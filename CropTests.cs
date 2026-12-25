using System;
using System.Drawing;
using System.Reflection;
using System.IO;
using System.Linq;
using System.Text;
namespace VimarBoq {
class CropTests {
 static Part P(string c,int qty,string desc){return new Part{Code=c,Qty=qty,Type=Rules.Type(c),Description=desc};}
 static void Check(bool b,string msg){if(!b)throw new Exception(msg);}
 static void Main(string[] args){
  Console.OutputEncoding=Encoding.UTF8;
  var mode=args[0];Rules.Load();System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
  var seven=new Set{Start=15,End=22};seven.Rows.AddRange(new[]{
  P("19257.M",1,"2P+E13ASICURY multistandard outlet Metal"),P("19292.AC.15.M",1,"A+C-USB power unit 15W 5V 1M Metal"),
  P("19001.M",4,"1P 16AX 1-way switch Metal"),P("19657.80",1,"Classic plate 7M technopolymer Metal"),P("19617",1,"Frame 7M +screws"),P("V71306",1,"Flush mounting box 6-7M light blue")});
  var three=new Set{Start=23,End=28};three.Rows.AddRange(new[]{
  P("14249",1,"Two 2P+E 16A USA+EU SICURY outlets white"),P("14653.01",1,"Plate 3M techn. white"),P("14613",1,"Frame 3M +screws"),P("V71303",1,"Flush mounting box 3M light blue")});
  var cat=new Catalog();
  if(args.Length>1)foreach(var path in Directory.GetFiles(args[1],"*.jpg")){
   var code=Path.GetFileNameWithoutExtension(path);
   cat.Photos[code]=File.ReadAllBytes(path);cat.Sources[code]="Test";
  }
  Check(Rules.NormalizeNumeric("9290")=="09290"&&Rules.NormalizeNumeric("9290.01")=="09290.01","09290 numeric");
  Check(Rules.Type("19291")==Rules.Ignore&&Rules.Type("X14290")==Rules.Ignore,"unrelated");
  foreach(var sample in new[]{new[]{"09290","09673.01"},new[]{"14290","14653.01"},new[]{"19290","19653.80"},new[]{"20290","22653.12"}}){
   foreach(string suffix in new[]{"",".0",".01","M","B.320",".642.12",".249"}){
    string key=sample[0]+suffix;
    Check(Rules.Type(key)==Rules.Socket&&Rules.Modules(key,"")==3&&Rules.Modules(key,"1M")==3,key);
   }
   var g=new Set{Start=15,End=22};
   g.Rows.Add(P(sample[0],1,"Shaver supply unit 230V"));
   g.Rows.Add(P(sample[1],1,"Plate 3M"));
   cat.Process(g);Check(g.Png!=null&&g.Front.Single().M==3&&g.Plate.M==3,sample[0]+" "+g.Error);
   File.WriteAllBytes(mode+"-"+sample[0]+".png",g.Png);
   Console.WriteLine("PASS "+sample[0]+" on "+sample[1]);
  }
  var invalid=new Set();invalid.Rows.Add(P("09290",1,""));invalid.Rows.Add(P("09662.01",1,"2M"));
  cat.Process(invalid);Check(invalid.Png==null&&invalid.Error.Contains("3M"),"3M must not fit 2M");
  foreach(string code in new[]{"09911","09913","09914"}){
   int slots=code=="09911"?2:code=="09913"?3:4;
   foreach(string suffix in new[]{"",".01",".0","A","249","B.320"}){
    string key=code+suffix;
    Check(Rules.Type(key)==Rules.Plate&&Rules.Modules(key,"")==slots&&Rules.Modules(key,"1M")==slots,key);
   }
   Check(Rules.NormalizeNumeric(code.Substring(1))==code&&Rules.NormalizeNumeric(code.Substring(1)+".01")==code+".01","leading zero");
   Check(Rules.PhotoCode(code+".CM")==code+".CM","explicit photo variant");
   foreach(string key in new[]{code,code+".01"}){
    var g=new Set{Start=15,End=22};
    g.Rows.Add(P(key,1,"1M"));
    if(slots==3)g.Rows.Add(P("09339.6",1,"1M"));
    g.Rows.Add(P("09257",slots==4?2:1,"2M"));
    cat.Process(g);
    Check(g.Png!=null&&g.Plate.M==slots&&g.Front.Sum(p=>p.M)==slots,key+" "+g.Error);
    File.WriteAllBytes(mode+"-"+key+".png",g.Png);Console.WriteLine("PASS "+key+" "+slots+"M");
   }
   Check(File.ReadAllBytes(mode+"-"+code+".png").SequenceEqual(File.ReadAllBytes(mode+"-"+code+".01.png")),code+" default");
  }
  Check(Rules.Type("09912")==Rules.Ignore&&Rules.Type("20001.0")==Rules.Ignore,"other codes");
  Check(Rules.NormalizeNumeric("9388.12")=="09388.12","Leading zero for 09388");
  Check(Rules.NormalizeNumeric("9388")=="09388"&&Rules.NormalizeNumeric("9041")=="09041"&&Rules.NormalizeNumeric("9041.2")=="09041.2","Zero padding");
  foreach(string prefix in new[]{"14386","19386","20386","09388","14388","19388","20388","09041","14041","19041","20041","19751","14751","20751"}){
   foreach(string suffix in new[]{"",".B",".AB.2",".01",".0.B",".249",".642.12"}){
    string code=prefix+suffix;
    Check(Rules.Type(code)==Rules.Switch && Rules.Modules(code,"")==1 && Rules.Modules(code,"3M")==1,code);
   }
   if(!prefix.EndsWith("751"))foreach(string tail in new[]{"B","X2","249","642.12"}){
    Check(Rules.Type(prefix+tail)==Rules.Switch&&Rules.Modules(prefix+tail,"2M")==1,prefix+tail);
   }
   Check(Rules.Type(prefix+".0")==Rules.Ignore&&Rules.Type(prefix+".AB.0")==Rules.Ignore,"exclude .0");
  }
  foreach(string prefix in new[]{"19751.","14751.","20751."}){
   foreach(string suffix in new[]{"M","2","AB.4.B","01","0.B","249","642.12"}){
    string key=prefix+suffix;
    Check(Rules.Type(key)==Rules.Switch && Rules.Modules(key,"")==1 && Rules.Modules(key,"2M")==1,key);
   }
   Check(Rules.Type(prefix+"0")==Rules.Ignore && Rules.Type(prefix+"AB.0")==Rules.Ignore,"exclude .0");
   Check(Rules.Type(prefix.Replace(".","X")+"2")==Rules.Ignore,"literal period");
  }
  foreach(var sample in new[]{new[]{"09388","09661.01","1"},new[]{"14388","14653.01","3"},new[]{"19388","19657.80","7"},new[]{"20388","22642.12","2"},
    new[]{"14751","14653.01","3"},new[]{"19751","19657.80","7"},new[]{"20751","22642.12","2"},
    new[]{"09041","09661.01","1"},new[]{"14041","14653.01","3"},new[]{"19041","19657.80","7"},new[]{"20041","22642.12","2"},
    new[]{"09388.SC","09661.01","1"},new[]{"09388.CM","09661.14","1"},
    new[]{"14388.SL","14653.01","3"},new[]{"19388.M","19657.80","7"},new[]{"20388.B","22642.12","2"},
    new[]{"19751.M","19657.80","7"},new[]{"14751.2","14653.01","3"},new[]{"20751.B","22642.12","2"}}){
   var item=new Set{Start=15,End=21};int count=int.Parse(sample[2]);
   item.Rows.Add(P(sample[0],count,""));item.Rows.Add(P(sample[1],1,count+"M"));
   cat.Process(item);Check(item.Png!=null&&item.Front.Count==count&&item.Front.All(p=>p.M==1),sample[0]+": "+item.Error);
   File.WriteAllBytes(mode+"-"+sample[0]+".png",item.Png);
   Console.WriteLine("PASS "+sample[0]+" x "+count);
  }
  foreach(var g in new[]{seven,three}){
   cat.Process(g);Check(g.Png!=null,g.Error);Console.WriteLine(g.Info);
   File.WriteAllBytes(mode+g.Plate.M+"M.png",g.Png);
   foreach(var p in g.Front.Distinct()){
    using(var ms=new MemoryStream(cat.Photos[p.Code]))using(var im=new Bitmap(ms)){
     var rect=(Rectangle)typeof(Renderer).GetMethod("Crop",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{im,p});
     Console.WriteLine(p.Code+" "+rect);
     if(mode=="old")continue;
     if(p.Code=="19292.AC.15.M")Check(rect.Top>=52&&rect.Bottom<=577&&rect.Top<64&&rect.Bottom>566&&rect.Left>=24&&rect.Right<=289,"USB");
     if(p.Code=="14249")Check(rect.Left<=38&&rect.Right>=810&&rect.Top>=51&&rect.Bottom<=578,"socket");
    }
   }
  }
  Check(seven.Front.Count==6&&three.Front.Count==1,"qty");
  Check(Rules.NormalizeNumeric("9661")=="09661"&&Rules.NormalizeNumeric("9339.6")=="09339.6"&&Rules.NormalizeNumeric("9661.01")=="09661.01","Leading zero");
  Check(Rules.Modules("09339.6","")==1&&Rules.Modules("09661","2M")==1&&Rules.Modules("09662","2M")==2,"Module rule");
  foreach(var code in new[]{"09661","09661.01","09661.11","09661.14"}){
   var one=new Set{Start=15,End=21};
   one.Rows.Add(P("09339.6",1,"RJ45 Cat6 Netsafe UTP 110 outlet white"));
   one.Rows.Add(P(code,1,"Plate 1centrMx2M techn.white"));
   cat.Process(one);Console.WriteLine(one.Info);
   Check(one.Png!=null&&one.Plate.M==1&&one.Front.Single().M==1,code+" "+one.Error);
   File.WriteAllBytes(mode+"-"+code+".png",one.Png);
  }
 }
}
}
