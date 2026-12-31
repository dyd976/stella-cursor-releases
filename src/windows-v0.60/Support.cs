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
    internal static class Support {
        internal const string Site="https://hpopeky.pages.dev/stella-cursor/";
        internal const string Issues="https://github.com/dyd976/stella-cursor-releases/issues/new";
        internal const string Current="0.60";
        static bool checking;

        internal static void Open(string url){
            if(url!=Site && url!=Issues && url!=Site+"#privacy")return;
            try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
            catch(Exception){MessageBox.Show(Locale.T("브라우저에서 열어 주세요.")+"\n"+url,"Stella Cursor");}
        }
        internal static Version Parse(string raw){
            if(raw==null||raw.Length>40)return null;
            string v=raw.Trim();
            if(!System.Text.RegularExpressions.Regex.IsMatch(v,@"^[0-9]{1,4}\.[0-9]{1,4}(\.[0-9]{1,4})?$"))return null;
            Version parsed=new Version(v);
            return new Version(parsed.Major,parsed.Minor,Math.Max(0,parsed.Build));
        }
        static Version Fetch(){
            // The framework compiler targets legacy TLS defaults without an app.config.
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            var request=(HttpWebRequest)WebRequest.Create(Site+"version.txt");
            request.AllowAutoRedirect=false;
            request.Timeout=request.ReadWriteTimeout=10000;
            request.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            using(var response=(HttpWebResponse)request.GetResponse()){
                if(response.StatusCode!=HttpStatusCode.OK||response.ContentLength>40)return null;
                using(var reader=new StreamReader(response.GetResponseStream())){
                    char[] buf=new char[41];
                    return Parse(new string(buf,0,reader.ReadBlock(buf,0,buf.Length)));
                }
            }
        }
        internal static void Check(Form owner){
            if(checking)return;
            checking=true;
            var worker=new BackgroundWorker();
            worker.DoWork+=delegate(object sender,DoWorkEventArgs e){e.Result=Fetch();};
            worker.RunWorkerCompleted+=delegate(object sender,RunWorkerCompletedEventArgs e){
                worker.Dispose();checking=false;
                if(owner.IsDisposed||owner.Disposing)return;
                string title=Locale.T("업데이트 확인");
                var v=e.Error==null?e.Result as Version:null;
                if(v==null){MessageBox.Show(Locale.T("업데이트를 확인할 수 없습니다. 연결을 확인하고 다시 시도해 주세요."),title);return;}
                if(v<=Parse(Current)){MessageBox.Show(Locale.T("최신 버전입니다.")+" (v"+Current+")",title);return;}
                if(MessageBox.Show("v"+Current+" → v"+v.ToString(v.Build==0?2:3)+"\n\n"+Locale.T("새 버전이 있습니다. 다운로드 페이지를 열까요?"),title,MessageBoxButtons.YesNo,MessageBoxIcon.Information)==DialogResult.Yes)Open(Site);
            };
            worker.RunWorkerAsync();
        }
        internal static void Guide(bool about){
            using(var appIcon=Icon.ExtractAssociatedIcon(Application.ExecutablePath))
            using(var dialog=new Form{Text=Edition.Title+" · "+Locale.T(about?"프로그램 정보":"사용 방법"),
                StartPosition=FormStartPosition.CenterScreen,AutoScaleMode=AutoScaleMode.Dpi,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,
                FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,Icon=appIcon,
                BackColor=Color.FromArgb(255,249,251),ForeColor=Color.FromArgb(57,36,56)})
            using(var titleFont=new Font(SystemFonts.MessageBoxFont.FontFamily,16,FontStyle.Bold))
            using(var bodyFont=new Font(SystemFonts.MessageBoxFont.FontFamily,10))
            using(var image=appIcon.ToBitmap()){
                var box=new FlowLayoutPanel{FlowDirection=FlowDirection.TopDown,AutoSize=true,WrapContents=false,Padding=new Padding(20)};
                dialog.Controls.Add(box);
                box.Controls.Add(new PictureBox{Image=image,SizeMode=PictureBoxSizeMode.Zoom,Size=new Size(42,42)});
                box.Controls.Add(new Label{Text=Edition.Title+"  v"+Current,Font=titleFont,AutoSize=true,Margin=new Padding(0,8,0,12)});
                string[] lines=about?new[]{"Hpopeky",Locale.T("비공식 팬 프로젝트 · 캐릭터 권리는 각 권리자에게 있습니다"),Locale.T("업데이트 확인을 선택할 때만 프로젝트 사이트에서 버전 번호를 조회합니다. 입력 내용은 전송하지 않습니다.")}:
                    new[]{Locale.T("작업 표시줄 알림 영역에서 별과 포인터 아이콘을 우클릭하세요. 숨겨져 있다면 ∧를 눌러 보세요."),
                    Locale.T("멤버와 소리, 크기, 로그인 시 자동 실행을 설정하거나 일시 정지하고 종료할 수 있어요."),
                    Locale.T("휠을 굴리거나 좌우로 살살 흔들어 보세요. 잠시 멈추면 팬캐릭터가 찾아와요.")};
                foreach(string line in lines)box.Controls.Add(new Label{Text=line,Font=bodyFont,AutoSize=true,MaximumSize=new Size(400,0),Margin=new Padding(0,0,0,12)});
                var ok=new Button{Text=Locale.T(about?"확인":"시작하기"),DialogResult=DialogResult.OK,AutoSize=true,Padding=new Padding(12,4,12,4),BackColor=Color.FromArgb(255,214,231),FlatStyle=FlatStyle.Flat};
                box.Controls.Add(ok);dialog.AcceptButton=ok;dialog.CancelButton=ok;
                dialog.ShowDialog();
            }
        }
    }
}
