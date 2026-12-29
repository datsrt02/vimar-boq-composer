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
 public InputColumns Columns {get;private set;}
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
  int index=g.Columns.ImageIndex;
  return doc.Root.Elements().Where(i=>{
   XElement f=i.Element(x+"from");if(f==null||(int?)f.Element(x+"col")!=index)return false;
   int y=((int?)f.Element(x+"row")??-2)+1;
   if(y<g.Start||y>g.End)return false;
   var to=i.Element(x+"to");if(to!=null&&((int?)to.Element(x+"col")>index+1||(int?)to.Element(x+"row")>g.End))return false;
   return i.Element(x+"pic")!=null||(i.Element(x+"grpSp")!=null&&i.Descendants(x+"pic").Any());
  }).ToList();
 }
 public void Analyze(string name){Analyze(name,InputColumns.Default);}
 public void Analyze(string name,InputColumns columns){
  Columns=columns;
  Name=name;sheetpath=Sheets[name];Groups=new List<Set>();
  using(var z=new ZipArchive(new MemoryStream(raw),ZipArchiveMode.Read)){
   sh=Read(z,sheetpath);var strings=Read(z,"xl/sharedStrings.xml");
   var table=strings==null?new string[0]:strings.Root.Elements().Select(Str).ToArray();
   var rows=sh.Descendants(s+"row").ToDictionary(e=>(int)e.Attribute("r"));
   var data=new Dictionary<string,string>();var numeric=new HashSet<string>();
   var fields=new HashSet<string>{"A","C",columns.Code,columns.Quantity};
   var codeRows=new SortedSet<int>();
   foreach(var c in sh.Descendants(s+"c")){
    string addr=(string)c.Attribute("r");if(string.IsNullOrEmpty(addr))continue;
    int split=0;
    while(split<addr.Length&&addr[split]>='A'&&addr[split]<='Z')split++;
    string col=addr.Substring(0,split);
    if(!fields.Contains(col))continue;
    string type=(string)c.Attribute("t");string v=(string)c.Element(s+"v")??"";
    if(type=="s"&&v!="")v=table[int.Parse(v)];if(type=="inlineStr")v=Str(c);
    if(col==columns.Code&&(type==null||type=="n"))numeric.Add(addr);
    data[addr]=v.Trim();
    int index;
    if(col==columns.Code&&data[addr]!=""&&int.TryParse(addr.Substring(split),out index))codeRows.Add(index);
   }
   Func<string,string> cell=k=>data.ContainsKey(k)?data[k]:"";
   var format=sh.Root.Elements(s+"sheetFormatPr");
   double defaultHeight=Number((string)format.Attributes("defaultRowHeight").FirstOrDefault(),15);
   double widthChars=Number((string)format.Attributes("defaultColWidth").FirstOrDefault(),64.0/7);
   int imageNumber=columns.ImageIndex+1; // Worksheet column definitions are one-based.
   foreach(var col in sh.Descendants(s+"col")){
    if((int)col.Attribute("min")>imageNumber||(int)col.Attribute("max")<imageNumber)continue;
    widthChars=(bool?)col.Attribute("hidden")==true?0:Number((string)col.Attribute("width"),widthChars);
   }
   int width=(int)Math.Round(widthChars*7);
   var anchor=sh.Root.Element(s+"drawing");dpath=null;dr=null;
   if(anchor!=null){dpath=Target(Read(z,RelPath(sheetpath)),sheetpath,(string)anchor.Attribute(r+"id"));dr=Read(z,dpath);}
   var ranges=new Dictionary<int,int>();
   foreach(string letter in columns.UseId?new[]{columns.Image,"A"}:new[]{columns.Image}){
    foreach(var merge in sh.Descendants(s+"mergeCell")){
     Match m=Regex.Match((string)merge.Attribute("ref"),"^"+letter+@"(\d+):"+letter+@"(\d+)$");
     if(!m.Success)continue;
     int first=int.Parse(m.Groups[1].Value),last=int.Parse(m.Groups[2].Value);
     if(last<first||last-first>1500||!codeRows.GetViewBetween(first,last).Any())continue;
     if(!ranges.Any(pair=>first<=pair.Value&&last>=pair.Key))ranges[first]=last;
    }
   }
   foreach(var pair in ranges.OrderBy(i=>i.Key)){
    var g=new Set{Columns=columns,Start=pair.Key,End=pair.Value,Width=width,
     Id=columns.UseId?cell("A"+pair.Key):"",Name=cell((columns.UseDescription?"C":columns.Code)+pair.Key)};
    if(g.Id=="")g.Id=g.Start.ToString();if(g.Name=="")g.Name="Bộ "+g.Id;
    double height=0;
    for(int i=g.Start;i<=g.End;i++){
     var row=rows.ContainsKey(i)?rows[i]:null;
     double ht=row!=null&&(string)row.Attribute("hidden")=="1"?0:row==null?defaultHeight:Number((string)row.Attribute("ht"),defaultHeight);height+=ht;g.Heights.Add((long)(ht*12700));
     string address=columns.Code+i;
     string code=cell(address).ToUpperInvariant();if(code=="")continue;
     var p=new Part{Row=i,Code=code,Description=columns.UseDescription?cell("C"+i):"",Type=Rules.Type(code)};
     if(numeric.Contains(address)){
      p.Code=Rules.NormalizeNumeric(code);
      if(p.Code!=code){p.Type=Rules.Type(p.Code);g.Notes+=address+" đã khôi phục mã "+p.Code+". ";}
     }
     if(p.Type==Rules.Switch&&!Rules.FixedSwitch(p.Code)&&numeric.Contains(address)&&!code.Contains(".")&&p.Description.IndexOf("mechanism",StringComparison.OrdinalIgnoreCase)>=0)
       g.Error=address+" là mã cơ dạng số. Kiểm tra đuôi .0 và lưu mã dạng Text.";
     double n=Number(cell(columns.Quantity+i),0);p.Qty=n>=1&&n<=9999&&n==Math.Floor(n)?(int)n:0;
     g.Rows.Add(p);
    }
    g.Height=(int)Math.Round(height*4/3);if(g.Width<25||g.Height<25)g.Error="Vùng ảnh "+g.Area+" quá nhỏ hoặc đang bị ẩn.";
    g.Existing=dr!=null&&Hits(dr,g).Count>0;
    if(g.Rows.Count>0)Groups.Add(g);
   }
   if(Groups.Count==0)throw new Exception("Không thấy bộ thiết bị. Kiểm tra cột mã "+columns.Code+" và ô gộp dọc ở cột "+columns.Image+(columns.UseId?" hoặc A.":"."));
   if(!Groups.SelectMany(g=>g.Rows).Any(p=>cell(columns.Quantity+p.Row)!=""))
    throw new Exception("Cột "+columns.Quantity+" trống ở các dòng có mã. Hãy kiểm tra cột số lượng.");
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
  // Use the original aspect ratio for identical Excel placement at every resolution.
  using(var ms=new MemoryStream(g.Png))using(var im=Image.FromStream(ms)){
   double k=Math.Min(g.Width*.83/im.Width,g.Height*.82/im.Height);
   long w=(long)(im.Width*k*9525),h=(long)(im.Height*k*9525);
   long dx=(g.Width*9525L-w)/2,dy=(g.Height*9525L-h)/2;
   int offset=0;while(offset<g.Heights.Count-1&&dy>=g.Heights[offset]){dy-=g.Heights[offset++];}var from=new XElement(x+"from",new XElement(x+"col",g.Columns.ImageIndex),new XElement(x+"colOff",dx),new XElement(x+"row",g.Start-1+offset),new XElement(x+"rowOff",dy));
   var nv=new XElement(x+"nvPicPr",new XElement(x+"cNvPr",new XAttribute("id",id),new XAttribute("name","Vimar_"+g.ImageCell),new XAttribute("descr",g.Codes+" | "+string.Join(" + ",g.Front.Select(p=>p.Code)))),new XElement(x+"cNvPicPr",new XElement(a+"picLocks",new XAttribute("noChangeAspect","1"))));
   var fill=new XElement(x+"blipFill",new XElement(a+"blip",new XAttribute(XNamespace.Xmlns+"r",r),new XAttribute(r+"embed",rid)),new XElement(a+"stretch",new XElement(a+"fillRect")));
   var shape=new XElement(x+"spPr",new XElement(a+"prstGeom",new XAttribute("prst","rect"),new XElement(a+"avLst")));
   return new XElement(x+"oneCellAnchor",from,new XElement(x+"ext",new XAttribute("cx",w),new XAttribute("cy",h)),new XElement(x+"pic",nv,fill,shape),new XElement(x+"clientData"));
  }
 }
 // A named expression lets a later export remove our warning without changing cell styles.
 const string MismatchFormula="N(\"VimarBoQ.ModuleMismatch\")=0";
 static int YellowFormat(ZipArchive z){
  const string workbook="xl/workbook.xml";
  var rels=Read(z,RelPath(workbook));
  var link=rels.Root.Elements().FirstOrDefault(e=>(string)e.Attribute("Type")==r.NamespaceName+"/styles");
  string path;
  XDocument styles;
  if(link==null){
   path="xl/styles.xml";
   rels.Root.Add(Relation(Unique(rels),"styles","styles.xml"));Put(z,RelPath(workbook),rels);
   var types=Read(z,"[Content_Types].xml");
   types.Root.Add(new XElement(ct+"Override",new XAttribute("PartName","/"+path),new XAttribute("ContentType","application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml")));
   Put(z,"[Content_Types].xml",types);
   styles=new XDocument(new XElement(s+"styleSheet"));
  }else{
   path=Target(rels,workbook,(string)link.Attribute("Id"));
   styles=Read(z,path);
  }
  var formats=styles.Root.Element(s+"dxfs");
  if(formats==null){
   formats=new XElement(s+"dxfs");
   var next=styles.Root.Elements().FirstOrDefault(e=>e.Name==s+"tableStyles"||e.Name==s+"colors"||e.Name==s+"extLst");
   if(next==null)styles.Root.Add(formats);else next.AddBeforeSelf(formats);
  }
  var yellow=new XElement(s+"dxf",new XElement(s+"fill",new XElement(s+"patternFill",new XElement(s+"bgColor",new XAttribute("rgb","FFFFFF00")))));
  var items=formats.Elements(s+"dxf").ToList();
  int id=items.FindIndex(e=>XNode.DeepEquals(e,yellow));
  if(id>=0)return id;
  formats.Add(yellow);formats.SetAttributeValue("count",items.Count+1);
  Put(z,path,styles);return items.Count;
 }
 static bool Highlight(ZipArchive z,XDocument sheet,List<Set> mismatches){
  bool changed=false;
  foreach(var block in sheet.Root.Elements(s+"conditionalFormatting").ToList()){
   var old=block.Elements(s+"cfRule").Where(e=>(string)e.Element(s+"formula")==MismatchFormula).ToList();
   if(old.Count==0)continue;
   old.Remove();changed=true;
   if(!block.Elements(s+"cfRule").Any())block.Remove();
  }
  if(mismatches.Count==0)return changed;
  // Give the warning precedence over existing fills, keeping other rules in order.
  var priorities=sheet.Descendants().Where(e=>e.Name.LocalName=="cfRule").Attributes("priority").ToList();
  if(priorities.Any(p=>(int)p==1))foreach(var p in priorities)p.SetValue((int)p+1);
  var ranges=mismatches.Select(g=>"A"+g.Start+":"+g.Columns.Image+g.End).ToList();
  foreach(string col in mismatches[0].Columns.ExtraHighlights)
   ranges.AddRange(mismatches.Select(g=>col+g.Start+":"+col+g.End));
  var warning=new XElement(s+"conditionalFormatting",new XAttribute("sqref",string.Join(" ",ranges)),
   new XElement(s+"cfRule",new XAttribute("type","expression"),new XAttribute("dxfId",YellowFormat(z)),
    new XAttribute("priority",1),new XElement(s+"formula",MismatchFormula)));
  // Analyze requires mergeCells. Only phoneticPr may come between merges and formatting.
  var anchor=sheet.Root.Element(s+"phoneticPr")??sheet.Root.Element(s+"mergeCells");
  anchor.AddAfterSelf(warning);
  return true;
 }
 public int Export(string target,bool replace,ImageQuality quality=ImageQuality.High){
  if(!target.EndsWith(".xlsx",StringComparison.OrdinalIgnoreCase)||File.Exists(target)||string.Equals(Path.GetFullPath(target),FileName,StringComparison.OrdinalIgnoreCase))throw new Exception("Chọn tên .xlsx mới, chưa tồn tại.");
  var valid=Groups.Where(g=>g.CanInsert(replace)).ToList();
  var mismatches=Groups.Where(g=>g.ModuleMismatch).ToList();
  if(valid.Count==0&&mismatches.Count==0)throw new Exception("Không có ảnh để ghi. Nếu file đã có ảnh, hãy chọn thay ảnh cũ.");
  string temp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   File.WriteAllBytes(temp,raw);
   using(var z=ZipFile.Open(temp,ZipArchiveMode.Update)){
    var sheet=new XDocument(sh);
    bool changed=Highlight(z,sheet,mismatches);
    if(valid.Count>0)WritePictures(z,sheet,valid,replace,quality);
    if(changed||(valid.Count>0&&dpath==null))Put(z,sheetpath,sheet);
   }
   File.Move(temp,target);return valid.Count;
  }finally{if(File.Exists(temp))File.Delete(temp);}
 }
 void WritePictures(ZipArchive z,XDocument sheet,List<Set> valid,bool replace,ImageQuality quality){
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
     var node=new XElement(s+"drawing",new XAttribute(XNamespace.Xmlns+"r",r),new XAttribute(r+"id",id));
     var after=sheet.Root.Elements().FirstOrDefault(i=>new[]{"legacyDrawing","legacyDrawingHF","picture","oleObjects","controls","webPublishItems","tableParts","extLst"}.Contains(i.Name.LocalName));
     if(after!=null)after.AddBeforeSelf(node);else sheet.Root.Add(node);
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
     string name="vimar_"+Path.GetFileNameWithoutExtension(sheetpath)+"_"+g.ImageCell+".png";
     var existing=z.GetEntry("xl/media/"+name);string rid=null;
     if(existing!=null){
      var rel=links.Root.Elements().FirstOrDefault(i=>(string)i.Attribute("Target")=="../media/"+name);
      if(rel!=null&&!doc.Descendants(a+"blip").Any(i=>(string)i.Attribute(r+"embed")==(string)rel.Attribute("Id"))){rid=(string)rel.Attribute("Id");existing.Delete();}
      else name="vimar_"+Guid.NewGuid().ToString("N")+".png";
     }
     byte[] png=Renderer.OutputPng(g.Png,quality);
     using(var str=z.CreateEntry("xl/media/"+name,CompressionLevel.NoCompression).Open())str.Write(png,0,png.Length);
     if(rid==null){rid=Unique(links);links.Root.Add(Relation(rid,"image","../media/"+name));}
     media[g.Png]=rid;doc.Root.Add(Picture(g,++max,rid));
    }
    Put(z,path,doc);Put(z,RelPath(path),links);
 }
}
}
