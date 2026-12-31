// SPDX-FileCopyrightText: 2026 hpopeky
// SPDX-License-Identifier: MIT
using System;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;

namespace StellaCursor {
    // Read the default render endpoint only. No device or volume changes.
    [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class DeviceEnumerator {}
    [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Devices {
        void Skip();
        void GetDefaultAudioEndpoint(int flow,int role,out Device device);
    }
    [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Device {
        void Activate(ref Guid id,uint context,IntPtr args,[MarshalAs(UnmanagedType.IUnknown)]out object result);
    }
    [ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Endpoint {
        void Skip1();void Skip2();void Skip3();void Skip4();void Skip5();void Skip6();
        void GetMasterVolumeLevelScalar(out float volume);
        void Skip8();void Skip9();void Skip10();void Skip11();void Skip12();
        void GetMute([MarshalAs(UnmanagedType.Bool)]out bool muted);
    }
    internal sealed class Feedback : IDisposable {
        Endpoint endpoint;
        int previous=-2;
        double nextPoll,nextDevice;
        internal readonly Effects Fx=new Effects();
        static void Free(object obj){if(obj!=null)Marshal.ReleaseComObject(obj);}
        internal int Read(double now){
            if(endpoint==null||now>=nextDevice){
                Free(endpoint);endpoint=null;
                Devices devices=null;Device device=null;
                try{
                    devices=(Devices)new DeviceEnumerator();
                    devices.GetDefaultAudioEndpoint(0,1,out device);
                    Guid id=typeof(Endpoint).GUID;object value;
                    device.Activate(ref id,23,IntPtr.Zero,out value);
                    endpoint=(Endpoint)value;nextDevice=now+4;
                }finally{Free(device);Free(devices);}
            }
            float level;bool muted;
            endpoint.GetMasterVolumeLevelScalar(out level);endpoint.GetMute(out muted);
            return muted?-1:(int)Math.Round(level*100);
        }
        internal readonly Greetings Voice=new Greetings();
        public void Suspend(){
            previous=-2;
            Fx.Suspend();
            Voice.Cancel();
        }
        public void Poll(double now,Motion motion,Settings cfg){
            if(now<nextPoll)return;
            nextPoll=now+.18;
            try{
                int value=Read(now);
                if(previous!=-2&&previous!=value){
                    if(cfg.volumeReaction)motion.VolumeChanged(value,now);
                    Voice.Volume(value,now,cfg);
                }
                previous=value;
            }catch(COMException){Free(endpoint);endpoint=null;nextPoll=now+4;}
            catch(InvalidCastException){nextPoll=double.MaxValue;}
        }
        public void Dispose(){Voice.Dispose();Free(endpoint);Fx.Dispose();}
    }

    internal sealed class Effects : IDisposable {
        internal static readonly string[] Names={"tap","pop","key1","key2","bounce","sparkle","dizzy","bonk"};
        readonly System.Collections.Generic.Dictionary<string,SoundPlayer> players=
            new System.Collections.Generic.Dictionary<string,SoundPlayer>();
        int gain=-1;
        double next;
        string click;
        bool keyPending,alternate;
        internal void Key(){keyPending=true;}
        SoundPlayer active;

        // Hook callbacks only queue a cue. Playback waits for app filtering and voice selection.
        internal void Click(int button){click=button==0?"tap":"pop";}
        internal string Select(double now,Settings cfg,Act state,Act last,bool bump,bool speaking){
            string cue=cfg.clickFx?click:null;
            bool key=keyPending&&cfg.keyFx&&state==Act.Typing;
            click=null;keyPending=false;
            if(speaking||cfg.fxVolume==0)return null;
            bool impact=state==Act.Impact&&last!=state&&cfg.impactFx;
            if(!impact&&now<next)return null;
            if(impact)cue="bonk";
            else if(bump&&cfg.ballFx)cue="bounce";
            else if(state!=last&&state==Act.Purr&&cfg.shakeFx)cue="sparkle";
            else if(state!=last&&state==Act.Dizzy&&cfg.shakeFx)cue="dizzy";
            else if(key){
                alternate=!alternate;
                next=now+.055;
                return alternate?"key1":"key2";
            }
            if(cue!=null)next=now+(cue=="tap"||cue=="pop"?.09:.35);
            return cue;
        }
        internal void Tick(double now,Settings cfg,Act state,Act last,bool bump,bool speaking){
            string cue=Select(now,cfg,state,last,bump,speaking);
            if(cue==null)return;
            if(gain!=cfg.fxVolume){Dispose();gain=cfg.fxVolume;}
            try{
                SoundPlayer player;
                if(!players.TryGetValue(cue,out player)){
                    string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"effects",cue+".wav");
                    byte[] data=Greetings.Samples(path,gain);
                    if(data==null)return;
                    player=new SoundPlayer(new MemoryStream(data,false));
                    players.Add(cue,player);
                    player.Load();
                }
                player.Play();
                active=player;
            }catch(IOException){}catch(UnauthorizedAccessException){}catch(InvalidOperationException){}
        }
        internal void Suspend(){
            click=null;keyPending=false;
            if(active!=null){active.Stop();active=null;}
        }
        public void Dispose(){
            Suspend();
            foreach(var player in players.Values){player.Stream.Dispose();player.Dispose();}
            players.Clear();
        }
    }

    // All playback happens on the UI tick, outside the low-level mouse hook.
    internal sealed class Greetings : IDisposable {
        readonly Random random=new Random();
        SoundPlayer player;
        double due,until,nextClick;
        bool clicked;
        internal bool Busy(double now){return now<until;}
        internal void Cancel(){
            clicked=false;due=0;
            if(player!=null){
                player.Stop();
                player.Stream.Dispose();
                player.Dispose();
                player=null;
            }
            until=0;
        }
        internal void Volume(int level,double now,Settings cfg){
            due=level>0&&cfg.voice&&cfg.volumeVoice ? now+.55 : 0;
        }
        internal void Click(int button,Settings cfg){
            if(!cfg.voice||!cfg.clickVoice)return;
            if(button==1||(button==0&&random.Next(100)<cfg.clickChance))clicked=true;
        }
        internal bool Ready(double now,Settings cfg){
            bool click=clicked&&cfg.clickVoice&&now>=nextClick;
            clicked=false;
            if(!cfg.voice||!cfg.volumeVoice)due=0;
            if(!cfg.voice||cfg.voiceVolume==0||Busy(now))return false;
            if(due>0){
                if(now<due)return false;
                due=0;
                return true;
            }
            return click;
        }
        internal void Tick(double now,Settings cfg,Character model){
            if(Ready(now,cfg))Play(now,cfg,model);
        }
        internal bool CanReact(double now,Settings cfg,Act state,Act last){
            return state==Act.Dizzy&&last!=state&&cfg.dizzyVoice&&cfg.voice&&cfg.voiceVolume>0&&!Busy(now);
        }
        internal void React(double now,Settings cfg,Character model,Act state,Act last){
            if(CanReact(now,cfg,state,last))Play(now,cfg,model,"dizzy.wav");
        }
        // The bundled WAVs have a canonical 44-byte PCM header, 24 kHz mono, 16 bits.
        internal static byte[] Samples(string path,int percent){
            byte[] data=Assets.Audio(path);
            if(data==null||data.Length<46||data.Length%2!=0||BitConverter.ToInt32(data,0)!=0x46464952||
               BitConverter.ToInt32(data,8)!=0x45564157||BitConverter.ToInt32(data,12)!=0x20746d66||
               BitConverter.ToInt32(data,16)!=16||BitConverter.ToInt32(data,20)!=65537||
               BitConverter.ToInt32(data,24)!=24000||BitConverter.ToInt32(data,28)!=48000||
               BitConverter.ToInt32(data,32)!=1048578||BitConverter.ToInt32(data,36)!=0x61746164||
               BitConverter.ToInt32(data,40)!=data.Length-44)return null;
            for(int i=44;i<data.Length;i+=2){
                int sample=BitConverter.ToInt16(data,i)*percent/100;
                data[i]=(byte)sample;data[i+1]=(byte)(sample>>8);
            }
            return data;
        }
        internal void Started(double now,double duration,Settings cfg){
            until=now+duration+.08;
            nextClick=now+cfg.voiceCooldown;
        }
        internal void Play(double now,Settings cfg,Character model,string file="greeting.wav"){
            Cancel();
            if(!cfg.voice||cfg.voiceVolume==0||!Assets.Exists(Path.Combine(model.Folder,file)))return;
            try{
                byte[] data=Samples(Path.Combine(model.Folder,file),cfg.voiceVolume);
                if(data==null)return;
                player=new SoundPlayer(new MemoryStream(data,false));
                player.Load();
                player.Play();
                Started(now,(data.Length-44)/48000.0,cfg);
            }catch(IOException){Cancel();}
            catch(UnauthorizedAccessException){Cancel();}
            catch(InvalidOperationException){Cancel();}
        }
        public void Dispose(){Cancel();}
    }
}
