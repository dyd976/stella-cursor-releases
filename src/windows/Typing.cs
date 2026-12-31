// SPDX-FileCopyrightText: 2026 hpopeky
// SPDX-License-Identifier: MIT
using System;
using System.Runtime.InteropServices;

namespace StellaCursor {
    // Only make/break is inspected. No key codes, character translation, or input history.
    internal sealed class TypingInput : IDisposable {
        [StructLayout(LayoutKind.Sequential)]
        struct Device { public ushort Page,Usage; public uint Flags; public IntPtr Target; }
        [DllImport("user32.dll")] static extern bool RegisterRawInputDevices(ref Device d,uint count,uint size);
        [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr data,uint command,IntPtr bytes,ref uint size,uint header);
        const uint InputSink=0x100,Remove=1,Input=0x10000003;
        IntPtr buffer=Marshal.AllocHGlobal(64);
        public bool WheelEnabled {get;private set;}
        public bool ConfigureWheel(IntPtr window,bool enable){
            if(enable==WheelEnabled)return true;
            var d=new Device{Page=1,Usage=2,Flags=enable?InputSink:Remove,Target=enable?window:IntPtr.Zero};
            if(!RegisterRawInputDevices(ref d,1,(uint)Marshal.SizeOf(typeof(Device))))return false;
            WheelEnabled=enable;return true;
        }
        public bool Enabled {get;private set;}
        // Permission to process input is separate from Windows registration.
        bool registered;
        public bool Configure(IntPtr window,bool enable){
            Enabled=false;
            if(enable==registered){Enabled=enable;return true;}
            var d=new Device{Page=1,Usage=6,Flags=enable?InputSink:Remove,Target=enable?window:IntPtr.Zero};
            if(!RegisterRawInputDevices(ref d,1,(uint)Marshal.SizeOf(typeof(Device))))return false;
            registered=Enabled=enable;return true;
        }
        internal static int WheelDelta(ushort flags,short delta){
            return (flags&0xc00)!=0?delta:0;
        }
        public bool Read(IntPtr packet,out int delta){
            delta=0;
            if(buffer==IntPtr.Zero)return false;
            int header=8+2*IntPtr.Size;
            uint size=64;
            uint n=GetRawInputData(packet,Input,buffer,ref size,(uint)header);
            if(n>64||n<header+8)return false;
            int type=Marshal.ReadInt32(buffer);
            if(type==0&&WheelEnabled){
                delta=WheelDelta((ushort)Marshal.ReadInt16(buffer,header+4),Marshal.ReadInt16(buffer,header+6));
                return false;
            }
            if(type!=1||n!=header+16)return false;
            bool down=Enabled&&(Marshal.ReadInt16(buffer,header+2)&1)==0;
            for(int i=0;i<16;i+=4)Marshal.WriteInt32(buffer,header+i,0);
            return down;
        }
        public void Dispose(){
            Configure(IntPtr.Zero,false);ConfigureWheel(IntPtr.Zero,false);
            if(buffer!=IntPtr.Zero){Marshal.FreeHGlobal(buffer);buffer=IntPtr.Zero;}
        }
    }

    // Pair matching observations across APIs only. A burst from one API remains a burst.
    internal sealed class WheelInput {
        struct Sample {public bool raw;public int delta;public double at;}
        readonly Sample[] recent=new Sample[64];
        int next;
        public bool Accept(bool raw,int delta,double now){
            if(delta==0)return false;
            for(int j=0;j<recent.Length;j++){
                int i=(next+j)%recent.Length;
                if(recent[i].delta==delta&&recent[i].raw!=raw&&now-recent[i].at<=.045){
                    recent[i].delta=0;return false;
                }
            }
            recent[next]=new Sample{raw=raw,delta=delta,at=now};
            next=(next+1)%recent.Length;
            return true;
        }
    }

    // Keep a single pending strike so autorepeat never builds up a backlog.
    internal sealed class TypingRhythm {
        double last=-10,start,period;
        int side,quick;
        bool active,pending,fast,contact;
        public bool Active {get{return active;}}
        public void Clear(){active=pending=false;last=-10;quick=0;}
        public void Pulse(double now){
            double gap=now-last;
            last=now;
            if(!active||gap>.6){
                active=true;pending=fast=contact=false;quick=side=0;
                start=now+.070;period=.164;
                return;
            }
            quick=gap<.155?Math.Min(quick+1,3):0;
            pending=true;
        }
        public int Frame(double now){
            if(!active)return -1;
            double t=now-start;
            if(pending&&contact&&t>=period*.68){
                pending=contact=false;side=1-side;fast=quick>=2;
                start=now;t=0;period=fast?.095:.155;
            }
            if(t<0)return t<-.035?12:13;
            // Preserve one visible contact even when rendering misses the impact frame.
            if(!contact&&t>=period*(fast?.36:.5)&&t<.32){
                contact=true;
                return fast?8+side*2:side*4+2;
            }
            if(t<period){
                if(fast)return 8+side*2+(t<period*.36?1:0);
                return side*4+Math.Min(3,(int)(4*t/period));
            }
            if(t<period+.065)return fast?9+side*2:side*4+3;
            if(t<period+.155)return 14;
            if(t<period+.265)return 15;
            active=false;return -1;
        }
    }
}
