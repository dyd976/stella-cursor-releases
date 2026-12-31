// SPDX-FileCopyrightText: 2026 hpopeky
// SPDX-License-Identifier: MIT
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace StellaCursor {
    // A per-session capability URL. No capture, file service or remote bindings.
    internal sealed class Broadcast : IDisposable {
        readonly TcpListener server=new TcpListener(IPAddress.Loopback,0);
        readonly string path="/"+Guid.NewGuid().ToString("N")+"/";
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly string host;
        int clients;
        long requested=-5000,last=-5000;
        volatile bool stopped;
        volatile string frame="null";
        public string Url {get{return "http://"+host+path;}}
        public Broadcast(){
            server.Start(8);
            host="127.0.0.1:"+((IPEndPoint)server.LocalEndpoint).Port;
            var worker=new Thread(Accept);worker.IsBackground=true;worker.Start();
        }
        void Accept(){
            while(!stopped){
                try{
                    TcpClient c=server.AcceptTcpClient();
                    if(Interlocked.Increment(ref clients)>8){Interlocked.Decrement(ref clients);c.Close();continue;}
                    ThreadPool.QueueUserWorkItem(Serve,c);
                }catch(SocketException){if(!stopped)Thread.Sleep(50);}
                catch(ObjectDisposedException){return;}
            }
        }
        void Serve(object client){
            try{
                using(var c=(TcpClient)client){
                    c.ReceiveTimeout=1000;c.SendTimeout=1000;
                    using(var stream=c.GetStream()){
                        byte[] header=new byte[8192];int length=0;
                        string request;
                        long deadline=clock.ElapsedMilliseconds+1500;
                        do{
                            int n=stream.Read(header,length,header.Length-length);
                            if(n==0||clock.ElapsedMilliseconds>deadline||stopped)return;
                            length+=n;
                            request=Encoding.ASCII.GetString(header,0,length);
                        }while(!request.Contains("\r\n\r\n"));
                        if(request.IndexOf("\r\nHost: "+host+"\r\n",StringComparison.OrdinalIgnoreCase)<0)return;
                        string content="",type="text/html";
                        if(request.StartsWith("GET "+path+" HTTP/1.1\r\n",StringComparison.Ordinal))content=Html;
                        else if(request.StartsWith("GET "+path+"frame HTTP/1.1\r\n",StringComparison.Ordinal)){
                            long now=clock.ElapsedMilliseconds;
                            Interlocked.Exchange(ref requested,now);
                            content=now-Interlocked.Read(ref last)<350?frame:"null";type="application/json";
                        }
                        string status=content==""?"404 Not Found":"200 OK";
                        var bytes=Encoding.ASCII.GetBytes("HTTP/1.1 "+status+"\r\nContent-Type: "+type+"\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nCross-Origin-Resource-Policy: same-origin\r\nContent-Length: "+content.Length+"\r\nConnection: close\r\n\r\n"+content);
                        stream.Write(bytes,0,bytes.Length);
                    }
                }
            }catch(IOException){}catch(SocketException){}catch(ObjectDisposedException){}
            finally{Interlocked.Decrement(ref clients);}
        }
        public void Push(Bitmap image,int x,int y,Rectangle display,double opacity,bool low){
            long now=clock.ElapsedMilliseconds;
            if(stopped||now-Interlocked.Read(ref requested)>1000||now-Interlocked.Read(ref last)<(low?60:29))return;
            using(var png=new MemoryStream()){
                image.Save(png,ImageFormat.Png);
                frame=String.Format(CultureInfo.InvariantCulture,"[{0},{1},{2},{3},{4},\"{5}\"]",
                    (x-display.X)/(double)display.Width,(y-display.Y)/(double)display.Height,
                    image.Width/(double)display.Width,image.Height/(double)display.Height,
                    opacity,Convert.ToBase64String(png.GetBuffer(),0,(int)png.Length));
                Interlocked.Exchange(ref last,now);
            }
        }
        public void Clear(){frame="null";}
        public void Dispose(){stopped=true;Clear();server.Stop();}
        const string Html=@"<!doctype html><meta charset=utf-8><style>body{margin:0;overflow:hidden;background:transparent}img{position:fixed}</style><img hidden><script>
const im=document.querySelector('img');let last=0;
setInterval(()=>{if(performance.now()-last>450)im.hidden=true},100);
async function tick(){
 try{
 const r=await fetch('frame',{cache:'no-store',signal:AbortSignal.timeout(800)});
 if(!r.ok)throw Error();
 const f=await r.json();
 if(!f)im.hidden=true;
 else{
 const [x,y,w,h,a,png]=f;
 im.src='data:image/png;base64,'+png;
 await im.decode();
 Object.assign(im.style,{left:x*100+'%',top:y*100+'%',width:w*100+'%',height:h*100+'%',opacity:a});
 last=performance.now();im.hidden=false;
 }
 }catch{im.hidden=true}
 setTimeout(tick,30)
}tick()
</script>";
    }
}
