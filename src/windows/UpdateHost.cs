// SPDX-FileCopyrightText: 2026 hpopeky
// SPDX-License-Identifier: MIT
using System;
using System.IO;
using System.Diagnostics;
using System.Windows.Forms;
using Microsoft.Win32;

namespace StellaCursor {
    // Installed in a versioned folder so Setup never overwrites its running helper.
    internal static class UpdateHost {
        internal const string Uninstall=@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Uninstall\{1CB70E4D-59F0-4E29-AFA9-E5468B9C35DB}_is1";
        internal static bool Registered(string root){
            var path=Registry.GetValue(Uninstall,"InstallLocation",null) as string;
            return path!=null && String.Equals(Path.GetFullPath(path).TrimEnd('\\'),root.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase);
        }
        internal static string Backup(string from,string target){
            using(var input=File.OpenRead(from)){
                string hash=Update.Digest(input);
                File.Copy(from,target);
                using(var saved=File.OpenRead(target))Update.Match(saved,hash);
                return hash;
            }
        }
        internal static void Restore(string from,string target,string hash){
            string temp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                File.Copy(from,temp);
                using(var copy=File.OpenRead(temp))Update.Match(copy,hash);
                if(File.Exists(target))File.Replace(temp,target,null);
                else File.Move(temp,target);
                using(var restored=File.OpenRead(target))Update.Match(restored,hash);
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
        internal static void CheckInstalled(Update info,string root){
            using(var input=File.OpenRead(Path.Combine(root,"StellaCursor.exe")))Update.Match(input,info.application);
            using(var input=File.OpenRead(Path.Combine(root,"Updates",info.version,"StellaUpdate.exe")))Update.Match(input,info.helper);
        }
        internal static int Run(string[] args){
            int pid;
            if(args.Length!=3||!Int32.TryParse(args[0],out pid))return 2;
            Locale.Select(args[1]);
            var dir=new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            string root=dir.Parent.Parent.FullName;
            if(!Registered(root)||dir.Parent.Name!="Updates"||Update.Parse(dir.Name)==null)return 2;
            string exe=Path.Combine(root,"StellaCursor.exe"),doc=Path.Combine(root,"README.txt");
            string backup=Path.Combine(Update.DirectoryName,Guid.NewGuid().ToString("N"));
            bool installing=false,ready=false;
            string appHash=null,docHash=null;
            // Until the tray confirms, it still owns the files and stays running.
            if(!UpdateHandoff.Accept(args[2]))return 2;
            try {
                try{
                    using(var parent=Process.GetProcessById(pid)){
                        // The tray process may already be exiting while this helper loads.
                        if(!parent.WaitForExit(60000))return 2;
                    }
                }catch(ArgumentException){ /* Already exited. */ }
                var current=FileVersionInfo.GetVersionInfo(exe);
                var old=new Version(current.FileMajorPart,current.FileMinorPart,current.FileBuildPart);
                if(old!=Update.Parse(dir.Name))throw new InvalidDataException();
                var info=Update.Verify(File.ReadAllText(Update.Manifest),old,Update.Key);
                using(var locked=new FileStream(Update.Setup,FileMode.Open,FileAccess.Read,FileShare.Read)){
                    info.CheckPackage(locked);
                    Directory.CreateDirectory(backup);
                    appHash=Backup(exe,Path.Combine(backup,"StellaCursor.exe"));
                    docHash=Backup(doc,Path.Combine(backup,"README.txt"));
                    var start=new ProcessStartInfo(Update.Setup,"/SILENT /NORESTART /SP- /DIR=\""+root+"\""){
                        UseShellExecute=false,WorkingDirectory=Update.DirectoryName};
                    using(var installer=Process.Start(start)){
                        installing=true;
                        installer.WaitForExit();
                        if(installer.ExitCode!=0)throw new IOException();
                    }
                    CheckInstalled(info,root);
                    var v=FileVersionInfo.GetVersionInfo(exe);
                    if(new Version(v.FileMajorPart,v.FileMinorPart,v.FileBuildPart)!=Update.Parse(info.version))
                        throw new InvalidDataException();
                }
                Restart(exe,info.application);
                ready=true;
                return 0;
            }catch(Exception){
                try{
                    if(installing){
                        Restore(Path.Combine(backup,"StellaCursor.exe"),exe,appHash);
                        Restore(Path.Combine(backup,"README.txt"),doc,docHash);
                    }
                    Restart(exe,appHash);
                    ready=true;
                }catch(Exception){}
                MessageBox.Show(Locale.T(ready?"업데이트에 실패해 기존 버전을 다시 실행했습니다.":"업데이트에 실패했습니다. 설치 파일로 복구해 주세요.")+
                    (ready?"":"\n"+backup),"Stella Cursor");
                return 1;
            }finally{
                Update.Clean();
                if(ready)try{
                    File.Delete(Path.Combine(backup,"StellaCursor.exe"));
                    File.Delete(Path.Combine(backup,"README.txt"));
                    Directory.Delete(backup);
                }catch(Exception){}
            }
        }
        static void Restart(string exe,string expected){
            using(var verified=File.OpenRead(exe)){
            if(expected!=null)Update.Match(verified,expected);
            using(var app=Process.Start(new ProcessStartInfo(exe){WorkingDirectory=Path.GetDirectoryName(exe),UseShellExecute=false})){
                if(app.WaitForExit(2500))throw new InvalidOperationException();
            }
            }
        }
    }
}
