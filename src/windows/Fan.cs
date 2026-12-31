// SPDX-FileCopyrightText: 2026 hpopeky
// SPDX-License-Identifier: MIT
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;

namespace StellaCursor {
    // One sheet per companion, shared by the interactive window and the idle layer.
    internal sealed class Fan {
        readonly Atlas atlas;
        public Fan(Atlas sheet){atlas=sheet;}
        public void Draw(Graphics g,int pose,float x,float y,float size,float angle=0){
            Cel f=atlas.Info.rows[pose/4][pose%4];
            float scale=size/Math.Max(f.w,f.h);
            var state=g.Save();
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            g.TranslateTransform(x,y);
            if(angle!=0)g.RotateTransform(angle);

            g.DrawImage(atlas.Picture,new RectangleF(-f.w*scale/2,-f.h*scale/2,f.w*scale,f.h*scale),
                        new Rectangle(f.x,f.y,f.w,f.h),GraphicsUnit.Pixel);
            g.Restore(state);
        }
        internal static bool Visiting(Motion m,Settings cfg){
            if(!cfg.fanVisits||!cfg.life||cfg.reduceMotion||m.ToyOut||m.Idle<5||m.Held||m.Drag!=DragKind.None)return false;
            switch(m.State){
                case Act.Idle:case Act.Sit:case Act.Curious:case Act.Yarn:case Act.Nod:
                case Act.Sleep:case Act.Yawn:case Act.Stretch:return true;
                default:return false;
            }
        }
        static double Ease(double t){
            t=Motion.Clamp(t,0,1);return t*t*(3-2*t);
        }
        // Each paired frame already includes both characters. Never overlay extra paws.
        public static int Hug(double t){
            return t<.18?0:t<.38?1:t<.77?2:t<.94?3:0;
        }
        public static int BondFrame(double t){
            if(t>=11&&t<12.5)return Hug((t-11)/1.5);
            if(t>=12.5&&t<16.5)return 4+(int)((t-12.5)*4)%4;
            if(t>=16.5&&t<18)return Hug((t-16.5)/1.5);
            if(t>=20&&t<21.5)return 4+(int)((t-20)*4/1.5)%4;
            if(t>=21.5&&t<23)return Hug((t-21.5)/1.5);
            return -1;
        }
        public void Visit(Graphics g,Motion m,double scale,int ax,int ay,int side){
            double t=m.Idle;
            if(BondFrame(t)>=0)return;
            var state=g.Save();
            g.TranslateTransform(ax,ay);
            g.ScaleTransform((float)scale,(float)scale);
            double enter=Ease((t-5)/.64);
            double near=Ease(t-10)*(1-Ease((t-23)/1.3));
            double hop=t<8?Math.Abs(Math.Sin((t-5)*5))*9*Ease((8-t)/.35):0;
            double play=t>=18&&t<20?Math.Sin((t-18)*Math.PI):0;
            float x=(float)(side*((1-near)*(62+22*(1-enter))+play*34-6*Ease((t-39.6)/1.1)));
            float y=(float)(-15-hop-near*(4+6*Math.Abs(play))+Ease((t-39.6)/1.1)*4);
            int pose=t<5.65?0:t<7?1:t<10?4:t<11?2:t<20?2:t<24?5:t<28?4:t<40?6:7;
            float size=(float)((39-5*near)*enter);
            if(size>1)Draw(g,pose,x,y,size,(float)(play*12+Math.Sin(t*2.5)*(t<28?4:1)));
            g.Restore(state);
        }
    }
}
