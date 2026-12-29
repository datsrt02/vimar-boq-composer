using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.IO;

namespace VimarBoq {
enum ImageQuality { High=100, Medium=60, Low=30 }

static class Renderer {
 public static Size OutputSize(Size original,ImageQuality quality){
  double scale=(int)quality/100.0;
  return new Size(Math.Max(1,(int)Math.Round(original.Width*scale)),
                  Math.Max(1,(int)Math.Round(original.Height*scale)));
 }
 // Always scale the finished composition, leaving the full-size preview reusable.
 public static byte[] OutputPng(byte[] original,ImageQuality quality){
  if(quality==ImageQuality.High)return original;
  using(var input=new MemoryStream(original))
  using(var source=Image.FromStream(input)){
   Size size=OutputSize(source.Size,quality);
   using(var result=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppArgb))
   using(var output=new MemoryStream()){
    using(var gr=Graphics.FromImage(result))
     Blit(gr,source,new Rectangle(Point.Empty,size),new Rectangle(Point.Empty,source.Size));
    result.Save(output,ImageFormat.Png);
    return output.ToArray();
   }
  }
 }
 static Bitmap ImageOf(byte[] bytes,int max){
  using(var m=new MemoryStream(bytes))using(var a=Image.FromStream(m)){
   double k=Math.Min(1,max/(double)Math.Max(a.Width,a.Height));
   Bitmap b=new Bitmap((int)(a.Width*k),(int)(a.Height*k),PixelFormat.Format32bppArgb);
   using(var gr=Graphics.FromImage(b)){gr.Clear(Color.White);Blit(gr,a,new Rectangle(0,0,b.Width,b.Height),new Rectangle(0,0,a.Width,a.Height));}return b;
  }
 }
 static void Blit(Graphics g,Image im,Rectangle dst,Rectangle src){
  g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.PixelOffsetMode=PixelOffsetMode.Half;
  using(var att=new ImageAttributes()){att.SetWrapMode(WrapMode.TileFlipXY);g.DrawImage(im,dst,src.X,src.Y,src.Width,src.Height,GraphicsUnit.Pixel,att);}
 }
 static Rectangle Hole(Bitmap b,int n){
  // Preserve existing placements where the middle scan already fits.
  Rectangle first=Scan(b,b.Width/2,b.Height/2,n==1?249:236);
  if(Fits(b,first,n))return first;
  // On white-on-white plates a light bevel can merge into the aperture.
  // Validate all four sides using 7 parallel lines at each contrast level.
  foreach(int level in new[]{249,246,243,251,253,239}){
   int[] left=new int[7],right=new int[7],top=new int[7],bottom=new int[7];
   for(int k=0;k<7;k++){
    var box=Scan(b,b.Width/2+(k-3)*b.Width/60,b.Height/2+(k-3)*b.Height/45,level);
    left[k]=box.Left;right[k]=box.Right;top[k]=box.Top;bottom[k]=box.Bottom;
   }
   Array.Sort(left);Array.Sort(right);Array.Sort(top);Array.Sort(bottom);
   int tol=Math.Max(3,b.Height/80);
   if(left[5]-left[1]>tol||right[5]-right[1]>tol||top[5]-top[1]>tol||bottom[5]-bottom[1]>tol)continue;
   var candidate=Rectangle.FromLTRB(left[3],top[3],right[3],bottom[3]);
   if(Fits(b,candidate,n)&&Math.Abs(candidate.Width*2.0/(candidate.Height*n)-1)<.1&&
      Math.Abs(candidate.Left+candidate.Right-b.Width)<b.Width*.10&&
      Math.Abs(candidate.Top+candidate.Bottom-b.Height)<b.Height*.14)return candidate;
  }
  throw new Exception("Chưa nhận diện được ô trống "+n+"M trên mặt che. Cần kiểm tra ảnh chính diện.");
 }
 static Rectangle Scan(Bitmap b,int cx,int cy,int level){
  int l=cx,r=cx,t=cy,h=cy;
  while(l>0&&White(b.GetPixel(l,cy),level))l--;
  while(r<b.Width-1&&White(b.GetPixel(r,cy),level))r++;
  while(t>0&&White(b.GetPixel(cx,t),level))t--;
  while(h<b.Height-1&&White(b.GetPixel(cx,h),level))h++;
  return Rectangle.FromLTRB(l,t,r+1,h+1);
 }
 static bool Fits(Bitmap b,Rectangle z,int n){
  return z.Left>=3&&z.Right<=b.Width-3&&z.Top>=3&&z.Bottom<=b.Height-3&&
     z.Height-1>=b.Height*.24&&z.Width-1>=b.Width*.15&&
     Math.Abs((z.Width-1)*2.0/((z.Height-1)*n)-1)<=.19;
 }
 static bool White(Color c,int limit){return c.R>limit&&c.G>limit&&c.B>limit;}
 // Measure the long outer edge of the face, not the shadow, key holes or tabs.
 // Take medians across the middle half so a local dark detail has little weight.
 static int Edge(int[] pixels,int w,int h,bool reverse){
  int[] sample=new int[81];int previous=255;
  for(int i=0;i<w/5;i++){
   int x=reverse?w-1-i:i;
   for(int j=0;j<sample.Length;j++){
    int y=h/4+(h/2)*j/(sample.Length-1);
    int v=pixels[y*w+x];sample[j]=(77*((v>>16)&255)+150*((v>>8)&255)+29*(v&255))>>8;
   }
   Array.Sort(sample);
   int value=sample[sample.Length/2];
   // A light face beside a dark cast shadow has a rising outer edge.
   if((previous-value>=7 && value<249)||(value-previous>=20 && value>=210 && previous<200))return i;
   previous=value;
  }
  return -1;
 }
 static Rectangle FrontFace(int[] pixels,int w,int h,int modules,Rectangle fallback){
  int left=Edge(pixels,w,h,false),right=Edge(pixels,w,h,true);
  if(left<0||right<0||Math.Abs(left-right)>Math.Max(6,w*.035))return fallback;
  int width=w-left-right;
  double expected=width*2.0/modules;
  if(expected<h*.68||expected>h*1.025)return fallback;
  // Keep a close, validated fit when the original bounds already follow the face.
  if(Math.Abs(fallback.Left-left)<=2&&Math.Abs(fallback.Right-(w-right))<=2&&
     Math.Abs(fallback.Height-expected)<=expected*.025&&
     Math.Abs(fallback.Top+fallback.Bottom-h)<=4)return fallback;
  // Vimar front views are centered vertically. Allow a small bevel tolerance
  // because the sockets can be slightly wider than nominal module pitch.
  int inset=Math.Max(0,(int)Math.Ceiling((h-expected*.988)/2.0));
  return new Rectangle(left,inset,width,h-2*inset);
 }
 // Some white sockets have two black tabs in a white band at both ends.
 // Trim only paired narrow bands that alternate exposed background and dark tabs.
 static int TabDepth(int[] pixels,int stride,Rectangle face,bool bottom){
  int limit=face.Height/16, tabs=0;
  for(int d=0;d<limit;d++){
   int row=bottom?face.Bottom-1-d:face.Top+d;
   int bright=0,dark=0;
   for(int x=face.Left;x<face.Right;x++){
    int rgb=pixels[row*stride+x];
    int luma=(((rgb>>16)&255)*77+((rgb>>8)&255)*150+(rgb&255)*29)>>8;
    if(luma>=252)bright++;
    if(luma<160)dark++;
   }
   if(bright<face.Width*.18)return tabs>=3?d:0;
   if(dark>face.Width*.1)tabs++;
  }
  return 0;
 }
 // Some Neve Up photos show the insert inside a large mounting frame.
 // Find paired vertical edges by comparing the center band on both sides.
 static Rectangle MountedSocket(int[] pixels,int w,int h){
  if(w<180||h<100||w<1.55*h||w>2.05*h)return Rectangle.Empty;
  int[] edges=new int[2];
  for(int side=0;side<2;side++){
   int best=0,step=Math.Max(2,w/350);
   for(int i=w*16/100;i<w*30/100;i++){
    int x=side==0?i:w-1-i,delta=side==0?step:-step,score=0;
    for(int j=0;j<41;j++){
     int pos=(h/4+h*j/80)*w+x;
     int outside=(pixels[pos-delta]>>8)&255,inside=(pixels[pos+delta]>>8)&255;
     if(outside<150&&inside>175)score+=inside-outside;
    }
    if(score>best){best=score;edges[side]=x;}
   }
   if(best<41*55)return Rectangle.Empty;
  }
  int width=edges[1]-edges[0]+1,height=(int)Math.Round(width/1.5);
  if(Math.Abs(edges[0]+edges[1]-w)>w*.04||height<h*.56||height>h*.77)return Rectangle.Empty;
  return new Rectangle(edges[0],(h-height)/2,width,height);
 }
 static Rectangle Crop(Bitmap b,Part p){
  int w=b.Width,h=b.Height;var bits=b.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
  int[] a=new int[w*h];Marshal.Copy(bits.Scan0,a,0,a.Length);b.UnlockBits(bits);
  if(p.Code.StartsWith("09290",StringComparison.Ordinal)&&p.M==3){
   var insert=MountedSocket(a,w,h);
   if(!insert.IsEmpty)return insert;
  }
  int[] x=new int[w],y=new int[h];
  for(int i=0;i<a.Length;i++){int v=a[i];if((v&255)<235||((v>>8)&255)<235||((v>>16)&255)<235){x[i%w]++;y[i/w]++;}}
  int left=Array.FindIndex(x,v=>v>h*.14),right=Array.FindLastIndex(x,v=>v>h*.14);
  int top=Array.FindIndex(y,v=>v>w*.14),bot=Array.FindLastIndex(y,v=>v>w*.14);
  if(left<0||top<0){left=top=0;right=w-1;bot=h-1;}
  int wide=right-left+1,high=bot-top+1;
  int expected=(int)Math.Round(wide*2.0/p.M);
  if(high>expected*1.04&&high<expected*1.52){top+=(high-expected)/2;high=expected;}
  Rectangle face=FrontFace(a,w,h,p.M,new Rectangle(left,top,wide,high));
  int up=TabDepth(a,w,face,false),down=TabDepth(a,w,face,true);
  if(up>0&&down>0&&Math.Abs(up-down)<face.Height*.025)
   face=Rectangle.FromLTRB(face.Left,face.Top+up,face.Right,face.Bottom-down);
  if(Math.Abs(face.Width*2.0/(face.Height*p.M)-1)>.30)throw new Exception("Ảnh "+p.Code+" chưa phù hợp khung "+p.M+"M. Kiểm tra góc chụp.");
  return face;
 }
 // Catalogue photos of two half keys can show a white studio gap. Fit
 // both faces in a single module with a separator like the vertical seams.
 static bool GapRow(Bitmap im,Rectangle bounds,int y){
  int white=0;
  for(int i=1;i<=19;i++)if(White(im.GetPixel(bounds.Left+bounds.Width*i/20,y),247))white++;
  return white>=14;
 }
 static bool Pair(Graphics g,Bitmap im,Rectangle src,Rectangle dst){
  int mid=im.Height/2,u=mid,v=mid;
  if(!GapRow(im,src,mid))return false;
  while(u>im.Height/3&&GapRow(im,src,u))u--;
  while(v<im.Height*2/3&&GapRow(im,src,v))v++;
  if(v-u<5||v-u>im.Height*.14)return false;
  int top=Math.Max(0,u-src.Width+1),bottom=Math.Min(im.Height-1,v+src.Width-1);
  int split=dst.Top+dst.Height/2;
  Blit(g,im,Rectangle.FromLTRB(dst.Left,dst.Top,dst.Right,split),
       Rectangle.FromLTRB(src.Left,top,src.Right,u));
  Blit(g,im,Rectangle.FromLTRB(dst.Left,split+1,dst.Right,dst.Bottom),
       Rectangle.FromLTRB(src.Left,v+1,src.Right,bottom+1));
  return true;
 }
 // IP55 covers have a grey transparent window surrounded by a dark gasket.
 // Follow the inner edge, taking the median to reject highlights and lettering.
 static int Gasket(Bitmap b,bool horizontal,int step){
  int length=horizontal?b.Width:b.Height,across=horizontal?b.Height:b.Width;
  int[] edges=new int[9];
  for(int k=0;k<edges.Length;k++){
   int offset=across/2+(k-4)*across/35;
   int pos=length/2;
   while(pos>0&&pos<length-1){
    Color pixel=horizontal?b.GetPixel(pos,offset):b.GetPixel(offset,pos);
    if(pixel.GetBrightness()<.53f)break;
    pos+=step;
   }
   edges[k]=pos;
  }
  Array.Sort(edges);return edges[4];
 }
 static Rectangle CoverWindow(Bitmap b,int modules){
  var z=Rectangle.FromLTRB(Gasket(b,true,-1)+1,Gasket(b,false,-1)+1,
                           Gasket(b,true,1),Gasket(b,false,1));
  if(!Fits(b,z,modules)||z.Height<b.Height*.38||z.Height>b.Height*.68||
     Math.Abs(z.Left+z.Right-b.Width)>.1*b.Width||Math.Abs(z.Top+z.Bottom-b.Height)>.13*b.Height)
    throw new Exception("Không tìm được viền nắp IP55 "+modules+"M. Hãy kiểm tra ảnh mặt che.");
  return z;
 }
 static int UnderGlass(int device,int cover,int center){
  return Math.Max(0,Math.Min(255,(device*76+center*24)/100+cover-center));
 }
 static void ApplyCover(Bitmap result,Rectangle area,Bitmap lid){
  int len=area.Width*area.Height;
  var original=new int[len];var face=new int[len];
  var fmt=PixelFormat.Format32bppArgb;
  var glass=lid.LockBits(new Rectangle(Point.Empty,lid.Size),ImageLockMode.ReadOnly,fmt);
  try{Marshal.Copy(glass.Scan0,original,0,len);}finally{lid.UnlockBits(glass);}
  var bits=result.LockBits(area,ImageLockMode.ReadWrite,fmt);
  try{
   int center=original[(area.Height/2)*area.Width+area.Width/2];
   for(int y=0;y<area.Height;y++){
    var ptr=IntPtr.Add(bits.Scan0,y*bits.Stride);
    int start=y*area.Width;
    Marshal.Copy(ptr,face,start,area.Width);
    for(int i=start;i<start+area.Width;i++){
     int rgb=unchecked((int)0xFF000000);
     for(int shift=0;shift<=16;shift+=8){
      int layer=(original[i]>>shift)&255;
      int mixed=UnderGlass((face[i]>>shift)&255,layer,(center>>shift)&255);
      rgb|=(layer<130?layer:mixed)<<shift;
     }
     face[i]=rgb;
    }
    Marshal.Copy(face,start,ptr,area.Width);
   }
  }finally{result.UnlockBits(bits);}
 }
 public static byte[] Stack(List<Set> sections){
  const int h=500,gap=50;
  var widths=new List<int>();int w=0;
  foreach(var z in sections)using(var ms=new MemoryStream(z.Png))using(var img=Image.FromStream(ms)){
   int width=Math.Max(1,Math.Min(2200,(int)Math.Round(img.Width*(double)h/img.Height)));
   widths.Add(width);w=Math.Max(w,width);
  }
  using(var result=new Bitmap(w,sections.Count*(h+gap)-gap)){
   using(var gr=Graphics.FromImage(result)){
    gr.Clear(Color.Transparent);
    for(int i=0;i<sections.Count;i++)using(var ms=new MemoryStream(sections[i].Png))using(var img=Image.FromStream(ms)){
     int height=Math.Min(h,(int)Math.Round(widths[i]*(double)img.Height/img.Width));
     Blit(gr,img,new Rectangle((w-widths[i])/2,i*(h+gap)+(h-height)/2,widths[i],height),new Rectangle(0,0,img.Width,img.Height));
    }
   }
   using(var ms=new MemoryStream()){result.Save(ms,ImageFormat.Png);return ms.ToArray();}
  }
 }
 public static byte[] Make(Set s,Dictionary<string,byte[]> photos){
  using(var b=ImageOf(photos[Rules.PhotoCode(s.Plate.Code)],1280)){
   bool covered=Rules.CoverModules(s.Plate.Code)>0;
   var hole=covered?CoverWindow(b,s.Plate.M):Hole(b,s.Plate.M);int n=0;
   using(var lid=covered?b.Clone(hole,PixelFormat.Format32bppArgb):null){
   using(var gr=Graphics.FromImage(b)){
    // A subtle gasket on light plates avoids a hard black line on white inserts.
    bool light=b.GetPixel(hole.Left/2,b.Height/2).GetBrightness()>.78f;
    gr.FillRectangle(light?Brushes.Silver:Brushes.Black,hole);
    foreach(var p in s.Front){
     int x=hole.Left+n*hole.Width/s.Plate.M;n+=p.M;int to=hole.Left+n*hole.Width/s.Plate.M;
     using(var im=ImageOf(photos[Rules.PhotoCode(p.Code)],1250)){
      var src=Crop(im,p);
      int insetY=Rules.ThreeModuleSocket(p.Code)?src.Height/84:src.Height/210;
      src.Inflate(-Math.Max(2,src.Width/170),-Math.Max(2,insetY));
      var dst=Rectangle.FromLTRB(x+1,hole.Top+1,to-(light&&n==s.Plate.M?1:0),hole.Bottom-1);
      var save=gr.Save();gr.SetClip(dst);
      if(!Rules.Is751(p.Code)||!Pair(gr,im,src,dst))Blit(gr,im,dst,src);
      gr.Restore(save);
     }
    }
   }
   if(covered)ApplyCover(b,hole,lid);
   }
   using(var buffer=new MemoryStream()){b.Save(buffer,ImageFormat.Png);return buffer.ToArray();}
  }
 }
}
}
