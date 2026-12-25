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
  Console.WriteLine("Rules OK");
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
