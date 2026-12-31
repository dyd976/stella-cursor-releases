// SPDX-FileCopyrightText: 2026 hpopeky
// SPDX-License-Identifier: MIT
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace StellaCursor {
    // X/Y in Motion always describe the OS input sample. These are presentation coordinates.
    internal sealed class Companion {
        public double X,Y;
        public bool Ready;
        public bool Detached;
        double returnX,returnY,progress;
        public static bool Contact(Motion m){
            return m.Drag!=DragKind.None||m.State==Act.ClickL||m.State==Act.ClickM||
                m.State==Act.ClickR||m.State==Act.Impact||m.State==Act.Play;
        }
        public void Step(Motion m,Settings cfg,double dt,double dpi,double size,Rectangle bounds,bool reset){
            bool direct=cfg.pointerMode==2||cfg.reduceMotion||Contact(m)||m.State==Act.Roll;
            bool locked=!direct&&(m.State==Act.Purr||m.State==Act.Dizzy);
            if(reset||!Ready||direct){X=m.X;Y=m.Y;Detached=false;Ready=true;}
            double desired=locked?Motion.Clamp((m.X-X)/dpi*.14,-7,7):m.Look;
            m.Gaze+=(desired-m.Gaze)*(1-Math.Exp(-dt*21));
            if(locked){
                double dx=X-m.X,dy=Y-m.Y;
                double f=90*dpi/Math.Max(90*dpi,Math.Sqrt(dx*dx+dy*dy));
                returnX=dx*f;returnY=dy*f;progress=0;Detached=true;
            }else if(Detached){
                progress=Math.Min(1,progress+dt*cfg.followPercent/12.5);
                Detached=progress<1-1e-9;
            }
            double weight=Detached?1-progress*progress*(3-2*progress):0;
            X=m.X+returnX*weight;Y=m.Y+returnY*weight;
        }
    }

    // Keep text, link and resize cursors intact. The private pipe closes on exit.
    internal sealed class Laser : IDisposable {
        Process host;
        string last="off";
        bool failed;
        readonly Stopwatch clock=Stopwatch.StartNew();
        long retryAt,checkAt,windowStart;
        int attempts,restarts,repairs;
        volatile string status="idle";
        string lastError="none";
        string lastRole="unknown";
        public void Observe(IntPtr cursor){
            if(cursor==IntPtr.Zero)return;
            lastRole=cursor==Role(Arrow)?"arrow":cursor==Role(Wait)?"wait":cursor==Role(Starting)?"appstarting":"other";
        }
        internal string Report(Settings cfg){
            return "Stella Cursor "+Support.Current+" / Windows "+Environment.OSVersion.Version+
                "\r\nMode: "+new[]{"hybrid","Windows","integrated"}[cfg.pointerMode]+
                " / menu: "+new[]{"character","Windows","dot"}[cfg.menuPointer]+
                "\r\nMarker: "+(!cfg.tipMarker?"hidden":cfg.arrowTip?"arrow":"triangle")+
                " / last cursor: "+lastRole+
                "\r\nHost: "+(failed?"paused":host==null?"idle":host.HasExited?"exited":"running")+
                " / last check: "+status+
                "\r\nRestarts: "+restarts+" / repairs: "+repairs+
                "\r\nLast error: "+lastError;
        }
        internal void Reset(){
            Dispose();failed=false;attempts=0;retryAt=0;last="off";status="idle";
        }
        public static readonly Color[] Colors={Color.FromArgb(255,35,93),Color.FromArgb(0,166,244),Color.FromArgb(146,76,255),Color.FromArgb(0,190,134)};
        internal static string Command(Settings cfg,double scale,bool detached,Motion m,string member=null){
            if(cfg.pointerMode==1)return "off";
            if(!detached&&m.Drag==DragKind.None&&m.State!=Act.Impact){
                if(!cfg.tipMarker)return "hidden";
                Point dir=cfg.PointFor(member??cfg.character).Direction;
                return (cfg.arrowTip?"pin ":"tip ")+TipPixels(cfg.tipSize,scale)+" "+cfg.dotColor+" "+dir.X+" "+dir.Y;
            }
            return Math.Max(3,(int)Math.Round(cfg.dotSize*scale))+" "+cfg.dotColor;
        }
        public void Update(Settings cfg,double scale,bool detached,Motion m,string member){
            Send(Command(cfg,scale,detached,m,member));
        }
        public void ThemeChanged(){
            if(last=="off"||failed)return;
            Send("theme");
            last="off";
        }
        internal static string MenuCommand(Settings cfg,double scale){
            if(cfg.menuPointer==0)return "panel";
            if(cfg.menuPointer==1)return "off";
            return Math.Max(3,(int)Math.Round(cfg.dotSize*scale))+" "+cfg.dotColor;
        }
        public void Menu(SpriteBank sprites,Settings cfg,double scale){
            string cmd=MenuCommand(cfg,scale);
            if(cmd=="panel")Panel(sprites,cfg,cfg.autoDpi?scale:1);
            else Send(cmd);
        }
        public void Panel(SpriteBank sprites,Settings cfg,double dpi){Send(sprites.PanelCursor(cfg,dpi));}
        public void Restore(){Send("off");}
        public bool Failed{get{return failed;}}
        void Lost(string reason,bool conflict){
            lastError=reason;
            Dispose();last="off";status="failed";
            long now=clock.ElapsedMilliseconds;
            if(now-windowStart>=60000){attempts=0;windowStart=now;}
            failed=conflict||++attempts>3;
            if(!failed)retryAt=now+500L*(1<<(attempts-1));
        }
        void Send(string cmd){
            if(failed)return;
            try{
                if(host!=null&&host.HasExited){
                    int code=host.ExitCode;Lost("exit "+code,code==3);return;
                }
                long now=clock.ElapsedMilliseconds;
                if(now<retryAt)return;
                if(host!=null&&last!="off"&&now>=checkAt&&cmd!="off"&&cmd!="theme"){
                    checkAt=now+2000;
                    host.StandardInput.WriteLine("check");
                }
                if(cmd==last)return;
                if(host==null){
                    if(cmd=="off")return;
                    host=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--laser-host --report"){
                        UseShellExecute=false,RedirectStandardInput=true,RedirectStandardOutput=true,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden});
                    if(attempts>0)restarts++;
                    checkAt=now+2000;
                    status="starting";
                    host.OutputDataReceived+=delegate(object sender,DataReceivedEventArgs e){
                        if(sender!=host||e.Data==null)return;
                        if(e.Data=="repaired")System.Threading.Interlocked.Increment(ref repairs);
                        if(e.Data=="ok"||e.Data=="repaired")status=e.Data;
                    };
                    host.BeginOutputReadLine();
                }
                host.StandardInput.WriteLine(cmd);host.StandardInput.Flush();last=cmd;
            }catch(Exception e){Lost(e.GetType().Name,false);}
        }
        public void Dispose(){
            var p=host;host=null;
            if(p==null)return;
            try{p.StandardInput.Close();if(!p.WaitForExit(1500)||p.ExitCode!=0)Reload();}
            catch(Exception){Reload();}
            finally{p.Dispose();}
        }
        const int Arrow=32512,Wait=32514,Starting=32650;
        static IntPtr Role(int id){return Native.LoadCursor(IntPtr.Zero,new IntPtr(id));}
        [StructLayout(LayoutKind.Sequential)] struct IconInfo{
            public int icon,hotX,hotY;
            public IntPtr mask,color;
        }
        [DllImport("user32.dll")] static extern IntPtr CreateIconIndirect(ref IconInfo info);
        [DllImport("user32.dll")] static extern bool SetSystemCursor(IntPtr cursor,int id);
        [DllImport("user32.dll")] static extern bool DestroyCursor(IntPtr cursor);
        [DllImport("user32.dll")] static extern bool DrawIconEx(IntPtr dc,int x,int y,IntPtr cursor,int width,int height,int frame,IntPtr brush,int flags);
        [DllImport("user32.dll")] static extern IntPtr CopyImage(IntPtr h,int type,int w,int height,uint flags);
        [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action,uint param,IntPtr data,uint flags);
        [DllImport("gdi32.dll")] static extern IntPtr CreateBitmap(int w,int h,uint planes,uint bits,byte[] data);
        static bool Reload(){return SystemParametersInfo(0x57,0,IntPtr.Zero,0);}
        [DllImport("user32.dll")] static extern IntPtr CreateCursor(IntPtr instance,int x,int y,int width,int height,byte[] andMask,byte[] xorMask);
        static IntPtr MakeHidden(){
            // Monochrome AND=1, XOR=0 leaves every screen pixel unchanged.
            int w=Native.GetSystemMetrics(13),h=Native.GetSystemMetrics(14);
            var mask=new byte[((w+15)/16)*2*h];
            for(int i=0;i<mask.Length;i++)mask[i]=255;
            return CreateCursor(IntPtr.Zero,w/2,h/2,w,h,mask,new byte[mask.Length]);
        }
        internal static IntPtr MakeDot(int diameter,Color color){
            double radius=diameter*.5;
            int n=Math.Max(32,(diameter*3+15)/16*16),center=n/2;
            var info=new IconInfo{hotX=center,hotY=center};
            try{
                var header=new Native.BitmapHeader{Size=(uint)Marshal.SizeOf(typeof(Native.BitmapHeader)),Width=n,Height=-n,Planes=1,BitCount=32};
                IntPtr bits;
                info.color=Native.CreateDIBSection(IntPtr.Zero,ref header,0,out bits,IntPtr.Zero,0);
                info.mask=CreateBitmap(n,n,1,1,new byte[n*n/8]);
                if(info.color==IntPtr.Zero||info.mask==IntPtr.Zero)return IntPtr.Zero;
                var pixels=new int[n*n];
                for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                    double d=Math.Sqrt((x-center)*(x-center)+(y-center)*(y-center));
                    if(d>radius*2.6)continue;
                    Color c=d<radius*.34?Color.White:d<radius?color:d<radius+.85?Color.FromArgb(84,23,51):color;
                    int alpha=d<radius?255:d<radius+.85?195:(int)(115*Math.Exp(-2.2*(d-radius)/radius));
                    pixels[y*n+x]=(alpha<<24)|((c.R*alpha/255)<<16)|((c.G*alpha/255)<<8)|(c.B*alpha/255);
                }
                Marshal.Copy(pixels,0,bits,pixels.Length);
                return CreateIconIndirect(ref info);
            }finally{
                if(info.mask!=IntPtr.Zero)Native.DeleteObject(info.mask);
                if(info.color!=IntPtr.Zero)Native.DeleteObject(info.color);
            }
        }
        // Shell flyouts can sit above normal topmost windows. Compose a native
        // cursor once per pack/size instead of fighting the shell for z-order.
        internal static string PanelCommand(Atlas rest,int size,int color,ClickPoint point=null,string tail=null){
            int n=(size+16+7)&~7;
            int x=n/2,y=n-6;
            if(point!=null&&point.mode!=0){
                x=point.mode==2?6:Math.Max(6,Math.Min(n-6,n/2-(int)Math.Round((10+point.x)*size/110.0)));
                y=point.mode==2?6:Math.Max(6,Math.Min(n-6,n-6-(int)Math.Round(point.y*size/110.0)));
            }
            using(var image=new Bitmap(n,n,System.Drawing.Imaging.PixelFormat.Format32bppPArgb)){
                using(var g=Graphics.FromImage(image)){
                    var f=rest.Info.rows[0][0];
                    float scale=(float)size/Math.Max(f.w,f.h);
                    g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                    var box=new RectangleF((n-f.w*scale)/2,n-15-f.h*scale,f.w*scale,f.h*scale);
                    if(tail!=null){
                        // Fit the silhouette inside the native 224px limit without moving the hotspot.
                        var state=g.Save();
                        g.TranslateTransform(n/2f,0);
                        g.ScaleTransform(Math.Min(1f,(n/2f-2)*110/(80*size)),1);
                        g.TranslateTransform(-n/2f,0);
                        Tails.Draw(g,tail,box,"rest",0,0,true,0);
                        g.Restore(state);
                    }
                    g.DrawImage(rest.Picture,box,
                        new Rectangle(f.x,f.y,f.w,f.h),GraphicsUnit.Pixel);
                    g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    g.FillEllipse(Brushes.Black,x-5,y-5,10,10);
                    g.FillEllipse(Brushes.White,x-4,y-4,8,8);
                    using(var dot=new SolidBrush(Colors[color]))g.FillEllipse(dot,x-3,y-3,6,6);
                }
                var data=image.LockBits(new Rectangle(0,0,n,n),System.Drawing.Imaging.ImageLockMode.ReadOnly,image.PixelFormat);
                var bytes=new byte[n*n*4];
                try{Marshal.Copy(data.Scan0,bytes,0,bytes.Length);}finally{image.UnlockBits(data);}
                return "panel "+n+" "+x+" "+y+" "+Convert.ToBase64String(bytes);
            }
        }
        static IntPtr MakePanel(string cmd){
            var fields=cmd.Split(' ');
            int n,x,y;
            if(fields.Length!=5||!Int32.TryParse(fields[1],out n)||n<40||n>224||n%8!=0||
                !Int32.TryParse(fields[2],out x)||!Int32.TryParse(fields[3],out y)||x<0||x>=n||y<0||y>=n)return IntPtr.Zero;
            var bytes=Convert.FromBase64String(fields[4]);
            if(bytes.Length!=n*n*4)return IntPtr.Zero;
            return ColorCursor(n,x,y,bytes);
        }
        // The native hotspot stays on the top-left vertex even between overlay frames.
        // Paint inside the hotspot, including the antialiasing fringe. Never shift the OS click.
        internal static int TipPixels(int size,double scale){
            return Math.Max(4,Math.Min(24,(int)Math.Round(size*scale)));
        }
        // Build both previews and native cursors from the same vertices and hotspot.
        internal static Bitmap TipImage(int size,Color color,bool arrow,Point dir,out Point hot){
            int n=Math.Max(32,(size+15)&~7);
            hot=new Point(dir.X==0?n/2:dir.X<0?2:n-3,dir.Y==0?n/2:dir.Y<0?2:n-3);
            var image=new Bitmap(n,n,PixelFormat.Format32bppPArgb);
            bool axial=dir.X==0||dir.Y==0;
            float unit=size*(axial?0.70710678f:0.5f);
            Point tip=hot;
            // Project the original diagonal marker onto inward and perpendicular axes.
            Func<float,float,PointF> vertex=delegate(float a,float b){
                float along=(a+b)*unit,across=(a-b)*unit;
                return new PointF(tip.X-dir.X*along-dir.Y*across,tip.Y-dir.Y*along+dir.X*across);
            };
            using(var g=Graphics.FromImage(image)){
                g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                g.SetClip(new Rectangle(2,2,n-4,n-4));
                PointF[] points=arrow
                    ?new[]{vertex(0,0),vertex(1,.54f),vertex(.56f,.56f),vertex(.54f,1)}
                    :new[]{vertex(0,0),vertex(1,.28f),vertex(.28f,1)};
                using(var fill=new SolidBrush(Color.FromArgb(235,(color.R+255)/2,(color.G+255)/2,(color.B+255)/2)))
                using(var rim=new Pen(Color.FromArgb(218,49,39,46),Math.Max(1f,size*.12f))){
                    rim.LineJoin=System.Drawing.Drawing2D.LineJoin.Round;
                    g.DrawPolygon(rim,points);g.FillPolygon(fill,points);
                }
            }
            // The rounded outline must not widen the outermost pixel into a flat edge.
            if(axial)for(int i=0;i<n;i++){
                if(dir.X==0)image.SetPixel(i,hot.Y,Color.Transparent);
                else image.SetPixel(hot.X,i,Color.Transparent);
            }
            image.SetPixel(hot.X,hot.Y,Color.FromArgb(49,39,46));
            image.SetPixel(hot.X-dir.X,hot.Y-dir.Y,Color.White);
            return image;
        }
        internal static IntPtr MakeTip(int size,Color color,bool arrow,Point dir){
            Point hot;
            using(var image=TipImage(size,color,arrow,dir,out hot)){
                int n=image.Width;
                var data=image.LockBits(new Rectangle(0,0,n,n),System.Drawing.Imaging.ImageLockMode.ReadOnly,image.PixelFormat);
                var pixels=new byte[n*n*4];
                try{Marshal.Copy(data.Scan0,pixels,0,pixels.Length);}finally{image.UnlockBits(data);}
                return ColorCursor(n,hot.X,hot.Y,pixels);
            }
        }
        static IntPtr ColorCursor(int n,int x,int y,byte[] bytes){
            var info=new IconInfo{hotX=x,hotY=y};
            try{
                var h=new Native.BitmapHeader{Size=(uint)Marshal.SizeOf(typeof(Native.BitmapHeader)),Width=n,Height=-n,Planes=1,BitCount=32};
                IntPtr bits;
                info.color=Native.CreateDIBSection(IntPtr.Zero,ref h,0,out bits,IntPtr.Zero,0);
                info.mask=CreateBitmap(n,n,1,1,new byte[((n+15)/16)*2*n]);
                if(info.color==IntPtr.Zero||info.mask==IntPtr.Zero)return IntPtr.Zero;
                Marshal.Copy(bytes,0,bits,bytes.Length);
                return CreateIconIndirect(ref info);
            }finally{
                if(info.color!=IntPtr.Zero)Native.DeleteObject(info.color);
                if(info.mask!=IntPtr.Zero)Native.DeleteObject(info.mask);
            }
        }
        internal static void CheckPanel(Atlas rest){
            foreach(int size in new[]{28,46,96,138,208})foreach(int mode in new[]{0,1,2,3}){
                string command=PanelCommand(rest,size,0,new ClickPoint(mode,-56,83));
                if(command.Length>267640)throw new Exception("Panel command too large");
                var handle=MakePanel(command);
                if(handle==IntPtr.Zero)throw new Exception("Quick settings cursor creation failed");
                DestroyCursor(handle);
            }
        }
        // A valid HCURSOR can draw nothing. Check the system arrow, never an
        // application's active cursor (games intentionally hide their own).
        static bool Transparent(IntPtr cursor){
            if(cursor==IntPtr.Zero)return false;
            using(var bitmap=new Bitmap(32,32,PixelFormat.Format24bppRgb))
            using(var graphics=Graphics.FromImage(bitmap)){
                foreach(var background in new[]{Color.Black,Color.White}){
                    graphics.Clear(background);
                    IntPtr dc=graphics.GetHdc();
                    try{
                        if(!DrawIconEx(dc,0,0,cursor,32,32,0,IntPtr.Zero,3))return false;
                    }finally{graphics.ReleaseHdc(dc);}
                    for(int y=0;y<32;y++)for(int x=0;x<32;x++)
                        if(bitmap.GetPixel(x,y).ToArgb()!=background.ToArgb())return false;
                }
                return true;
            }
        }
        static IntPtr SystemArrow(){return Native.LoadCursor(IntPtr.Zero,new IntPtr(Arrow));}
        internal static void RecoverArrow(){
            if(Transparent(SystemArrow()))Reload();
        }
        static IntPtr SaveArrow(){
            IntPtr copy=CopyImage(SystemArrow(),2,0,0,0);
            if(!Transparent(copy))return copy;
            DestroyCursor(copy);
            Reload();
            copy=CopyImage(SystemArrow(),2,0,0,0);
            if(!Transparent(copy))return copy;
            DestroyCursor(copy);
            return IntPtr.Zero;
        }
        // Reload the scheme to restore animated wait cursors. CopyImage alone
        // can flatten animations. Keep snapshots for a failed scheme reload.
        static readonly int[] roles={Arrow,Wait,Starting};
        static void PutBack(IntPtr[] saved){
            if(saved[0]==IntPtr.Zero)return;
            bool loaded=Reload();
            for(int i=0;i<roles.Length;i++){
                if(saved[i]==IntPtr.Zero)continue;
                if(loaded)DestroyCursor(saved[i]);
                else SetSystemCursor(saved[i],roles[i]);
                saved[i]=IntPtr.Zero;
            }
        }
        static int Stamp(int role){
            using(var bitmap=new Bitmap(32,32,PixelFormat.Format32bppArgb))
            using(var g=Graphics.FromImage(bitmap)){
                g.Clear(Color.Gray);
                IntPtr dc=g.GetHdc();
                try{if(!DrawIconEx(dc,0,0,Role(role),32,32,0,IntPtr.Zero,3))return 0;}
                finally{g.ReleaseHdc(dc);}
                var pixels=bitmap.LockBits(new Rectangle(0,0,32,32),ImageLockMode.ReadOnly,bitmap.PixelFormat);
                try{
                    int hash=17;
                    for(int i=0;i<1024;i++)hash=unchecked(hash*31+Marshal.ReadInt32(pixels.Scan0,4*i));
                    return hash;
                }finally{bitmap.UnlockBits(pixels);}
            }
        }
        internal static int RunHost(bool report){
            var saved=new IntPtr[3];
            var stamps=new int[3];
            string active=null;
            var timer=Stopwatch.StartNew();
            int conflicts=0;
            try{
                using(var output=report?new StreamWriter(Console.OpenStandardOutput()){AutoFlush=true}:null)
                using(var input=new StreamReader(Console.OpenStandardInput())){
                    string cmd;
                    while((cmd=SelectionHost.ReadCommand(input,267640))!=null){
                        if(cmd=="theme"){
                            // Windows just reloaded the scheme. Discard our copy of the previous arrow.
                            PutBack(saved);active=null;continue;
                        }
                        if(cmd=="off"){PutBack(saved);active=null;continue;}
                        bool repair=cmd=="check";
                        if(repair){
                            if(active==null)continue;
                            bool changed=false;
                            for(int i=0;i<roles.Length;i++)if(Stamp(roles[i])!=stamps[i])changed=true;
                            if(!changed){if(report)output.WriteLine("ok");continue;}
                            if(timer.ElapsedMilliseconds>=60000){timer.Restart();conflicts=0;}
                            if(++conflicts>3)return 3;
                            cmd=active;
                        }
                        bool arrow=cmd.StartsWith("pin ",StringComparison.Ordinal);
                        bool tip=arrow||cmd.StartsWith("tip ",StringComparison.Ordinal);
                        bool hidden=cmd=="hidden",panel=cmd.StartsWith("panel ",StringComparison.Ordinal);
                        int size=0,index=0,dx=0,dy=0;
                        if(!hidden&&!panel){
                            var fields=(tip?cmd.Substring(4):cmd).Split(' ');
                            if(fields.Length!=(tip?4:2)||!int.TryParse(fields[0],out size)||!int.TryParse(fields[1],out index))return 1;
                            if(tip&&(size<4||size>24||!int.TryParse(fields[2],out dx)||!int.TryParse(fields[3],out dy)||
                                dx < -1||dx>1||dy < -1||dy>1||(dx==0&&dy==0)))return 1;
                            if(size<2||size>64||index<0||index>=Colors.Length)return 1;
                        }
                        bool first=active==null;
                        if(first){
                            saved[0]=SaveArrow();
                            if(saved[0]==IntPtr.Zero)return 1;
                            for(int i=1;i<roles.Length;i++){
                                saved[i]=CopyImage(Role(roles[i]),2,0,0,0);
                                if(saved[i]==IntPtr.Zero)return 1;
                            }
                        }
                        IntPtr dot=tip?MakeTip(size,Colors[index],arrow,new Point(dx,dy)):panel?MakePanel(cmd):hidden?MakeHidden():MakeDot(size,Colors[index]);
                        if(dot==IntPtr.Zero||!SetSystemCursor(dot,Arrow))return 1;
                        stamps[0]=Stamp(Arrow);
                        if(first||repair){
                            for(int i=1;i<roles.Length;i++){
                                IntPtr busy=MakeDot(6,Colors[index]);
                                if(busy==IntPtr.Zero||!SetSystemCursor(busy,roles[i]))return 1;
                                stamps[i]=Stamp(roles[i]);
                            }
                        }
                        active=cmd;
                        if(report&&(first||repair))output.WriteLine(repair?"repaired":"ok");
                    }
                }
                return 0;
            }catch(Exception){return 1;}
            finally{PutBack(saved);}
        }
        internal static void CheckDot(){
            foreach(int size in new[]{4,5,6,8,10,20}){
                var tip=MakeTip(size,Colors[0],false,new Point(-1,1));
                if(tip==IntPtr.Zero)throw new Exception("Triangle creation failed");
                if(Transparent(tip))throw new Exception("Visible tip detected as blank");
                DestroyCursor(tip);
            }
            IntPtr dot=MakeDot(6,Colors[0]);
            if(dot==IntPtr.Zero)throw new Exception("Laser cursor creation failed");
            DestroyCursor(dot);
            IntPtr blank=MakeHidden();
            if(blank==IntPtr.Zero)throw new Exception("Transparent cursor creation failed");
            IntPtr copy=CopyImage(blank,2,0,0,0);
            try{
                if(copy==IntPtr.Zero||!Transparent(blank)||!Transparent(copy))
                    throw new Exception("Blank arrow accepted as a restore target");
            }finally{
                if(copy!=IntPtr.Zero)DestroyCursor(copy);
                DestroyCursor(blank);
            }
        }
    }
}
