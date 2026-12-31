// SPDX-FileCopyrightText: 2026 hpopeky
// SPDX-License-Identifier: MIT
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Automation;
using System.Web.Script.Serialization;

namespace StellaCursor {
    // The UIA provider belongs to another application. Run all potentially blocking
    // calls, including event registration and removal, outside the render process.
    internal sealed class SelectionHost {
        internal sealed class Reply {
            public int Id;
            public long Stamp;
            public string Source;
            public int[] Boxes;
        }
        sealed class Request { public int Id,X,Y; }
        readonly AutoResetEvent signal=new AutoResetEvent(false);
        volatile Request current;
        int dirty;
        AutomationElement watched;
        void Changed(object sender,AutomationEventArgs e){
            Interlocked.Exchange(ref dirty,1);
            signal.Set();
        }
        void Unwatch(){
            if(watched==null)return;
            try{Automation.RemoveAutomationEventHandler(TextPattern.TextSelectionChangedEvent,watched,Changed);}catch(Exception){}
            watched=null;
        }
        void Watch(AutomationElement e){
            if(watched!=null)return;
            try{
                Automation.AddAutomationEventHandler(TextPattern.TextSelectionChangedEvent,e,TreeScope.Element,Changed);
                watched=e;
            }catch(Exception){} // Some controls only implement polling.
        }
        void Work(){
            var json=new JavaScriptSerializer();
            var output=new StreamWriter(Console.OpenStandardOutput()){AutoFlush=true};
            Request last=null;
            using(var watchdog=new Timer(delegate{Environment.Exit(74);},null,-1,-1)){
                while(true){
                    var q=current;
                    watchdog.Change(700,-1);
                    if(q!=last){Unwatch();last=q;dirty=0;}
                    if(q==null){watchdog.Change(-1,-1);signal.WaitOne();continue;}
                    var msg=new Reply{Id=q.Id,Stamp=Stopwatch.GetTimestamp()};
                    bool notified=Interlocked.Exchange(ref dirty,0)!=0;
                    try{
                        string source;
                        var rects=SelectionProbe.Query(q.X,q.Y,out source,Watch);
                        msg.Source=(notified?"event-":"")+source;
                        if(rects!=null){
                            msg.Boxes=new int[rects.Length*4];int i=0;
                            foreach(var r in rects){
                                msg.Boxes[i++]=r.X;msg.Boxes[i++]=r.Y;msg.Boxes[i++]=r.Width;msg.Boxes[i++]=r.Height;
                            }
                        }
                    }catch(Exception){msg.Source="error";Unwatch();}
                    watchdog.Change(-1,-1);
                    if(current!=q)continue;
                    output.WriteLine(json.Serialize(msg));
                    // Always poll as a fallback. Coalesce event bursts to one read per 24 ms.
                    int elapsed=(int)((Stopwatch.GetTimestamp()-msg.Stamp)*1000/Stopwatch.Frequency);
                    signal.WaitOne(Math.Max(1,(watched==null?45:85)-elapsed));
                    if(elapsed<24&&current==q)Thread.Sleep(24-elapsed);
                }
            }
        }
        // Keep a broken pipe or malformed helper message from becoming an unhandled exception.
        internal static string ReadCommand(TextReader input,int limit){
            var line=new System.Text.StringBuilder();
            for(;;){
                int ch=input.Read();
                if(ch<0)return line.Length==0?null:line.ToString();
                if(ch=='\n')return line.ToString().TrimEnd('\r');
                if(line.Length>=limit)throw new InvalidDataException("Helper message too large");
                line.Append((char)ch);
            }
        }
        internal static int Run(){
            try{return RunInput();}catch(IOException){return 1;}catch(InvalidDataException){return 1;}
        }
        static int RunInput(){
            var host=new SelectionHost();
            var worker=new Thread(new ThreadStart(delegate{try{host.Work();}catch(Exception){Environment.Exit(75);}}));
            worker.IsBackground=true;worker.SetApartmentState(ApartmentState.MTA);worker.Start();
            using(var input=new StreamReader(Console.OpenStandardInput())){
                string line;
                while((line=ReadCommand(input,64))!=null){
                    if(line=="stop")host.current=null;
                    else{
                        string[] fields=line.Split(' ');
                        int id,x,y;
                        if(fields.Length!=3||!int.TryParse(fields[0],out id)||
                           !int.TryParse(fields[1],out x)||!int.TryParse(fields[2],out y))return 1;
                        host.current=new Request{Id=id,X=x,Y=y};
                    }
                    host.signal.Set();
                }
            }
            return 0;
        }
    }
}
