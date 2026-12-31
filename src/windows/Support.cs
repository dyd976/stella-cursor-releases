// SPDX-FileCopyrightText: 2026 hpopeky
// SPDX-License-Identifier: MIT
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Windows.Forms;

namespace StellaCursor {
    internal static class Support {
        internal const string Site="https://hpopeky.pages.dev/stella-cursor/";
        internal const string Issues="https://github.com/dyd976/stella-cursor-releases/issues/new";
        internal const string Current="0.75";

        internal const string Guidelines="https://stellive.me/guideline";
        internal const string Channel="https://www.youtube.com/@stellive_official/videos";
        static readonly System.Collections.Generic.Dictionary<string,System.Collections.Generic.Dictionary<string,string>> notices=ReadNotices();
        static System.Collections.Generic.Dictionary<string,System.Collections.Generic.Dictionary<string,string>> ReadNotices(){
            using(var reader=new StreamReader(typeof(Support).Assembly.GetManifestResourceStream("Stella.Notices")))
                return new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string,System.Collections.Generic.Dictionary<string,string>>>(reader.ReadToEnd());
        }
        internal static string Notice(string key){return notices[Locale.Code][key];}
        static Control NoticeText(string key){
            var body=new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,WordWrap=true,
                BorderStyle=BorderStyle.None,BackColor=Color.White,Dock=DockStyle.Fill,
                Text=Notice(key).Replace("\n",Environment.NewLine)};
            body.Select(0,0);
            return body;
        }
        internal static Form ProjectWindow(int index){
            var dialog=new Form{Text=Edition.Title+"  ·  "+Notice("title"),StartPosition=FormStartPosition.CenterScreen,
                AutoScaleDimensions=new SizeF(96,96),AutoScaleMode=AutoScaleMode.Dpi,Font=SystemFonts.MessageBoxFont,
                ClientSize=new Size(564,440),MinimumSize=new Size(470,410),BackColor=Color.White,MaximizeBox=false,TopMost=true};
            var tabs=new TabControl{Dock=DockStyle.Fill};
            var foot=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=48,FlowDirection=FlowDirection.RightToLeft,Padding=new Padding(7)};
            var close=new Button{Text=Notice("close"),DialogResult=DialogResult.Cancel,AutoSize=true};
            foot.Controls.Add(close);dialog.CancelButton=close;
            dialog.Controls.Add(tabs);dialog.Controls.Add(foot);
            foreach(string name in new[]{"title","privacy","terms"}){
                var page=new TabPage(Notice(name)){BackColor=Color.White,AutoScroll=true,Padding=new Padding(16)};
                tabs.TabPages.Add(page);
                if(name!="title"){
                    page.Controls.Add(NoticeText(name=="privacy"?"policy":"agreement"));continue;
                }
                var flow=new FlowLayoutPanel{FlowDirection=FlowDirection.TopDown,WrapContents=false,Dock=DockStyle.Fill,AutoScroll=true};
                page.Controls.Add(flow);
                string[] keys={"credit","summary","rights","guide","videos","warning","contact"};
                foreach(string key in keys){
                    string url=key=="guide"?Guidelines:key=="videos"?Channel:key=="contact"?Issues:null;
                    Label lbl;
                    if(url==null)lbl=new Label();
                    else{
                        var link=new LinkLabel{TabStop=true};
                        link.LinkClicked+=delegate{Open(url);};
                        lbl=link;
                    }
                    lbl.Text=Notice(key);lbl.AutoSize=true;lbl.UseMnemonic=false;
                    lbl.MaximumSize=new Size(470,0);lbl.Margin=new Padding(2,3,2,10);
                    flow.Controls.Add(lbl);
                }
                flow.Resize+=delegate{foreach(Control item in flow.Controls)item.MaximumSize=new Size(Math.Max(180,flow.ClientSize.Width-25),0);};
            }
            tabs.SelectedIndex=index;
            return dialog;
        }
        internal static void Project(int index){
            using(var dialog=ProjectWindow(index))dialog.ShowDialog();
        }
        internal static void Open(string url){
            if(url!=Site && url!=Issues && url!=Guidelines && url!=Channel)return;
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
        internal static Version Fetch(){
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
                string[] lines=about?new[]{Notice("credit"),Notice("summary"),Notice("rights"),Locale.T("시작할 때 업데이트를 확인합니다. 설정에서 끌 수 있으며 설치 전에 동의를 받습니다.")}:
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
