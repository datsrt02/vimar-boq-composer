using System;
using System.Linq;
using System.Net;
using System.IO;
using System.Text;
using System.Drawing;
namespace VimarBoq {
class NewTests {
 static void Check(bool b,string s){if(!b)throw new Exception(s);}
 static Part P(string code,int qty,string desc){return new Part{Code=code,Qty=qty,Type=Rules.Type(code),Description=desc};}
 static void CheckQuality(){
  byte[] original;
  using(var image=new Bitmap(200,100))
  using(var stream=new MemoryStream()){
   using(var canvas=Graphics.FromImage(image)){
    canvas.Clear(Color.Transparent);
    canvas.FillRectangle(Brushes.Teal,50,25,100,50);
   }
   image.Save(stream,System.Drawing.Imaging.ImageFormat.Png);
   original=stream.ToArray();
  }
  byte[] snapshot=(byte[])original.Clone();
  foreach(var level in new[]{ImageQuality.Medium,ImageQuality.Low,ImageQuality.High}){
   byte[] output=Renderer.OutputPng(original,level);
   int h=level==ImageQuality.High?100:level==ImageQuality.Medium?60:30;
   using(var stream=new MemoryStream(output))using(var image=new Bitmap(stream)){
    Check(image.Width==2*h&&image.Height==h,"dimensions "+level);
    Check(image.GetPixel(0,0).A==0&&image.GetPixel(h,h/2).A==255,"transparency "+level);
   }
   if(level==ImageQuality.High)Check(output.SequenceEqual(snapshot),"original PNG preserved");
  }
  Check(Renderer.OutputSize(new Size(1,1),ImageQuality.Low)==new Size(1,1),"minimum output size");
 }
 static void CheckColumns(){
  var columns=new InputColumns(" aa ","xfd");
  Check(columns.Code=="AA"&&columns.Quantity=="XFD"&&columns.ExtraHighlights.Length==2,"column normalization");
  Check(InputColumns.Default.Code=="B"&&InputColumns.Default.Quantity=="D"&&InputColumns.Default.ExtraHighlights.Length==0,"default columns");
  Check(InputColumns.Default.Image=="I"&&InputColumns.Default.ImageIndex==8,"default image column");
  var custom=new InputColumns("I","G"," aa ");
  Check(custom.ImageIndex==26&&new Set{Columns=custom,Start=4,End=7}.Area=="AA4:AA7","image range after Z");
  Check(new InputColumns("E","I","XFD").ImageIndex==16383,"last column");
  var first=new InputColumns("I","D","A");
  Check(first.ImageIndex==0&&!first.UseId&&first.ExtraHighlights.SequenceEqual(new[]{"I","D"}),"image before inputs");
  Check(!new InputColumns("B","D","C").UseDescription,"image in description column");
  foreach(string image in new[]{"", "B", " d ", "A1", "XFE"}){
   try{new InputColumns("B","D",image);throw new Exception("accepted invalid image column "+image);}
   catch(ArgumentException){}
  }
  Check(!new InputColumns("C","A").UseDescription&&!new InputColumns("C","A").UseId,"role conflicts");
  foreach(string col in new[]{"","A1","I","b","XFE","AAAA","$B"}){
   try{new InputColumns("B",col);throw new Exception("accepted invalid column "+col);}
   catch(ArgumentException){}
  }
  var set=new Set{Columns=columns};
  var part=P("19388.M",0,"");part.Row=7;
  set.Rows.AddRange(new[]{part,P("09662.01",1,"")});
  new Catalog().Process(set);
  Check(set.Error.Contains("XFD7")&&set.Info.Contains("AA7"),"cell addresses");
 }
 static void CheckMismatch(){
  var cat=new Catalog();
  cat.Fail["19257.M"]="Lỗi tải thử";
  var set=new Set();
  set.Rows.AddRange(new[]{P("19257.M",1,""),P("ET257",5,"1M"),P("19653.78",1,"3M")});
  cat.Process(set);
  Check(set.ModuleMismatch&&!set.Retryable&&set.Error.Contains("2M")&&set.Error.Contains("3M"),"2M < 3M");
  set.Error="";set.Rows[0].Qty=2;cat.Process(set);
  Check(set.ModuleMismatch&&set.Png==null&&set.Error.Contains("4M"),"4M > 3M");
  set.Error="";set.Rows[0].Qty=1;set.Rows.Insert(1,P("19388.M",1,""));cat.Process(set);
  Check(!set.ModuleMismatch&&set.Retryable&&set.Error=="Lỗi tải thử","3M = 3M, download error");
  set.Error="";set.Rows[0].Qty=0;cat.Process(set);
  Check(!set.ModuleMismatch&&set.Error.Contains("số lượng"),"invalid quantity");
  var multi=new Set();
  multi.Rows.AddRange(new[]{P("19257.M",1,""),P("19642.78",1,"2M"),P("19388.M",1,""),P("19653.78",1,"3M")});
  int[] rows={2,3,5,6};
  for(int i=0;i<rows.Length;i++)multi.Rows[i].Row=rows[i];
  cat.Process(multi);
  Check(multi.ModuleMismatch&&!multi.Retryable&&multi.Error.Contains("B5–B6"),"mismatch on second plate");
  multi.Error="";multi.Columns=new InputColumns("E","G");cat.Process(multi);
  Check(multi.ModuleMismatch&&multi.Error.Contains("E5–E6"),"custom column on second plate");
 }
 static void Main(string[] args){
  Console.OutputEncoding=Encoding.UTF8;ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;Rules.Load();
  foreach(var code in new[]{"ET257","S3157","14386.0","19386.B.0","20386.0","20001.0","09386"}) Check(Rules.Type(code)==Rules.Ignore,code);
  foreach(var code in new[]{"14386","19386","20386"})foreach(var suff in new[]{"",".B","A2","B.33",".642.12",".257",".0.B",".01"}){
    var c=code+suff;Check(Rules.Type(c)==Rules.Switch&&Rules.Modules(c,"3M")==1&&Rules.Modules(c,"")==1,c);
  }
  foreach(var c in new[]{"339","339.F","A339","A339.B","09339","09339.6","19339.8","14339.6","20339.C","14339.0","X.339.Y"}){
    Check(Rules.Type(c)==Rules.Socket&&Rules.Modules(c,"2M 4M")==1&&Rules.Modules(c,"")==1,c);
  }
  Check(Rules.NormalizeNumeric("9339.8")=="09339.8"&&Rules.NormalizeNumeric("9339")=="09339","zero");
  Check(Rules.Type("19257.M")==Rules.Socket&&Rules.Type("ET257.B")==Rules.Socket&&Rules.Type("14385")==Rules.Ignore,"scope");
  CheckColumns();CheckMismatch();CheckQuality();
  Console.WriteLine("Rules, column, module and image quality checks OK");
  if(args.Length==0)return;
  var cat=new Catalog();int downloads=0;cat.Log=x=>{Console.WriteLine(x);downloads++;};
  foreach(var row in new[]{new[]{"14386.B","14339.6","14653.01","3"},new[]{"19386.M","19386","19653.80","3"},new[]{"20386.B","20339.6","22642.12","2"}}){
   int n=int.Parse(row[3]);var set=new Set();
   set.Rows.AddRange(new[]{P(row[0],1,"3M"),P("ET257",10,"2M"),P("S3157",0,""),P(row[1],n-1,"2M"),P(row[2],1,n+"M")});
   cat.Process(set);Console.WriteLine(set.Info);
   Check(set.Png!=null&&set.Front.Count==n&&set.Front.All(p=>p.M==1),row[0]+" "+set.Error);
   using(var ms=new MemoryStream(set.Png))using(var b=new Bitmap(ms))using(var mini=new Bitmap(b,440,b.Height*440/b.Width))mini.Save("verify-"+row[0]+".png");
   Console.WriteLine("PASS "+row[0]);
  }
  Check(downloads==9&&cat.Photos.Count==9&&cat.Fail.Count==0,"unique");
  var p2=P("14339.6",1,"");p2.M=1;cat.Get(p2);Check(downloads==9,"reuse within call");
  foreach(string bad in new[]{"14386","20386"}){
   var p=P(bad,1,"");p.M=1;
   try{cat.Get(p);}catch(IOException e){Console.WriteLine(e.Message);}
   Check(!cat.Photos.ContainsKey(bad)&&cat.Fail.ContainsKey(bad),"No substitution for "+bad);
  }
 }
}
}
