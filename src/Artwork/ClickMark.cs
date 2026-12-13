// SPDX-License-Identifier: MIT
// Compile and run through Build-Icon.ps1. Pure vector drawing, no input images.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

class ClickMark {
    static GraphicsPath Tile(float r,float top,float bottom) {
        GraphicsPath path = new GraphicsPath();
        float d=2*r;
        path.AddArc(3,top,d,d,180,90); path.AddArc(97-d,top,d,d,270,90);
        path.AddArc(97-d,bottom-d,d,d,0,90); path.AddArc(3,bottom-d,d,d,90,90);
        path.CloseFigure(); return path;
    }
    static void Arrow(Graphics g, Color color, float dy, bool tiny) {
        GraphicsState state=g.Save();
        g.TranslateTransform(0,dy);
        PointF[] points = {
            new PointF(32,30), new PointF(82,49), new PointF(61,56),
            new PointF(78,73), new PointF(69,82), new PointF(52,64),new PointF(44,82)
        };
        if(tiny) { points[0]=new PointF(31,30); points[1]=new PointF(85,48);
                   points[3]=new PointF(80,73); points[4]=new PointF(69,84); }
        using(Pen edge=new Pen(color,tiny ? 4f : 3.6f))
        using(Brush b=new SolidBrush(color)) {
            edge.LineJoin=LineJoin.Round;
            g.FillPolygon(b,points); g.DrawPolygon(edge,points);
        }
        g.Restore(state);
    }
    static Bitmap Draw(int size) {
        // Draw in a 100-unit coordinate system. At tray sizes the glints are thicker.
        int samples=size<64 ? 12 : 5, side=size*samples;
        bool tiny=size<=24;
        using(Bitmap big=new Bitmap(side,side,PixelFormat.Format32bppPArgb))
        using(Graphics g=Graphics.FromImage(big)) {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.ScaleTransform(side/100f,side/100f);
            using(GraphicsPath tile=Tile(23,3,98))
            using(Brush edge=new SolidBrush(Color.FromArgb(54,31,161))) g.FillPath(edge,tile);
            using(GraphicsPath tile=Tile(23,2,95))
            using(LinearGradientBrush wash=new LinearGradientBrush(new PointF(15,0),new PointF(80,98),Color.FromArgb(41,131,255),Color.FromArgb(90,40,214))) {
                wash.InterpolationColors=new ColorBlend(3) { Colors=new []{Color.FromArgb(31,149,255),Color.FromArgb(84,80,247),Color.FromArgb(92,39,214)},Positions=new float[]{0,.55f,1} };
                g.FillPath(wash,tile);
                if(!tiny) {
                    using(Pen light=new Pen(Color.FromArgb(80,203,230,255),1.7f)) {
                        light.Alignment=PenAlignment.Inset; g.DrawPath(light,tile);
                    }
                    Arrow(g,Color.FromArgb(57,34,184),4,false);
                }
            }
            using(Pen spark=new Pen(Color.FromArgb(108,255,234),tiny ? 7.1f : 5.9f)) {
                spark.StartCap=LineCap.Round; spark.EndCap=LineCap.Round;
                g.DrawLine(spark,17,21,21,25); g.DrawLine(spark,34,13,34,18);
                g.DrawLine(spark,13,38,20,37);
            }
            Arrow(g,Color.White,0,tiny);
            Bitmap result=new Bitmap(size,size,PixelFormat.Format32bppArgb);
            using(Graphics dst=Graphics.FromImage(result)) {
                dst.CompositingMode=CompositingMode.SourceCopy;
                dst.PixelOffsetMode=PixelOffsetMode.Half;
                dst.InterpolationMode=InterpolationMode.HighQualityBicubic;
                dst.DrawImage(big,new Rectangle(0,0,size,size),0,0,side,side,GraphicsUnit.Pixel);
            }
            return result;
        }
    }
    static byte[] Encode(Bitmap bmp) {
        int n=bmp.Width;
        using(MemoryStream data=new MemoryStream())
        using(BinaryWriter w=new BinaryWriter(data)) {
            if(n>=128) bmp.Save(data,ImageFormat.Png);
            else {
                int stride=((n+31)/32)*4;
                w.Write(40); w.Write(n); w.Write(n*2); w.Write((short)1); w.Write((short)32);
                w.Write(0); w.Write(n*n*4+stride*n); w.Write(new byte[16]);
                byte[] mask=new byte[stride*n];
                for(int y=0;y<n;y++) for(int x=0;x<n;x++) {
                    Color c=bmp.GetPixel(x,n-1-y); w.Write(c.ToArgb());
                    if(c.A==0) mask[y*stride+x/8]|=(byte)(128>>(x%8));
                }
                w.Write(mask);
            }
            return data.ToArray();
        }
    }
    static void Main(string[] args) {
        int[] sizes={16,20,24,28,32,36,40,48,56,64,72,80,96,128,256};
        byte[][] frames=new byte[sizes.Length][];
        using(BinaryWriter w=new BinaryWriter(File.Create(args[0]))) {
            w.Write((short)0);w.Write((short)1);w.Write((short)sizes.Length);
            int offset=6+sizes.Length*16;
            for(int i=0;i<sizes.Length;i++) using(Bitmap bmp=Draw(sizes[i])) {
                if(sizes[i]==256) bmp.Save(args[1],ImageFormat.Png);
                frames[i]=Encode(bmp);
                w.Write((byte)sizes[i]); w.Write((byte)sizes[i]); w.Write((short)0);
                w.Write((short)1); w.Write((short)32); w.Write(frames[i].Length); w.Write(offset);
                offset+=frames[i].Length;
            }
            foreach(byte[] frame in frames) w.Write(frame);
        }
        Console.WriteLine("Generated {0} frames: {1}",sizes.Length,string.Join(", ",sizes));
    }
}
