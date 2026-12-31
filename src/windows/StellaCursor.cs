// SPDX-FileCopyrightText: 2026 hpopeky
// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace StellaCursor {
    internal static class Edition {
        internal const string Id="StellaCursor", Title="Stella Cursor", DefaultCharacter="mashiro";
        // Both editions replace the system cursor: only one may run at a time.
        internal const string MutexName=@"Local\StellaCursorV014";
    }
    // Offsets move the character, never the OS mouse. Units match the unscaled idle pose.
    public sealed class ClickPoint {
        public int mode,x,y;
        public ClickPoint(){}
        public ClickPoint(int kind,int dx=0,int dy=0){mode=kind;x=dx;y=dy;Normalize();}
        public void Normalize(){
            if(mode<0||mode>3)mode=0;
            if(mode!=3){x=mode==2?56:mode==1?-10:0;y=mode==2?112:0;}
            x=Math.Max(-80,Math.Min(80,x));y=Math.Max(-18,Math.Min(130,y));
        }
        [ScriptIgnore] public bool Upper {get{return mode==2||mode==3&&x>=28&&y>=78;}}
        // Stored offsets move the sprite, so the click is at (-x,-y).
        // The center line is 10 units right of the left paw, halfway to the upper preset.
        [ScriptIgnore] public Point Direction {get{
            if(mode==0)return new Point(-1,1);
            if(mode==1)return new Point(0,1);
            if(mode==2)return new Point(-1,-1);
            int dx=-x-10,dy=56-y;
            if(dx==0&&dy==0)return new Point(0,-1);
            // Quantize to the closest of eight directions (tan 22.5 degrees).
            const double boundary=0.414213562373095;
            return new Point(Math.Abs(dx)<Math.Abs(dy)*boundary?0:Math.Sign(dx),
                             Math.Abs(dy)<Math.Abs(dx)*boundary?0:Math.Sign(dy));
        }}
        public Point Shift(double scale){return new Point((int)Math.Round(x*scale),(int)Math.Round(y*scale));}
    }
    public sealed class Settings {
        public bool checkAtLaunch=true;
        public string skippedUpdate="";
        public bool lowMemory,arrowTip;
        public int tipSize=5;
        public ClickPoint defaultPoint=new ClickPoint();
        public Dictionary<string,ClickPoint> clickPoints=new Dictionary<string,ClickPoint>();
        public ClickPoint PointFor(string id){
            ClickPoint point;
            return clickPoints.TryGetValue(id,out point)&&point!=null?point:defaultPoint;
        }
        public void SetPoint(string id,ClickPoint point,bool all){
            if(all){defaultPoint=point;clickPoints.Clear();}
            else clickPoints[id]=point;
        }
        public string language="auto";
        public string character=Edition.DefaultCharacter;
        public bool shuffle;
        public bool showGuests=false;
        internal static bool Guest(Character c){return c.id=="gangji"||c.id=="kanna";}
        internal List<Character> VisibleMembers(List<Character> roster){
            var list=roster.FindAll(c=>!Guest(c));
            if(showGuests){
                foreach(string id in new[]{"gangji","kanna"}){
                    var guest=roster.Find(c=>c.id==id);
                    if(guest!=null)list.Add(guest);
                }
            }
            return list;
        }
        internal List<Character> Participants(List<Character> roster){
            var visible=VisibleMembers(roster);
            var eligible=visible.FindAll(c=>!excludedMembers.Contains(c.id));
            if(eligible.Count>0)return eligible;
            // When the last selected guests are hidden, resume with the regular roster.
            excludedMembers.RemoveAll(id=>visible.Exists(c=>c.id==id));
            return visible;
        }
        public int minutes=15;
        public List<string> excludedMembers=new List<string>(), remaining=new List<string>();
        static readonly Random lottery=new Random();
        internal static readonly int[] intervals={0,5,15,30,60};
        internal Character Draw(List<Character> roster){
            var eligible=Participants(roster);
            if(eligible.Count==0)throw new InvalidDataException("No visible character packs");
            var seen=new HashSet<string>();
            remaining.RemoveAll(id=>!eligible.Exists(c=>c.id==id)||!seen.Add(id)||id==character);
            if(remaining.Count==0)foreach(var c in eligible)remaining.Add(c.id);
            int index=lottery.Next(remaining.Count);
            if(remaining.Count>1&&remaining[index]==character)
                index=(index+lottery.Next(1,remaining.Count))%remaining.Count;
            string next=remaining[index];remaining.RemoveAt(index);
            return eligible.Find(c=>c.id==next);
        }
        public int menuSizePercent=0;
        public int sizePercent=75, shakePercent=100, opacityPercent=95;
        public bool typingConsent;
        [ScriptIgnore] public bool NeedsTypingConsent {get;private set;}
        public void ChooseTyping(bool allow){
            NeedsTypingConsent=false;
            typingAnimation=typingConsent=allow;
            if(allow)hideTyping=false;
        }
        public bool typingAnimation=false,hideTyping=false,hideGames=true,menuLaser=false,life=true;
        public int menuPointer=0; // character, Windows, laser
        public bool tipMarker=true,fanVisits=true;
        public bool readSelection=true,clickLines=true,impactLines=true;
        public int lineOffset=0,lineThickness=2;
        public int pointerMode=0, dotSize=6, dotColor=0, followPercent=100;
        public bool voice=true,volumeVoice=true,switchVoice=true,clickVoice=false;
        public int voiceVolume=50,clickChance=5,voiceCooldown=5;
        public int fxVolume=35;
        public bool clickFx=true,keyFx=true,shakeFx=true,ballFx=true;
        public bool impactFx=true,dizzyVoice=true,volumeReaction=true;
        public bool autoDpi=true, hideOnDrag=false, reduceMotion=false;
        public List<string> hiddenApps=new List<string>();
        public void Normalize() {
            if(defaultPoint==null)defaultPoint=new ClickPoint();
            defaultPoint.Normalize();
            if(clickPoints==null)clickPoints=new Dictionary<string,ClickPoint>();
            foreach(var point in clickPoints.Values)if(point!=null)point.Normalize();
            if(Array.IndexOf(intervals,minutes)<0)minutes=15;
            if(excludedMembers==null)excludedMembers=new List<string>();
            if(remaining==null)remaining=new List<string>();
            language=Locale.Normalize(language);
            var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if(hiddenApps!=null) foreach(string name in hiddenApps)
                if(!String.IsNullOrWhiteSpace(name)&&name.Length<=260&&name.IndexOfAny(Path.GetInvalidFileNameChars())<0) names.Add(name.Trim());
            hiddenApps=new List<string>(names);
            hiddenApps.Sort(StringComparer.OrdinalIgnoreCase);
            menuPointer=Clamp(menuPointer,0,2);
            if(menuLaser){menuPointer=2;menuLaser=false;} // legacy opt-in
            fxVolume=Clamp(fxVolume,0,100);
            voiceVolume=Clamp(voiceVolume,0,100);
            clickChance=Clamp(clickChance,0,100);
            voiceCooldown=Clamp(voiceCooldown,1,60);
            if(menuSizePercent!=0)menuSizePercent=Clamp(menuSizePercent,35,150);
            sizePercent=Clamp(sizePercent,35,150);
            lineOffset=Clamp(lineOffset,-3,3);lineThickness=Clamp(lineThickness,1,3);
            tipSize=Clamp(tipSize,4,16);pointerMode=Clamp(pointerMode,0,2);dotSize=Clamp(dotSize,5,7);
            dotColor=Clamp(dotColor,0,3);followPercent=Clamp(followPercent,60,180);
            shakePercent=Clamp(shakePercent,40,180); opacityPercent=Clamp(opacityPercent,30,100);
        }
        static int Clamp(int n,int a,int b) { return Math.Max(a,Math.Min(b,n)); }
        public static string PathName { get {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),Edition.Id,"settings.json");
        } }
        public static Settings Load() {
            try {
                using(var stream=File.OpenRead(PathName)){
                    if(stream.Length>1048576)return new Settings();
                    using(var reader=new StreamReader(stream)){
                        var s=new JavaScriptSerializer{RecursionLimit=16}.Deserialize<Settings>(reader.ReadToEnd());
                        if(s!=null){
                            s.Normalize();
                            s.NeedsTypingConsent=s.typingAnimation&&!s.typingConsent&&!s.hideTyping;
                            if(!s.typingConsent)s.typingAnimation=false;
                            return s;
                        }
                    }
                }
            } catch(Exception){
                // .NET type converters can wrap malformed JSON values in plain Exception.
                // Keep startup usable without writing over a damaged settings file.
            }
            return new Settings();
        }
        public void Save() {
            Normalize();
            string path=PathName;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                using(var file=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                using(var writer=new StreamWriter(file)){
                    writer.Write(new JavaScriptSerializer().Serialize(this));
                    writer.Flush();file.Flush(true);
                }
                if(File.Exists(path))File.Replace(temp,path,null);
                else File.Move(temp,path);
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
    }

    // Pure logic, screen position and mouse events are observers only.
    public enum DragKind { None, Text, ObjectOrUnknown }
    public enum Act { Idle, Walk, Run, Brake, Sit, Sleep, Wake, Stretch, Dizzy, Purr, ClickL, ClickR, ClickM, Drag, Roll, Loading, Impact, Turn, Volume, Play, Curious, Yarn, Yawn, Nod, Typing }
    public sealed class Motion {
        public Act State=Act.Idle; public DragKind Drag=DragKind.None;
        double stillX,stillY;
        bool microMove;
        public double Age, Idle, X, Y, Phase, Speed, NextStretch=14;
        public int Direction=1;
        int carrySide;
        // Keep the body on one side of the grip while the motion reverses.
        public int BodySide(double refX,double span,Rectangle area){
            if(FileDrag&&Drag!=DragKind.Text)return Math.Abs(FileSide)==1?FileSide:-Direction;
            bool text=Drag==DragKind.Text;
            if(carrySide==0)carrySide=text?(HasSelection?EndSide:Direction):-Direction;
            if(text&&Math.Abs(Stroke)>=14){
                int next=HasSelection?EndSide:Math.Sign(Stroke);
                if(next!=0&&refX+next*(span+18)>=area.Left&&refX+next*(span+18)<=area.Right)
                    carrySide=next;
            }
            if(!area.IsEmpty&&area.Width>2*span){
                if(refX-span<area.Left)carrySide=1;
                if(refX+span>area.Right)carrySide=-1;
            }
            return carrySide;
        }
        public double GripBlend(bool reduce){
            if(reduce)return 1;
            double t=Clamp(Age/.105,0,1);
            return t*t*(3-2*t);
        }
        public double Stroke, Stride, TurnDistance,LineX,LineY;
        public int Line,Volume;
        public int PressId,EndX,EndY,EndSide,InkWidth=2,LineOffset,FileSide;
        public bool HasSelection,FileDrag,OnText,UseDesktop;
        public double StartX{get{return downX;}}
        public double StartY{get{return downY;}}
        public double Bounce,Gaze;
        double runUntil;
        double animSpeed,quiet,travelX,travelY;
        public bool Watching;
        readonly ShakeDetector shake=new ShakeDetector();
        int pendingSide;
        double pendingX,pendingSince;
        // Confirm a new baseline only after sustained vertical travel. A single
        // outlier must never truncate the line, even on a fast mouse.
        void TrackLine(double x,double y,double scale,double now){
            double offset=(y-LineY)/scale;
            int side=Math.Abs(offset)>=16?Math.Sign(offset):0;
            if(side==0){pendingSide=0;return;}
            if(side!=pendingSide){
                pendingSide=side;pendingSince=now;pendingX=x;return;
            }
            if(now-pendingSince<.09)return;
            if(Math.Abs(y-downY)<=8*scale){
                LineX=downX;LineY=downY;
            }else{
                LineX=pendingX;LineY=y;
            }
            pendingSide=0;Line++;
        }
        public bool Busy;
        public Rectangle ScreenBounds;
        public int HitX,HitY;
        internal Native.Pt ImpactPoint;
        public double ImpactScale,ImpactPower;
        public Rectangle ImpactBounds;
        public bool Tapping {get{return State==Act.ClickL||State==Act.ClickM||State==Act.ClickR;}}
        public const double BumpTime=.68,TurnTime=.30,BrakeTime=.39,PlayTime=.64;
        public bool FaceLeft;
        public void Swat(bool left,Settings cfg){
            if(cfg.reduceMotion||Held||Tapping||State==Act.Roll||Drag!=DragKind.None||State==Act.Impact||State==Act.Dizzy||State==Act.Purr||State==Act.Play)return;
            FaceLeft=left;SetState(Act.Play);
        }
        public double VolumeUntil;
        double priorX,priorY,impactAfter;
        public void VolumeChanged(int value,double now){Volume=value;VolumeUntil=now+1.1;}
        readonly Random rhythm=new Random();
        public double Heading,Lean,Look;
        double targetHeading;
        bool oriented,restPlanned;
        public bool ToyOut;
        public int Facing {get{return oriented?((int)Math.Round(Heading)+8)%8:VisualSector;}}
        void Orient(double dt,double dx,double scale,bool reduce){
            if(reduce){Heading=VisualSector;Lean=Look=0;oriented=false;return;}
            if(Tapping||Drag!=DragKind.None||State==Act.Purr||State==Act.Dizzy)return;
            if(Idle>=.35&&Speed<12){VisualSector=0;targetHeading=0;}
            if(!oriented&&Speed>18&&!Watching){Heading=VisualSector;oriented=true;}
            double turn=(targetHeading-Heading+12)%8-4;
            if(Math.Abs(turn)>3.99&&Heading>4)turn=4;
            Heading=(Heading+Clamp(turn*(1-Math.Exp(-dt*19)),-dt*21,dt*21)+8)%8;
            double push=Clamp((Speed-animSpeed)/160,-1,1);
            Lean+=(Clamp(animSpeed/160,0,4)+push*4-Lean)*(1-Math.Exp(-dt*19));
            Look=Watching?Clamp(Look*Math.Exp(-dt*5)+dx/scale*1.4,-7,7):0;
        }
        public int VisualSector, Button=-1;
        readonly TypingRhythm typing=new TypingRhythm();
        public int TypingFrame;
        public bool TypingActive {get{return typing.Active;}}
        public void CancelTyping(){
            typing.Clear();
            if(State==Act.Typing)SetState(Act.Idle);
        }
        public bool KeyPulse(double now,Settings cfg){
            if(!cfg.typingAnimation||cfg.hideTyping||cfg.reduceMotion||Held||Drag!=DragKind.None||
                now<ClickUntil||State==Act.Roll||State==Act.Impact||State==Act.Play)return false;
            typing.Pulse(now);
            lastMove=now;Idle=0;NextStretch=14;return true;
        }
        public double ClickUntil; public bool Held, HasPosition;
        double downX,downY,originScale=1,lastX,lastY,lastMove,cooldown;
        bool textAtDown;
        public static double Clamp(double v,double lo,double hi){return Math.Max(lo,Math.Min(hi,v));}
        static double Len(double x,double y){return Math.Sqrt(x*x+y*y);}
        public void SetState(Act a){if(State!=a){State=a;Age=0;}}
        public void Reset(double x,double y,double now) {
            oriented=restPlanned=false;targetHeading=Heading=Lean=Look=VisualSector=0;shake.Clear();animSpeed=quiet=travelX=travelY=0;Watching=false;runUntil=0;X=x;Y=y;Speed=Phase=priorX=priorY=impactAfter=VolumeUntil=0;lastX=x;lastY=y;lastMove=now;Idle=0;NextStretch=14;
            ClearInput();cooldown=0;HasPosition=true;SetState(Act.Idle);
        }
        public void Rebase(double px,double py){shake.Clear();animSpeed=quiet=travelX=travelY=0;X=px;Y=py;Speed=priorX=priorY=0;lastX=px;lastY=py;}
        public void ClearInput(){CancelTyping();Held=false;Button=-1;Drag=DragKind.None;ClickUntil=0;wheel.Reset();}
        public void Press(int b,double x,double y,double scale,bool text,double now){
            if(Held&&Button!=b) return;
            CancelTyping();shake.Clear();PressId++;carrySide=0;FileDrag=HasSelection=false;FileSide=0;Stroke=Stride=TurnDistance=0;LineX=x;LineY=y;Line=0;pendingSide=0;Held=true;Button=b;downX=x;downY=y;originScale=Math.Max(.5,scale);textAtDown=text;
            Drag=DragKind.None;Age=0;pressedAt=now;ClickUntil=now+.19;wheel.Reset();lastMove=now;Idle=0;NextStretch=14;
            SetState(b==0?Act.ClickL:b==1?Act.ClickM:Act.ClickR);
        }
        double pressedAt;
        public double PressTime {get{return pressedAt;}}
        public double PressScale {get{return originScale;}}
        readonly WheelMotion wheel=new WheelMotion();
        public int RollFrame {get{return wheel.Frame;}}
        public int TapFrame {
            get {
                if(Age<.032)return 0;
                if(Age<.060)return 1;
                if(Held||Age<ClickUntil-pressedAt-.09)return 2;
                return State==Act.ClickM||Age<ClickUntil-pressedAt-.045?3:4;
            }
        }
        public void Release(int b,double now){
            if(Button!=b)return;
            Held=false;Button=-1;Drag=DragKind.None;lastMove=now;Idle=0;NextStretch=14;
            if(State==Act.Drag){ClickUntil=0;SetState(Act.Brake);}
            else ClickUntil=Math.Max(pressedAt+.19,now+.09);
        }
        public void Scroll(int delta,double now){
            if(Held||delta==0)return;
            CancelTyping();wheel.Push(delta,now);ClickUntil=0;lastMove=now;Idle=0;NextStretch=14;SetState(Act.Roll);
        }
        // press coordinates and OS drag thresholds are physical pixels; compare in the origin monitor's DIPs.
        public void Observe(double px,double py,double scale,double dragX,double dragY,double now,Settings cfg,bool textNow) {
            if(Held&&Button==0&&Drag==DragKind.None &&
                (Math.Abs(px-downX)/originScale>=dragX || Math.Abs(py-downY)/originScale>=dragY)) {
                Direction=px<downX?-1:1;
                lastX=downX;lastY=downY;
                Drag=textAtDown||textNow?DragKind.Text:DragKind.ObjectOrUnknown;
                ClickUntil=0;wheel.Reset();SetState(Act.Drag);
            }
            double dx=(px-lastX)/scale,dy=(py-lastY)/scale;
            if(Drag!=DragKind.None){
                // A short reversal should not swap sides on every jitter.
                TurnDistance=Math.Max(0,TurnDistance-Direction*dx);
                if(TurnDistance>=(FileDrag?14:5)){Direction=-Direction;TurnDistance=0;}
                if(Drag==DragKind.Text)TrackLine(px,py,scale,now);
                Stroke=(px-LineX)/scale;
            }
            // Keep the real cursor moving. Filter only changes to the idle animation.
            microMove=Idle>=5&&cfg.life&&cfg.fanVisits&&!ToyOut&&!cfg.reduceMotion&&!Held&&
                Len(px-stillX,py-stillY)<6*scale;
            if(!microMove&&Len(dx,dy)>.35){lastMove=now;Idle=0;NextStretch=14;
                if(State==Act.Sleep||State==Act.Nod)SetState(Len(dx,dy)>65?Act.Idle:Act.Wake);
                if(State==Act.Sit)SetState(Act.Wake);
            }
            lastX=px;lastY=py;
            if(microMove)return;
            if(Held||now<ClickUntil||now<cooldown||State==Act.Roll||cfg.reduceMotion){
                shake.Clear();return;
            }
            Act gesture=shake.Read(dx,dy,now,cfg.shakePercent/100.0);
            if(gesture!=Act.Idle){SetState(gesture);cooldown=now+3;}
        }
        public void Step(double now,double dt,double tx,double ty,double scale,Settings cfg) {
            // Sample displacement before snapping. Only the animation uses elapsed time.
            if(Idle<5){stillX=tx;stillY=ty;microMove=false;}
            double dx=microMove?0:tx-X,dy=microMove?0:ty-Y;
            if(dx!=0||dy!=0||Held||Drag!=DragKind.None||cfg.reduceMotion||cfg.hideTyping||!cfg.typingAnimation)
                CancelTyping();
            int typeFrame=typing.Frame(now);
            X=tx;Y=ty;
            double vx=dx/(scale*Math.Max(.001,dt)),vy=dy/(scale*Math.Max(.001,dt));
            double oldSpeed=Len(priorX,priorY);
            bool reverse=oldSpeed>400&&Len(vx,vy)>400&&vx*priorX+vy*priorY<-.65*oldSpeed*Len(vx,vy);
            priorX=vx;priorY=vy;Speed=Len(vx,vy);
            // Clip time is wall time, independent of physics smoothing and monitor refresh.
            dt=Clamp(dt,.001,.25);Age+=dt;Idle=Math.Max(0,now-lastMove);
            animSpeed+=(Speed-animSpeed)*(1-Math.Exp(-dt*18));
            quiet=Speed<12?quiet+dt:0;
            travelX+=dx/scale;travelY+=dy/scale;
            if(animSpeed>215&&Speed>20)runUntil=now+.12;
            Watching=cfg.pointerMode!=2&&!cfg.reduceMotion&&State==Act.Idle&&Len(travelX,travelY)<9;
            if(!Watching){travelX=travelY=0;}
            if(Drag!=DragKind.None){
                // Use actual distance at low speed so a one-pixel adjustment is not a full step.
                double distance=Len(dx,dy)/scale;
                Stride=(Stride+Math.Min(distance/120,dt*(FileDrag?2.6:1.65)))%1;
                SetState(Act.Drag);return;
            }
            if(!Held&&now>=ClickUntil&&!Watching&&Speed>18&&State!=Act.Dizzy&&State!=Act.Purr){
                targetHeading=(Math.Atan2(dx,dy)/(Math.PI/4)+8)%8;
                VisualSector=(int)Math.Round(targetHeading)%8;
            }
            Orient(dt,dx,scale,cfg.reduceMotion);
            if(Idle<1)restPlanned=false;
            else if(!restPlanned){NextStretch=cfg.life&&cfg.fanVisits&&!ToyOut?24.45:12+rhythm.NextDouble()*4;restPlanned=true;}
            bool shaking=State==Act.Dizzy||State==Act.Purr;
            bool lockPose=(State==Act.Wake||State==Act.Stretch)&&Age<Duration(State)&&(Speed<20||Age<.12);
            int hx=tx<=ScreenBounds.Left&&vx< -550?-1:tx>=ScreenBounds.Right-1&&vx>550?1:0;
            int hy=ty<=ScreenBounds.Top&&vy< -550?-1:ty>=ScreenBounds.Bottom-1&&vy>550?1:0;
            if(UseDesktop){
                if(hx!=0&&!Desktop.Outer(tx,ty,hx,0))hx=0;
                if(hy!=0&&!Desktop.Outer(tx,ty,0,hy))hy=0;
            }
            if(Held){SetState(Button==0?Act.ClickL:Button==1?Act.ClickM:Act.ClickR);Age=now-pressedAt;}
            else if(now<ClickUntil){Age=now-pressedAt;}
            else if(wheel.Advance(now))SetState(Act.Roll);
            else if(typeFrame>=0){
                TypingFrame=typeFrame;
                SetState(Act.Typing);
            }
            else if(shaking&&!cfg.reduceMotion&&Age<Duration(State)){/* keep playing while moving */}
            else if(!cfg.reduceMotion&&!ScreenBounds.IsEmpty&&(hx!=0||hy!=0)&&now>=impactAfter){
                ImpactPoint=new Native.Pt((int)tx,(int)ty);ImpactBounds=ScreenBounds;ImpactScale=scale;
                double approach=Math.Max(Math.Abs(hx*vx),Math.Abs(hy*vy));
                ImpactPower=Clamp((approach-550)/1275,0,1);
                Age=0;HitX=hx;HitY=hy;Bounce=scale*Clamp(20+(Math.Max(Math.Abs(vx),Math.Abs(vy))-550)/85,20,35);impactAfter=now+BumpTime;FaceLeft=hx<0;SetState(Act.Impact);
            }
            else if(!cfg.reduceMotion&&State==Act.Impact&&Age<BumpTime){}
            else if(!cfg.reduceMotion&&State==Act.Play&&Age<PlayTime){}
            else if(now<VolumeUntil&&cfg.volumeReaction)SetState(Act.Volume);
            else if(Busy)SetState(Act.Loading);
            else if(!cfg.reduceMotion&&State==Act.Turn&&Age<TurnTime){}
            else if(!cfg.reduceMotion&&reverse){FaceLeft=vx<0;SetState(Act.Turn);}
            else if(lockPose){/* complete short gesture */}
            else if(!Watching&&(Speed>20||(quiet<.066&&(State==Act.Walk||State==Act.Run))))
                SetState(now<runUntil||animSpeed>(State==Act.Run?155:215)?Act.Run:Act.Walk);
            else if(State==Act.Run||State==Act.Walk||State==Act.Drag)SetState(State==Act.Walk?Act.Idle:Act.Brake);
            else if(State==Act.Brake&&Age<BrakeTime){}
            else if(!cfg.reduceMotion&&Idle>=40)SetState(Act.Sleep);
            else if(!cfg.reduceMotion&&cfg.life&&Idle>=28)SetState(Act.Nod);
            else if(!cfg.reduceMotion&&cfg.life&&Idle>=25)SetState(Act.Yawn);
            else if(!cfg.reduceMotion&&Idle>=NextStretch&&(!cfg.life||!cfg.fanVisits||ToyOut||Idle>=24.4)){SetState(Act.Stretch);NextStretch=Idle+16+rhythm.NextDouble()*6;}
            else if(!cfg.reduceMotion&&cfg.life&&cfg.fanVisits&&!ToyOut&&Idle>=18&&Idle<24)SetState(Act.Yarn);
            else if(!cfg.reduceMotion&&cfg.life&&Idle>=8&&Idle<11)SetState(Act.Curious);
            else if(!cfg.reduceMotion&&Idle>=6)SetState(Act.Sit);
            else SetState(Act.Idle);
            if(State==Act.Walk||State==Act.Run){Phase=(Phase+dt*Clamp(animSpeed/105,1,3.25))%1;}
            else if(State==Act.Idle)Phase=0;
        }
        static double Duration(Act state){return state==Act.Dizzy?2.6:state==Act.Purr?2:state==Act.Stretch?1.5:.72;}
    }
    public sealed class Cel { public int x,y,w,h,ax,ay,hx,hy; }
    public sealed class AtlasInfo { public Cel[][] rows; public double[] units; }
    public sealed class Atlas : IDisposable {
        public AtlasInfo Info;
        readonly string folder,name;
        readonly List<Atlas> cache;
        Bitmap picture;
        bool disposed;
        internal static volatile bool LowMemory;
        public Bitmap Picture {
            get {
                if(disposed)throw new ObjectDisposedException("Atlas");
                if(picture==null){
                    using(var source=Assets.Open(Path.Combine(folder,name+".png")))
                    using(var raw=new Bitmap(source)){
                        picture=raw.Clone(new Rectangle(0,0,raw.Width,raw.Height),PixelFormat.Format32bppArgb);
                    }
                    try{
                        Character.Validate(name,this);
                        if(name=="walk"||name=="run")ClipStride(new DirectoryInfo(folder),name);
                    }catch{Unload();throw;}
                }
                if(cache.Count==0||cache[cache.Count-1]!=this){
                    cache.Remove(this);cache.Add(this);
                }
                while(cache.Count>(LowMemory?2:5))cache[0].Unload();
                return picture;
            }
        }
        public Atlas(string folder,string name):this(folder,name,new List<Atlas>()){}
        internal Atlas(string folder,string name,List<Atlas> cache){
            this.folder=folder;this.name=name;this.cache=cache;
            Info=new JavaScriptSerializer().Deserialize<AtlasInfo>(Assets.Text(Path.Combine(folder,name+".json")));
            Character.Validate(name,this,true);
        }
        void Unload(){
            cache.Remove(this);
            if(picture!=null)picture.Dispose();
            picture=null;
        }
        // Absolute pixel polygons on the original 4x4 sheets, before facing and DPI transforms.
        void ClipStride(DirectoryInfo folder,string name){
            var path=Path.Combine(folder.Parent.Parent.FullName,"StrideClips.json");
            var clips=new JavaScriptSerializer().Deserialize<Dictionary<string,int[][]>>(Assets.Text(path));
            int[][] polygons;
            if(!clips.TryGetValue(folder.Name+"/"+name,out polygons))return;
            if(Picture.Width!=1254||Picture.Height!=1254)throw new InvalidDataException("Stride sheet");
            using(var g=Graphics.FromImage(Picture)){
                g.CompositingMode=CompositingMode.SourceCopy;
                g.SmoothingMode=SmoothingMode.AntiAlias;
                foreach(var xy in polygons){
                    if(xy.Length<6||xy.Length%2!=0)throw new InvalidDataException("Stride clip");
                    var points=new Point[xy.Length/2];
                    for(int i=0;i<points.Length;i++)points[i]=new Point(xy[i*2],xy[i*2+1]);
                    g.FillPolygon(Brushes.Transparent,points);
                }
            }
        }
        public void Dispose(){Unload();disposed=true;}
    }
    public sealed class SpriteBank : IDisposable {
        internal bool CanReach {get{return bank.ContainsKey("reach");}}
        internal void PaintReach(Graphics g,Motion motion,double scale,int x,int y,bool reduce){
            var a=bank["reach"];
            int row=motion.State==Act.ClickR?1:0;
            var f=a.Info.rows[row][reduce?2:motion.TapFrame];
            float u=(float)(a.Info.units[row]*scale);
            g.DrawImage(a.Picture,new RectangleF(x-f.hx*u,y-f.hy*u,f.w*u,f.h*u),
                new Rectangle(f.x,f.y,f.w,f.h),GraphicsUnit.Pixel);
        }
        internal void Preview(Graphics g,int x,int y,double scale){
            Paint(g,new Motion{State=Act.Idle},scale,x,y+(int)Math.Round(5*scale),true);
        }
        readonly Dictionary<string,Atlas> bank=new Dictionary<string,Atlas>();
        public readonly Character Model;
        internal readonly Fan Mascot;
        public SpriteBank(string root):this(Character.Read(Path.Combine(root,"mashiro"))){}
        public SpriteBank(Character model){
            Model=model;
            var cache=new List<Atlas>();
            try{
                if(Assets.Exists(Path.Combine(model.Folder,"reach.json"))){
                    var a=new Atlas(model.Folder,"reach",cache);
                    bank.Add("reach",a);
                }
                foreach(string key in Character.Layout.Keys){
                    var a=new Atlas(model.Folder,key,cache);
                    bank.Add(key,a);
                    if(key=="fan")Mascot=new Fan(a);
                }
                // Prepare only the common movement sheets before the first visible frame.
                foreach(var key in MovementKeys()){
                    var atlas=bank[key];
                    foreach(var row in atlas.Info.rows)foreach(var f in row)Foot(atlas,f,false);
                }
            }catch{Dispose();throw;}
        }
        static IEnumerable<string> MovementKeys(){
            yield return "rest";
            yield return "walk";
            if(!Atlas.LowMemory)yield return "run";
        }
        // Find the pale shoe nearest the screen-left side of the stance.
        // Cache source coordinates, independent of cursor size and DPI.
        readonly Dictionary<Cel,PointF[]> feet=new Dictionary<Cel,PointF[]>();
        internal PointF Foot(Atlas atlas,Cel f,bool mirror){
            PointF[] pair;
            if(!feet.TryGetValue(f,out pair)){
                pair=new PointF[2];
                for(int side=0;side<2;side++){
                    float target=f.w*.5f+(side==0?-1:1)*f.h*.09f;
                    float best=float.MinValue,px=target;
                    for(int y=f.h-5;y>=f.h*.855;y-=2){
                        int start=-1;
                        for(int x=f.w/5;x<=f.w*4/5;x++){
                            Color c=atlas.Picture.GetPixel(f.x+x,f.y+y);
                            if(c.A>180&&c.R>195&&c.G>175&&c.B>155){
                                if(start<0)start=x;
                            }else if(start>=0){
                                float mid=(start+x)*.5f;
                                float score=Math.Min(x-start,.135f*f.h)-Math.Abs(mid-target)*1.25f-(f.h-y)*.5f;
                                if(x-start>f.h*.035f&&score>best){best=score;px=mid;}
                                start=-1;
                            }
                        }
                    }
                    // Bound stride changes so raised legs do not pull the body around.
                    float limit=f.h*.055f;
                    px=Math.Max(target-limit,Math.Min(target+limit,px));
                    // Pin the mark to actual outline ink, including a lifted shoe.
                    px=Math.Max(0,Math.Min(f.w-1,px));
                    int bottom=f.h-1;
                    while(bottom>0&&atlas.Picture.GetPixel(f.x+(int)px,f.y+bottom).A<150)bottom--;
                    if(bottom<f.h*.93f){
                        int center=(int)px;
                        for(int dx=1;dx<=f.h*.055f&&bottom<f.h*.93f;dx++){
                            for(int sign=-1;sign<=1;sign+=2){
                                int x=center+dx*sign;
                                if(x<0||x>=f.w||(side==0?x*2>=f.w:x*2<=f.w))continue;
                                for(int y=f.h-1;y>bottom;y--){
                                    if(atlas.Picture.GetPixel(f.x+x,f.y+y).A<150)continue;
                                    px=x;bottom=y;break;
                                }
                            }
                        }
                    }
                    pair[side]=new PointF(px,Math.Max(0,bottom-1));
                }
                feet.Add(f,pair);
            }
            return pair[mirror?1:0];
        }
        string panelCursor;
        int panelSize,panelColor;
        ClickPoint panelPoint;
        internal static int PanelPixels(Settings cfg,double dpi){
            bool follow=cfg.menuSizePercent==0;
            int percent=follow?cfg.sizePercent:cfg.menuSizePercent;
            return Math.Max(28,Math.Min(follow?96:208,(int)Math.Round(92*dpi*percent/100)));
        }
        internal string PanelCursor(Settings cfg,double dpi){
            int size=PanelPixels(cfg,dpi);
            var point=cfg.PointFor(Model.id);
            if(panelCursor==null||panelSize!=size||panelColor!=cfg.dotColor||panelPoint!=point){
                panelCursor=Laser.PanelCommand(bank["rest"],size,cfg.dotColor,point,Model.TailFor("rest",0,0));
                panelPoint=point;
                panelSize=size;panelColor=cfg.dotColor;
            }
            return panelCursor;
        }
        internal int Review(Graphics g){
            int total=0,line=0;
            foreach(string key in Character.Layout.Keys){
                var a=bank[key];
                if(a.Picture.GetPixel(0,0).A>10)throw new InvalidDataException(Model.id+" background "+key);
                int slot=0;
                g.DrawString(key,SystemFonts.MessageBoxFont,Brushes.SlateGray,4,line*84+36);
                foreach(Cel[] row in a.Info.rows)foreach(Cel f in row){
                    int ink=0;
                    for(int y=0;y<f.h;y+=6)for(int x=0;x<f.w;x+=6)
                        if(a.Picture.GetPixel(f.x+x,f.y+y).A>100)ink++;
                    if((key=="both"||key=="tap"||key=="carry"||key=="effort"||key=="write")&&
                       a.Picture.GetPixel(f.x+f.hx,f.y+f.hy).A==0)
                        throw new InvalidDataException(Model.id+" transparent contact "+key+" "+slot);
                    if(ink<10)throw new InvalidDataException(Model.id+" empty "+key+" "+slot);
                    float scale=76f/Math.Max(f.w,f.h);
                    float left=76+slot*84+(76-scale*f.w)/2,top=line*84+80-scale*f.h;
                    g.DrawImage(a.Picture,new RectangleF(left,top,f.w*scale,f.h*scale),new Rectangle(f.x,f.y,f.w,f.h),GraphicsUnit.Pixel);
                    if(f.hx>0)g.FillEllipse(Brushes.DeepPink,left+f.hx*scale-2,top+f.hy*scale-2,4,4);
                    slot++;total++;
                }
                line++;
            }
            foreach(var entry in feet){
                Cel frame=entry.Key;
                if(entry.Value[0].X>=frame.w*.5||entry.Value[1].X<=frame.w*.5)
                    throw new InvalidDataException(Model.id+" screen-left foot placement");
            }
            Laser.CheckPanel(bank["rest"]);
            return total;
        }
        public void Dispose(){foreach(var a in bank.Values)a.Dispose();}
        // Local origin is the physical pointer. Rotate around the paw, never the feet.
        public void PaintDrag(Graphics g,Motion m,double s,double dpi,int center,Rectangle work,bool reduce) {
            bool text=m.Drag==DragKind.Text;
            int dir=m.Direction;
            double refX=m.X;
            int body=m.BodySide(refX,94*s,work);
            float penY=text?Underline.Offset(m,dpi,work):0;
            g.TranslateTransform(center,center);
            g.TranslateTransform(0,penY);
            g.ScaleTransform(-body,1);
            string dragKey=text?"write":m.FileDrag?"effort":"carry";
            var atlas=bank[dragKey];
            int effort=m.FileDrag&&body==dir?1:0;
            int frame=reduce?0:(int)(m.Stride*(text?6:m.FileDrag?4:8));
            Cel f=atlas.Info.rows[effort][frame];
            float u=(float)(atlas.Info.units[effort]*s*(text?.68:1));
            double space=m.Y+penY-work.Top;
            double tilt=Motion.Clamp((f.hy*u+18*s-space)/Math.Max(1,26*s),0,1);
            if(tilt>0)g.RotateTransform((float)(-82*tilt*tilt*(3-2*tilt)));
            Tails.Draw(g,Model.TailFor(dragKey,effort,frame),new RectangleF(-f.hx*u,-f.hy*u,f.w*u,f.h*u),dragKey,effort,m.Stride*Math.PI/4,reduce,frame);
            g.DrawImage(atlas.Picture,new RectangleF(-f.hx*u,-f.hy*u,f.w*u,f.h*u),
                new Rectangle(f.x,f.y,f.w,f.h),GraphicsUnit.Pixel);
            g.ResetTransform();
        }
        // Align the painted eye line to 30-degree intervals about the centre of the curl.
        static readonly float[] rollCorrection={0,-2,-3,0,10,0,0,30,24,-101,-25,-30};
        public void Paint(Graphics g,Motion m,double s,int anchorX,int anchorY,bool reduce,bool aim=false,int bond=-1) {
            int d=m.Facing,row=d>4?8-d:d,col=0;bool flip=d>4;string key="rest";double t=m.Age;
            switch(m.State){
                case Act.Loading:key="load";row=0;flip=false;col=reduce?0:(int)(t*5)%6;break;
                case Act.Volume:key="volume";row=0;flip=false;col=reduce?5:Math.Min(5,(int)(t*7));break;
                case Act.Impact:key="impact";row=0;flip=m.FaceLeft;col=Math.Min(7,(int)(t*8/Motion.BumpTime));break;
                case Act.Turn:key="turn";row=0;flip=m.FaceLeft;col=Math.Min(5,(int)(t*6/Motion.TurnTime));break;
                case Act.Brake:key="brake";row=0;col=reduce?5:Math.Min(5,(int)(t*6/Motion.BrakeTime));break;
                case Act.Play:key="play";row=0;flip=m.FaceLeft;col=Math.Min(7,(int)(t*8/Motion.PlayTime));break;
                case Act.Idle:
                    if(d!=0&&!reduce){key="walk";row=Math.Min(3,row);col=1;}
                    else {key="rest";row=0;flip=false;col=t%4.7>4.53?2:0;}break;
                case Act.Typing:
                    key="type";row=m.TypingFrame/4;col=m.TypingFrame%4;flip=false;break;
                case Act.Curious:case Act.Yarn:case Act.Yawn:case Act.Nod:
                    key="life";flip=false;row=(int)m.State-(int)Act.Curious;
                    col=row==1?(int)(t*4)%4:row==3?(int)(t%4/1.0):Math.Min(3,(int)(t*1.4));break;
                case Act.Sit:key="rest";row=1;col=t<.22?0:t<.45?1:2;break;
                case Act.Sleep:key="rest";row=2;col=t<.48?0:t<.9?1:(Math.Sin(t*1.8)>0?2:3);break;
                case Act.Wake:key="rest";row=3;col=t<.16?0:t<.37?1:t<.6?2:3;break;
                case Act.Stretch:key="gesture";row=0;col=t<.25?0:t<.52?1:t<1.14?2:3;break;
                case Act.Dizzy:key="gesture";row=t<.92?1:2;col=t<.92?(t<.18?0:t<.41?1:t<.67?2:3):(t<1.15?0:t<2?1:t<2.38?2:3);break;
                case Act.Purr:key="gesture";row=3;col=t<.25?0:t<1.65?1+(int)(t*4)%2:3;break;
                case Act.ClickL:case Act.ClickM:case Act.ClickR:
                    key=m.State==Act.ClickM?"both":"tap";row=m.State==Act.ClickR?1:0;
                    flip=false;col=reduce?2:m.TapFrame;break;
                case Act.Roll:
                    int frame=reduce?15:m.RollFrame;
                    key="tumble";row=frame/4;col=frame%4;flip=false;break;
                case Act.Walk:case Act.Run:
                    col=(int)(m.Phase*4)%4;
                    if(row==3||m.State==Act.Run&&(row==1||row==2)){key="run";row=row==3?2:row-1;}
                    else {key="walk";row=row==4?3:Math.Min(2,row);}break;
            }
            // The original yarn illustrations include a ball. Use free hands for a visitor.
            if(bond>=0){key="bond";row=bond/4;col=bond%4;flip=false;}
            else if(m.State==Act.Yarn){
                key="gesture";row=3;col=1+(int)(m.Idle*4)%2;flip=false;
            }
            var atlas=bank[key];row=Math.Min(row,atlas.Info.rows.Length-1);col=Math.Min(col,atlas.Info.rows[row].Length-1);
            Cel f=atlas.Info.rows[row][col];float u=(float)(atlas.Info.units[row]*s);
            if(key=="tumble"&&row<3){
                g.TranslateTransform(anchorX,anchorY-(float)(52*s));
                float correction=(Model.roll??rollCorrection)[m.RollFrame];
                g.RotateTransform(correction);
                Tails.Draw(g,Model.TailFor(key,row,col),new RectangleF(-f.w*u/2,-f.h*u/2,f.w*u,f.h*u),key,row,m.RollFrame*30-correction,reduce,col);
                g.DrawImage(atlas.Picture,new RectangleF(-f.w*u/2,-f.h*u/2,f.w*u,f.h*u),
                    new Rectangle(f.x,f.y,f.w,f.h),GraphicsUnit.Pixel);
                g.ResetTransform();return;
            }
            bool planted=(bond<0&&m.State==Act.Idle)||key=="walk"||key=="run"||key=="brake"||key=="turn";
            PointF foot=PointF.Empty;
            if(planted){
                foot=Foot(atlas,f,flip);
                anchorX+=(int)Math.Round((flip?-1:1)*(f.ax-foot.X)*u);
                anchorY-=(int)Math.Round(5*s)+(int)Math.Round((foot.Y-f.ay)*u);
            }
            if(aim&&m.Tapping){
                double reach=col==2?1:col==1||col==3?.55:.12;
                anchorX+=(int)Math.Round((f.ax-f.hx)*u*reach+10*s*(1-reach));
                anchorY+=(int)Math.Round((f.ay-f.hy)*u);
            }
            g.TranslateTransform(anchorX,anchorY);
            if(m.State==Act.Impact){
                // Shift the sprite, not the pointer. Keep its silhouette inside the screen.
                float margin=(float)(2*s);
                float x=m.HitX==0?0:-m.HitX*((f.w-f.ax)*u+margin);
                float y=m.HitY<0?f.ay*u-(float)(35*s)+margin:m.HitY>0?-(f.h-f.ay)*u-(float)(35*s)-margin:0;
                float rebound=(float)(m.Bounce*Math.Sin(Math.PI*Motion.Clamp((t/Motion.BumpTime-.36)/.64,0,1)));
                g.TranslateTransform(x-m.HitX*rebound,y-m.HitY*rebound);
            }
            if(flip)g.ScaleTransform(-1,1);
            if(key=="walk"||key=="run"){
                float px=(foot.X-f.ax)*u,py=(foot.Y-f.ay)*u;
                g.TranslateTransform(px,py);
                if(!reduce)g.RotateTransform((float)(m.Lean*Math.Abs(Math.Sin(d*Math.PI/4))));
                g.TranslateTransform(-px,-py);
            }
            Tails.Draw(g,Model.TailFor(key,row,col),new RectangleF(-f.ax*u,-f.ay*u,f.w*u,f.h*u),key,row,
                key=="walk"||key=="run"?m.Phase*Math.PI/4:t,reduce,col);
            if(key=="rest"&&!reduce&&m.State==Act.Idle&&Math.Abs(m.Gaze)>.1){
                // Pivot the head at the neck while both feet stay planted.
                float neck=(f.h*.68f-f.ay)*u;
                var state=g.Save();
                g.SetClip(new RectangleF(-f.w*u,neck-2*u,f.w*u*2,f.h*u));
                g.DrawImage(atlas.Picture,new RectangleF(-f.ax*u,-f.ay*u,f.w*u,f.h*u),new Rectangle(f.x,f.y,f.w,f.h),GraphicsUnit.Pixel);
                g.Restore(state);
                g.TranslateTransform(0,neck);g.RotateTransform((float)(flip?-m.Gaze:m.Gaze));g.TranslateTransform(0,-neck);
                g.SetClip(new RectangleF(-f.w*u,neck-f.h*u,f.w*u*2,f.h*u+2*u));
            }
            if(!reduce&&m.State==Act.Idle&&key=="rest")g.ScaleTransform(1,(float)(1+.008*Math.Sin(t*3)));
            if(!reduce&&m.State==Act.Sleep&&t>.9)g.ScaleTransform(1,(float)(1-.006*Math.Sin(t*2.4)));
            g.DrawImage(atlas.Picture,new RectangleF(-f.ax*u,-f.ay*u,f.w*u,f.h*u),new Rectangle(f.x,f.y,f.w,f.h),GraphicsUnit.Pixel);
            g.ResetClip();g.ResetTransform();
            if(m.State==Act.Loading||m.State==Act.Volume){
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.TranslateTransform(anchorX,anchorY);
                g.ScaleTransform((float)s,(float)s);
                using(var bg=new SolidBrush(Color.FromArgb(241,66,43,65)))
                using(var dot=new SolidBrush(Color.FromArgb(255,172,191))){
                    g.FillEllipse(bg,-34,-139,68,27);
                    if(m.State==Act.Loading){
                        for(int j=0;j<3;j++)g.FillEllipse(dot,j*12-15,-128-(reduce?0:(float)Math.Sin(t*8-j)*3),6,6);
                    }else using(var font=new Font("Segoe UI",14,FontStyle.Bold,GraphicsUnit.Pixel))
                    using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
                        g.DrawString(m.Volume<0?"MUTE":m.Volume+"%",font,Brushes.White,new RectangleF(-34,-139,68,27),fmt);
                }
                g.ResetTransform();
            }
        }
    }
    internal static class Native {
        [DllImport("user32.dll")] internal static extern IntPtr WindowFromPoint(Pt point);
        [DllImport("user32.dll")] internal static extern IntPtr GetAncestor(IntPtr hwnd,uint flags);
        [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(IntPtr hwnd,out int pid);
        [DllImport("user32.dll")] internal static extern bool PostMessage(IntPtr hwnd,int msg,IntPtr w,IntPtr l);
        [DllImport("user32.dll")] internal static extern bool GetWindowRect(IntPtr hwnd,out Rect rect);
        [DllImport("user32.dll")] internal static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int cx,int cy,uint flags);
        internal const int WH_MOUSE_LL=14, ULW_ALPHA=2, SW_SHOWNOACTIVATE=4;
        internal const int WS_EX_LAYERED=0x80000, WS_EX_TRANSPARENT=0x20, WS_EX_NOACTIVATE=0x08000000, WS_EX_TOOLWINDOW=0x80, WS_EX_TOPMOST=8;
        [StructLayout(LayoutKind.Sequential)] internal struct Pt { public int X,Y; public Pt(int x,int y){X=x;Y=y;} }
        [StructLayout(LayoutKind.Sequential)] internal struct Sz { public int W,H; public Sz(int w,int h){W=w;H=h;} }
        [StructLayout(LayoutKind.Sequential)] internal struct Rect { public int L,T,R,B; public Rectangle Managed {get{return Rectangle.FromLTRB(L,T,R,B);}} }
        [StructLayout(LayoutKind.Sequential)] internal struct MonitorInfo { public int Size;public Rect Monitor,Work;public int Flags; }
        [StructLayout(LayoutKind.Sequential)] internal struct CursorInfo { public int Size,Flags;public IntPtr Cursor;public Pt Point; }
        [StructLayout(LayoutKind.Sequential)] internal struct HookInfo { public Pt Point;public uint Data,Flags,Time;public UIntPtr Extra; }
        [StructLayout(LayoutKind.Sequential,Pack=1)] internal struct Blend { public byte Op,Flags,Alpha,Format; }
        [StructLayout(LayoutKind.Sequential)] internal struct BitmapHeader { public uint Size;public int Width,Height;public ushort Planes,BitCount;public uint Compression,SizeImage;public int XPels,YPels;public uint Used,Important; }
        internal delegate IntPtr MouseProc(int n,IntPtr w,IntPtr l);
        [DllImport("user32.dll")] internal static extern bool SetProcessDpiAwarenessContext(IntPtr context);
        [DllImport("shcore.dll")] internal static extern int SetProcessDpiAwareness(int a);
        [DllImport("shcore.dll")] internal static extern int GetDpiForMonitor(IntPtr monitor,int kind,out uint x,out uint y);
        [DllImport("user32.dll")] internal static extern int GetSystemMetricsForDpi(int index,uint dpi);
        [DllImport("user32.dll")] internal static extern int GetSystemMetrics(int i);
        [DllImport("user32.dll")] internal static extern IntPtr MonitorFromPoint(Pt p,uint f);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern bool GetMonitorInfo(IntPtr m,ref MonitorInfo info);
        [DllImport("user32.dll")] internal static extern bool GetCursorPos(out Pt p);
        [DllImport("user32.dll")] internal static extern bool GetCursorInfo(ref CursorInfo info);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] internal static extern IntPtr LoadCursor(IntPtr module,IntPtr name);
        [DllImport("user32.dll")] internal static extern short GetAsyncKeyState(int code);
        [DllImport("user32.dll",SetLastError=true)] internal static extern IntPtr SetWindowsHookEx(int id,MouseProc proc,IntPtr mod,uint thread);
        [DllImport("user32.dll")] internal static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] internal static extern IntPtr CallNextHookEx(IntPtr hook,int n,IntPtr w,IntPtr l);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] internal static extern IntPtr GetModuleHandle(string name);
        [DllImport("user32.dll")] internal static extern IntPtr GetDC(IntPtr window);
        [DllImport("user32.dll")] internal static extern int ReleaseDC(IntPtr window,IntPtr dc);
        [DllImport("gdi32.dll")] internal static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] internal static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] internal static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
        [DllImport("gdi32.dll")] internal static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] internal static extern IntPtr CreateDIBSection(IntPtr dc,ref BitmapHeader header,uint usage,out IntPtr bits,IntPtr section,uint offset);
        [DllImport("user32.dll",SetLastError=true)] internal static extern bool UpdateLayeredWindow(IntPtr window,IntPtr screen,ref Pt dest,ref Sz size,IntPtr src,ref Pt origin,uint key,ref Blend blend,uint flags);
        internal static bool InitDpi(){
            try{if(SetProcessDpiAwarenessContext(new IntPtr(-4)))return true;}catch{}
            try{return SetProcessDpiAwareness(2)==0;}catch{return false;}
        }
        internal static uint Dpi(IntPtr m){uint x,y;try{if(GetDpiForMonitor(m,0,out x,out y)==0&&x>=72&&x<=480)return x;}catch{}return 96;}
        internal static int Metric(int i,uint dpi){try{return GetSystemMetricsForDpi(i,dpi);}catch{return GetSystemMetrics(i);}}
    }
    internal sealed class AppFilter {
        readonly HashSet<string> names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int childId,rootId;
        bool hidden;
        double refresh;
        public void Update(Settings cfg){
            names.Clear();
            foreach(string name in cfg.hiddenApps) names.Add(name);
            refresh=-1;
        }
        bool Matches(int pid){
            if(pid<=0)return false;
            try{using(var app=Process.GetProcessById(pid))return names.Contains(app.ProcessName+".exe");}
            catch(ArgumentException){return false;}
            catch(InvalidOperationException){return false;}
            catch(System.ComponentModel.Win32Exception){return false;}
        }
        public bool At(Native.Pt point,double now){
            if(names.Count==0)return false;
            return MatchesWindow(Native.WindowFromPoint(point),now);
        }
        internal bool MatchesWindow(IntPtr window,double now){
            if(names.Count==0)return false;
            if(window==IntPtr.Zero)return false;
            int child,root;
            Native.GetWindowThreadProcessId(window,out child);
            Native.GetWindowThreadProcessId(Native.GetAncestor(window,2),out root);
            if(child!=childId||root!=rootId||now>=refresh){
                childId=child;rootId=root;refresh=now+1;
                hidden=Matches(child)||(child!=root&&Matches(root));
            }
            return hidden;
        }
    }
    internal sealed class LayerSurface : IDisposable {
        Bitmap surface;IntPtr memDc=IntPtr.Zero,dib=IntPtr.Zero,oldDib=IntPtr.Zero,bits=IntPtr.Zero;
        byte[] pixels;int dim;
        public Bitmap Picture {get{return surface;}}
        public void Alloc(int n){
            if(n==dim&&surface!=null)return;FreeSurface();dim=n;
            surface=new Bitmap(n,n,PixelFormat.Format32bppPArgb);pixels=new byte[n*n*4];
            IntPtr screen=Native.GetDC(IntPtr.Zero);if(screen==IntPtr.Zero)throw new Exception("GetDC failed");
            try{
                memDc=Native.CreateCompatibleDC(screen);
                var head=new Native.BitmapHeader();head.Size=(uint)Marshal.SizeOf(typeof(Native.BitmapHeader));head.Width=n;head.Height=-n;head.Planes=1;head.BitCount=32;
                dib=Native.CreateDIBSection(screen,ref head,0,out bits,IntPtr.Zero,0);
                if(memDc==IntPtr.Zero||dib==IntPtr.Zero||bits==IntPtr.Zero) throw new Exception("CreateDIBSection failed");
                oldDib=Native.SelectObject(memDc,dib);
            }finally{Native.ReleaseDC(IntPtr.Zero,screen);}
        }
        public void Present(IntPtr Handle,Native.Pt dest,double opacity){
            int n=dim;
            var size=new Native.Sz(n,n);
            var locked=surface.LockBits(new Rectangle(0,0,n,n),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
            try{for(int y=0;y<n;y++)Marshal.Copy(IntPtr.Add(locked.Scan0,y*locked.Stride),pixels,y*n*4,n*4);}finally{surface.UnlockBits(locked);}
            Marshal.Copy(pixels,0,bits,pixels.Length);
            var b=new Native.Blend();b.Alpha=(byte)Motion.Clamp(opacity*255,0,255);b.Format=1;var origin=new Native.Pt(0,0);
            IntPtr screen=Native.GetDC(IntPtr.Zero);
            try{if(!Native.UpdateLayeredWindow(Handle,screen,ref dest,ref size,memDc,ref origin,0,ref b,Native.ULW_ALPHA))throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());}finally{Native.ReleaseDC(IntPtr.Zero,screen);}
        }
        void FreeSurface(){if(memDc!=IntPtr.Zero&&oldDib!=IntPtr.Zero)Native.SelectObject(memDc,oldDib);if(dib!=IntPtr.Zero)Native.DeleteObject(dib);if(memDc!=IntPtr.Zero)Native.DeleteDC(memDc);if(surface!=null)surface.Dispose();surface=null;memDc=dib=oldDib=bits=IntPtr.Zero;dim=0;}
        public void Dispose(){FreeSurface();}
    }
    internal sealed class PointEditor : Form {
        readonly SpriteBank sprites;
        readonly CheckBox all=new CheckBox();
        readonly Label coords=new Label();
        readonly Panel canvas=new Panel();
        internal ClickPoint Value;
        internal bool All {get{return all.Checked;}}
        Point Origin {get{return new Point(canvas.Width/2,canvas.Height/2+(int)Math.Round(Unit*56));}}
        double Unit {get{return Math.Min(canvas.Width/184.0,canvas.Height/164.0);}}
        internal PointEditor(SpriteBank bank,ClickPoint initial){
            sprites=bank;Value=initial;
            Text=Locale.T("클릭 기준점")+" · "+Locale.T(bank.Model.name);
            Font=SystemFonts.MessageBoxFont;StartPosition=FormStartPosition.CenterScreen;
            FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=MinimizeBox=false;
            AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
            ClientSize=new Size(406,490);KeyPreview=true;TopMost=true;
            var hint=new Label{Text=Locale.T("클릭하거나 드래그하세요. 방향키로 미세 조정할 수 있어요."),TextAlign=ContentAlignment.MiddleCenter};
            hint.SetBounds(6,4,394,38);
            canvas.SetBounds(16,44,374,326);canvas.BackColor=Color.FromArgb(236,241,250);canvas.Cursor=Cursors.Cross;
            canvas.Paint+=Preview;
            canvas.MouseDown+=MovePoint;canvas.MouseMove+=MovePoint;
            coords.SetBounds(16,374,374,24);coords.TextAlign=ContentAlignment.MiddleCenter;
            all.SetBounds(16,403,374,28);all.Text=Locale.T("모든 캐릭터에 적용");
            var reset=new Button{Text=Locale.T("왼발로 초기화")};
            reset.SetBounds(16,443,140,32);
            reset.Click+=delegate{Value=new ClickPoint();RefreshPoint();};
            var ok=new Button{Text=Locale.T("적용"),DialogResult=DialogResult.OK};
            var cancel=new Button{Text=Locale.T("취소"),DialogResult=DialogResult.Cancel};
            ok.SetBounds(208,443,88,32);cancel.SetBounds(302,443,88,32);
            AcceptButton=ok;CancelButton=cancel;
            Controls.AddRange(new Control[]{hint,canvas,coords,all,reset,ok,cancel});
            RefreshPoint();
        }
        void RefreshPoint(){
            coords.Text="X  "+(-Value.x)+"     Y  "+(-Value.y);
            canvas.Invalidate();
        }
        void MovePoint(object sender,MouseEventArgs e){
            if(e.Button!=MouseButtons.Left)return;
            Value=new ClickPoint(3,(int)Math.Round((Origin.X-e.X)/Unit),(int)Math.Round((Origin.Y-e.Y)/Unit));
            RefreshPoint();
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys key){
            int dx=key==Keys.Left?1:key==Keys.Right?-1:0,dy=key==Keys.Up?1:key==Keys.Down?-1:0;
            if(dx==0&&dy==0)return base.ProcessCmdKey(ref msg,key);
            Value=new ClickPoint(3,Value.x+dx,Value.y+dy);RefreshPoint();return true;
        }
        void Preview(object sender,PaintEventArgs e){
            var g=e.Graphics;g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            sprites.Preview(g,Origin.X,Origin.Y,Unit);
            Point offset=Value.Shift(Unit);
            int x=Origin.X-offset.X,y=Origin.Y-offset.Y;
            using(var pen=new Pen(Color.FromArgb(221,30,90),2)){
                g.DrawEllipse(Pens.White,x-7,y-7,14,14);
                g.DrawEllipse(pen,x-6,y-6,12,12);
                g.DrawLine(pen,x-11,y,x+11,y);g.DrawLine(pen,x,y-11,x,y+11);
            }
        }
    }
    internal sealed class Overlay : Form {
        readonly AppFilter filter=new AppFilter();
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly Motion motion=new Motion();
        readonly Companion body=new Companion();
        readonly Laser laser=new Laser();
        bool warned,instantFrame;
        readonly Underline underline=new Underline();
        readonly Toy toy=new Toy();
        readonly Feedback feedback=new Feedback();
        IntPtr waitCursor,starting;
        Act lastAct;
        Broadcast broadcast;
        protected override void OnVisibleChanged(EventArgs e){
            if(!Visible&&broadcast!=null)broadcast.Clear();
            base.OnVisibleChanged(e);
        }
        void ClearExtras(bool restore=true,bool suspendAudio=true){if(broadcast!=null)broadcast.Clear();if(suspendAudio)feedback.Suspend();lines.Cancel(motion);if(restore)laser.Restore();body.Ready=false;underline.Stop();if(toy.Active)toy.Suspend();}
        void ChangeToy(){
            if(toy.Active){toy.Active=false;toy.Suspend();}
            else{
                Native.Pt p;
                if(Native.GetCursorPos(out p))toy.Toss(p,Screen.FromPoint(new Point(p.X,p.Y)).WorkingArea,activeScale);
            }
            BuildMenu();
        }
        SpriteBank sprites;
        readonly List<Character> models;
        readonly List<string> packErrors=new List<string>();
        bool loadingPack;
        void InstallBank(SpriteBank next){
            SpriteBank old=sprites;
            sprites=next;
            toy.SetFan(next.Mascot);
            cfg.character=next.Model.id;
            body.Ready=false;
            if(old!=null)old.Dispose();
        }
        double nextShuffle=double.PositiveInfinity;
        SpriteBank pendingBank;
        void Schedule(){
            nextShuffle=cfg.shuffle&&cfg.minutes>0?clock.Elapsed.TotalSeconds+60*cfg.minutes:double.PositiveInfinity;
        }
        void ToggleGuests(){
            if(loadingPack)return;
            cfg.showGuests=!cfg.showGuests;
            cfg.remaining.Clear();
            var pool=cfg.Participants(models);
            if(!cfg.showGuests&&Settings.Guest(sprites.Model)){
                var next=cfg.shuffle?cfg.Draw(models):models.Find(c=>c.id==Edition.DefaultCharacter)??pool[0];
                if(!SwitchCharacter(next)&&!pool.Exists(c=>c!=next&&SwitchCharacter(c))){
                    cfg.showGuests=true;
                    tray.ShowBalloonTip(3000,Edition.Title,Locale.T("캐릭터 전환 실패"),ToolTipIcon.Warning);
                }
                Schedule();
            }
            Save();
        }
        void ShuffleMenu(ToolStripMenuItem selector){
            var random=new ToolStripMenuItem(Locale.T("랜덤")){Checked=cfg.shuffle,Name="shuffle"};
            selector.DropDownItems.Add(random);
            selector.DropDownItems.Add(new ToolStripSeparator());
            random.DropDownItems.Add(new ToolStripMenuItem(Locale.T("랜덤 사용"),null,delegate{
                cfg.shuffle=!cfg.shuffle;
                cfg.remaining.Clear();Schedule();Save();
                if(cfg.shuffle)LoadFromTray(cfg.Draw(models),true);
            }){Checked=cfg.shuffle});
            random.DropDownItems.Add(new ToolStripSeparator());
            foreach(int n in Settings.intervals){
                int interval=n;
                string label=n==0?Locale.T("실행할 때마다"):n==60?Locale.T("1시간마다"):String.Format(Locale.T("{0}분마다"),n);
                random.DropDownItems.Add(new ToolStripMenuItem(label,null,delegate{
                    bool start=!cfg.shuffle;cfg.minutes=interval;cfg.shuffle=true;
                    Schedule();Save();
                    if(start)LoadFromTray(cfg.Draw(models),true);
                }){Checked=cfg.minutes==n});
            }
            random.DropDownItems.Add(new ToolStripSeparator());
            var pool=new ToolStripMenuItem(Locale.T("참여 캐릭터 설정"));
            random.DropDownItems.Add(pool);
            int count=cfg.Participants(models).Count;
            foreach(var item in cfg.VisibleMembers(models)){
                var member=item;
                bool included=!cfg.excludedMembers.Contains(member.id);
                pool.DropDownItems.Add(new ToolStripMenuItem(Locale.T(member.name),null,delegate{
                    if(included)cfg.excludedMembers.Add(member.id);
                    else cfg.excludedMembers.RemoveAll(id=>id==member.id);
                    cfg.remaining.Clear();Save();
                    if(cfg.shuffle&&cfg.excludedMembers.Contains(cfg.character))LoadFromTray(cfg.Draw(models),true);
                }){Name=member.id,Checked=included,Enabled=!included||count>1});
            }
        }
        internal static bool CanSwap(Motion m,int button){
            return button<0&&!m.Held&&m.Drag==DragKind.None&&m.State!=Act.Typing;
        }
        void FinishShuffle(){
            InstallBank(pendingBank);pendingBank=null;loadingPack=false;
            Schedule();Save();
        }
        void LoadFromTray(Character model,bool automatic=false){
            if(loadingPack||(!cfg.showGuests&&Settings.Guest(model)))return;
            if(!automatic){cfg.shuffle=false;cfg.remaining.Clear();Schedule();}
            if(model==sprites.Model){Save();return;}
            loadingPack=true;
            BuildMenu();
            var worker=new System.ComponentModel.BackgroundWorker();
            worker.DoWork+=delegate(object sender,System.ComponentModel.DoWorkEventArgs e){
                e.Result=new SpriteBank(model);
            };
            worker.RunWorkerCompleted+=delegate(object sender,System.ComponentModel.RunWorkerCompletedEventArgs e){
                worker.Dispose();
                loadingPack=false;
                if(IsDisposed||Disposing){if(e.Error==null)((SpriteBank)e.Result).Dispose();return;}
                if(e.Error!=null){
                    tray.ShowBalloonTip(3000,Locale.T("캐릭터 전환 실패"),Locale.T(model.name)+" · "+Locale.T("캐릭터 파일을 확인하지 못했습니다."),ToolTipIcon.Warning);
                    BuildMenu();return;
                }
                if(automatic){
                    pendingBank=(SpriteBank)e.Result;
                    loadingPack=true;
                    if(paused||(!trayOpen&&!externalMenu&&CanSwap(motion,PollButton())))FinishShuffle();
                    return;
                }
                InstallBank((SpriteBank)e.Result);
                if(dying)BuildMenu();else{
                    Save();
                    if(!paused&&!excluded&&!away&&cfg.switchVoice)
                        feedback.Voice.Play(clock.Elapsed.TotalSeconds,cfg,model);
                }
            };
            worker.RunWorkerAsync();
        }
        bool SwitchCharacter(Character model){
            if(sprites==null||sprites.Model!=model){
                SpriteBank next;
                try{next=new SpriteBank(model);}
                catch(Exception e){packErrors.Add(Locale.T(model.name)+" · "+e.Message);return false;}
                InstallBank(next);
            }
            cfg.character=model.id;
            return true;
        }
        Settings cfg=Settings.Load();
        readonly WheelInput scrollInput=new WheelInput();
        void WheelPulse(bool raw,int delta,double now){
            if(motion.Held||!scrollInput.Accept(raw,delta,now))return;
            mouseActivity=true;
            motion.Scroll(delta,now);
            timer.Wake();
        }
        readonly TypingInput typingInput=new TypingInput();
        void ConfigureTyping(){
            bool enabled=cfg.typingConsent&&cfg.typingAnimation&&!cfg.hideTyping&&!cfg.reduceMotion&&!paused;
            if(!enabled)motion.CancelTyping();
            if(typingInput.Configure(Handle,enabled))return;
            if(!enabled){
                if(!typingInput.Configure(Handle,false))
                    tray.ShowBalloonTip(6000,"Stella Cursor",Locale.T("키 입력 처리는 중단했지만 Windows 등록 해제에 실패했습니다. 앱을 종료해 주세요."),ToolTipIcon.Warning);
                return;
            }
            tray.ShowBalloonTip(3000,"Stella Cursor",Locale.T("키보드 입력을 감지할 수 없어 타이핑 동작을 시작하지 못했습니다."),ToolTipIcon.Warning);
        }
        readonly FrameClock timer=new FrameClock();
        readonly PopupMonitor popups;
        readonly ContextState context=new ContextState();
        bool mouseActivity,away,fitFrame;
        int frameCount;
        double lastSize;
        double dragReleasedAt=-1;
        bool Reaching {get{return sprites.CanReach&&cfg.PointFor(sprites.Model.id).Upper&&
            (motion.State==Act.ClickL||motion.State==Act.ClickR)&&motion.Drag==DragKind.None;}}
        Native.Pt Fit(Native.Pt pt,bool checkOnly=false){
            if(!fitFrame||!motion.ScreenBounds.Contains(pt.X,pt.Y))return pt;
            var point=cfg.PointFor(sprites.Model.id);
            var shift=point.Shift(lastSize);
            var area=motion.ScreenBounds;
            if(Reaching){
                return new Native.Pt((int)Motion.Clamp(pt.X,area.Left+6*lastSize,area.Right-122*lastSize),
                    (int)Motion.Clamp(pt.Y,area.Top+38*lastSize,area.Bottom-116*lastSize));
            }
            // Keep the grip at the actual pointer, then settle back into the chosen stance.
            if(!cfg.reduceMotion&&motion.State==Act.Brake&&dragReleasedAt>=0){
                double t=Motion.Clamp((last-dragReleasedAt)/.105,0,1);
                shift=point.Shift(lastSize*t*t*(3-2*t));
            }
            if(motion.Tapping&&point.mode==1)shift=Point.Empty;
            pt.X+=shift.X;pt.Y+=shift.Y;
            var result=ContextState.Fit(pt,area,lastSize,motion.State==Act.Walk||motion.State==Act.Run||
                (motion.State==Act.Idle&&motion.Facing!=0)||motion.Tapping);
            if(checkOnly){result.X-=shift.X;result.Y-=shift.Y;}
            return result;
        }
        readonly NotifyIcon tray=new NotifyIcon();
        readonly Icon brand=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        readonly Native.MouseProc mouseProc;
        IntPtr mouseHook,monitor,ibeam;
        const int MoveMessage=0x8001;
        bool moveQueued;
        double lastPositionUpdate;
        uint dpi=96;
        Rectangle work;
        double last,alpha=1; bool excluded,paused,visibleCursor=true,pausedForCursor=false,dying,failedDraw;
        readonly LayerSurface layer=new LayerSurface();
        readonly ClickLines lines=new ClickLines();
        int hotX,hotY;double activeScale=1; bool textCursor; int lastPoll=-1;
        readonly bool dpiAware;
        static bool ConfirmTyping(){
            return MessageBox.Show(Locale.T("다른 앱에서 키를 누를 때도 캐릭터가 반응합니다. 키 종류와 입력 내용은 기록하지 않습니다. 켤까요?"),Locale.T("키보드 동작"),MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
        }
        public Overlay(string assets,bool aware) {
            if(cfg.NeedsTypingConsent){
                cfg.ChooseTyping(ConfirmTyping());
                try{cfg.Save();}catch(Exception){
                    cfg.ChooseTyping(false);
                    MessageBox.Show(Locale.T("설정을 저장하지 못했습니다. 디스크 여유 공간과 폴더 권한을 확인해 주세요."));
                }
            }
            Atlas.LowMemory=cfg.lowMemory;
            Locale.Select(cfg.language);
            motion.UseDesktop=true;filter.Update(cfg);dpiAware=aware;Text=Edition.Title+" v"+Support.Current;FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;
            StartPosition=FormStartPosition.Manual;Size=new Size(1,1);
            models=Character.Discover(assets,packErrors);
            var visible=cfg.VisibleMembers(models);
            if(visible.Count<2)cfg.shuffle=false;
            cfg.Participants(models);
            if(cfg.shuffle){
                cfg.character=cfg.Draw(models).id;
                Schedule();
            }
            var saved=visible.Find(c=>c.id==cfg.character)??visible.Find(c=>c.id==Edition.DefaultCharacter);
            if(saved==null||!SwitchCharacter(saved)){
                foreach(Character model in visible)if(model!=saved&&SwitchCharacter(model))break;
                if(sprites==null)throw new InvalidDataException(String.Join(", ",packErrors));
            }
            toy.Remove=ChangeToy;
            waitCursor=Native.LoadCursor(IntPtr.Zero,new IntPtr(32514));
            starting=Native.LoadCursor(IntPtr.Zero,new IntPtr(32650));
            ibeam=Native.LoadCursor(IntPtr.Zero,new IntPtr(32513));mouseProc=MouseHook;
            mouseHook=Native.SetWindowsHookEx(Native.WH_MOUSE_LL,mouseProc,Native.GetModuleHandle(null),0);
            Icon=brand;tray.Icon=brand;tray.Visible=true;tray.Text=Edition.Title+" v"+Support.Current;if(cfg.shuffle)Save();else BuildMenu();
            popups=new PopupMonitor(timer.Wake);
            typingInput.ConfigureWheel(Handle,true);ConfigureTyping();timer.Start(Handle);
        }
        protected override bool ShowWithoutActivation {get{return true;}}
        protected override CreateParams CreateParams {get{var cp=base.CreateParams;cp.ExStyle|=Native.WS_EX_LAYERED|Native.WS_EX_TRANSPARENT|Native.WS_EX_NOACTIVATE|Native.WS_EX_TOOLWINDOW|Native.WS_EX_TOPMOST;return cp;}}
        protected override void WndProc(ref Message m) {
            if(m.Msg==0x00ff&&!dying&&!trayOpen&&!externalMenu&&!paused&&!away&&!excluded){
                int delta;
                if(typingInput.Read(m.LParam,out delta)){
                    if(motion.KeyPulse(clock.Elapsed.TotalSeconds,cfg))feedback.Fx.Key();
                    timer.Wake();
                }else if(delta!=0&&!pausedForCursor)WheelPulse(true,delta,clock.Elapsed.TotalSeconds);
            }
            if(m.Msg==FrameClock.Message){
                try{if(!dying)Tick(this,EventArgs.Empty);else frameCount++;}
                finally{timer.Done(externalMenu?25:Math.Max(cfg.lowMemory?30:0,FrameClock.Delay(motion,paused||trayOpen||away||excluded||!visibleCursor,toy.Active)));}
                return;
            }
            if(laser!=null&&((m.Msg==0x1a&&m.WParam.ToInt64()==0x57)||(m.Msg==0x218&&m.WParam.ToInt64()==18)))laser.ThemeChanged();
            if(m.Msg==MoveMessage){
                moveQueued=false;
                // Reuse the last rendered surface between animation frames.
                Native.Pt point;
                if(!paused&&!dying&&!trayOpen&&Visible&&Native.GetCursorPos(out point)){
                    double now=clock.Elapsed.TotalSeconds;
                    if(filter.At(point,now)){excluded=true;ClearExtras();Hide();}
                    else if(instantFrame){point=Fit(point);Native.SetWindowPos(Handle,IntPtr.Zero,point.X-hotX,point.Y-hotY,0,0,
                        0x0001|0x0004|0x0010|0x0200);} // no resize, z-order, activation or owner change
                    lastPositionUpdate=now;
                }
                return;
            }
            if(m.Msg==0x84){m.Result=new IntPtr(-1);return;} // HTTRANSPARENT (layered style is what makes cross-process passthrough)
            if(m.Msg==0x21){m.Result=new IntPtr(3);return;} // MA_NOACTIVATE
            if(m.Msg==0x02E0){m.Result=IntPtr.Zero;return;} // drawing dimensions computed against cursor monitor, not Form automatic scale
            base.WndProc(ref m);
        }
        bool IsText(){var ci=new Native.CursorInfo();ci.Size=Marshal.SizeOf(typeof(Native.CursorInfo));return Native.GetCursorInfo(ref ci)&&ci.Cursor==ibeam&&ibeam!=IntPtr.Zero;}
        IntPtr MouseHook(int n,IntPtr w,IntPtr l) {
            try {
                if(n>=0&&!paused&&!dying&&!trayOpen){
                    mouseActivity=true;timer.Wake();
                    if(externalMenu&&w.ToInt32()==(Native.GetSystemMetrics(23)!=0?0x202:0x205))
                        popups.RightRelease(((Native.HookInfo)Marshal.PtrToStructure(l,typeof(Native.HookInfo))).Point);
                }
                if(n>=0&&!paused&&!dying&&!trayOpen&&!externalMenu&&(!pausedForCursor||away&&visibleCursor)){
                    double now=clock.Elapsed.TotalSeconds;
                    if(w.ToInt32()==0x200){
                        if(!moveQueued&&now-lastPositionUpdate>=.004&&IsHandleCreated)
                            moveQueued=Native.PostMessage(Handle,MoveMessage,IntPtr.Zero,IntPtr.Zero);
                    }else{
                        var h=(Native.HookInfo)Marshal.PtrToStructure(l,typeof(Native.HookInfo));
                        int msg=w.ToInt32(),button=msg==0x201||msg==0x202?0:msg==0x207||msg==0x208?1:msg==0x204||msg==0x205?2:-1;
                        if(button>=0&&button!=1&&Native.GetSystemMetrics(23)!=0)button=2-button;
                        if(msg==(Native.GetSystemMetrics(23)!=0?0x202:0x205))popups.RightRelease(h.Point);
                        if(msg==0x201||msg==0x204||msg==0x207)motion.Press(button,h.Point.X,h.Point.Y,activeScale,IsText(),now);
                        else if(msg==0x202||msg==0x205||msg==0x208)ReleaseButton(button,h.Point,now);
                        else if(msg==0x20A||msg==0x20E)WheelPulse(false,(short)(h.Data>>16),now);
                    }
                }
            } catch {} // No synchronous file/paint/automation operations in hook.
            return Native.CallNextHookEx(mouseHook,n,w,l); // never consumes, injects or rewrites an OS event
        }
        void ReleaseButton(int button,Native.Pt point,double now){
            if(!excluded&&!away&&motion.Held&&motion.Button==button&&motion.Drag==DragKind.None&&
                Math.Abs(point.X-motion.StartX)<=5*activeScale&&Math.Abs(point.Y-motion.StartY)<=5*activeScale)
            {
                feedback.Voice.Click(button,cfg);
                feedback.Fx.Click(button);
            }
            if(button==motion.Button&&motion.Drag!=DragKind.None)dragReleasedAt=now;
            motion.Release(button,now);
        }
        bool IsButtonDown(int b){bool swap=Native.GetSystemMetrics(23)!=0;int vk=b==0?(swap?2:1):b==1?4:(swap?1:2);return Native.GetAsyncKeyState(vk)<0;}
        int PollButton() {
            bool swap=Native.GetSystemMetrics(23)!=0;
            if(Native.GetAsyncKeyState(swap?2:1)<0)return 0;
            if(Native.GetAsyncKeyState(4)<0)return 1;
            if(Native.GetAsyncKeyState(swap?1:2)<0)return 2;
            return -1;
        }
        void Register(string name){
            cfg.hiddenApps.Add(name);cfg.Normalize();Save();
        }
        void AddAppMenu(ToolStripDropDown menu){
            var apps=new ToolStripMenuItem(Locale.T("프로그램별 숨김 (")+cfg.hiddenApps.Count+")");
            var open=new ToolStripMenuItem(Locale.T("실행 중인 프로그램 추가"));
            open.DropDownItems.Add(Locale.T("목록 불러오기"));
            open.DropDownOpening+=delegate{
                open.DropDownItems.Clear();
                var choices=new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach(var proc in Process.GetProcesses())using(proc){
                    try{
                        if(proc.MainWindowHandle!=IntPtr.Zero && proc.MainWindowHandle!=Handle)
                            choices.Add(proc.ProcessName+".exe");
                    }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
                }
                foreach(string choice in choices){
                    string name=choice;
                    var item=open.DropDownItems.Add(name);
                    item.Enabled=!cfg.hiddenApps.Exists(x=>String.Equals(x,name,StringComparison.OrdinalIgnoreCase));
                    item.Click+=delegate{Register(name);};
                }
                if(choices.Count==0)open.DropDownItems.Add(Locale.T("열린 창 없음")).Enabled=false;
            };
            apps.DropDownItems.Add(open);
            apps.DropDownItems.Add(Locale.T("실행 파일 선택…")).Click+=delegate{
                using(var picker=new OpenFileDialog{Title=Locale.T("캐릭터를 숨길 프로그램 선택"),Filter=Locale.T("프로그램 (*.exe)")+"|*.exe",RestoreDirectory=true}){
                    if(picker.ShowDialog()==DialogResult.OK)Register(Path.GetFileName(picker.FileName));
                }
            };
            if(cfg.hiddenApps.Count>0)apps.DropDownItems.Add(new ToolStripSeparator());
            foreach(string app in cfg.hiddenApps){
                string name=app;
                apps.DropDownItems.Add(name+Locale.T("  ·  숨김 해제")).Click+=delegate{cfg.hiddenApps.Remove(name);Save();};
            }
            menu.Items.Add(apps);
        }
        bool trayOpen, refreshTray, externalMenu;
        void EnterTray(){
            trayOpen=true;
            externalMenu=false;
            SuspendForMenu();
            if(!paused&&!dying&&!excluded&&!editingPoint){
                Native.Pt p;
                double scale=Native.GetCursorPos(out p)?Math.Max(.75,Native.Dpi(Native.MonitorFromPoint(p,2))/96.0):activeScale;
                laser.Menu(sprites,cfg,scale);
            }
            else laser.Restore();
        }
        void SuspendForMenu(bool taskbar=false){
            ClearExtras(false,!taskbar);
            if(Visible)Hide();
            motion.ClearInput();
            motion.SetState(Act.Idle);
            motion.HasPosition=false;
            pausedForCursor=true;
            lastPoll=-1;
        }
        void LeaveTray(){
            trayOpen=false;
            if(dying||IsDisposed||Disposing)return;
            if(paused)laser.Restore();
            timer.Wake();
            if(refreshTray)BeginInvoke((Action)BuildMenu);
        }
        static ToolStripDropDown Section(ToolStripDropDown parent,string id,string label){
            var item=new ToolStripMenuItem(label){Name=id};
            parent.Items.Add(item);
            return item.DropDown;
        }
        void BuildMenu() {
            // Do not dispose a dropdown during its own selection or while loading a pack.
            if(trayOpen){refreshTray=true;return;}
            refreshTray=false;
            var old=tray.ContextMenuStrip;var menu=new ContextMenuStrip();
            menu.Opening+=delegate(object sender,System.ComponentModel.CancelEventArgs e){
                if(editingPoint){e.Cancel=true;return;}
                EnterTray();
            };
            menu.Closed+=delegate{LeaveTray();};
            tray.Text=Edition.Title+" v"+Support.Current+" · "+Locale.T(sprites.Model.name)+(paused?Locale.T(" · 일시 정지"):"");
            string health=(dpiAware?Locale.T("Per-monitor DPI"):Locale.T("DPI fallback"))+(mouseHook==IntPtr.Zero?(typingInput.WheelEnabled?Locale.T(" · 버튼 폴링 + 휠"):Locale.T(" · 버튼 폴링 (휠 미감지)")):Locale.T(" · 마우스 관찰"));
            var selector=new ToolStripMenuItem(loadingPack?Locale.T("캐릭터 불러오는 중…"):Locale.T("캐릭터 · ")+Locale.T(sprites.Model.name)){Enabled=!loadingPack,Name="characters"};
            if(models.Count>1)ShuffleMenu(selector);
            int generation=-1;
            var visible=cfg.VisibleMembers(models);
            foreach(Character item in visible){
                if(Settings.Guest(item))break;
                if(models.Count>6&&generation!=item.generation){
                    if(generation!=-1)selector.DropDownItems.Add(new ToolStripSeparator());
                    generation=item.generation;
                }
                var model=item;
                var option=new ToolStripMenuItem(Locale.T(model.name)){Checked=!cfg.shuffle&&model==sprites.Model,Name=model.id,Padding=new Padding(5,5,12,5)};
                option.Click+=delegate{LoadFromTray(model);};
                selector.DropDownItems.Add(option);
            }
            if(models.Exists(Settings.Guest)){
                selector.DropDownItems.Add(new ToolStripSeparator());
                selector.DropDownItems.Add(new ToolStripMenuItem(Locale.T("특별출연 보기"),null,delegate{ToggleGuests();}){
                    Name="guests",Checked=cfg.showGuests});
                foreach(var item in visible.FindAll(Settings.Guest)){
                    var guest=item;
                    selector.DropDownItems.Add(new ToolStripMenuItem(Locale.T(guest.name),null,delegate{LoadFromTray(guest);}){
                        Name=guest.id,Checked=!cfg.shuffle&&guest==sprites.Model,Padding=new Padding(5,5,12,5)});
                }
            }
            menu.Items.Add(selector);
            menu.Items.Add(new ToolStripMenuItem(Locale.T("설정")+"…",null,delegate{
                BeginInvoke((Action)OpenPreferences);
            }){Name="preferences",Enabled=!loadingPack});
            var obs=Section(menu,"obs","OBS");
            var enable=new ToolStripMenuItem(Locale.T("브라우저 소스 사용")){Checked=broadcast!=null};
            enable.Click+=delegate{
                if(broadcast!=null){broadcast.Dispose();broadcast=null;}
                else try{broadcast=new Broadcast();}
                catch(System.Net.Sockets.SocketException error){MessageBox.Show(error.Message,"OBS");}
                BuildMenu();
            };
            obs.Items.Add(enable);
            obs.Items.Add(Locale.T("주소 복사 · 주 화면"),null,delegate{
                if(broadcast!=null)try{Clipboard.SetText(broadcast.Url);}
                catch(ExternalException error){MessageBox.Show(error.Message,"OBS");}
            }).Enabled=broadcast!=null;
            var pause=new ToolStripMenuItem(paused?Locale.T("일시 정지 해제"):Locale.T("일시 정지"));pause.Click+=delegate{paused=!paused;ConfigureTyping();motion.ClearInput();if(paused){ClearExtras();Hide();}else{motion.HasPosition=false;lastPoll=-1;}BuildMenu();};menu.Items.Add(pause);
            menu.Items.Add(String.Format(toy.Active?Locale.T("{0} 치우기"):Locale.T("{0} 꺼내기"),Locale.T(sprites.Model.fanName))).Click+=delegate{ChangeToy();};
            menu.Items.Add(new ToolStripSeparator());
            var pointer=Section(menu,"pointer",Locale.T("포인터"));
            AddPointMenu(pointer);
            Options(pointer,Locale.T("포인터 모드"),new[]{Locale.T("하이브리드 레이저"),Locale.T("Windows 포인터"),Locale.T("일체형")},cfg.pointerMode,delegate(int i){cfg.pointerMode=i;body.Ready=false;if(i==1)laser.Restore();});
            Options(pointer,Locale.T("메뉴·작업 표시줄"),new[]{Locale.T("캐릭터와 점"),Locale.T("Windows 화살표"),Locale.T("레이저 점")},cfg.menuPointer,delegate(int i){cfg.menuPointer=i;});
            var panelSizes=new[]{0,35,50,75,100,125,150};
            Options(pointer,Locale.T("메뉴·작업 표시줄 캐릭터 크기"),new[]{Locale.T("기본 크기 따르기"),"35%","50%","75%","100%","125%","150%"},Array.IndexOf(panelSizes,cfg.menuSizePercent),delegate(int i){cfg.menuSizePercent=panelSizes[i];});
            Options(pointer,Locale.T("표식 모양"),new[]{Locale.T("삼각형"),Locale.T("화살표"),Locale.T("표식 숨기기")},cfg.tipMarker?(cfg.arrowTip?1:0):2,delegate(int i){cfg.tipMarker=i!=2;cfg.arrowTip=i==1;});
            AddChoices(pointer,Locale.T("표식 크기"),new[]{4,5,6,8,10,12,14,16},cfg.tipSize,delegate(int v){cfg.tipSize=v;}," DIP");
            Options(pointer,Locale.T("레이저 색상"),new[]{Locale.T("로즈 핑크"),Locale.T("하늘색"),Locale.T("보라색"),Locale.T("민트")},cfg.dotColor,delegate(int i){cfg.dotColor=i;});
            Options(pointer,Locale.T("레이저 크기"),new[]{"5 DIP","6 DIP","7 DIP"},cfg.dotSize-5,delegate(int i){cfg.dotSize=i+5;});
            AddToggle(pointer,Locale.T("클릭 강조선"),cfg.clickLines,delegate{cfg.clickLines=!cfg.clickLines;});
            AddToggle(pointer,Locale.T("충돌 강조선"),cfg.impactLines,delegate{cfg.impactLines=!cfg.impactLines;});
            var looks=Section(menu,"looks",Locale.T("크기와 동작"));
            AddChoices(looks,Locale.T("캐릭터 크기"),new[]{35,50,75,100,125,150},cfg.sizePercent,delegate(int v){cfg.sizePercent=v;});
            AddChoices(looks,Locale.T("불투명도"),new[]{30,50,75,95,100},cfg.opacityPercent,delegate(int v){cfg.opacityPercent=v;});
            AddToggle(looks,Locale.T("모니터 DPI 자동 크기 보정"),cfg.autoDpi,delegate{cfg.autoDpi=!cfg.autoDpi;});
            AddChoices(looks,Locale.T("복귀 속도"),new[]{60,80,100,130,150,180},cfg.followPercent,delegate(int v){cfg.followPercent=v;});
            AddChoices(looks,Locale.T("흔들기 민감도"),new[]{40,70,100,140,180},cfg.shakePercent,delegate(int v){cfg.shakePercent=v;});
            AddToggle(looks,Locale.T("대기 중 팬캐릭터 방문"),cfg.fanVisits,delegate{cfg.fanVisits=!cfg.fanVisits;});
            AddToggle(looks,Locale.T("저사양 모드"),cfg.lowMemory,delegate{Atlas.LowMemory=cfg.lowMemory=!cfg.lowMemory;});
            AddToggle(looks,Locale.T("생활 동작"),cfg.life,delegate{cfg.life=!cfg.life;});
            AddToggle(looks,Locale.T("생활·흔들기 동작 줄이기"),cfg.reduceMotion,delegate{cfg.reduceMotion=!cfg.reduceMotion;});
            var drag=Section(menu,"drag",Locale.T("타이핑과 드래그"));
            Options(drag,Locale.T("타이핑"),new[]{Locale.T("키보드 동작"),Locale.T("캐릭터 숨김"),Locale.T("반응 없음")},cfg.hideTyping?1:cfg.typingAnimation?0:2,delegate(int i){
                if(i==0&&!cfg.typingConsent&&!ConfirmTyping())return;
                cfg.ChooseTyping(i==0);cfg.hideTyping=i==1;
            });
            drag.Items.Add(new ToolStripSeparator());
            AddToggle(drag,Locale.T("드래그 중 캐릭터 완전히 숨기기"),cfg.hideOnDrag,delegate{cfg.hideOnDrag=!cfg.hideOnDrag;});
            AddToggle(drag,Locale.T("선택 영역에 밑줄 맞추기"),cfg.readSelection,delegate{cfg.readSelection=!cfg.readSelection;});
            Options(drag,Locale.T("밑줄 위치"),new[]{"-3 DIP","-2 DIP","-1 DIP",Locale.T("기본"),"+1 DIP","+2 DIP","+3 DIP"},cfg.lineOffset+3,delegate(int i){cfg.lineOffset=i-3;});
            Options(drag,Locale.T("밑줄 두께"),new[]{"1 DIP","2 DIP","3 DIP"},cfg.lineThickness-1,delegate(int i){cfg.lineThickness=i+1;});
            var options=Section(menu,"audio",Locale.T("음성과 효과음"));
            AddToggle(options,Locale.T("음성 사용"),cfg.voice,delegate{cfg.voice=!cfg.voice;});
            AddToggle(options,Locale.T("볼륨 조절 완료 시"),cfg.volumeVoice,delegate{cfg.volumeVoice=!cfg.volumeVoice;});
            AddToggle(options,Locale.T("어지러울 때 멤버 음성"),cfg.dizzyVoice,delegate{cfg.dizzyVoice=!cfg.dizzyVoice;});
            AddToggle(options,Locale.T("캐릭터 변경 시"),cfg.switchVoice,delegate{cfg.switchVoice=!cfg.switchVoice;});
            AddChoices(options,Locale.T("음성 크기"),new[]{0,10,25,50,75,100},cfg.voiceVolume,v=>cfg.voiceVolume=v);
            options.Items.Add(new ToolStripSeparator());
            AddToggle(options,Locale.T("클릭 음성 사용 (좌클릭 · 휠 클릭)"),cfg.clickVoice,delegate{cfg.clickVoice=!cfg.clickVoice;});
            AddChoices(options,Locale.T("좌클릭 확률"),new[]{0,1,5,10,25,50,100},cfg.clickChance,v=>cfg.clickChance=v);
            AddChoices(options,Locale.T("클릭 최소 간격"),new[]{1,3,5,10,30,60},cfg.voiceCooldown,v=>cfg.voiceCooldown=v,Locale.T("초"));
            options.Items.Add(new ToolStripSeparator());
            AddChoices(options,Locale.T("효과음 크기"),new[]{0,10,20,35,50,75,100},cfg.fxVolume,v=>cfg.fxVolume=v);
            AddToggle(options,Locale.T("클릭 효과음"),cfg.clickFx,delegate{cfg.clickFx=!cfg.clickFx;});
            AddToggle(options,Locale.T("키보드 타건음"),cfg.keyFx,delegate{cfg.keyFx=!cfg.keyFx;});
            AddToggle(options,Locale.T("흔들기 효과음"),cfg.shakeFx,delegate{cfg.shakeFx=!cfg.shakeFx;});
            AddToggle(options,Locale.T("팬캐릭터 효과음"),cfg.ballFx,delegate{cfg.ballFx=!cfg.ballFx;});
            AddToggle(options,Locale.T("화면 가장자리 충돌음"),cfg.impactFx,delegate{cfg.impactFx=!cfg.impactFx;});
            AddToggle(options,Locale.T("시스템 볼륨 변화 표시"),cfg.volumeReaction,delegate{cfg.volumeReaction=!cfg.volumeReaction;});
            var hide=Section(menu,"hide",Locale.T("자동 숨김"));
            AddToggle(hide,Locale.T("전체 화면 게임 중 숨김"),cfg.hideGames,delegate{cfg.hideGames=!cfg.hideGames;});
            AddAppMenu(hide);
            var login=new ToolStripMenuItem(Locale.T("Windows 로그인 시 자동 실행")){Name="login"};
            Action refreshLogin=delegate{
                try{login.Checked=LoginStart.Registered();login.Enabled=true;login.ToolTipText="";}
                catch(Exception){login.Checked=false;login.Enabled=false;login.ToolTipText=Locale.T("자동 실행 설정을 변경할 수 없습니다.");}
            };
            menu.Opening+=delegate{refreshLogin();};
            login.Click+=delegate{
                try{LoginStart.Set(!login.Checked);}
                catch(Exception){tray.ShowBalloonTip(3500,"Stella Cursor",Locale.T("자동 실행 설정을 변경할 수 없습니다."),ToolTipIcon.Warning);}
                refreshLogin();
            };
            menu.Items.Add(login);
            var languages=Section(menu,"language","언어 / Language / 言語");
            foreach(string code in Locale.Codes){
                string selection=code;
                var entry=new ToolStripMenuItem(Locale.Label(code)){Name=code,Checked=cfg.language==code};
                entry.Click+=delegate{cfg.language=selection;Save();};
                languages.Items.Add(entry);
            }
            var help=Section(menu,"help",Locale.T("도움말 및 업데이트"));
            help.Items.Add(Locale.T("사용 방법")).Click+=delegate{Support.Guide(false);};
            help.Items.Add(Locale.T("프로그램 정보")).Click+=delegate{Support.Guide(true);};
            help.Items.Add(Locale.T("업데이트 확인")).Click+=delegate{UpdateDialog.Check(this,cfg,false);};
            help.Items.Add(Locale.T("프로젝트 페이지")).Click+=delegate{Support.Open(Support.Site);};
            help.Items.Add(Support.Notice("title")).Click+=delegate{Support.Project(0);};
            help.Items.Add(Support.Notice("privacy")).Click+=delegate{Support.Project(1);};
            help.Items.Add(Support.Notice("terms")).Click+=delegate{Support.Project(2);};
            help.Items.Add(Locale.T("버그 제보")).Click+=delegate{Support.Open(Support.Issues);};
            var advanced=Section(menu,"advanced",Locale.T("고급 설정"));
            advanced.Items.Add(Edition.Title+" v"+Support.Current).Enabled=false;
            advanced.Items.Add(health).Enabled=false;
            if(packErrors.Count>0)advanced.Items.Add(new ToolStripMenuItem(Locale.T("캐릭터 파일을 확인하지 못했습니다.")){Enabled=false});
            advanced.Items.Add(new ToolStripSeparator());
            var reset=new ToolStripMenuItem(Locale.T("기본 설정 복원…")){Enabled=!loadingPack};reset.Click+=delegate{if(MessageBox.Show(Locale.T("캐릭터와 모든 설정을 기본값으로 되돌릴까요?"),"Stella Cursor",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;cfg=new Settings();Atlas.LowMemory=false;if(broadcast!=null){broadcast.Dispose();broadcast=null;}SwitchCharacter(models.Find(delegate(Character c){return c.id==Edition.DefaultCharacter;})??sprites.Model);cfg.character=sprites.Model.id;Save();};advanced.Items.Add(reset);
            menu.Items.Add(new ToolStripSeparator());
            var exit=new ToolStripMenuItem(Locale.T("종료"));exit.Click+=delegate{Close();};menu.Items.Add(exit);
            foreach(ToolStripItem item in menu.Items)if(item is ToolStripMenuItem)item.Padding=new Padding(5,4,8,4);
            tray.ContextMenuStrip=menu;if(old!=null){if(dying)old.Dispose();else BeginInvoke((Action)old.Dispose);}
        }
        bool editingPoint;
        void OpenPreferences(){
            if(dying||editingPoint||loadingPack)return;
            editingPoint=true;SuspendForMenu();laser.Restore();
            try{
                using(var dialog=new Preferences(sprites,cfg,broadcast!=null,laser)){
                    if(dialog.ShowDialog()!=DialogResult.OK)return;
                    if(dialog.BroadcastEnabled&&broadcast==null){
                        try{broadcast=new Broadcast();}
                        catch(System.Net.Sockets.SocketException error){MessageBox.Show(error.Message,"OBS");return;}
                    }else if(!dialog.BroadcastEnabled&&broadcast!=null){broadcast.Dispose();broadcast=null;}
                    dialog.Apply();body.Ready=false;Save();
                }
            }finally{editingPoint=false;timer.Wake();}
        }
        void AddPointMenu(ToolStripDropDown menu){
            string id=sprites.Model.id;
            var current=cfg.PointFor(id);
            string[] choices={Locale.T("왼발"),Locale.T("양발 중앙"),Locale.T("좌측 상단"),Locale.T("사용자 지정…")};
            var group=new ToolStripMenuItem(Locale.T("클릭 기준점")+" · "+choices[current.mode]){Name="clickPoint",Enabled=!loadingPack};
            for(int i=0;i<choices.Length;i++){
                int index=i;
                var item=new ToolStripMenuItem(choices[i]){Checked=i==current.mode};
                item.Click+=delegate{
                    if(index<3){cfg.SetPoint(id,new ClickPoint(index),false);Save();return;}
                    BeginInvoke((Action)delegate{
                        if(dying||editingPoint||loadingPack||sprites.Model.id!=id)return;
                        editingPoint=true;SuspendForMenu();laser.Restore();
                        try{
                            using(var editor=new PointEditor(sprites,current)){
                                if(editor.ShowDialog()==DialogResult.OK){
                                    cfg.SetPoint(id,editor.Value,editor.All);Save();
                                }
                            }
                        }finally{editingPoint=false;timer.Wake();}
                    });
                };
                group.DropDownItems.Add(item);
            }
            group.DropDownItems.Add(new ToolStripSeparator());
            group.DropDownItems.Add(Locale.T("모든 캐릭터에 적용")).Click+=delegate{cfg.SetPoint(id,current,true);Save();};
            menu.Items.Add(group);
        }
        void Options(ToolStripDropDown menu,string title,string[] labels,int selected,Action<int> change){
            var group=new ToolStripMenuItem(title+" · "+labels[selected]);
            for(int i=0;i<labels.Length;i++){
                int index=i;
                var entry=new ToolStripMenuItem(labels[i]){Checked=i==selected};
                entry.Click+=delegate{change(index);Save();};
                group.DropDownItems.Add(entry);
            }
            menu.Items.Add(group);
        }
        void AddChoices(ToolStripDropDown menu,string label,int[] vals,int current,Action<int> cb,string unit="%"){
            var item=new ToolStripMenuItem(label+" · "+current+unit);foreach(int v in vals){int captured=v;var x=new ToolStripMenuItem(v+unit);x.Checked=v==current;x.Click+=delegate{cb(captured);Save();};item.DropDownItems.Add(x);}menu.Items.Add(item);
        }
        void AddToggle(ToolStripDropDown menu,string label,bool val,Action change){var x=new ToolStripMenuItem(label);x.Checked=val;x.Click+=delegate{change();Save();};menu.Items.Add(x);}
        void Save(){Locale.Select(cfg.language);ConfigureTyping();filter.Update(cfg);try{cfg.Save();}catch(Exception){tray.ShowBalloonTip(2500,"Stella Cursor",Locale.T("설정을 저장하지 못했습니다. 디스크 여유 공간과 폴더 권한을 확인해 주세요."),ToolTipIcon.Warning);}BuildMenu();}
        void Tick(object sender,EventArgs e) {
            if(paused&&pendingBank!=null&&!trayOpen&&!dying)FinishShuffle();
            if(paused||dying||trayOpen||editingPoint)return; double now=clock.Elapsed.TotalSeconds,dt=last==0 ? .016 : now-last;last=now;
            Native.Pt p;var ci=new Native.CursorInfo();ci.Size=Marshal.SizeOf(typeof(Native.CursorInfo));
            bool havePoint=Native.GetCursorPos(out p)&&Native.GetCursorInfo(ref ci);
            // Some editors hide the system cursor while typing. Keep the last visible
            // overlay alive for this short clip, except for suppressed touch cursors.
            visibleCursor=havePoint&&((ci.Flags&1)!=0||
                (motion.TypingActive&&motion.HasPosition&&(ci.Flags&2)==0&&!mouseActivity));
            bool moved=mouseActivity||(visibleCursor&&motion.HasPosition&&(p.X!=motion.X||p.Y!=motion.Y));
            if(moved)motion.CancelTyping();
            mouseActivity=false;
            away=context.Hide(cfg,now,moved,motion.Held,mouseHook!=IntPtr.Zero);
            bool popup=havePoint&&popups.Active();
            string root=havePoint?popups.RootAt(p):"";
            bool panel=root=="ControlCenterWindow"&&(!popup||!ContextState.NativeMenu());
            bool taskbar=!popup&&PopupMonitor.IsTaskbar(root);
            if(taskbar||panel||popup){
                if(!externalMenu){externalMenu=true;SuspendForMenu(taskbar||panel);}
                if(away||!visibleCursor||filter.At(p,now))laser.Restore();
                else{
                    double shellScale=panel||cfg.menuPointer!=1?Math.Max(.75,Native.Dpi(Native.MonitorFromPoint(p,2))/96.0):1;
                    if(panel&&cfg.pointerMode!=1)laser.Panel(sprites,cfg,cfg.autoDpi?shellScale:1);
                    else if(panel)laser.Restore();
                    else laser.Menu(sprites,cfg,shellScale);
                    if(taskbar||panel){
                        if(cfg.volumeReaction||(cfg.voice&&cfg.volumeVoice))feedback.Poll(now,motion,cfg);
                        feedback.Voice.Tick(now,cfg,sprites.Model);
                    }
                }
                return;
            }
            externalMenu=false;
            if(!visibleCursor||away){ClearExtras();if(Visible)Hide();motion.HasPosition=false;motion.ClearInput();motion.SetState(Act.Idle);lastPoll=-1;pausedForCursor=true;return;}
            // Re-entering while a button is down must not synthesize a new click.
            if(pausedForCursor)lastPoll=PollButton();
            pausedForCursor=false;textCursor=ci.Cursor==ibeam&&ibeam!=IntPtr.Zero;
            IntPtr m=Native.MonitorFromPoint(p,2);bool switched=m!=monitor;
            uint readDpi=Native.Dpi(m);bool dpiChanged=readDpi!=dpi;
            if(switched||dpiChanged||!motion.HasPosition){monitor=m;dpi=readDpi;var mi=new Native.MonitorInfo();mi.Size=Marshal.SizeOf(typeof(Native.MonitorInfo));bool ok=Native.GetMonitorInfo(m,ref mi);
                work=ok?mi.Work.Managed:SystemInformation.VirtualScreen;
                motion.ScreenBounds=ok?mi.Monitor.Managed:work;}
            double normalized=Math.Max(.75,dpi/96.0);activeScale=normalized;
            double visualScale=cfg.autoDpi?normalized:1, size=cfg.sizePercent/100.0*sprites.Model.scale;
            bool initial=!motion.HasPosition;
            if(initial&&(!motion.Tapping||(!motion.Held&&motion.ClickUntil<=now)))motion.Reset(p.X,p.Y,now);
            else if(initial)motion.HasPosition=true;
            bool wasExcluded=excluded;
            excluded=filter.At(p,now);
            if(initial||switched||dpiChanged||wasExcluded!=excluded)motion.Rebase(p.X,p.Y);
            // Polling recovers missed release / suspended hook; hook still observes fast presses and wheel.
            int button=PollButton();
            if(motion.Held&&!IsButtonDown(motion.Button))ReleaseButton(motion.Button,p,now);
            else if(button>=0&&!motion.Held&&button!=lastPoll)motion.Press(button,p.X,p.Y,normalized,textCursor,now);
            lastPoll=button;
            double dragX=Math.Max(1,Native.Metric(68,dpi)/normalized),dragY=Math.Max(1,Native.Metric(69,dpi)/normalized);
            motion.OnText=textCursor;
            if(toy.Active&&toy.ball.Held)motion.ClearInput();
            motion.Observe(p.X,p.Y,normalized,dragX,dragY,now,cfg,textCursor);
            if(motion.Held&&motion.Button==0&&motion.FileSide==0&&!toy.ball.Held){
                motion.FileDrag=Desktop.Explorer(motion.StartX,motion.StartY);
                motion.FileSide=2; // source resolved before Explorer starts its drag image
            }
            if(motion.Drag==DragKind.Text)motion.FileDrag=false;
            if(motion.Drag==DragKind.ObjectOrUnknown){
                if(motion.FileSide==2){
                    motion.FileSide=-motion.Direction;
                }
                if(motion.FileDrag){
                    double margin=56*normalized+102*visualScale*size;
                    if(p.X-work.Left<margin)motion.FileSide=1;
                    else if(work.Right-p.X<margin)motion.FileSide=-1;
                }
            }
            laser.Observe(ci.Cursor);
            motion.Busy=ci.Cursor!=IntPtr.Zero&&(ci.Cursor==waitCursor||ci.Cursor==starting);
            if(!excluded&&(cfg.volumeReaction||(cfg.voice&&cfg.volumeVoice)))feedback.Poll(now,motion,cfg);
            motion.ToyOut=toy.Active;
            motion.Step(now,dt,p.X,p.Y,normalized,cfg);
            if(excluded){ClearExtras();if(Visible)Hide();return;}
            if(CanSwap(motion,button)){
                if(pendingBank!=null){
                    FinishShuffle();
                }else if(!loadingPack&&cfg.shuffle&&now>=nextShuffle){
                    Schedule();LoadFromTray(cfg.Draw(models),true);
                }
            }
            feedback.Voice.Tick(now,cfg,sprites.Model);
            toy.Reduce=cfg.reduceMotion;
            bool bump=toy.Active&&toy.TickBall(p,dt,button==0,button<0&&!wasExcluded,button>=0||motion.State==Act.Roll||motion.State==Act.Typing);
            if(toy.Active&&toy.ball.Held){
                motion.SetState(cfg.reduceMotion?Act.Idle:Act.Play);motion.Age=.18;
            }
            if(toy.Active&&button<0&&!motion.Tapping&&motion.Drag==DragKind.None&&motion.State!=Act.Roll&&motion.State!=Act.Typing){
                var grip=ContextState.Fit(p,motion.ScreenBounds,visualScale*size);
                if(grip.X==p.X&&grip.Y==p.Y&&toy.TryCatch(p,visualScale*size))bump=true;
                if(toy.Caught){motion.SetState(Act.Sit);motion.Age=.5;}
            }
            if(bump&&toy.ball.Struck)motion.Swat(toy.ball.Vx<0,cfg);
            feedback.Voice.React(now,cfg,sprites.Model,motion.State,lastAct);
            feedback.Fx.Tick(now,cfg,motion.State,lastAct,bump,feedback.Voice.Busy(now));
            lastAct=motion.State;
            body.Step(motion,cfg,dt,normalized,visualScale*size,motion.ScreenBounds,
                initial||switched||dpiChanged||wasExcluded);
            if(cfg.hideOnDrag&&motion.Drag!=DragKind.None){alpha=0;ClearExtras();if(Visible)Hide();return;}
            lastSize=visualScale*size;
            fitFrame=motion.Drag==DragKind.None&&motion.State!=Act.Impact;
            var fitted=Fit(p,true);
            laser.Update(cfg,normalized,body.Detached||fitted.X!=p.X||fitted.Y!=p.Y,motion,sprites.Model.id);
            if(!laser.Failed)warned=false;
            if(laser.Failed&&!warned){
                warned=true;tray.ShowBalloonTip(3000,"Stella Cursor",Locale.T("레이저 적용 실패. Windows 포인터를 유지합니다."),ToolTipIcon.Warning);
            }
            double targetAlpha=cfg.opacityPercent/100.0;
            if(motion.Drag==DragKind.None && textCursor)targetAlpha*=motion.State==Act.Typing?.78:.42;
            alpha+=(targetAlpha-alpha)*(1-Math.Exp(-Math.Min(.06,dt)*20));
            if(alpha<.025){ClearExtras();if(Visible)Hide();return;}
            underline.Update(motion,normalized,work,now,alpha,cfg);
            try{
                DrawFrame(visualScale*size,normalized,alpha);
                if(!excluded)lines.Render(motion,cfg,now,filter);
            }
            catch(Exception){timer.Stop();ClearExtras();Hide();if(!failedDraw){failedDraw=true;MessageBox.Show(Locale.T("앱을 다시 시작해 주세요. 문제가 계속되면 최신 설치 파일로 다시 설치해 주세요."),"Stella Cursor",MessageBoxButtons.OK,MessageBoxIcon.Error);}Close();}
        }
        void DrawFrame(double s,double dpiScale,double opacity){
            bool drag=motion.Drag!=DragKind.None;
            bool tap=motion.Tapping;
            instantFrame=!body.Detached;
            bool caught=toy.Active&&toy.Caught;
            bool visit=Fan.Visiting(motion,cfg);
            bool tail=visit||caught||sprites.Model.bakedTail||!String.IsNullOrEmpty(sprites.Model.tail);
            int n=Math.Max(64,(int)Math.Ceiling(drag?2*Math.Max((tail?170:124)*s+16*dpiScale,86*dpiScale):motion.State==Act.Impact?224*s+72*dpiScale:tap?272*s:tail?252*s:192*s));layer.Alloc(n);int ax=n/2,ay=drag||tap?ax:motion.State==Act.Impact?ax+(int)Math.Round(35*s):(int)(n*(tail?.72:.79));
            using(Graphics g=Graphics.FromImage(layer.Picture)){g.Clear(Color.Transparent);g.CompositingMode=CompositingMode.SourceOver;g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                if(drag)sprites.PaintDrag(g,motion,s,dpiScale,ax,work,cfg.reduceMotion);
                else if(Reaching)sprites.PaintReach(g,motion,s,ax,ay,cfg.reduceMotion);
                else {
                    int bond=caught?toy.BondFrame:visit?Fan.BondFrame(motion.Idle):-1;
                    sprites.Paint(g,motion,s,ax,ay,cfg.reduceMotion,tap,bond);
                    if(visit&&bond<0)sprites.Mascot.Visit(g,motion,s,ax,ay,motion.ScreenBounds.Right-motion.X<108*s?-1:1);
                }
            }
            // Keep a fixed body contact point across idle, run and brake sprites.
            hotX=ax;hotY=drag||tap?ay:ay-(int)Math.Round((motion.State==Act.Impact?35:5)*s);
            // Rasterization takes time. Use the newest position for presentation.
            Native.Pt latest;
            if(!Native.GetCursorPos(out latest))latest=new Native.Pt((int)motion.X,(int)motion.Y);
            if(filter.At(latest,clock.Elapsed.TotalSeconds)){excluded=true;ClearExtras();Hide();return;}
            // UIA rectangles locate ink only. Always use the latest hardware point for the sprite.
            if(!instantFrame)latest=new Native.Pt((int)Math.Round(body.X),(int)Math.Round(body.Y));
            if(drag&&motion.FileDrag){
                double blend=motion.GripBlend(cfg.reduceMotion);
                hotX-=motion.FileSide*(int)Math.Round(54*dpiScale*blend);
                hotY+=(int)Math.Round(14*dpiScale*blend);
            }
            latest=Fit(latest);
            var dest=new Native.Pt(latest.X-hotX,latest.Y-hotY);
            if(!Visible)Show();
            layer.Present(Handle,dest,opacity);
            if(broadcast!=null){
                var screen=Screen.PrimaryScreen.Bounds;
                if(screen.Contains((int)motion.X,(int)motion.Y))
                    broadcast.Push(layer.Picture,dest.X,dest.Y,screen,opacity,cfg.lowMemory);
                else broadcast.Clear();
            }
            if(drag)underline.Presented(motion,clock.Elapsed.TotalSeconds,latest);
        }
        internal void CheckOnLaunch(){
            if(cfg.checkAtLaunch)UpdateDialog.Check(this,cfg,true);
        }
        protected override void OnFormClosed(FormClosedEventArgs e){dying=true;if(broadcast!=null)broadcast.Dispose();if(pendingBank!=null)pendingBank.Dispose();timer.Stop();popups.Dispose();typingInput.Dispose();laser.Dispose();if(mouseHook!=IntPtr.Zero)Native.UnhookWindowsHookEx(mouseHook);tray.Visible=false;tray.Dispose();brand.Dispose();layer.Dispose();lines.Dispose();underline.Dispose();toy.Dispose();feedback.Dispose();sprites.Dispose();base.OnFormClosed(e);}
    }
    internal static class LoginStart {
        const string Key=@"Software\Microsoft\Windows\CurrentVersion\Run";
        internal const string Name=Edition.Id;
        internal static string Command {get{return "\""+Application.ExecutablePath+"\" --startup";}}
        static object ReadRun(){
            using(var key=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Key)){
                return key==null?null:key.GetValue(Name,null,Microsoft.Win32.RegistryValueOptions.DoNotExpandEnvironmentNames);
            }
        }
        internal static bool Registered(){
            object value=ReadRun();
            if(value==null)return false;
            if(!String.Equals(value as string,Command,StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Another executable path is registered.");
            return true;
        }
        internal static void Set(bool enable){
            bool registered=Registered();
            if(enable&&!registered&&Command.Length>260)throw new PathTooLongException();
            if(registered!=enable)
                using(var key=Microsoft.Win32.Registry.CurrentUser.CreateSubKey(Key)){
                    if(enable)key.SetValue(Name,Command,Microsoft.Win32.RegistryValueKind.String);
                    else key.DeleteValue(Name,false);
                }
        }
    }
    internal static class Program {
        [STAThread] static void Main(string[] args) {
            if(args.Length>0&&args[0]=="--selection-host"){Native.InitDpi();Environment.ExitCode=SelectionHost.Run();return;}
            if(args.Length>0&&args[0]=="--laser-host"){Native.InitDpi();Environment.ExitCode=Laser.RunHost(args.Length==2&&args[1]=="--report");return;}
            bool aware=Native.InitDpi();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            bool startup=args.Length==1&&args[0]=="--startup";
            if(args.Length!=0&&!startup){Environment.ExitCode=2;return;}
            Locale.Select(Settings.Load().language);
            bool first;using(var mutex=new System.Threading.Mutex(true,Edition.MutexName,out first)) {
                if(!first){if(startup)return;MessageBox.Show(Locale.T("Stella Cursor가 이미 실행 중입니다. 트레이 아이콘을 확인하세요."));return;}
                try{

                    if(!startup&&!File.Exists(Settings.PathName)){
                        Support.Guide(false);
                        try{new Settings().Save();}catch(Exception){MessageBox.Show(Locale.T("설정을 저장하지 못했습니다. 디스크 여유 공간과 폴더 권한을 확인해 주세요."));}
                    }
                    Laser.RecoverArrow();
                    var main=new Overlay(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"assets"),aware);
                    main.Shown+=delegate{main.CheckOnLaunch();};
                    Application.Run(main);
                }catch(Exception){MessageBox.Show(Locale.T("앱을 다시 시작해 주세요. 문제가 계속되면 최신 설치 파일로 다시 설치해 주세요."),Locale.T("Stella Cursor 실행 실패"),MessageBoxButtons.OK,MessageBoxIcon.Error);}
            }
        }
    }
}
