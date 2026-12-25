using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.IO.Compression;
using System.Xml.Linq;
using System.Text.RegularExpressions;
using System.Globalization;
using System.Drawing;

namespace VimarBoq {
class Book {
 static readonly XNamespace s="http://schemas.openxmlformats.org/spreadsheetml/2006/main",r="http://schemas.openxmlformats.org/officeDocument/2006/relationships",pr="http://schemas.openxmlformats.org/package/2006/relationships",x="http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing",a="http://schemas.openxmlformats.org/drawingml/2006/main",ct="http://schemas.openxmlformats.org/package/2006/content-types";
 public string FileName,Name; public List<Set> Groups=new List<Set>();
 public Dictionary<string,string> Sheets=new Dictionary<string,string>();
 byte[] raw;string sheetpath,dpath;XDocument sh,dr;
 static string RelPath(string p){int i=p.LastIndexOf('/')+1;return p.Substring(0,i)+"_rels/"+p.Substring(i)+".rels";}
 static string Target(XDocument doc,string origin,string id){
  var el=doc.Root.Elements().First(i=>(string)i.Attribute("Id")==id);
  if((string)el.Attribute("TargetMode")=="External")throw new InvalidDataException("Không hỗ trợ đối tượng ngoài tệp.");
  return new Uri(new Uri("https://local/"+origin),(string)el.Attribute("Target")).AbsolutePath.TrimStart('/');
 }
 static XDocument Read(ZipArchive z,string name){
  var e=z.GetEntry(name);if(e==null)return null;
  if(e.Length>150000000)throw new Exception("Thành phần Excel quá lớn.");
  using(var st=e.Open())return XDocument.Load(st,LoadOptions.PreserveWhitespace);
 }
 static double Number(string str,double fallback){double n;return double.TryParse(str,NumberStyles.Float,CultureInfo.InvariantCulture,out n)?n:fallback;}
 public Book(string file){
  FileName=Path.GetFullPath(file);
  using(var stream=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))using(var m=new MemoryStream()){
   if(stream.Length>150000000)throw new Exception("Vui lòng chọn tệp có dung lượng tối đa 150 MB.");stream.CopyTo(m);raw=m.ToArray();}
  using(var z=new ZipArchive(new MemoryStream(raw),ZipArchiveMode.Read)){
   var rels=Read(z,"xl/_rels/workbook.xml.rels");
   foreach(var sheet in Read(z,"xl/workbook.xml").Descendants(s+"sheet")){
    if(((string)sheet.Attribute("state")??"visible")!="visible")continue;
    string path=Target(rels,"xl/workbook.xml",(string)sheet.Attribute(r+"id"));
    if(path.Contains("/worksheets/"))Sheets.Add((string)sheet.Attribute("name"),path);
   }
   if(Sheets.Count==0)throw new Exception("Không có trang tính XLSX hiển thị.");
  }
 }
 static string Str(XElement t){return string.Concat(t.Descendants(s+"t").Where(i=>i.Parent.Name!=s+"rPh").Select(i=>i.Value));}
 static List<XElement> Hits(XDocument doc,Set g){
  return doc.Root.Elements().Where(i=>{
   XElement f=i.Element(x+"from");if(f==null||(int?)f.Element(x+"col")!=8)return false;
   int y=((int?)f.Element(x+"row")??-2)+1;
   if(y<g.Start||y>g.End)return false;
   var to=i.Element(x+"to");if(to!=null&&((int?)to.Element(x+"col")>9||(int?)to.Element(x+"row")>g.End))return false;
   return i.Element(x+"pic")!=null||(i.Element(x+"grpSp")!=null&&i.Descendants(x+"pic").Any());
  }).ToList();
 }
 public void Analyze(string name){
  Name=name;sheetpath=Sheets[name];Groups=new List<Set>();
  using(var z=new ZipArchive(new MemoryStream(raw),ZipArchiveMode.Read)){
   sh=Read(z,sheetpath);var strings=Read(z,"xl/sharedStrings.xml");
   var table=strings==null?new string[0]:strings.Root.Elements().Select(Str).ToArray();
   var rows=sh.Descendants(s+"row").ToDictionary(e=>(int)e.Attribute("r"));
   var data=new Dictionary<string,string>();var numeric=new HashSet<string>();
   foreach(var c in sh.Descendants(s+"c")){
    string addr=(string)c.Attribute("r");if(addr==null||!"ABCD".Contains(addr[0]))continue;
    string type=(string)c.Attribute("t");string v=(string)c.Element(s+"v")??"";
    if(type=="s"&&v!="")v=table[int.Parse(v)];if(type=="inlineStr")v=Str(c);
    if(type==null||type=="n")numeric.Add(addr);
    data[addr]=v.Trim();
   }
   Func<string,string> cell=k=>data.ContainsKey(k)?data[k]:"";
   int width=64;foreach(var col in sh.Descendants(s+"col"))if((int)col.Attribute("min")<=9&&(int)col.Attribute("max")>=9)width=(int)Math.Round(Number((string)col.Attribute("width"),9)*7);
   double defaultHeight=Number((string)sh.Root.Elements(s+"sheetFormatPr").Attributes("defaultRowHeight").FirstOrDefault(),15);
   var anchor=sh.Root.Element(s+"drawing");dpath=null;dr=null;
   if(anchor!=null){dpath=Target(Read(z,RelPath(sheetpath)),sheetpath,(string)anchor.Attribute(r+"id"));dr=Read(z,dpath);}
   var ranges=new Dictionary<int,int>();
   var codeRows=new SortedSet<int>(data.Keys.Where(k=>Regex.IsMatch(k,@"^B\d+$")&&cell(k)!="").Select(k=>int.Parse(k.Substring(1))));
   foreach(string letter in new[]{"I","A"}){
    foreach(var merge in sh.Descendants(s+"mergeCell")){
     Match m=Regex.Match((string)merge.Attribute("ref"),"^"+letter+@"(\d+):"+letter+@"(\d+)$");
     if(!m.Success)continue;
     int first=int.Parse(m.Groups[1].Value),last=int.Parse(m.Groups[2].Value);
     if(last<first||last-first>1500||!codeRows.GetViewBetween(first,last).Any())continue;
     if(!ranges.Any(pair=>first<=pair.Value&&last>=pair.Key))ranges[first]=last;
    }
   }
   foreach(var pair in ranges.OrderBy(i=>i.Key)){
    var g=new Set{Start=pair.Key,End=pair.Value,Width=width,Id=cell("A"+pair.Key),Name=cell("C"+pair.Key)};
    if(g.Id=="")g.Id=g.Start.ToString();if(g.Name=="")g.Name="Bộ "+g.Id;
    double height=0;
    for(int i=g.Start;i<=g.End;i++){
     var row=rows.ContainsKey(i)?rows[i]:null;
     double ht=row!=null&&(string)row.Attribute("hidden")=="1"?0:row==null?defaultHeight:Number((string)row.Attribute("ht"),defaultHeight);height+=ht;g.Heights.Add((long)(ht*12700));
     string code=cell("B"+i).ToUpperInvariant();if(code=="")continue;
     var p=new Part{Row=i,Code=code,Description=cell("C"+i),Type=Rules.Type(code)};
     if(numeric.Contains("B"+i)){
      p.Code=Rules.NormalizeNumeric(code);
      if(p.Code!=code){p.Type=Rules.Type(p.Code);g.Notes+="B"+i+" đã khôi phục mã "+p.Code+". ";}
     }
     if(p.Type==Rules.Switch&&!Rules.FixedSwitch(p.Code)&&numeric.Contains("B"+i)&&!code.Contains(".")&&p.Description.IndexOf("mechanism",StringComparison.OrdinalIgnoreCase)>=0)
       g.Error="B"+i+" là mã cơ dạng số. Kiểm tra đuôi .0 và lưu mã dạng Text.";
     double n=Number(cell("D"+i),0);p.Qty=n>=1&&n<=9999&&n==Math.Floor(n)?(int)n:0;
     g.Rows.Add(p);
    }
    g.Height=(int)Math.Round(height*4/3);if(g.Width<25||g.Height<25)g.Error="Vùng ảnh quá nhỏ hoặc đang bị ẩn.";
    g.Existing=dr!=null&&Hits(dr,g).Count>0;
    if(g.Rows.Count>0)Groups.Add(g);
   }
   if(Groups.Count==0)throw new Exception("Không thấy bộ thiết bị. Chọn sheet có ô gộp dọc cột I hoặc A và mã ở cột B.");
  }
 }
 static void Put(ZipArchive z,string name,XDocument doc){
  var old=z.GetEntry(name);if(old!=null)old.Delete();
  using(var stream=z.CreateEntry(name).Open())doc.Save(stream,SaveOptions.DisableFormatting);
 }
 static XElement Relation(string id,string kind,string target){return new XElement(pr+"Relationship",new XAttribute("Id",id),new XAttribute("Type",r.NamespaceName+"/"+kind),new XAttribute("Target",target));}
 static string Unique(XDocument rels){
  int n=1;var ids=new HashSet<string>(rels.Root.Elements().Select(i=>(string)i.Attribute("Id")));while(ids.Contains("rId"+n))n++;return "rId"+n;
 }
 static XElement Picture(Set g,int id,string rid){
  using(var ms=new MemoryStream(g.Png))using(var im=Image.FromStream(ms)){
   double k=Math.Min(g.Width*.83/im.Width,g.Height*.82/im.Height);
   long w=(long)(im.Width*k*9525),h=(long)(im.Height*k*9525);
   long dx=(g.Width*9525L-w)/2,dy=(g.Height*9525L-h)/2;
   int offset=0;while(offset<g.Heights.Count-1&&dy>=g.Heights[offset]){dy-=g.Heights[offset++];}var from=new XElement(x+"from",new XElement(x+"col",8),new XElement(x+"colOff",dx),new XElement(x+"row",g.Start-1+offset),new XElement(x+"rowOff",dy));
   var nv=new XElement(x+"nvPicPr",new XElement(x+"cNvPr",new XAttribute("id",id),new XAttribute("name","Vimar_I"+g.Start),new XAttribute("descr",g.Codes+" | "+string.Join(" + ",g.Front.Select(p=>p.Code)))),new XElement(x+"cNvPicPr",new XElement(a+"picLocks",new XAttribute("noChangeAspect","1"))));
   var fill=new XElement(x+"blipFill",new XElement(a+"blip",new XAttribute(XNamespace.Xmlns+"r",r),new XAttribute(r+"embed",rid)),new XElement(a+"stretch",new XElement(a+"fillRect")));
   var shape=new XElement(x+"spPr",new XElement(a+"prstGeom",new XAttribute("prst","rect"),new XElement(a+"avLst")));
   return new XElement(x+"oneCellAnchor",from,new XElement(x+"ext",new XAttribute("cx",w),new XAttribute("cy",h)),new XElement(x+"pic",nv,fill,shape),new XElement(x+"clientData"));
  }
 }
 public int Export(string target,bool replace){
  if(!target.EndsWith(".xlsx",StringComparison.OrdinalIgnoreCase)||File.Exists(target)||string.Equals(Path.GetFullPath(target),FileName,StringComparison.OrdinalIgnoreCase))throw new Exception("Chọn tên .xlsx mới, chưa tồn tại.");
  var valid=Groups.Where(g=>g.Png!=null&&g.Error==""&&(!g.Existing||replace)).ToList();
  if(valid.Count==0)throw new Exception("Không có ảnh để ghi. Nếu file đã có ảnh, hãy chọn thay ảnh cũ.");
  string temp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   File.WriteAllBytes(temp,raw);
   using(var z=ZipFile.Open(temp,ZipArchiveMode.Update)){
    string path=dpath;var content=Read(z,"[Content_Types].xml");bool update=false;
    if(!content.Root.Elements(ct+"Default").Any(i=>string.Equals((string)i.Attribute("Extension"),"png",StringComparison.OrdinalIgnoreCase))){
     content.Root.AddFirst(new XElement(ct+"Default",new XAttribute("Extension","png"),new XAttribute("ContentType","image/png")));update=true;
    }
    XDocument doc;
    if(path==null){
     int n=1;do{path="xl/drawings/drawing"+n++ +".xml";}while(z.GetEntry(path)!=null);
     doc=new XDocument(new XElement(x+"wsDr",new XAttribute(XNamespace.Xmlns+"xdr",x),new XAttribute(XNamespace.Xmlns+"a",a)));
     var rels=Read(z,RelPath(sheetpath))??new XDocument(new XElement(pr+"Relationships"));
     var id=Unique(rels);rels.Root.Add(Relation(id,"drawing","../drawings/"+Path.GetFileName(path)));Put(z,RelPath(sheetpath),rels);
     var sheet=new XDocument(sh);var node=new XElement(s+"drawing",new XAttribute(XNamespace.Xmlns+"r",r),new XAttribute(r+"id",id));
     var after=sheet.Root.Elements().FirstOrDefault(i=>new[]{"legacyDrawing","legacyDrawingHF","picture","oleObjects","controls","webPublishItems","tableParts","extLst"}.Contains(i.Name.LocalName));
     if(after!=null)after.AddBeforeSelf(node);else sheet.Root.Add(node);Put(z,sheetpath,sheet);
     content.Root.Add(new XElement(ct+"Override",new XAttribute("PartName","/"+path),new XAttribute("ContentType","application/vnd.openxmlformats-officedocument.drawing+xml")));update=true;
    }else doc=new XDocument(dr);
    if(update)Put(z,"[Content_Types].xml",content);
    var links=Read(z,RelPath(path))??new XDocument(new XElement(pr+"Relationships"));
    int max=doc.Descendants(x+"cNvPr").Select(i=>(int?)i.Attribute("id")??0).DefaultIfEmpty(0).Max();
    var media=new Dictionary<byte[],string>();
    if(replace)foreach(var g in valid)foreach(var old in Hits(doc,g))old.Remove();
    foreach(var g in valid){
     string earlier;
     if(media.TryGetValue(g.Png,out earlier)){doc.Root.Add(Picture(g,++max,earlier));continue;}
     string name="vimar_"+Path.GetFileNameWithoutExtension(sheetpath)+"_I"+g.Start+".png";
     var existing=z.GetEntry("xl/media/"+name);string rid=null;
     if(existing!=null){
      var rel=links.Root.Elements().FirstOrDefault(i=>(string)i.Attribute("Target")=="../media/"+name);
      if(rel!=null&&!doc.Descendants(a+"blip").Any(i=>(string)i.Attribute(r+"embed")==(string)rel.Attribute("Id"))){rid=(string)rel.Attribute("Id");existing.Delete();}
      else name="vimar_"+Guid.NewGuid().ToString("N")+".png";
     }
     using(var str=z.CreateEntry("xl/media/"+name,CompressionLevel.NoCompression).Open())str.Write(g.Png,0,g.Png.Length);
     if(rid==null){rid=Unique(links);links.Root.Add(Relation(rid,"image","../media/"+name));}
     media[g.Png]=rid;doc.Root.Add(Picture(g,++max,rid));
    }
    Put(z,path,doc);Put(z,RelPath(path),links);
   }
   File.Move(temp,target);return valid.Count;
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
}
}
