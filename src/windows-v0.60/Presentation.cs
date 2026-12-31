// SPDX-FileCopyrightText: 2026 hpopeky
// SPDX-License-Identifier: MIT
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;

namespace StellaCursor {
    // Only the pacing thread waits on the compositor. Never queue a backlog on the UI thread.
    internal sealed class FrameClock {
        [DllImport("dwmapi.dll")] static extern int DwmFlush();
        internal const int Message=0x8031;
        readonly AutoResetEvent wake=new AutoResetEvent(false);
        volatile bool stopped;
        volatile int delay;
        int pending;
        public void Start(IntPtr hwnd){
            var worker=new Thread(new ThreadStart(delegate{
                try{
                    while(!stopped){
                        int wait=delay;
                        if(wait>0)wake.WaitOne(wait);
                        else {
                            var start=System.Diagnostics.Stopwatch.GetTimestamp();
                            if(DwmFlush()!=0)wake.WaitOne(16);
                            else if(System.Diagnostics.Stopwatch.GetTimestamp()-start<System.Diagnostics.Stopwatch.Frequency/1000)
                                wake.WaitOne(4);
                        }
                        if(!stopped&&Interlocked.Exchange(ref pending,1)==0&&
                           !Native.PostMessage(hwnd,Message,IntPtr.Zero,IntPtr.Zero))break;
                    }
                }finally{wake.Dispose();}
            }));
            worker.IsBackground=true;worker.Start();
        }
        public void Done(int ms){delay=ms;Interlocked.Exchange(ref pending,0);}
        public void Wake(){if(!stopped&&delay>0)wake.Set();}
        public void Stop(){if(stopped)return;stopped=true;try{wake.Set();}catch(ObjectDisposedException){}}
        public static int Delay(Motion m,bool hidden,bool toy){
            if(hidden)return 100;
            if(toy||m.Held||m.Idle<1.5)return 0;
            if(m.State==Act.Sleep&&m.Age>1)return 80;
            return m.State==Act.Sit||m.State==Act.Idle?40:0;
        }
    }

    internal sealed class PopupMonitor : IDisposable {
        delegate void WinEvent(IntPtr hook,uint code,IntPtr hwnd,int obj,int child,uint thread,uint time);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint from,uint to,IntPtr module,WinEvent callback,uint process,uint thread,uint flags);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,System.Text.StringBuilder text,int length);
        [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int GetWindowLong(IntPtr hwnd,int index);
        readonly WinEvent callback;
        readonly Action wake;
        readonly IntPtr menus,shown;
        readonly System.Collections.Generic.HashSet<IntPtr> windows=new System.Collections.Generic.HashSet<IntPtr>();
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string name,string caption);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        static readonly string[] classes={"Microsoft.UI.Content.PopupWindowSiteBridge","Xaml_WindowedPopupClass","Chrome_WinUI_MenuHost","#32768","Chrome_WidgetWin_2"};
        int released,scanAt;
        bool armed;
        Native.Pt click;
        static int Owner(IntPtr hwnd){int pid;Native.GetWindowThreadProcessId(hwnd,out pid);return pid;}
        bool Recent {get{return armed&&unchecked((uint)(Environment.TickCount-released))<1700;}}
        public PopupMonitor(Action wakeUp){
            wake=wakeUp;callback=Observe;scanAt=Environment.TickCount;
            // Out-of-context callbacks on the overlay thread. Skip this process (handled by tray events).
            menus=SetWinEventHook(4,7,IntPtr.Zero,callback,0,0,2);
            shown=SetWinEventHook(0x8002,0x8003,IntPtr.Zero,callback,0,0,2);
        }
        public void RightRelease(Native.Pt p){armed=true;click=p;released=Environment.TickCount;scanAt=released;}
        // The taskbar may host a XAML input child. Check its root, including
        // secondary monitors and the separately owned overflow window.
        internal static bool IsTaskbar(string name){
            return name=="Shell_TrayWnd"||name=="Shell_SecondaryTrayWnd"||
                name=="NotifyIconOverflowWindow"||name=="TopLevelWindowForOverflowXamlIsland"||
                name=="TrayNotifyWnd"||name=="TaskListThumbnailWnd";
        }
        readonly System.Text.StringBuilder hitClass=new System.Text.StringBuilder(128);
        internal string RootAt(Native.Pt point){
            IntPtr hit=Native.WindowFromPoint(point);
            if(hit==IntPtr.Zero)return "";
            IntPtr root=Native.GetAncestor(hit,2);
            return GetClassName(root==IntPtr.Zero?hit:root,hitClass,hitClass.Capacity)>0?hitClass.ToString():"";
        }
        internal static bool IsPopup(string name,bool recent){
            if(name=="#32768"||name=="Chrome_WinUI_MenuHost")return true;
            if(!recent)return false;
            return name=="Xaml_WindowedPopupClass"||name=="Microsoft.UI.Content.PopupWindowSiteBridge"||
                name=="Chrome_WidgetWin_2"||name=="Qt5QWindowPopupDropShadowSaveBits"||
                name=="Qt6QWindowPopupDropShadowSaveBits"||name.StartsWith("WindowsForms10.Window.",StringComparison.Ordinal);
        }
        void Observe(IntPtr hook,uint code,IntPtr hwnd,int obj,int child,uint thread,uint time){
            if(code<=7){scanAt=Environment.TickCount;wake();return;}
            if(obj!=0||child!=0||hwnd==IntPtr.Zero)return;
            if(code==0x8003){if(windows.Remove(hwnd))wake();return;}
            if(Native.GetAncestor(hwnd,2)!=hwnd)return;
            var name=new System.Text.StringBuilder(128);
            GetClassName(hwnd,name,name.Capacity);
            Consider(hwnd,name.ToString());
        }
        void Consider(IntPtr hwnd,string name){
            bool recent=Recent;
            bool bridge=name=="Microsoft.UI.Content.PopupWindowSiteBridge"||name=="Xaml_WindowedPopupClass";
            if(!IsPopup(name,recent||windows.Count!=0||bridge))return;
            Native.Rect r;
            if(!Native.GetWindowRect(hwnd,out r)||r.R-r.L<24||r.B-r.T<10)return;
            if(name!="#32768"&&GetWindowLong(hwnd,-16)>=0)return;
            if(bridge||name=="Chrome_WinUI_MenuHost"){
                int pid=Owner(hwnd);
                if(pid==0||pid!=Owner(GetForegroundWindow())&&pid!=Owner(GetShellWindow()))return;
                if(bridge&&!recent&&windows.Count==0){
                    Native.Pt p;
                    if(!Native.GetCursorPos(out p))return;
                    var bounds=r.Managed;bounds.Inflate(32,32);
                    if(!bounds.Contains(p.X,p.Y))return;
                }
            }
            if(windows.Add(hwnd))wake();
        }
        // WinUI hosts may be reused or shown before the mouse-up notification.
        // Rescan actual top-level popups; never synthesize a menu from a right click.
        void Scan(){
            bool recent=Recent;
            foreach(string name in classes){
                IntPtr w=IntPtr.Zero;
                for(int n=0;n<48;n++){
                    w=FindWindowEx(IntPtr.Zero,w,name,null);
                    if(w==IntPtr.Zero)break;
                    if(IsWindowVisible(w))Consider(w,name);
                }
            }
            if(recent){
                IntPtr root=Native.GetAncestor(Native.WindowFromPoint(click),2);
                if(root!=IntPtr.Zero&&IsWindowVisible(root)){
                    var name=new System.Text.StringBuilder(128);
                    GetClassName(root,name,name.Capacity);
                    Consider(root,name.ToString());
                }
            }
        }
        public bool Active(){
            if(windows.Count!=0)windows.RemoveWhere(delegate(IntPtr w){return !IsWindowVisible(w);});
            int now=Environment.TickCount;
            if(windows.Count==0&&unchecked(now-scanAt)>=0){
                scanAt=unchecked(now+(Recent?35:220));
                Scan();
            }
            return windows.Count!=0||ContextState.NativeMenu();
        }
        public void Dispose(){
            if(menus!=IntPtr.Zero)UnhookWinEvent(menus);
            if(shown!=IntPtr.Zero)UnhookWinEvent(shown);
        }
    }

    internal sealed class ContextState {
        [StructLayout(LayoutKind.Sequential)] struct LastInput {public uint size,time;}
        [StructLayout(LayoutKind.Sequential)] struct Gui {
            public int size,flags;
            public IntPtr active,focus,capture,menu,move,caret;
            public Native.Rect box;
        }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput state);
        [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(int id,ref Gui info);
        [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);
        bool typing,game,ready;
        uint input;
        double next,lastMouse,lastTyped;
        // USER32 exposes native menus, including keyboard-opened submenus.
        internal static bool NativeMenu(){
            var gui=new Gui{size=Marshal.SizeOf(typeof(Gui))};
            return GetGUIThreadInfo(0,ref gui)&&(gui.flags&0x14)!=0;
        }
        internal bool Typing(uint stamp,bool mouse,double now){
            if(mouse||!ready){lastMouse=now;typing=false;}
            else if(stamp!=input&&now-lastMouse>.25){typing=true;lastTyped=now;}
            else if(now-lastTyped>=1)typing=false;
            input=stamp;ready=true;
            return typing;
        }
        public bool Hide(Settings cfg,double now,bool mouse,bool held,bool hasHook){
            if(now>=next){
                next=now+.15;
                int state;
                game=SHQueryUserNotificationState(out state)==0&&state==3;
            }
            var li=new LastInput{size=8};
            bool writing=GetLastInputInfo(ref li)&&Typing(li.time,mouse||held,now);
            return (cfg.hideGames&&game)||(cfg.hideTyping&&hasHook&&writing);
        }
        public static Native.Pt Fit(Native.Pt p,Rectangle area,double scale,bool moving=false){
            if(area.IsEmpty)return p;
            int side=(int)Math.Ceiling((moving?91:59)*scale);
            int top=(int)Math.Ceiling(114*scale);
            return new Native.Pt((int)Motion.Clamp(p.X,area.Left+side,area.Right-side),
                (int)Motion.Clamp(p.Y,area.Top+top,area.Bottom-(int)Math.Ceiling((moving?39:13)*scale)));
        }
    }
}
