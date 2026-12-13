// SPDX-License-Identifier: MIT
using System;
using System.Drawing;
using System.Windows.Forms;

namespace ClickRelay {
    sealed class HeaderCheck : CheckBox {
        public HeaderCheck(){DoubleBuffered=true;AutoCheck=false;Cursor=Cursors.Hand;AccessibleName=L.SelectAll;Text=L.Device;}
        protected override void OnPaint(PaintEventArgs e) {
            e.Graphics.Clear(Parent.BackColor);
            Ui.Mark(e.Graphics,Ui.U(9),Height/2,CheckState==CheckState.Checked,CheckState==CheckState.Indeterminate);
            Ui.Text(e.Graphics,Text,Ui.Small,Ui.Muted,new Rectangle(Ui.U(30),0,Width-Ui.U(30),Height));
            if(Focused&&ShowFocusCues) ControlPaint.DrawFocusRectangle(e.Graphics,ClientRectangle);
        }
    }
    sealed class RuleList:ListView {
        public readonly HeaderCheck All=new HeaderCheck();
        readonly Label[] headings=new Label[5];
        public void Relabel() {
            string[] titles={L.Device,L.Mapping,L.Mode,L.Interval,L.Status};
            All.Text=L.Device; All.AccessibleName=L.SelectAll; AccessibleName=L.Rules;
            for(int i=0;i<titles.Length;i++) {
                Columns[i].Text=titles[i];
                if(i!=0)headings[i].Text=titles[i];
            }
        }
        readonly int[] widths = { 96,130,59,72,89 };
        public RuleList() {
            DoubleBuffered=true;
            View=View.Details; FullRowSelect=true; MultiSelect=true; HideSelection=false;
            CheckBoxes=true; HeaderStyle=ColumnHeaderStyle.None; BorderStyle=BorderStyle.None;
            Font=Ui.Body; OwnerDraw=true; ShowItemToolTips=true; AccessibleName=L.Rules;
            SmallImageList=new ImageList { ImageSize=new Size(1,Ui.U(39)) };
            DrawItem+=delegate(object sender,DrawListViewItemEventArgs e) { e.DrawDefault=false; };
            DrawSubItem+=DrawCell;
        }
        public void MakeHeader(Control parent) {
            Panel strip=new Panel {BackColor=Ui.Soft,Bounds=Ui.R(1,55,466,31)};
            parent.Controls.Add(strip);
            string[] titles={L.Device,L.Mapping,L.Mode,L.Interval,L.Status};
            int x=0;
            for(int i=0;i<widths.Length;i++) {
                Columns.Add(titles[i],Ui.U(widths[i]));
                if(i==0) { All.Bounds=Ui.R(0,0,94,31); strip.Controls.Add(All); }
                else {
                    Label title=new Label {Text=titles[i],Font=Ui.Small,ForeColor=Ui.Muted,
                        TextAlign=ContentAlignment.MiddleLeft,Bounds=Ui.R(x+1,0,widths[i],31)};
                    headings[i]=title;strip.Controls.Add(title);
                }
                x+=widths[i];
            }
        }
        void DrawCell(object sender,DrawListViewSubItemEventArgs e) {
            // Native ListView can repaint only column zero on hover. Its reported
            // bounds may cover the row; never erase any other cell from here.
            Graphics g=e.Graphics;
            Rectangle r=e.Bounds;
            int col=e.ColumnIndex;
            if(col==0) { r.X=0; r.Width=Columns[0].Width; }
            else if(col==Columns.Count-1) r.Width=Math.Max(0,ClientSize.Width-r.X);
            if(r.Width<=0 || r.Height<=0) return;
            bool selected=e.Item.Selected;
            if(selected) {
                using(Brush fill=new SolidBrush(Ui.Tint)) g.FillRectangle(fill,r);
                if(col==0) using(Brush line=new SolidBrush(Ui.Accent)) g.FillRectangle(line,r.X,r.Y,Ui.U(3),r.Height);
            } else {
                g.FillRectangle(Brushes.White,r);
                g.DrawLine(Pens.WhiteSmoke,r.Left,r.Bottom-1,r.Right-1,r.Bottom-1);
            }
            int cy=r.Y+r.Height/2;
            Color ink=e.Item.Checked?Ui.Ink:Ui.Muted;
            string s=e.SubItem.Text;
            r.X+=Ui.U(4);r.Width-=Ui.U(4);
            if(col==0) {
                Ui.Mark(g,Ui.U(9),cy,e.Item.Checked,false);
                r.X=Ui.U(30);r.Width=Ui.U(65);
                Ui.Text(g,s,Ui.Body,ink,r);
            } else if(col==1) {
                string[] pair=s.Split(new[]{" → "},StringSplitOptions.None);
                if(pair.Length!=2) return;
                int tx=r.X;
                for(int i=0;i<2;i++) {
                    bool ascii=pair[i].Length>0&&pair[i][0]<128;
                    Font f=ascii?Ui.Key:Ui.Small;
                    int w=TextRenderer.MeasureText(g,pair[i],f,Size.Empty,TextFormatFlags.NoPadding|TextFormatFlags.SingleLine).Width;
                    w=Math.Max(Ui.U(25),Math.Min((r.Width-Ui.U(20))/2,w+Ui.U(9)));
                    Rectangle chip=new Rectangle(tx,cy-Ui.U(11),w,Ui.U(22));
                    Ui.Round(g,chip,Ui.U(4),selected?Color.White:Ui.Soft,Color.Empty);
                    Ui.Text(g,pair[i],f,i==1&&e.Item.Checked?Ui.Accent:ink,chip,true);
                    tx+=w;
                    if(i==0){Ui.Symbol(g,"arrow",tx+Ui.U(10),cy,Ui.Muted,14);tx+=Ui.U(20);}
                }
            } else if(col==4) {
                Color c=s.StartsWith(L.ActiveLabel)||s.StartsWith(L.ReadyLabel)?Ui.Green:s.Contains(L.ErrorLabel)?Ui.Red:Ui.Muted;
                Ui.Symbol(g,"dot",r.X+Ui.U(3),cy,c,11);r.X+=Ui.U(11);r.Width-=Ui.U(11);
                Ui.Text(g,s,Ui.Small,c,r);
            } else Ui.Text(g,s,Ui.Small,ink,r);
        }
        protected override void WndProc(ref Message m) {
            // Place the hit target at the same inset as the painted check box.
            if(m.Msg==0x201||m.Msg==0x203) {
                int x=(short)(m.LParam.ToInt64()&65535),y=(short)(m.LParam.ToInt64()>>16);
                if(x>=0&&x<Ui.U(27)) {
                    ListViewItem row=GetItemAt(Ui.U(32),y);
                    if(row!=null) {
                        Focus();
                        if(!row.Selected) { SelectedIndices.Clear(); row.Selected=true; }
                        row.Focused=true; row.Checked=!row.Checked; return;
                    }
                }
            }
            base.WndProc(ref m);
        }
        protected override void Dispose(bool disposing) {
            if(disposing&&SmallImageList!=null) { var images=SmallImageList; SmallImageList=null;images.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
