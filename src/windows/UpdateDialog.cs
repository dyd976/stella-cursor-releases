// SPDX-FileCopyrightText: 2026 hpopeky
// SPDX-License-Identifier: MIT
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Windows.Forms;

namespace StellaCursor {
    internal static class UpdateDialog {
        static bool busy;
        static string T(string s){return Locale.T(s);}
        static string Title {get{return T("업데이트 확인");}}
        static string Helper {get{return Path.Combine(Application.StartupPath,"Updates",Support.Current,"StellaUpdate.exe");}}
        static HttpWebResponse Get(string address,bool package){
            var uri=new Uri(address);
            for(int i=0;i<5;i++){
                if(uri.Scheme!="https"||!uri.IsDefaultPort||uri.UserInfo!=""||
                    (package ? uri.Host!="github.com"&&uri.Host!="release-assets.githubusercontent.com"&&uri.Host!="objects.githubusercontent.com" :
                     uri.Host!=new Uri(Support.Site).Host))throw new InvalidDataException();
                var req=(HttpWebRequest)WebRequest.Create(uri);
                req.AllowAutoRedirect=false;
                req.Timeout=req.ReadWriteTimeout=package?30000:10000;
                req.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
                var response=(HttpWebResponse)req.GetResponse();
                if(response.StatusCode==HttpStatusCode.OK)return response;
                using(response){
                    if(!package||(int)response.StatusCode<300||(int)response.StatusCode>=400)throw new InvalidDataException();
                    uri=new Uri(uri,response.Headers["Location"]);
                }
            }
            throw new InvalidDataException();
        }
        static string ReadManifest(){
            using(var response=Get(Support.Site+"updates/windows.txt",false))
            using(var reader=new StreamReader(response.GetResponseStream())){
                var buf=new char[32769];
                int n=reader.ReadBlock(buf,0,buf.Length);
                if(n==buf.Length)throw new InvalidDataException();
                return new string(buf,0,n);
            }
        }
        static void Manual(bool unavailable){
            string message=unavailable ?
                T("업데이트 도우미를 사용할 수 없어 현재 버전을 유지합니다.")+"\n"+T("수동 설치를 위해 공식 다운로드 페이지를 열까요?") :
                T("새 버전이 있습니다. 다운로드 페이지를 열까요?");
            if(MessageBox.Show(message,Title,MessageBoxButtons.YesNo,MessageBoxIcon.Information,
                MessageBoxDefaultButton.Button2)==DialogResult.Yes)Support.Open(Support.Site);
        }
        internal static void Check(Form owner,Settings settings,bool automatic){
            if(busy)return;
            busy=true;
            var worker=new BackgroundWorker();
            string manifest=null;
            Update info=null;
            Version latest=null;
            bool unavailable=false;
            worker.DoWork+=delegate{
                latest=Support.Fetch();
                if(latest==null||latest<=Support.Parse(Support.Current)||
                    (automatic&&Support.Parse(settings.skippedUpdate)==latest))return;
                if(!UpdateHost.Registered(Application.StartupPath))return;
                unavailable=!Update.WithHelper(Helper,null);
                if(unavailable)return;
                manifest=ReadManifest();
                info=Update.Verify(manifest,Support.Parse(Support.Current),Update.Key);
                if(Update.Parse(info.version)!=latest)throw new InvalidDataException();
            };
            worker.RunWorkerCompleted+=delegate(object sender,RunWorkerCompletedEventArgs e){
                worker.Dispose();
                try{
                    if(owner.IsDisposed||owner.Disposing||automatic&&!settings.checkAtLaunch)return;
                    if(e.Error!=null||latest==null){
                        if(!automatic)MessageBox.Show(T(latest==null?"업데이트를 확인할 수 없습니다. 연결을 확인하고 다시 시도해 주세요.":"설치 승인을 확인할 수 없어 업데이트를 중단했습니다."),Title);
                        return;
                    }
                    if(latest<=Support.Parse(Support.Current)){
                        if(!automatic)MessageBox.Show(T("최신 버전입니다.")+" (v"+Support.Current+")",Title);
                        return;
                    }
                    if(automatic&&Support.Parse(settings.skippedUpdate)==latest)return;
                    if(info==null){
                        Manual(unavailable);
                        return;
                    }
                    Prompt(owner,settings,info,manifest);
                }catch(Exception){MessageBox.Show(T("업데이트를 완료하지 못했습니다. 기존 버전을 유지합니다."),Title);}
                finally{busy=false;}
            };
            worker.RunWorkerAsync();
        }
        static void Prompt(Form owner,Settings settings,Update info,string manifest){
            using(var box=new Form{Text=Title,ClientSize=new Size(490,286),StartPosition=FormStartPosition.CenterScreen,
                FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,TopMost=true,AutoScaleMode=AutoScaleMode.Dpi}){
                int lang=Locale.Resolve(settings.language,System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);
                var heading=new Label{Text="Stella Cursor   v"+Support.Current+"  →  v"+info.version+"    ·    "+(info.size/1048576.0).ToString("0.0")+" MiB"};
                heading.SetBounds(16,16,455,24);
                var notes=new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,Text=(lang==1?info.ko:lang==3?info.ja:info.en)??info.en};
                notes.SetBounds(16,43,456,115);
                var state=new Label{Text=T("설치를 완료하면 커서가 다시 시작됩니다.")};
                state.SetBounds(16,170,456,25);
                var bar=new ProgressBar();bar.SetBounds(16,198,456,12);
                var skip=new Button{Text=T("이번 버전 건너뛰기")};skip.SetBounds(16,230,164,36);
                var later=new Button{Text=T("나중에")};later.SetBounds(192,230,120,36);
                var install=new Button{Text=T("지금 업데이트")};install.SetBounds(324,230,148,36);
                box.Controls.AddRange(new Control[]{heading,notes,state,bar,skip,later,install});
                box.CancelButton=later;later.DialogResult=DialogResult.None;
                later.Click+=delegate{box.Close();};
                BackgroundWorker job=null;
                skip.Click+=delegate{
                    settings.skippedUpdate=info.version;
                    try{settings.Save();}catch(Exception){MessageBox.Show(T("설정을 저장하지 못했습니다. 디스크 여유 공간과 폴더 권한을 확인해 주세요."));}
                    box.Close();
                };
                box.FormClosing+=delegate(object s,FormClosingEventArgs e){
                    if(job!=null){job.CancelAsync();e.Cancel=true;later.Enabled=false;}
                };
                install.Click+=delegate{
                    var handoff=new UpdateHandoff();
                    string language=Locale.Normalize(settings.language);
                    install.Enabled=skip.Enabled=false;later.Text=T("취소");
                    state.Text=T("다운로드 중");
                    job=new BackgroundWorker{WorkerReportsProgress=true,WorkerSupportsCancellation=true};
                    job.DoWork+=delegate(object s,DoWorkEventArgs e){
                        Directory.CreateDirectory(Update.DirectoryName);
                        Update.Clean();
                        using(var response=Get(info.Url,true))
                        using(var src=response.GetResponseStream())
                        using(var dst=new FileStream(Update.Setup,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
                            if(response.ContentLength>0&&response.ContentLength!=info.size)throw new InvalidDataException();
                            int n,last=-1;byte[] buf=new byte[131072];
                            while((n=src.Read(buf,0,buf.Length))>0){
                                if(job.CancellationPending){e.Cancel=true;return;}
                                if(dst.Position+n>info.size)throw new InvalidDataException();
                                dst.Write(buf,0,n);
                                int percent=(int)(100*dst.Position/info.size);
                                if(last!=percent){last=percent;job.ReportProgress(percent);}
                            }
                            dst.Position=0;info.CheckPackage(dst);
                        }
                        Update.Verify(manifest,Support.Parse(Support.Current),Update.Key);
                        File.WriteAllText(Update.Manifest,manifest);
                        if(job.CancellationPending){e.Cancel=true;return;}
                        e.Result=Update.WithHelper(Helper,delegate{
                            return handoff.Wait(delegate(string token){
                                using(var parent=Process.GetCurrentProcess())
                                    return Process.Start(new ProcessStartInfo(Helper,parent.Id+" "+language+" "+token){
                                        UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(Helper)});
                            },()=>job.CancellationPending,8000);
                        });
                    };
                    job.ProgressChanged+=delegate(object s,ProgressChangedEventArgs e){
                        bar.Value=e.ProgressPercentage;
                        state.Text=bar.Value==100?T("파일 확인 중"):T("다운로드 중")+"  "+bar.Value+"%";
                    };
                    job.RunWorkerCompleted+=delegate(object s,RunWorkerCompletedEventArgs e){
                        job.Dispose();job=null;
                        bool cancelled=e.Cancelled||!later.Enabled;
                        using(handoff){
                            if(!cancelled&&e.Error==null&&(bool)e.Result&&handoff.Commit()){
                                box.DialogResult=DialogResult.OK;
                                return;
                            }
                        }
                        Update.Clean();box.Close();
                        if(cancelled)return;
                        if(e.Error==null)Manual(true);
                        else MessageBox.Show(T("업데이트를 완료하지 못했습니다. 기존 버전을 유지합니다."),Title);
                    };
                    job.RunWorkerAsync();
                };
                if(box.ShowDialog()==DialogResult.OK)owner.Close();
            }
        }
    }
}
