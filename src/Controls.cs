// SPDX-License-Identifier: MIT
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ClickRelay {
    static class Ui {
        public static readonly Color Ink=Color.FromArgb(31,38,60), Muted=Color.FromArgb(94,106,132),
            Accent=Color.FromArgb(83,73,223), Line=Color.FromArgb(219,224,237),
            Soft=Color.FromArgb(241,243,249), Tint=Color.FromArgb(237,237,255),
            Red=Color.FromArgb(207,56,71), Green=Color.FromArgb(0,130,99), Canvas=Color.FromArgb(245,246,251);
        static readonly float scale=Scale();
        static float Scale(){using(Graphics g=Graphics.FromHwnd(IntPtr.Zero)) return Math.Max(1f,g.DpiX/96f);}
        public static int U(float n){return (int)Math.Round(n*scale,MidpointRounding.AwayFromZero);}
        public static Rectangle R(float x,float y,float w,float h){return new Rectangle(U(x),U(y),U(w),U(h));}
        public static readonly Font Small=new Font("Microsoft YaHei UI",8.5F), Body=new Font("Microsoft YaHei UI",9F),
            Bold=new Font("Microsoft YaHei UI",9F,FontStyle.Bold), Title=new Font("Microsoft YaHei UI",10.25F,FontStyle.Bold),
            Key=new Font("Segoe UI",9.25F,FontStyle.Bold), Hotkey=new Font("Segoe UI",8.5F,FontStyle.Bold);
        public static void Text(Graphics g,string s,Font f,Color c,Rectangle r,bool center=false) {
            TextRenderer.DrawText(g,s,f,r,c,TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis |
                (center ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left));
        }
        public static void Round(Graphics g,Rectangle r,int radius,Color fill,Color line) {
            int d=radius*2; r.Width--;r.Height--;
            if(r.Width<d || r.Height<d) return;
            using(GraphicsPath p=new GraphicsPath()) {
                p.AddArc(r.Left,r.Top,d,d,180,90); p.AddArc(r.Right-d,r.Top,d,d,270,90);
                p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90); p.AddArc(r.Left,r.Bottom-d,d,d,90,90); p.CloseFigure();
                var old=g.SmoothingMode; g.SmoothingMode=SmoothingMode.AntiAlias;
                using(Brush b=new SolidBrush(fill))g.FillPath(b,p);
                if(line!=Color.Empty) using(Pen pen=new Pen(line,Math.Max(1,U(0.8f))))g.DrawPath(pen,p);
                g.SmoothingMode=old;
            }
        }
        public static void Mark(Graphics g,int x,int cy,bool on,bool partial) {
            var box=new Rectangle(x,cy-U(7),U(14),U(14));
            Round(g,box,U(3),on||partial?Accent:Color.White,on||partial?Accent:Color.FromArgb(153,164,188));
            if(on||partial) Symbol(g,partial?"minus":"check",x+U(7),cy,Color.White,13);
        }
        // Line icons on one 20-unit grid so command states have the same visual weight.
        public static void Symbol(Graphics g,string name,int x,int y,Color c,float size=17) {
            GraphicsState saved=g.Save();
            float k=U(size)/20f;g.TranslateTransform(x-10*k,y-10*k);g.ScaleTransform(k,k);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(Pen p=new Pen(c,1.8F)) using(Brush b=new SolidBrush(c)) {
                p.StartCap=p.EndCap=LineCap.Round; p.LineJoin=LineJoin.Round;
                switch(name) {
                    case "globe":
                        g.DrawEllipse(p,1.5f,1.5f,17,17);g.DrawEllipse(p,6,1.5f,8,17);
                        g.DrawLine(p,2,10,18,10);break;
                    case "play":g.FillPolygon(b,new[]{new Point(5,2),new Point(18,10),new Point(5,18)});break;
                    case "pause":g.FillRectangle(b,4,3,4,14);g.FillRectangle(b,12,3,4,14);break;
                    case "stop":g.FillRectangle(b,3,3,14,14);break;
                    case "plus":g.DrawLine(p,3,10,17,10);g.DrawLine(p,10,3,10,17);break;
                    case "minus":g.DrawLine(p,5,10,15,10);break;
                    case "check":p.Width=2.4F;g.DrawLines(p,new[]{new Point(4,10),new Point(8,14),new Point(16,6)});break;
                    case "save":
                        g.DrawPolygon(p,new[]{new Point(3,2),new Point(14,2),new Point(18,6),new Point(18,18),new Point(3,18)});
                        g.DrawRectangle(p,7,11,7,7);g.DrawLine(p,7,3,7,7);g.DrawLine(p,7,7,13,7);break;
                    case "pin":
                        g.DrawPolygon(p,new[]{new Point(10,2),new Point(18,10),new Point(15,10),new Point(11,14),
                            new Point(11,17),new Point(3,9),new Point(6,9),new Point(10,5)});
                        g.DrawLine(p,7,13,2,18);break;
                    case "copy":g.DrawRectangle(p,7,7,11,11);g.DrawLines(p,new[]{new Point(3,13),new Point(2,13),
                        new Point(2,2),new Point(13,2),new Point(13,3)}); break;
                    case "trash":
                        g.DrawLine(p,2,5,18,5);g.DrawLine(p,8,2,12,2);
                        g.DrawLines(p,new[]{new Point(4,5),new Point(5,18),new Point(15,18),new Point(16,5)});
                        g.DrawLine(p,8,9,8,14);g.DrawLine(p,12,9,12,14);break;
                    case "refresh":
                        g.DrawArc(p,2,2,16,16,10,313);
                        g.DrawLines(p,new[]{new Point(11,6),new Point(17,6),new Point(17,1)});break;
                    case "keyboard":
                        g.DrawRectangle(p,1,4,18,12);
                        for(int row=7;row<=10;row+=3) for(int col=4;col<=16;col+=4)
                            g.FillEllipse(b,col-1,row-1,2,2);
                        g.DrawLine(p,6,13,14,13);break;
                    case "scan":
                        g.DrawEllipse(p,3,3,14,14);g.FillEllipse(b,8,8,4,4);
                        g.DrawLine(p,1,10,5,10);g.DrawLine(p,15,10,19,10);g.DrawLine(p,10,1,10,5);g.DrawLine(p,10,15,10,19);break;
                    case "cancel":g.DrawLine(p,4,4,16,16);g.DrawLine(p,4,16,16,4);break;
                    case "help":g.DrawEllipse(p,1.5f,1.5f,17,17);g.DrawArc(p,7.4f,5,5.2f,5,-170,243);g.DrawLine(p,10,10,10,11);g.FillEllipse(b,8.8F,13,2.4F,2.4F);break;
                    case "mouse":
                        g.DrawArc(p,4,1,12,12,180,180);g.DrawArc(p,4,7,12,12,0,180);
                        g.DrawLine(p,4,7,4,13);g.DrawLine(p,16,7,16,13);g.DrawLine(p,10,5,10,8);break;
                    case "arrow":
                        g.DrawLine(p,3,10,17,10);g.DrawLines(p,new[]{new Point(12,5),new Point(17,10),new Point(12,15)});break;
                    case "dot":g.FillEllipse(b,5,5,10,10);break;
                }
            }
            g.Restore(saved);
        }
    }

    sealed class Surface:Panel {
        readonly int radius;
        readonly bool field;
        public Surface(bool input=false) {
            DoubleBuffered=true; BackColor=Color.White; radius=Ui.U(input?6:10);field=input;
        }
        protected override void OnPaint(PaintEventArgs e) {
            e.Graphics.Clear(Parent.BackColor);
            Ui.Round(e.Graphics,ClientRectangle,radius,BackColor,field&&ContainsFocus?Ui.Accent:Ui.Line);
            base.OnPaint(e);
        }
    }
    sealed class Command:Button {
        public string Symbol,Hotkey;
        public bool Primary,Soft,Alert;
        bool hot,down,active;
        public bool Active { get {return active;} set { if(active!=value){active=value;Invalidate();}}}
        public Command() {DoubleBuffered=true;Cursor=Cursors.Hand;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;UseVisualStyleBackColor=false;}
        protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hot=true;Invalidate();}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hot=down=false;Invalidate();}
        protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);down=true;Invalidate();}
        protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);down=false;Invalidate();}
        protected override void OnPaint(PaintEventArgs e) {
            Graphics g=e.Graphics;g.Clear(Parent.BackColor);
            Color tint=Alert?Ui.Red:Ui.Accent;
            Color fill=Primary ? (Active?Ui.Green:tint) : Active||Soft ? Ui.Tint:Color.White;
            Color ink=Primary?Color.White:Active||Soft?tint:Ui.Ink;
            Color line=Primary||Active||Soft?Color.Empty:Ui.Line;
            if(Enabled&&hot) {
                if(Primary) fill=ControlPaint.Dark(fill,down ? .25F : .08F);
                else {fill=Alert?Color.FromArgb(255,238,239):down?Color.FromArgb(219,219,255):Ui.Tint;line=ink=tint;}
            }
            if(!Enabled) {fill=Ui.Soft;ink=Color.FromArgb(154,163,182);line=Color.Empty;}
            Rectangle r=ClientRectangle;r.Inflate(-1,-1);
            Ui.Round(g,r,Ui.U(6),fill,Focused&&ShowFocusCues ? Ui.Ink:line);
            int cy=Height/2,iconSize=Ui.U(16),gap=Text==""?0:Ui.U(5);
            int tw=Text==""?0:TextRenderer.MeasureText(g,Text,Font,Size.Empty,TextFormatFlags.NoPadding|TextFormatFlags.SingleLine).Width;
            int kw=string.IsNullOrEmpty(Hotkey)?0:Ui.U(Hotkey=="F8"?26:32);
            int w=iconSize+gap+tw+(kw==0?0:kw+Ui.U(9)),x=(Width-w)/2;
            Color ic=Alert&&Enabled?Ui.Red:ink;
            Ui.Symbol(g,Symbol,x+iconSize/2,cy,ic,Symbol=="help"?18:16);
            x+=iconSize+gap;
            if(tw>0) Ui.Text(g,Text,Font,ink,new Rectangle(x,0,tw+2,Height));
            if(kw>0) {
                Color bg=Primary ? ControlPaint.Light(fill,.21f) : Ui.Soft;
                Rectangle cap=new Rectangle(x+tw+Ui.U(9),cy-Ui.U(10),kw,Ui.U(20));
                Ui.Round(g,cap,Ui.U(4),bg,Color.Empty);
                Ui.Text(g,Hotkey,Ui.Hotkey,Primary?Color.White:Ui.Muted,cap,true);
            }
        }
    }
    sealed class Slide:CheckBox {
        public Slide(){DoubleBuffered=true;Cursor=Cursors.Hand;}
        protected override void OnPaint(PaintEventArgs e) {
            Graphics g=e.Graphics; g.Clear(Parent.BackColor);
            int y=Height/2,w=Ui.U(30),h=Ui.U(17);
            Ui.Round(g,new Rectangle(1,y-h/2,w,h),Ui.U(7),!Enabled?Ui.Line:Checked?Ui.Accent:Color.FromArgb(159,170,189),Color.Empty);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.FillEllipse(Brushes.White,1+(Checked?w-h:0)+Ui.U(2),y-h/2+Ui.U(2),h-Ui.U(4),h-Ui.U(4));
            Ui.Text(g,Text,Font,Enabled?Ui.Ink:Ui.Muted,new Rectangle(w+Ui.U(8),0,Width-w-Ui.U(8),Height));
            if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,ClientRectangle);
        }
    }
    sealed class ModeChoice:RadioButton {
        public ModeChoice(){DoubleBuffered=true;Cursor=Cursors.Hand;Appearance=Appearance.Button;FlatStyle=FlatStyle.Flat;}
        protected override void OnPaint(PaintEventArgs e) {
            Graphics g=e.Graphics; g.Clear(Parent.BackColor);
            Rectangle box=ClientRectangle;box.Inflate(-1,-1);
            if(Checked) Ui.Round(g,box,Ui.U(5),Color.White,Ui.Line);
            Ui.Text(g,Text,Checked?Ui.Bold:Ui.Body,Enabled&&Checked?Ui.Accent:Ui.Muted,ClientRectangle,true);
            if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,box);
        }
    }
    sealed class CountBox:NumericUpDown {
        public void Relabel(){ UpdateEditText(); }
        protected override void UpdateEditText(){
            if(!UserEdit&&Value==0&&!ContainsFocus){ChangingText=true;Text=L.Unlimited;return;}
            base.UpdateEditText();
        }
        protected override void OnEnter(EventArgs e) {
            base.OnEnter(e);if(Text==L.Unlimited){ChangingText=true;Text="0";Select(0,1);}
        }
        protected override void OnLeave(EventArgs e){base.OnLeave(e);if(Value==0){ChangingText=true;Text=L.Unlimited;}}
    }
}
