// SPDX-FileCopyrightText: 2026 hpopeky
// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Diagnostics;
using System.Web.Script.Serialization;
using System.Threading;
using System.Windows.Automation;

namespace StellaCursor {
    internal sealed class SelectionProbe : IDisposable {
        readonly JavaScriptSerializer json=new JavaScriptSerializer();
        volatile SelectionHost.Reply latest;
        SelectionHost.Reply decoded;
        Rectangle[] lines;
        Process host;
        int generation=-1,failures;
        double retryAt;
        bool sent;
        public double Age=-1;
        public string Status="pending";
        internal static Rectangle[] Bounds(AutomationElement element){
            object raw;
            if(element.Current.IsPassword||!element.TryGetCurrentPattern(TextPattern.Pattern,out raw))return null;
            var pattern=(TextPattern)raw;
            var lines=new List<Rectangle>();
            var view=element.Current.BoundingRectangle;
            foreach(var range in pattern.GetSelection()){
                foreach(var rect in range.GetBoundingRectangles()){
                    var r=System.Windows.Rect.Intersect(view,rect);
                    if(r.IsEmpty||r.Width<1||r.Height<3||r.Height>256||r.Width>32000)continue;
                    lines.Add(Rectangle.FromLTRB((int)Math.Floor(r.Left),(int)Math.Floor(r.Top),
                        (int)Math.Ceiling(r.Right),(int)Math.Ceiling(r.Bottom)));
                    if(lines.Count==64)return lines.ToArray();
                }
            }
            return lines.Count>0?lines.ToArray():null;
        }
        // Chromium exposes TextPattern on individual words. Their viewport clips a
        // multi-line selection to the starting run, even when GetSelection is global.
        internal static Rectangle[] Merge(Rectangle[] rects){
            if(rects==null||rects.Length<2)return rects;
            Array.Sort(rects,delegate(Rectangle a,Rectangle b){
                int order=a.Top.CompareTo(b.Top);return order!=0?order:a.Left.CompareTo(b.Left);
            });
            var lines=new List<Rectangle>();
            foreach(var r in rects){
                if(lines.Count>0){
                    var prev=lines[lines.Count-1];
                    if(Math.Abs(prev.Bottom-r.Bottom)<=2&&Math.Abs(prev.Top-r.Top)<=3&&
                        r.Left<=prev.Right+2&&r.Right>=prev.Left-2){
                        lines[lines.Count-1]=Rectangle.Union(prev,r);continue;
                    }
                }
                lines.Add(r);
            }
            return lines.ToArray();
        }
        internal static Rectangle[] Query(int x,int y,out string source,Action<AutomationElement> watch){
            source="empty";
            var e=AutomationElement.FromPoint(new System.Windows.Point(x,y));
            if(e==null||e.Current.IsPassword)return null;
            int pid=e.Current.ProcessId;
            using(var self=System.Diagnostics.Process.GetCurrentProcess())if(pid==self.Id)return null;
            AutomationElement leaf=e;
            for(int i=0;i<16&&e!=null&&e.Current.ProcessId==pid;i++){
                if(e.Current.IsPassword)return null;
                var role=e.Current.ControlType;
                if(role==ControlType.Document||role==ControlType.Edit){
                    watch(e);
                    var result=Bounds(e);
                    if(result!=null){
                        source=role==ControlType.Document?"document":"edit";
                        return Merge(result);
                    }
                    if(role==ControlType.Edit)return null;
                }
                e=TreeWalker.ControlViewWalker.GetParent(e);
            }
            var focused=AutomationElement.FocusedElement;
            if(focused!=null&&focused.Current.ProcessId==pid&&!focused.Current.IsPassword&&
               focused.Current.BoundingRectangle.Contains(x,y)){
                var result=Bounds(focused);
                if(result!=null){source="focus";return Merge(result);}
            }
            var partial=Bounds(leaf);
            if(partial!=null)source="leaf";
            return Merge(partial);
        }
        void Receive(object sender,DataReceivedEventArgs e){
            if(e.Data==null||sender!=host)return;
            try{latest=json.Deserialize<SelectionHost.Reply>(e.Data);}catch(ArgumentException){}
        }
        void EnsureHost(){
            if(host==null){
                var p=new Process{StartInfo=new ProcessStartInfo(System.Windows.Forms.Application.ExecutablePath,"--selection-host"){
                    RedirectStandardInput=true,RedirectStandardOutput=true,UseShellExecute=false,CreateNoWindow=true,
                    WindowStyle=ProcessWindowStyle.Hidden}};
                p.OutputDataReceived+=Receive;
                host=p;p.Start();p.BeginOutputReadLine();
            }
        }
        double warmAfter;
        public void Warm(double now){
            if(generation>=0||now<warmAfter)return;
            warmAfter=now+1;
            try{
                if(host!=null&&host.HasExited)Dispose();
                EnsureHost();
            }catch(Exception){Dispose();warmAfter=now+10;}
        }
        void Connect(Motion m){
            EnsureHost();
            latest=null;
            host.StandardInput.WriteLine(m.PressId+" "+(int)m.StartX+" "+(int)m.StartY);
            host.StandardInput.Flush();
        }
        public void Stop(){
            if(generation<0)return;
            generation=-1;latest=decoded=null;lines=null;
            try{if(host!=null){host.StandardInput.WriteLine("stop");host.StandardInput.Flush();}}
            catch(Exception){Dispose();}
        }
        public void Dispose(){
            var p=host;host=null;
            if(p==null)return;
            try{p.StandardInput.Close();}catch(Exception){}
            p.Dispose();
        }
        public Rectangle[] Sample(Motion m,double now){
            int id=m.PressId;
            if(generation!=id){generation=id;failures=0;retryAt=0;sent=false;latest=null;}
            try{
                if(host!=null&&host.HasExited){
                    Dispose();
                    // Only an in-flight request consumes this gesture's retry budget.
                    if(sent){sent=false;failures++;retryAt=now+.25;}
                }
                if(failures>=2||now<retryAt){Status="backoff";Age=-1;return null;}
                if(!sent){Connect(m);sent=true;}
            }catch(Exception){Dispose();sent=false;failures++;retryAt=now+.25;Status="unavailable";Age=-1;return null;}
            var snap=latest;
            Age=snap!=null&&snap.Id==id?(Stopwatch.GetTimestamp()-snap.Stamp)/(double)Stopwatch.Frequency:-1;
            Status=Age<0?"pending":Age>=.16?"expired":snap.Source;
            if(Age<0||Age>=.16||snap.Boxes==null)return null;
            if(decoded!=snap){
                var b=snap.Boxes;lines=new Rectangle[b.Length/4];
                for(int i=0;i<lines.Length;i++)lines[i]=new Rectangle(b[4*i],b[4*i+1],b[4*i+2],b[4*i+3]);
                decoded=snap;
            }
            return lines;
        }
    }
    internal sealed class Underline : IDisposable {
        readonly List<Floating> strips=new List<Floating>();
        readonly SelectionProbe probe=new SelectionProbe();
        string source;
        double age;
        int rectangles;
        // Log the actual presentation sample, which may be newer than the UIA query.
        internal void Presented(Motion m,double now,Native.Pt anchor){
        }
        int count;
        internal int Count{get{return count;}} internal int Width{get{return count==0?0:strips[0].Width;}}
        internal static int Offset(Motion m,double scale,Rectangle area){
            // The hand is allowed to move a few pixels vertically, never to another line.
            if(m.HasSelection&&Math.Abs(m.EndX-m.X)<=22*scale&&Math.Abs(m.EndY-m.Y)<=24*scale)return m.EndY-(int)m.Y;
            int offset=(int)Math.Round((9+m.LineOffset)*scale);
            int drift=(int)Motion.Clamp(m.LineY-m.Y,-5*scale,5*scale);
            return m.Y+drift+offset+3*scale>area.Bottom?-offset:offset+drift;
        }
        internal static Rectangle Segment(Motion m,double scale,Rectangle area){
            int b=(int)m.X,limit=(int)Math.Round(44*scale);
            int a=(int)Motion.Clamp(m.LineX,b-limit,b+limit);
            int h=Math.Max(1,(int)Math.Round(m.InkWidth*scale));
            return new Rectangle(Math.Min(a,b),(int)m.Y+Offset(m,scale,area)-h/2,Math.Abs(a-b),h);
        }
        void ShowStrip(Rectangle rect,double opacity){
            if(rect.Width<=0||rect.Height<=0)return;
            if(count==strips.Count)strips.Add(new Floating(false){BackColor=Color.FromArgb(213,67,107)});
            var strip=strips[count++];
            if(strip.Bounds!=rect)strip.Bounds=rect;
            strip.Opacity=Math.Min(.99,opacity);
            if(!strip.Visible)strip.Show();
        }
        internal static bool Near(Rectangle[] lines,double x,double y,double scale,bool edge){
            if(lines==null)return false;
            foreach(var r in lines){
                if(y<r.Top-5*scale||y>r.Bottom+5*scale)continue;
                if(edge?Math.Min(Math.Abs(x-r.Left),Math.Abs(x-r.Right))<=16*scale:
                   x>=r.Left-16*scale&&x<=r.Right+16*scale)return true;
            }
            return false;
        }
        // A valid selection can end at the last glyph while the mouse is in the
        // empty right margin. The fixed endpoint is a better identity than the moving tip.
        internal static bool Matches(Motion m,Rectangle[] lines,double scale){
            if(lines==null||lines.Length==0)return false;
            if(Near(lines,m.X,m.Y,scale,false))return true;
            return Near(lines,m.StartX,m.StartY,scale,true);
        }
        internal static int ActiveSide(Motion m,Rectangle r,double scale){
            // A selection is usually returned in document order even for backwards drags.
            // Prefer the endpoint opposite the press when both are on this line.
            if(m.PressId>0&&m.StartY<r.Top-3*scale)return 1;
            if(m.PressId>0&&m.StartY>r.Bottom+3*scale)return -1;
            if(m.PressId>0&&m.StartY>=r.Top-3*scale&&m.StartY<=r.Bottom+3*scale&&
                Math.Abs(m.X-m.StartX)>=4*scale&&Math.Abs(m.Y-m.StartY)<=r.Height)
                return m.X<m.StartX?-1:1;
            return Math.Abs(m.X-r.Left)<Math.Abs(m.X-r.Right)?-1:1;
        }
        public void Update(Motion m,double scale,Rectangle area,double now,double opacity,Settings cfg){
            m.HasSelection=false;
            if(m.Drag==DragKind.None){
                Stop();
                if(cfg.readSelection&&m.OnText)probe.Warm(now);
                return;
            }
            bool query=cfg.readSelection&&!m.FileDrag;
            if(!query)probe.Stop();
            var sample=query?probe.Sample(m,now):null;
            source=query?probe.Status:"disabled";age=query?probe.Age:-1;rectangles=sample==null?0:sample.Length;
            if(m.Drag!=DragKind.Text){
                // An arrow at mouse-down can become a real text selection. Require both ends.
                if(!m.FileDrag&&Near(sample,m.StartX,m.StartY,scale,true)&&Near(sample,m.X,m.Y,scale,true)
                    &&(Math.Abs(m.X-m.StartX)>18*scale||Math.Abs(m.Y-m.StartY)>12*scale)){
                    m.Drag=DragKind.Text;
                }else{
                    if(!query)source="object";
                    Clear();return;
                }
            }
            m.LineOffset=cfg.lineOffset;m.InkWidth=cfg.lineThickness;
            bool valid=Matches(m,sample,scale);
            if(valid&&!Near(sample,m.X,m.Y,scale,false))source+="-anchored";
            Display(m,scale,area,opacity,valid?sample:null);
            if(sample!=null&&!valid)source="distant";
        }
        internal void Display(Motion m,double scale,Rectangle area,double opacity,Rectangle[] rects){
            int before=count;count=0;
            double nearest=double.MaxValue;
            int order=0;
            if(rects!=null&&rects.Length>1&&m.PressId>0){
                var first=rects[0];var last=rects[rects.Length-1];
                if(last.Top>first.Top+3*scale){
                    double a=Math.Abs(m.StartY-(first.Top+first.Height*.5));
                    double b=Math.Abs(m.StartY-(last.Top+last.Height*.5));
                    order=a<=b?1:-1;
                }
            }
            m.HasSelection=false;
            if(rects!=null)foreach(var rect in rects){
                int h=Math.Max(1,(int)Math.Round(m.InkWidth*scale));
                int y=rect.Bottom+(int)Math.Round(m.LineOffset*scale);
                var ink=Rectangle.Intersect(area,new Rectangle(rect.Left,y,rect.Width,h));
                if(ink.Width<1||ink.Height<1)continue;
                ShowStrip(ink,opacity);
                bool left=ActiveSide(m,rect,scale)<0;
                int x=left?ink.Left:ink.Right;
                double vertical=Math.Max(0,Math.Max(rect.Top-m.Y,m.Y-rect.Bottom));
                double score=order==0?vertical*65536+Math.Abs(x-m.X):
                    -order*(rect.Top*65536.0+x);
                if(score<nearest){nearest=score;m.HasSelection=true;m.EndX=x;m.EndY=ink.Top+h/2;m.EndSide=left?-1:1;}
            }
            if(!m.HasSelection)ShowStrip(Segment(m,scale,area),opacity);
            for(int i=count;i<before;i++)strips[i].Hide();
        }
        public void Clear(){while(count>0)strips[--count].Hide();}
        void FlushTrace(){
        }
        public void Stop(){probe.Stop();FlushTrace();Clear();}
        public void Dispose(){probe.Dispose();FlushTrace();foreach(var strip in strips)strip.Dispose();}
    }
}
