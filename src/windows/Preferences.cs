// SPDX-FileCopyrightText: 2026 hpopeky
// SPDX-License-Identifier: MIT
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace StellaCursor {
    internal sealed class Preferences : Form {
        readonly SpriteBank sprites;
        readonly Settings cfg;
        readonly TabControl tabs=new TabControl();
        readonly Panel view=new Panel();
        readonly ComboBox shape,mode,preset,color;
        readonly NumericUpDown size,tip,dot;
        readonly CheckBox all,obs;
        readonly System.Collections.Generic.List<Action> changes=new System.Collections.Generic.List<Action>();
        ClickPoint point;
        int row;
        static string T(string text){return Locale.T(text);}
        internal bool BroadcastEnabled {get{return obs.Checked;}}
        internal Preferences(SpriteBank bank,Settings settings,bool running,Laser laser=null){
            sprites=bank;cfg=settings;point=cfg.PointFor(bank.Model.id);
            Text="Stella Cursor  ·  "+T("설정");
            Font=SystemFonts.MessageBoxFont;StartPosition=FormStartPosition.CenterScreen;
            FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=MinimizeBox=false;
            AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
            ClientSize=new Size(724,462);
            BackColor=Color.White;TopMost=true;
            var label=new Label{Text=T(bank.Model.name),TextAlign=ContentAlignment.MiddleCenter};
            label.SetBounds(16,12,272,30);
            view.SetBounds(16,48,272,350);
            view.BackColor=Color.FromArgb(244,246,252);
            tabs.Multiline=true;tabs.SetBounds(304,16,404,382);
            Controls.AddRange(new Control[]{label,view,tabs});
            var tab=Page("포인터");
            mode=Choice(tab,"포인터 모드",cfg.pointerMode,"하이브리드 레이저","Windows 포인터","일체형");
            preset=Choice(tab,"클릭 기준점",point.mode,"왼발","양발 중앙","좌측 상단","사용자 지정…");
            var adjust=new Button{Text=T("기준점 조정…")};
            adjust.SetBounds(172,row,204,28);tab.Controls.Add(adjust);row+=34;
            all=Toggle(tab,"모든 캐릭터에 적용",false,null);
            shape=Choice(tab,"표식 모양",cfg.tipMarker?(cfg.arrowTip?1:0):2,"삼각형","화살표","표식 숨기기");
            tip=Number(tab,"표식 크기","DIP",cfg.tipSize,4,16,null);
            dot=Number(tab,"레이저 크기","DIP",cfg.dotSize,5,7,null);
            color=Choice(tab,"레이저 색상",cfg.dotColor,"로즈 핑크","하늘색","보라색","민트");
            tab=Page("크기와 동작");
            size=Number(tab,"캐릭터 크기","%",cfg.sizePercent,35,150,v=>cfg.sizePercent=v);
            Number(tab,"불투명도","%",cfg.opacityPercent,30,100,v=>cfg.opacityPercent=v);
            Toggle(tab,"저사양 모드",cfg.lowMemory,v=>Atlas.LowMemory=cfg.lowMemory=v);
            Toggle(tab,"모니터 DPI 자동 크기 보정",cfg.autoDpi,v=>cfg.autoDpi=v);
            Toggle(tab,"대기 중 팬캐릭터 방문",cfg.fanVisits,v=>cfg.fanVisits=v);
            Toggle(tab,"생활 동작",cfg.life,v=>cfg.life=v);
            Toggle(tab,"생활·흔들기 동작 줄이기",cfg.reduceMotion,v=>cfg.reduceMotion=v);
            Toggle(tab,"클릭 강조선",cfg.clickLines,v=>cfg.clickLines=v);
            Toggle(tab,"충돌 강조선",cfg.impactLines,v=>cfg.impactLines=v);
            tab=Page("음성과 효과음");
            Toggle(tab,"음성 사용",cfg.voice,v=>cfg.voice=v);
            Number(tab,"음성 크기","%",cfg.voiceVolume,0,100,v=>cfg.voiceVolume=v);
            Number(tab,"효과음 크기","%",cfg.fxVolume,0,100,v=>cfg.fxVolume=v);
            Toggle(tab,"클릭 효과음",cfg.clickFx,v=>cfg.clickFx=v);
            Toggle(tab,"흔들기 효과음",cfg.shakeFx,v=>cfg.shakeFx=v);
            tab=Page("OBS");
            obs=Toggle(tab,"브라우저 소스 사용",running,null);
            var note=new Label{Text=T("적용 후 트레이 → OBS → 주소 복사를 선택하세요. OBS 브라우저 소스에 붙여 넣고 주 화면과 같은 비율로 맞춰주세요. 주소는 켤 때마다 바뀌며 외부에 공유하지 마세요.")};note.SetBounds(18,64,350,190);tab.Controls.Add(note);
            var project=new LinkLabel{Text=Support.Notice("credit")+"  ·  "+Support.Notice("title"),AutoSize=true,TabStop=true};
            project.Location=new Point(16,422);
            project.LinkClicked+=delegate{Support.Project(0);};
            Controls.Add(project);
            tab=Page("업데이트");
            Toggle(tab,"시작할 때 업데이트 확인",cfg.checkAtLaunch,v=>cfg.checkAtLaunch=v);
            var help=new Label{Text=T("설치 전에 변경 내역을 확인하고 직접 승인합니다. 건너뛴 버전도 트레이의 업데이트 확인에서 다시 볼 수 있습니다.")};
            help.SetBounds(18,64,350,190);tab.Controls.Add(help);
            if(laser!=null){
                tab=Page("커서 진단");
                var explanation=new Label{Text=T("설정 창에서는 Windows 커서를 사용합니다. 아래 내용은 적용된 설정과 마지막 검사 결과입니다.")};
                explanation.SetBounds(16,12,360,52);
                var report=new TextBox{ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,Text=laser.Report(cfg)};
                report.SetBounds(16,68,360,154);
                var copy=new Button{Text=T("진단 복사")};
                var reset=new Button{Text=T("커서 복구")};
                copy.SetBounds(16,232,174,32);reset.SetBounds(202,232,174,32);
                var result=new Label();result.SetBounds(16,272,360,48);
                copy.Click+=delegate{
                    try{Clipboard.SetText(report.Text);result.Text=T("복사했습니다.");}
                    catch(System.Runtime.InteropServices.ExternalException){report.Focus();report.SelectAll();result.Text=T("Ctrl+C로 복사하세요.");}
                };
                reset.Click+=delegate{
                    laser.Reset();report.Text=laser.Report(cfg);
                    result.Text=T("설정 창을 닫으면 커서를 다시 적용합니다.");
                };
                tab.Controls.AddRange(new Control[]{explanation,report,copy,reset,result});
            }
            var ok=new Button{Text=T("적용"),DialogResult=DialogResult.OK};
            var cancel=new Button{Text=T("취소"),DialogResult=DialogResult.Cancel};
            ok.SetBounds(484,414,108,32);cancel.SetBounds(600,414,108,32);
            AcceptButton=ok;CancelButton=cancel;Controls.AddRange(new Control[]{ok,cancel});
            adjust.Click+=delegate{Adjust();};
            preset.SelectionChangeCommitted+=delegate{
                if(preset.SelectedIndex==3)Adjust();
                else point=new ClickPoint(preset.SelectedIndex);
                view.Invalidate();
            };
            mode.SelectedIndexChanged+=delegate{RefreshShape();};
            shape.SelectedIndexChanged+=delegate{RefreshShape();};
            view.Paint+=Draw;
            RefreshShape();
        }
        void RefreshShape(){
            shape.Enabled=mode.SelectedIndex!=1;
            tip.Enabled=shape.Enabled&&shape.SelectedIndex!=2;
            view.Invalidate();
        }
        void Adjust(){
            using(var dialog=new PointEditor(sprites,point)){
                if(dialog.ShowDialog(this)==DialogResult.OK){point=dialog.Value;all.Checked=dialog.All;}
            }
            preset.SelectedIndex=point.mode;view.Invalidate();
        }
        TabPage Page(string name){
            var page=new TabPage(T(name)){UseVisualStyleBackColor=true,AutoScroll=true};
            tabs.TabPages.Add(page);row=12;return page;
        }
        void Field(Control page,string name,Control control){
            var label=new Label{Text=T(name),TextAlign=ContentAlignment.MiddleLeft};
            label.SetBounds(16,row,152,28);control.SetBounds(172,row,204,28);
            page.Controls.AddRange(new Control[]{label,control});row+=37;
        }
        ComboBox Choice(Control page,string name,int index,params string[] vals){
            var c=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
            foreach(string v in vals)c.Items.Add(T(v));
            c.SelectedIndex=index;c.SelectedIndexChanged+=delegate{view.Invalidate();};Field(page,name,c);return c;
        }
        CheckBox Toggle(Control page,string name,bool value,Action<bool> change){
            var c=new CheckBox{Text=T(name),Checked=value};
            c.SetBounds(16,row,360,28);row+=34;page.Controls.Add(c);
            if(change!=null)changes.Add(delegate{change(c.Checked);});return c;
        }
        NumericUpDown Number(Control page,string name,string unit,int value,int min,int max,Action<int> change){
            var c=new NumericUpDown{Minimum=min,Maximum=max,Value=value};
            var units=new Label{Text=unit,AutoSize=true};units.SetBounds(304,row+4,68,24);page.Controls.Add(units);
            Field(page,name,c);c.Width=120;c.ValueChanged+=delegate{view.Invalidate();};
            if(change!=null)changes.Add(delegate{change((int)c.Value);});return c;
        }
        void Draw(object sender,PaintEventArgs e){
            Graphics g=e.Graphics;float u=view.ClientSize.Width/272f;
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            double scale=(double)size.Value/100*u;
            int x=view.Width/2,y=(int)((118+54*(double)size.Value/100)*u);
            sprites.Preview(g,x,y,scale);
            var shift=point.Shift(scale);x-=shift.X;y-=shift.Y;
            g.DrawLine(Pens.SlateGray,x-12*u,y,x-3*u,y);
            g.DrawLine(Pens.SlateGray,x,y-12*u,x,y-3*u);
            if(!tip.Enabled)return;
            Point hot,dir=point.Direction;
            int pixels=Laser.TipPixels((int)tip.Value,u);
            using(var marker=Laser.TipImage(pixels,Laser.Colors[color.SelectedIndex],shape.SelectedIndex==1,dir,out hot)){
                g.DrawImageUnscaled(marker,x-hot.X,y-hot.Y);
                g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;
                int mx=(int)(136*u)+dir.X*pixels*2,my=(int)(264*u)+dir.Y*pixels*2;
                int sx=dir.X>0?1:-1,sy=dir.Y>0?1:-1;
                g.DrawLine(Pens.SlateGray,mx+sx*30*u,my,mx+sx*3*u,my);
                g.DrawLine(Pens.SlateGray,mx,my+sy*20*u,mx,my+sy*3*u);
                g.DrawImage(marker,new Rectangle(mx-hot.X*4-2,my-hot.Y*4-2,marker.Width*4,marker.Height*4),0,0,marker.Width,marker.Height,GraphicsUnit.Pixel);
                g.DrawString("4×",Font,Brushes.SlateGray,24*u,252*u);
            }
        }
        internal void Apply(){
            foreach(var change in changes)change();
            cfg.pointerMode=mode.SelectedIndex;cfg.tipMarker=shape.SelectedIndex!=2;
            cfg.arrowTip=shape.SelectedIndex==1;cfg.tipSize=(int)tip.Value;
            cfg.dotColor=color.SelectedIndex;cfg.dotSize=(int)dot.Value;
            if(all.Checked||point!=cfg.PointFor(sprites.Model.id))cfg.SetPoint(sprites.Model.id,point,all.Checked);
        }
    }
}
