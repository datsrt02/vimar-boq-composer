using System;using System.IO;using System.Linq;using System.Text;
namespace VimarBoq {
class Test {
 static void Check(bool b){if(!b)throw new Exception("test failed");}
 static void Main(string[] args){
 Console.OutputEncoding=Encoding.UTF8;
 Rules.Load();System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
 foreach(var c in "09001.0 14001.0 19005.0 20001.0 20008.0 30001.0".Split(' '))Check(Rules.Type(c)==Rules.Ignore);
 foreach(var c in "20001.01 20001.0.B 09001 20021.C".Split(' '))Check(Rules.Type(c)==Rules.Switch);
 Check(Rules.Type("20249.0")==Rules.Socket&&Rules.Type("22642.12")==Rules.Plate);
 Check(Rules.Modules("x","71mm 10A 230V")==0&&Rules.Modules("x","Test 2 M")==2&&Rules.Modules("x","7-module")==7);
 var b=new Book(args[0]);b.Analyze("BoQ_CTOC");var cat=new Catalog();
 foreach(var g in b.Groups){cat.Process(g);Console.WriteLine(g.Info);if(g.Png!=null)File.WriteAllBytes("Preview"+g.Start+".png",g.Png);}
 Check(cat.Photos.Count==7&&b.Groups.Count==2&&b.Groups[0].Front.Count==2&&b.Groups[1].Front.Count==4);

 Check(b.Export(args[1],true)==2);var reload=new Book(args[1]);reload.Analyze("BoQ_CTOC");Check(reload.Groups.All(g=>g.Existing));Console.WriteLine("PASS");
 }
}
}
