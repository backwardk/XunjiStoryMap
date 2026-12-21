using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using System.Collections.Generic;

namespace Xunji.Setup
{
    // 仅在窗口绘制时使用矢量山景，无游戏资源、外部字体或后台定时器。
    static class Landscape
    {
        public static readonly Color Paper=Color.FromArgb(251,249,243),Black=Color.FromArgb(42,44,37),
            Cinnabar=Color.FromArgb(151,50,35),Green=Color.FromArgb(50,96,79),Bronze=Color.FromArgb(123,95,58);
        static float Mix(float x,float a,float b){return a+(b-a)*x;}
        static void Ridge(Graphics g,Random r,Color color,int baseY,params int[] points){
            var path=new List<PointF>();float y=0;
            for(int k=0;k<points.Length-2;k+=2){
                for(int x=points[k];x<points[k+2];x++){
                    y=y*.88f+(float)(r.NextDouble()-.5)*2.3f;
                    float v=Mix((x-points[k])*1f/(points[k+2]-points[k]),points[k+1],points[k+3]);
                    path.Add(new PointF(x,v+y));
                }
            }
            path.Add(new PointF(730,baseY));path.Add(new PointF(points[0],baseY));
            using(var wash=new LinearGradientBrush(new Point(0,35),new Point(0,baseY),color,Color.FromArgb(14,color))){
                wash.WrapMode=WrapMode.TileFlipXY;g.FillPolygon(wash,path.ToArray());
            }
            using(var brush=new SolidBrush(Color.FromArgb(color.A/7,color))){
                for(int i=3;i<path.Count-4;i+=r.Next(2,7)){
                    PointF p=path[i];float d=r.Next(3,21);
                    g.FillPolygon(brush,new[]{p,new PointF(p.X-3,p.Y+6),new PointF(p.X-d*.7f,p.Y+d),new PointF(p.X+1,p.Y+4)});
                }
            }
        }
        static void Pine(Graphics g,Random r,float x,float y,float h,Color c){
            using(var pen=new Pen(c,Math.Max(h*.023f,.65f)))using(var b=new SolidBrush(c)){
                g.DrawLine(pen,x,y,x+h*.06f,y-h);
                for(int i=0;i<10;i++){
                    float dx=h*(.12f+(float)r.NextDouble()*.13f)*(1-i*.075f)*(i%2==0?1:-1);
                    float py=y-h*(.36f+i*.061f), px=x+.04f*h;
                    g.DrawLine(pen,px,py,px+dx,py-h*.06f);
                    for(int j=0;j<7;j++){
                        float u=px+dx*(.5f+.1f*j);
                        float v=py-h*(.067f+(float)r.NextDouble()*.04f);
                        g.FillEllipse(b,u-h*.065f,v,h*.14f,h*.047f);
                    }
                }
            }
        }
        public static Font Script(float size){
            foreach(var family in new[]{"KaiTi","楷体","STKaiti","SimSun"}){
                var font=new Font(family,size,FontStyle.Bold,GraphicsUnit.Pixel);
                if(!font.Name.Equals("Microsoft Sans Serif",StringComparison.OrdinalIgnoreCase))return font;
                font.Dispose();
            }
            return new Font(FontFamily.GenericSerif,size,FontStyle.Bold,GraphicsUnit.Pixel);
        }
        public static void Paint(Graphics g){
            var r=new Random(278);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            using(var bg=new LinearGradientBrush(new Rectangle(0,0,729,134),Color.FromArgb(247,242,228),Color.FromArgb(239,234,216),90f))
                g.FillRectangle(bg,0,0,729,133);
            using(var sun=new SolidBrush(Color.FromArgb(207,106,76)))g.FillEllipse(sun,530,23,46,46);
            Ridge(g,r,Color.FromArgb(96,126,144,131),108, 219,107,303,76,338,79,400,48,429,61,493,43,558,79,640,37,681,43,731,15);
            Ridge(g,r,Color.FromArgb(137,91,114,106),116, 278,109,365,85,412,84,459,63,500,77,522,80,612,49,660,62,732,27);
            Ridge(g,r,Color.FromArgb(177,68,94,87),118, 300,117,361,87,411,95,458,107,524,92,568,86,614,65,634,69,693,36,732,31);
            using(var p=new Pen(Color.FromArgb(56,103,118,101),.7f)){
                for(int i=0;i<95;i++){
                    int x=r.Next(260,729),y=r.Next(111,132);g.DrawLine(p,x,y,x+r.Next(6,62),y);
                }
            }
            using(var b=new SolidBrush(Color.FromArgb(58,75,65))){
                g.FillPolygon(b,new[]{new Point(566,119),new Point(596,114),new Point(624,111),new Point(662,95),new Point(693,91),new Point(730,68),new Point(730,123)});
                for(int i=0;i<38;i++){
                    int x=r.Next(591,729);float y=118-(x-590)*.27f;
                    Pine(g,r,x,y,(x-572)*r.Next(7,24)*.013f,Color.FromArgb(150,52,76,64));
                }
                Pine(g,r,667,96,56,Color.FromArgb(46,62,55));Pine(g,r,700,89,78,Color.FromArgb(37,56,49));
                Pine(g,r,651,101,37,Color.FromArgb(54,71,58));
            }
            using(var pen=new Pen(Color.FromArgb(70,75,64),1.2f)){
                foreach(var p in new[]{new Point(454,39),new Point(470,30),new Point(488,33),new Point(479,43)}){
                    g.DrawBezier(pen,p.X-6,p.Y-2,p.X-2,p.Y-2,p.X-1,p.Y,p.X,p.Y+1);
                    g.DrawBezier(pen,p.X,p.Y+1,p.X+2,p.Y-2,p.X+3,p.Y-3,p.X+6,p.Y-4);
                }
                g.DrawLine(pen,450,119,486,119);g.DrawLine(pen,449,118,453,120);g.DrawLine(pen,485,119,488,117);
                g.DrawArc(pen,456,113,14,10,180,180);g.DrawLine(pen,476,118,477,111);
                g.DrawLine(pen,473,112,484,122);g.FillEllipse(Brushes.DimGray,475.5f,108,3,3);
            }
            using(var font=Script(43))using(var ink=new SolidBrush(Black))using(var seal=new SolidBrush(Cinnabar))
            using(var small=Script(13))using(var label=new Font("Microsoft YaHei UI",13,FontStyle.Regular,GraphicsUnit.Pixel))
            using(var accent=new SolidBrush(Color.FromArgb(97,83,63))){
                for(int i=0;i<4;i++)g.DrawString("寻迹江湖"[i].ToString(),font,ink,26+i*46,27);
                g.FillRectangle(seal,224,36,20,34);
                g.DrawString("唐",small,Brushes.White,225,38);g.DrawString("门",small,Brushes.White,225,52);
                g.DrawString("活侠传模组    /    安装管理     "+Engine.DisplayVersion,label,accent,33,85);
            }
            using(var line=new Pen(Color.FromArgb(154,134,96)))g.DrawLine(line,0,132,728,132);
        }
    }

    sealed class PaperButton:Button
    {
        public bool Primary,Quiet;
        bool over,down;
        public PaperButton(){
            SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);
            Cursor=Cursors.Hand;FlatStyle=FlatStyle.Flat;UseMnemonic=false;
        }
        protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);over=true;Invalidate();}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);over=down=false;Invalidate();}
        protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);down=true;Invalidate();}
        protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);down=false;Invalidate();}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            bool hot=Enabled&&(over||Focused);
            var outline=hot?Landscape.Cinnabar:Color.FromArgb(178,159,127);
            var face=Primary&&Enabled?(down?Color.FromArgb(112,38,26):hot?Color.FromArgb(174,64,42):Landscape.Cinnabar):
                Quiet&&!hot?BackColor:hot?Color.FromArgb(246,235,211):Color.FromArgb(248,244,233);
            var fg=!Enabled?Color.FromArgb(123,117,102):Primary?Color.White:hot?Landscape.Cinnabar:ForeColor;
            using(var b=new SolidBrush(face))using(var pen=new Pen(outline))using(var text=new SolidBrush(fg))
            using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}){
                g.FillRectangle(b,ClientRectangle);
                if(!Quiet && (!Primary||!Enabled))g.DrawRectangle(pen,0,0,Width-1,Height-1);
                if(Primary&&Enabled)using(var gold=new Pen(Color.FromArgb(210,188,147)))
                    g.DrawRectangle(gold,3,3,Width-7,Height-7);
                g.DrawString(Text,Font,text,new RectangleF(0,down?1:0,Width,Height),fmt);
                if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,new Rectangle(5,5,Width-10,Height-10),fg,face);
            }
        }
    }
}
