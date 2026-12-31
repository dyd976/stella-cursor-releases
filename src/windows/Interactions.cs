// SPDX-FileCopyrightText: 2026 hpopeky
// SPDX-License-Identifier: MIT
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace StellaCursor {
    internal class Floating : Form {
        readonly bool interactive;
        internal Floating(bool mouse){
            interactive=mouse; FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;
            StartPosition=FormStartPosition.Manual;TopMost=true;DoubleBuffered=true;
        }
        protected override bool ShowWithoutActivation{get{return true;}}
        protected override CreateParams CreateParams{get{
            var cp=base.CreateParams;
            cp.ExStyle|=Native.WS_EX_NOACTIVATE|Native.WS_EX_TOOLWINDOW|Native.WS_EX_LAYERED|
                (interactive?0:Native.WS_EX_TRANSPARENT);
            return cp;
        }}
        protected override void WndProc(ref Message m){
            if(m.Msg==0x21){m.Result=new IntPtr(3);return;}
            if(!interactive&&m.Msg==0x84){m.Result=new IntPtr(-1);return;}
            base.WndProc(ref m);
        }
    }

    // A separate click-through layer keeps the ink on the press point as the pointer moves.
    internal sealed class ClickLines : Floating {
        readonly LayerSurface layer=new LayerSurface();
        int cancelled;
        const double Duration=.175;
        static readonly int[] angles={-14,30,72,115,158,200};
        internal ClickLines():base(false){}
        internal void Cancel(Motion m){
            cancelled=m.PressId;
            if(Visible)Hide();
        }
        internal void Render(Motion m,Settings cfg,double now,AppFilter filter){
            if(m.State==Act.Impact){RenderImpact(m,cfg,now,filter);return;}
            double age=now-m.PressTime;
            if(cancelled==m.PressId||!cfg.clickLines||cfg.reduceMotion||!m.Tapping||
               m.Drag!=DragKind.None||age>=Duration){
                Cancel(m);return;
            }
            var point=new Native.Pt((int)m.StartX,(int)m.StartY);
            if(filter.At(point,now)){Cancel(m);return;}
            double t=Motion.Clamp(age/Duration,0,1);
            float scale=(float)(cfg.autoDpi?m.PressScale:1);
            int r=(int)Math.Ceiling(31*scale);
            layer.Alloc(2*r);
            using(var g=Graphics.FromImage(layer.Picture)){
                g.Clear(Color.Transparent);
                g.TranslateTransform(r,r);g.ScaleTransform(scale,scale);
                PaintLines(g,t,Laser.Colors[cfg.dotColor]);
            }
            if(!Visible){Bounds=new Rectangle(point.X-r,point.Y-r,2*r,2*r);Show();}
            layer.Present(Handle,new Native.Pt(point.X-r,point.Y-r),
                cfg.opacityPercent*.01*(1-t*t*t));
        }
        // Positive local X points back into the display. The star stays at the hit.
        void RenderImpact(Motion m,Settings cfg,double now,AppFilter filter){
            double t=m.Age/.25;
            var point=m.ImpactPoint;
            if(!cfg.impactLines||cfg.reduceMotion||t>=1||m.ImpactScale<=0||
                m.ImpactBounds.IsEmpty||filter.At(point,now)){Cancel(m);return;}
            float scale=(float)(cfg.autoDpi?m.ImpactScale:1);
            int r=(int)Math.Ceiling(60*scale);
            layer.Alloc(2*r);
            using(var g=Graphics.FromImage(layer.Picture)){
                g.Clear(Color.Transparent);
                g.TranslateTransform(r,r);g.ScaleTransform(scale,scale);
                PaintImpact(g,m,scale,t);
            }
            var pos=new Native.Pt(point.X-r,point.Y-r);
            if(!Visible){Bounds=new Rectangle(pos.X,pos.Y,2*r,2*r);Show();}
            layer.Present(Handle,pos,cfg.opacityPercent*.01*(1-t*t*t));
        }
        static PointF Polar(double angle,double length){
            return new PointF((float)(Math.Cos(angle)*length),(float)(Math.Sin(angle)*length));
        }
        static void Star(Graphics g,Pen rim,Pen ink,Brush color,float radius,int tips,double angle){
            var shape=new PointF[tips*2];
            for(int i=0;i<shape.Length;i++)
                shape[i]=Polar(angle+i*Math.PI/tips,radius*(i%2==0?1:.49));
            g.DrawPolygon(rim,shape);g.FillPolygon(color,shape);g.DrawPolygon(ink,shape);
        }
        internal static void PaintImpact(Graphics g,Motion m,float scale,double t){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            var b=m.ImpactBounds;var p=m.ImpactPoint;
            int hx=m.HitX,hy=m.HitY;
            // Near a second edge, narrow the fan so even its outer sparks stay inside.
            if(hx==0)hx=p.X-b.Left<42*scale?-1:b.Right-1-p.X<42*scale?1:0;
            if(hy==0)hy=p.Y-b.Top<42*scale?-1:b.Bottom-1-p.Y<42*scale?1:0;
            double power=m.ImpactPower;
            float size=(float)(.57+.20*power);
            float inset=12*size;
            g.TranslateTransform(-hx*inset,-hy*inset);
            g.RotateTransform((float)(Math.Atan2(-hy,-hx)*180/Math.PI));
            g.ScaleTransform(size,size);
            double arc=hx*hy==0?1.30:.64;
            double travel=t*(2-t);
            int count=2+(int)Math.Round(2*power);
            using(var rim=new Pen(Color.FromArgb(255,252,247),3.2f))
            using(var ink=new Pen(Color.FromArgb(77,46,57),1.2f))
            using(var gold=new SolidBrush(Color.FromArgb(255,205,57)))
            using(var light=new SolidBrush(Color.FromArgb(255,245,151))){
                rim.LineJoin=ink.LineJoin=LineJoin.Round;
                for(int i=0;i<count;i++){
                    var state=g.Save();
                    g.RotateTransform((float)((2.0*i/(count-1)-1)*arc*180/Math.PI));
                    float end=(float)(10+travel*(i%2==0?25:19));
                    float start=end-(float)(8*(1-t));
                    if(t<.46){
                        var ray=new[]{new PointF(start,0),new PointF(end,-1.35f),new PointF(end+1,0),new PointF(end,1.35f)};
                        g.DrawPolygon(rim,ray);g.FillPolygon(gold,ray);g.DrawPolygon(ink,ray);
                    }
                    if(t>.23){
                        g.TranslateTransform(end+2,0);
                        g.ScaleTransform(.82f,.82f);
                        Star(g,rim,ink,i%2==0?gold:light,(float)(3.6-1.8*t),4,t*2+i);
                    }
                    g.Restore(state);
                }
                if(t<.78){
                    float radius=(float)(9.6*Math.Min(1,.68+2*t)*Math.Min(1,(.78-t)/.44));
                    Star(g,rim,ink,gold,radius,6,-.2);
                    g.FillEllipse(light,-radius*.39f,-radius*.39f,radius*.78f,radius*.78f);
                }
            }
        }
        internal static void PaintLines(Graphics g,double t,Color accent){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            float start=(float)(5+13*t*t);
            float reach=(float)(8+7*Math.Sin(Math.PI*Math.Min(1,t*1.65)) - 6*t*t);
            using(var rim=new Pen(Color.FromArgb(255,252,247),3.3f))
            using(var ink=new Pen(Color.FromArgb(77,46,57),1.25f))
            using(var fill=new SolidBrush(accent)){
                rim.LineJoin=ink.LineJoin=LineJoin.Round;
                for(int i=0;i<angles.Length;i++){
                    var saved=g.Save();
                    g.RotateTransform(angles[i]);
                    float end=start+reach*(i%2==0?1:.72f);
                    var ray=new[]{new PointF(start,0),new PointF(end-1.5f,-1.65f),
                        new PointF(end,0),new PointF(end-1.5f,1.65f)};
                    g.DrawPolygon(rim,ray);g.FillPolygon(fill,ray);g.DrawPolygon(ink,ray);
                    g.Restore(saved);
                }
            }
        }
        protected override void Dispose(bool disposing){
            if(disposing)layer.Dispose();
            base.Dispose(disposing);
        }
    }

    internal sealed class Ball {
        public double X,Y,Vx,Vy,Spin,Radius;
        public bool Held,Struck;
        public void Grab(){Held=true;Vx=Vy=0;}
        public void Pull(double x,double y,double dt){
            double f=1-Math.Exp(-24*dt);
            Vx+=(Motion.Clamp((x-X)/dt,-1800,1800)-Vx)*f;
            Vy+=(Motion.Clamp((y-Y)/dt,-1800,1800)-Vy)*f;
            Spin+=(x-X)/Radius;X=x;Y=y;
        }
        public bool Advance(double dt,Rectangle r,double px,double py,double dx,double dy,bool push){
            bool hit=false;
            Struck=false;double speed=Math.Sqrt(dx*dx+dy*dy)/dt;
            if(push&&speed>380*Radius/20){
                // Swept contact catches fast passes between timer samples.
                double u=Motion.Clamp(((X-px)*dx+(Y-py)*dy)/(dx*dx+dy*dy),-1,0);
                double a=X-px-u*dx,b=Y-py-u*dy;
                if(a*a+b*b<Radius*Radius*1.4){
                    double impulse=Math.Min(1100*Radius/20,speed*.64);
                    Vx=impulse*dx/(dt*speed);Vy=impulse*dy/(dt*speed);hit=Struck=true;
                }
            }
            X+=Vx*dt;Y+=Vy*dt;Spin+=Vx*dt/Radius;
            double decay=Math.Exp(-1.85*dt);
            Vx*=decay;Vy*=decay;
            double x=Motion.Clamp(X,r.Left+Radius,r.Right-Radius),y=Motion.Clamp(Y,r.Top+Radius,r.Bottom-Radius);
            if(X!=x){if(Math.Abs(Vx)>140)hit=true;Vx*=-.72;X=x;}
            if(Y!=y){if(Math.Abs(Vy)>140)hit=true;Vy*=-.72;Y=y;}
            if(Math.Abs(Vx)+Math.Abs(Vy)<4)Vx=Vy=0;
            return hit;
        }
    }
    internal sealed class Toy : Floating {
        internal readonly Ball ball=new Ball();
        int lastX,lastY;bool ready;
        public bool Active,Reduce;
        Fan mascot;
        readonly LayerSurface surface=new LayerSurface();
        double age,quiet,hitAge,cuddle,catchAfter,pushAfter;
        const double Reach=.16,Hold=1.1,Return=.18,Total=Reach+Hold+Return;
        double fromX,fromY,fromSize,fromSpin,gripScale,originX,originY;
        internal double DisplaySize {get;private set;}
        internal int BondFrame {get{
            double elapsed=Total-cuddle;
            return Caught&&elapsed>=Reach&&elapsed<Reach+Hold?Fan.Hug((elapsed-Reach)/Hold):-1;
        }}
        static double Smooth(double x){x=Motion.Clamp(x,0,1);return x*x*(3-2*x);}
        int launchSide;
        internal bool Caught {get{return cuddle>0;}}
        internal bool TryCatch(Native.Pt p,double scale){
            // Only a returning, moving mascot can be caught. Let slow pointer
            // approaches reach its own window for dragging or right-clicking.
            if(Reduce||ball.Held||ball.Struck||age<catchAfter||Caught)return false;
            double x=p.X-ball.X,y=p.Y-20*scale-ball.Y;
            if(x*x+y*y>Math.Pow(ball.Radius+9*scale,2)||x*ball.Vx+y*ball.Vy<=0||
                Math.Abs(ball.Vx)+Math.Abs(ball.Vy)<35)return false;
            originX=p.X;originY=p.Y;gripScale=scale;
            fromX=ball.X;fromY=ball.Y;fromSize=DisplaySize;
            fromSpin=lastAngle%360;
            if(fromSpin>180)fromSpin-=360;
            if(fromSpin< -180)fromSpin+=360;
            launchSide=ball.X<p.X?-1:1;
            cuddle=Total;ball.Vx=ball.Vy=0;return true;
        }
        float lastAngle;
        public void SetFan(Fan fan){
            mascot=fan;age=quiet=catchAfter=pushAfter=0;hitAge=1;
            if(Active)Suspend();
        }
        public Action Remove;
        public Toy():base(true){

            MouseDown+=delegate(object sender,MouseEventArgs e){
                if(e.Button==MouseButtons.Right){Remove();return;}
                if(e.Button==MouseButtons.Left){ball.Grab();Capture=true;}
            };
            MouseUp+=delegate{Release();};
            MouseCaptureChanged+=delegate{if(!Capture)ball.Held=false;};
        }
        public void Release(){ball.Held=false;if(Capture)Capture=false;}
        public void Suspend(){Release();ready=false;cuddle=0;Hide();}
        public void Toss(Native.Pt p,Rectangle r,double scale){
            age=quiet=0;hitAge=1;cuddle=0;catchAfter=.65;pushAfter=0;ball.Spin=0;Active=true;ball.Radius=Math.Round(20*scale);
            ball.X=Motion.Clamp(p.X,r.Left+ball.Radius,r.Right-ball.Radius);
            ball.Y=Motion.Clamp(p.Y,r.Top+ball.Radius,r.Bottom-ball.Radius);
            ball.Vx=(p.X<r.Left+r.Width/2?510:-510)*scale;ball.Vy=-400*scale;ready=false;
        }
        public bool TickBall(Native.Pt p,double dt,bool held,bool push,bool cancel=false){
            dt=Motion.Clamp(dt,.004,.05);
            double dx=ready?p.X-lastX:0,dy=ready?p.Y-lastY:0;
            ready=true;lastX=p.X;lastY=p.Y;
            if(!held&&ball.Held)Release();
            var pos=ball.Held?p:new Native.Pt((int)ball.X,(int)ball.Y);
            var monitor=Native.MonitorFromPoint(pos,2);
            var info=new Native.MonitorInfo{Size=Marshal.SizeOf(typeof(Native.MonitorInfo))};
            if(!Native.GetMonitorInfo(monitor,ref info))return false;
            ball.Radius=Math.Round(20*Native.Dpi(monitor)/96.0);
            int r=(int)ball.Radius;
            if(Caught){
                ball.Struck=false;
                double elapsed=Total-cuddle;
                double dx0=p.X-originX,dy0=p.Y-originY;
                if(held||Reduce||cancel||dx0*dx0+dy0*dy0>=Math.Pow(6*r/20.0,2)){
                    // Release at the last rendered position even if the pointer jumped.
                    cuddle=0;
                }else{
                    cuddle=Math.Max(0,cuddle-dt);
                    elapsed=Total-cuddle;
                    double t=Smooth(elapsed/Reach),outward=Smooth((elapsed-Reach-Hold)/Return);
                    double reach=34*gripScale;
                    ball.X=fromX+(p.X-fromX)*t+launchSide*r*1.25*outward;
                    ball.Y=fromY+(p.Y-14*gripScale-fromY)*t-r*.35*outward;
                    DisplaySize=fromSize+(reach-fromSize)*t+(r*1.94-reach)*outward;
                    if(BondFrame>=0){if(Visible)Hide();return false;}
                    if(Caught){
                        PresentFan(r,elapsed<Reach?2:1,(float)DisplaySize,(float)(fromSpin*(1-t)));
                        return false;
                    }
                }
                catchAfter=age+1.2;pushAfter=age+.1;ball.Spin=0;
                ball.Vx=launchSide*r*10;ball.Vy=-r*5;
                hitAge=1;quiet=0;
                if(DisplaySize<=0)DisplaySize=r*1.94;
            }
            bool hit=false;
            if(ball.Held)ball.Pull(p.X,p.Y,dt);
            else hit=ball.Advance(dt,info.Work.Managed,p.X,p.Y,dx,dy,push&&!held&&age>=pushAfter);
            age+=dt;hitAge=hit?0:hitAge+dt;
            double speed=Math.Abs(ball.Vx)+Math.Abs(ball.Vy);
            quiet=ball.Held||speed>5?0:quiet+dt;
            int pose=Reduce?0:ball.Held?((int)(age*7)%2==0?3:2):age<.55?1:
                hitAge<.25?5:speed>60?2:quiet>12?7:quiet>7?6:quiet>3?4:0;
            float roll=Reduce?0:ball.Held?(float)(Math.Sin(age*13)*14):
                age>.55&&speed>60?(float)(ball.Spin*180/Math.PI):0;
            double target=r*(roll==0?1.94:1.68);
            if(DisplaySize<=0||age<=dt)DisplaySize=target;
            DisplaySize+=(target-DisplaySize)*(1-Math.Exp(-25*dt));
            PresentFan(r,pose,(float)DisplaySize,roll);
            return hit;
        }
        void PresentFan(int r,int pose,float size,float roll){
            lastAngle=roll;
            int pad=Math.Max(r,(int)Math.Ceiling(size*(roll==0?.5:.71)));
            surface.Alloc(2*pad);
            using(var g=Graphics.FromImage(surface.Picture)){
                g.Clear(Color.Transparent);
                mascot.Draw(g,pose,pad,pad,size,roll);
            }
            var pos2=new Native.Pt((int)Math.Round(ball.X)-pad,(int)Math.Round(ball.Y)-pad);
            if(!Visible){Bounds=new Rectangle(pos2.X,pos2.Y,pad*2,pad*2);Show();}
            surface.Present(Handle,pos2,1);
        }
        protected override void Dispose(bool disposing){
            if(disposing)surface.Dispose();
            base.Dispose(disposing);
        }
    }
}
