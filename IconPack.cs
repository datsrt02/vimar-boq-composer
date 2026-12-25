using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

// Build Windows icon resources from the supplied VTD artwork.
class IconPack {
    static Bitmap Render(Image logo, int n) {
        var bmp=new Bitmap(n,n,PixelFormat.Format32bppArgb);
        using(var g=Graphics.FromImage(bmp))
        using(var shape=new GraphicsPath()) {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            float d=n*0.32f;
            shape.AddArc(0,0,d,d,180,90);
            shape.AddArc(n-d,0,d,d,270,90);
            shape.AddArc(n-d,n-d,d,d,0,90);
            shape.AddArc(0,n-d,d,d,90,90);
            shape.CloseFigure();
            g.FillPath(Brushes.White,shape);
            bool small=n<48;
            var src=small?new RectangleF(71,339,252,252):new RectangleF(66,333,734,274);
            float w=n*(small?0.88f:0.94f),h=w*src.Height/src.Width;
            if(small)g.SetClip(new RectangleF(n*0.80f,n*0.72f,n*0.20f,n*0.28f),CombineMode.Exclude);
            g.DrawImage(logo,new RectangleF((n-w)/2,(n-h)/2,w,h),src,GraphicsUnit.Pixel);
        }
        return bmp;
    }
    static void Main(){
        int[] sizes={16,20,24,32,40,48,64,96,128,256};
        using(var logo=Image.FromFile("VTD.png"))
        using(var f=new BinaryWriter(File.Create("VTD.ico"))){
            f.Write((short)0);f.Write((short)1);f.Write((short)sizes.Length);
            int offset=6+16*sizes.Length;
            foreach(int n in sizes){
                int bytes=40+4*n*n+((n+31)/32)*4*n;
                if(n>=48)using(var bmp=Render(logo,n))using(var temp=new MemoryStream()){
                    bmp.Save(temp,ImageFormat.Png);bytes=(int)temp.Length;
                }
                f.Write((byte)n);f.Write((byte)n);f.Write((short)0);
                f.Write((short)1);f.Write((short)32);f.Write(bytes);f.Write(offset);
                offset+=bytes;
            }
            foreach(int n in sizes) using(var bmp=Render(logo,n)){
                if(n>=48){
                    using(var temp=new MemoryStream()){bmp.Save(temp,ImageFormat.Png);f.Write(temp.ToArray());}
                    continue;
                }
                f.Write(40);f.Write(n);f.Write(n*2);f.Write((short)1);f.Write((short)32);
                f.Write(0);f.Write(n*n*4);for(int i=0;i<4;i++)f.Write(0);
                for(int y=n-1;y>=0;y--)for(int x=0;x<n;x++) f.Write(bmp.GetPixel(x,y).ToArgb());
                for(int y=n-1;y>=0;y--){
                    byte[] mask=new byte[((n+31)/32)*4];
                    for(int x=0;x<n;x++)if(bmp.GetPixel(x,y).A==0)mask[x/8]|=(byte)(128>>(x%8));
                    f.Write(mask);
                }
            }
        }
    }
}
