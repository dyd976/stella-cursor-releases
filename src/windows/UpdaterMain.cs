// SPDX-FileCopyrightText: 2026 hpopeky
// SPDX-License-Identifier: MIT
using System;
[assembly:System.Reflection.AssemblyVersion("0.75.0.0")]
[assembly:System.Reflection.AssemblyFileVersion("0.75.0.0")]
[assembly:System.Reflection.AssemblyCompany("Hpopeky")]
[assembly:System.Reflection.AssemblyProduct("Stella Cursor")]
[assembly:System.Reflection.AssemblyTitle("Stella Cursor Update")]
[assembly:System.Reflection.AssemblyDescription("Installs approved Stella Cursor updates after user confirmation")]
namespace StellaCursor {
    static class UpdaterMain {
        [STAThread] static int Main(string[] args){
            bool first;
            using(var gate=new System.Threading.Mutex(true,@"Local\StellaCursor.Update",out first)){
                if(!first)return 2;
                try{return UpdateHost.Run(args);}catch(Exception){return 1;}
            }
        }
    }
}
