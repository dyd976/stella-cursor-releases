// SPDX-FileCopyrightText: 2026 hpopeky
// SPDX-License-Identifier: MIT
using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Web.Script.Serialization;

namespace StellaCursor {
    // A successful Process.Start alone doesn't mean the helper survived startup.
    internal sealed class UpdateHandoff : IDisposable {
        const string Prefix=@"Local\StellaCursor.Update.";
        EventWaitHandle ready,proceed,abort;
        bool prepared,committed;
        Process child;
        internal bool Wait(Func<string,Process> launch,Func<bool> cancelled,int timeout){
            string token=Guid.NewGuid().ToString("N");
            ready=new EventWaitHandle(false,EventResetMode.AutoReset,Prefix+token+".ready");
            proceed=new EventWaitHandle(false,EventResetMode.AutoReset,Prefix+token+".go");
            abort=new EventWaitHandle(false,EventResetMode.ManualReset,Prefix+token+".abort");
            child=launch(token);
            var clock=Stopwatch.StartNew();
            while(child!=null&&!child.HasExited&&!cancelled()&&clock.ElapsedMilliseconds<timeout){
                if(ready.WaitOne(100)){
                    prepared=!child.HasExited&&!cancelled();
                    return prepared;
                }
            }
            return false;
        }
        internal bool Commit(){
            if(!prepared||committed)return false;
            try{committed=!child.HasExited&&proceed.Set();}
            catch(System.ComponentModel.Win32Exception){return false;}
            catch(InvalidOperationException){return false;}
            return committed;
        }
        internal static bool Accept(string token){
            Guid id;
            if(!Guid.TryParseExact(token,"N",out id))return false;
            using(var stop=EventWaitHandle.OpenExisting(Prefix+token+".abort"))
            using(var go=EventWaitHandle.OpenExisting(Prefix+token+".go"))
            using(var signal=EventWaitHandle.OpenExisting(Prefix+token+".ready")){
                signal.Set();
                return WaitHandle.WaitAny(new WaitHandle[]{stop,go},15000)==1;
            }
        }
        public void Dispose(){
            if(abort!=null){
                if(!committed)abort.Set();
                abort.Dispose();
            }
            if(child!=null)child.Dispose();
            if(ready!=null)ready.Dispose();
            if(proceed!=null)proceed.Dispose();
        }
    }
    // Only a signature over the exact payload bytes can authorize a package.
    internal sealed class Update {
        internal const string Key="<RSAKeyValue><Modulus>3Cjuuz3KUJql8f3OaiE7tb9aXIMgx0gA4wXYv/oYLDEXq2Kc0r9LNVueBwt+p1js4FvKhOPNdzylRgpapntaKuPigDBchpLYQZOiM0VSwo5lQld6Yt3OuayWSqP95ZLFyuQkk++xMFCI1CHtiAtmcTwoKor49+lDjxs8Se0RHzBUn6iZzeqgX5f3YYbW4iHEHLQmizgnfU61xZ1XgEGagJ2wDhbQ3pQXolPSwYSZNrSPxntkTkk7lI1/qZF+e2B9in0ihN90W4euT8RuqX62tpZQ8bxC7LfERPZ/OZgI78RF64tX2PUPvjL65wjzWzhjRy2kDNKG1tstqfGkttT/LsCaDz1rW/cDReKoTIRKTlFRCVpjNO6rEz9v4GjP8haC9wD5AqAF+B9RClvzpr4EeBnDDWeYzu7V0Ina2mizqVoG/TqgK5vck7ZHACvQSsoveM+j4N3ulPpxP4HR/PRm42lUVnEBnPLVSnh6we6gcZRPvXJg8HidDk4xY95aLfGZ</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";
        public string version {get;set;}
        public string sha256 {get;set;}
        public string application {get;set;}
        public string helper {get;set;}
        public string ko {get;set;}
        public string en {get;set;}
        public string ja {get;set;}
        public long size {get;set;}
        public long expires {get;set;}
        public bool approved {get;set;}
        internal static string DirectoryName {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"StellaCursor","Update");}}
        internal static string Setup {get{return Path.Combine(DirectoryName,"Setup.exe");}}
        internal static string Manifest {get{return Path.Combine(DirectoryName,"release.txt");}}
        internal string Url {get{return "https://github.com/dyd976/stella-cursor-releases/releases/download/v"+version+"/StellaCursor-v"+version+"-Windows-Setup.exe";}}
        internal static Version Parse(string s){
            Version v;
            return s!=null && Regex.IsMatch(s,@"\A[0-9]{1,4}\.[0-9]{1,4}(\.[0-9]{1,4})?\z") && Version.TryParse(s,out v)
                ?new Version(v.Major,v.Minor,Math.Max(0,v.Build)):null;
        }
        internal static Update Verify(string text,Version current,string publicKey){
            var parts=text.Trim().Split('.');
            if(parts.Length!=2||text.Length>32768)throw new InvalidDataException();
            byte[] data=Convert.FromBase64String(parts[0]);
            using(var rsa=new RSACryptoServiceProvider()){
                rsa.PersistKeyInCsp=false;
                rsa.FromXmlString(publicKey);
                if(!rsa.VerifyData(data,"SHA256",Convert.FromBase64String(parts[1])))throw new InvalidDataException();
            }
            var release=new JavaScriptSerializer{RecursionLimit=4}.Deserialize<Update>(Encoding.UTF8.GetString(data));
            if(release==null||!release.approved||Parse(release.version)==null||Parse(release.version)<=current||
                release.expires<=DateTimeOffset.UtcNow.ToUnixTimeSeconds()||release.size<1||release.size>1073741824||
                !IsHash(release.sha256)||!IsHash(release.application)||!IsHash(release.helper))throw new InvalidDataException();
            return release;
        }
        static bool IsHash(string s){return s!=null&&Regex.IsMatch(s,@"\A[a-fA-F0-9]{64}\z");}
        internal static string Digest(Stream file){
            using(var sha=SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(file)).Replace("-","");
        }
        internal static void Match(Stream file,string expected){
            if(!String.Equals(Digest(file),expected,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
        }
        internal static void CheckLocalHelper(Stream file){
            using(var resource=typeof(Update).Assembly.GetManifestResourceStream("Stella.HelperHash")){
                if(resource==null)throw new InvalidDataException();
                using(var reader=new StreamReader(resource))Match(file,reader.ReadToEnd().Trim());
            }
        }
        internal static bool WithHelper(string path,Func<bool> use){
            try{
                using(var file=File.OpenRead(path)){
                    CheckLocalHelper(file);
                    return use==null||use();
                }
            }catch(InvalidDataException){return false;}
            catch(IOException){return false;}
            catch(UnauthorizedAccessException){return false;}
            catch(System.Security.SecurityException){return false;}
            catch(System.ComponentModel.Win32Exception){return false;}
            catch(InvalidOperationException){return false;}
        }
        internal void CheckPackage(Stream file){
            if(file.Length!=size)throw new InvalidDataException();
            Match(file,sha256);
        }
        internal static void Clean(){
            foreach(string file in new[]{Setup,Manifest})try{File.Delete(file);}catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
}
