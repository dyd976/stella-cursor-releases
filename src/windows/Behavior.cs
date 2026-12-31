// SPDX-FileCopyrightText: 2026 hpopeky
// SPDX-License-Identifier: MIT
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

namespace StellaCursor {
    internal static class Desktop {
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern int GetClassName(IntPtr window,StringBuilder name,int count);
        public static bool Explorer(double x,double y){
            var hwnd=Native.WindowFromPoint(new Native.Pt((int)x,(int)y));
            var name=new StringBuilder(100);
            GetClassName(Native.GetAncestor(hwnd,2),name,name.Capacity);
            switch(name.ToString()){
                case "CabinetWClass":case "ExploreWClass":case "Progman":case "WorkerW":return true;
                default:return false;
            }
        }
        public static bool Outer(double x,double y,int hx,int hy){
            return Native.MonitorFromPoint(new Native.Pt((int)x+hx,(int)y+hy),0)==IntPtr.Zero;
        }
    }
    // Only deliberate back-and-forth strokes count. Curves have substantial vertical travel
    // even when their starting and ending Y coordinates are almost the same.
    internal sealed class ShakeDetector {
        readonly double[] times=new double[5], rates=new double[5];
        double x,y,start,peak,peakTime,minY,maxY,last;
        int direction,count;
        public void Clear(){
            x=y=start=peak=peakTime=minY=maxY=last=0;direction=count=0;
        }
        public Act Read(double dx,double dy,double now,double sensitivity){
            if(now-last>.32||now<=last)Clear();
            if(direction==0){
                if(Math.Abs(dx)<.25){last=now;return Act.Idle;}
                direction=Math.Sign(dx);
                start=last>0?last:Math.Max(0,now-.016);
            }
            last=now;x+=dx;y+=dy;
            minY=Math.Min(minY,y);maxY=Math.Max(maxY,y);
            if((x-peak)*direction>=0){
                if(x!=peak){peak=x;peakTime=now;}
                return Act.Idle;
            }
            if(Math.Abs(x-peak)<3)return Act.Idle;
            double span=Math.Abs(peak),duration=peakTime-start;
            bool valid=span>=14&&duration>0&&duration<=.6&&maxY-minY<=Math.Max(5,span*.42);
            if(valid){
                times[count%5]=peakTime;rates[count%5]=span/Math.Max(.01,duration);count++;
            }else count=0;
            x-=peak;peak=x;start=peakTime;peakTime=now;direction=-direction;
            minY=maxY=y=0;
            if(count<5||start-times[count%5]>1.3)return Act.Idle;
            double speed=0;
            foreach(double rate in rates)speed+=rate/5;
            Clear();
            return speed*sensitivity>1100?Act.Dizzy:Act.Purr;
        }
    }
}

namespace StellaCursor {
    // Integrate in turns, using the event clock even when several deltas arrive in one paint.
    internal sealed class WheelMotion {
        double phase,speed,target,last,input,landing;
        bool active,settling;
        public int Frame {get;private set;}
        public void Reset(){active=false;settling=false;phase=speed=target=0;Frame=0;}
        public void Push(int delta,double now){
            Advance(now);
            if(!active||settling){Reset();last=now;active=true;}
            double turns=-delta/120.0;
            if(target*turns<0)target=0;
            target=Motion.Clamp(target+turns*3.2,-4.5,4.5);
            input=now;
        }
        public bool Advance(double now){
            if(!active)return false;
            if(now-last>1){Reset();return false;}
            // Small integration steps make reversal and landing independent of display cadence.
            while(!settling&&last<now){
                double dt=Math.Min(.004,now-last);
                last+=dt;
                speed+=(target-speed)*(1-Math.Exp(-dt/.033));
                double before=phase;
                phase+=speed*dt;
                if(last-input>.085&&speed*target>0&&Math.Floor(before)!=Math.Floor(phase)){
                    settling=true;landing=last;
                }
                if(last-input>.085&&Math.Abs(target)<2.8)target=Math.Sign(target)*2.8;
            }
            if(settling){
                if(now-landing>=.16){Reset();return false;}
                Frame=12+(int)((now-landing)/.04);
            }else Frame=((int)Math.Round(phase*12)%12+12)%12;
            return true;
        }
    }
}
