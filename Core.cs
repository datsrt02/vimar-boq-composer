using System;
using System.Linq;
using System.IO;
using System.Net;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace VimarBoq {
class Part {
 public int Row, M, Qty; public string Code, Type, Description, Source="";
 public string Label { get {return Code+"  ·  "+(M==0?"?":M.ToString())+"M";} }
}
class Set {
 public List<long> Heights=new List<long>(); public int Start,End,Width,Height; public string Name,Id,Error="",Notes="";
 public List<Part> Rows=new List<Part>(), Front=new List<Part>();
 public Part Plate; public byte[] Png; public bool Existing;
 public bool Retryable;
 public List<Set> Sections=new List<Set>();
 public string PlateLabel {get{return Sections.Count==0?(Plate==null?"—":Plate.M.ToString()):string.Join("+",Sections.Select(z=>z.Plate.M.ToString()));}}
 public string Codes {get{return Sections.Count==0?(Plate==null?"":Plate.Code):string.Join(" + ",Sections.Select(z=>z.Plate.Code));}}
 public int SectionIndex(int index){
  if(Sections.Count==0)return 0;
  for(int i=0;i<Sections.Count;i++){index-=Sections[i].Front.Count;if(index<0)return i;}
  return -1;
 }
 public string Area { get{return "I"+Start+":I"+End;} }
 public string Status {get{return Error!=""?"Cần kiểm tra":Png==null?"Chưa ghép":Existing?"Thay ảnh cũ":"Ảnh mới";}}
 public string Info {
 get {
 var s=new StringBuilder();
 if(Error!="")s.AppendLine(Error);
 s.AppendLine(Area+"   •   "+(Existing?"Có ảnh trong file gốc":"Chưa có ảnh"));
 foreach(var p in Rows) s.AppendLine("B"+p.Row+"    "+p.Code+"  × "+p.Qty+"    "+p.Type+(p.Type==Rules.Ignore?"":"   "+(p.M==0?"?":p.M.ToString())+"M   "+p.Source));
 s.Append(Notes);return s.ToString();}}
}
static class Rules {
 public const string Plate="Mặt che",Ignore="Bỏ qua",Switch="Công tắc",Socket="Ổ cắm",Special="Thiết bị";
 static Dictionary<string,string> exact=new Dictionary<string,string>{{"09661",Plate},{"09339.6",Socket}};
 // The 2M in "1centrMx2M" is the mounting box, not the usable aperture.
 public static int CoverModules(string code){
  if(code.StartsWith("09911",StringComparison.Ordinal))return 2;
  if(code.StartsWith("09913",StringComparison.Ordinal))return 3;
  if(code.StartsWith("09914",StringComparison.Ordinal))return 4;
  return 0;
 }
 public static string PhotoCode(string code){
  return code=="09661"||(code.Length==5&&CoverModules(code)>0)?code+".01":code;
 }
 static bool IsCentralPlate(string code){return Regex.IsMatch(code,@"^09661(?:\.\d{2})?$");}
 public static string NormalizeNumeric(string raw){
  if(Regex.IsMatch(raw,@"^(?:9290|9339|9388|9041|991[134])(?:\.\d+)?$"))return "0"+raw;
  decimal n;
  if(decimal.TryParse(raw,NumberStyles.Float,CultureInfo.InvariantCulture,out n)){
   if(n==9339.6m)return "09339.6";
   if(n==9661m)return "09661";
   if(n>9661m&&n<9662m&&n*100==decimal.Truncate(n*100))
    return "0"+n.ToString("0.00",CultureInfo.InvariantCulture);
  }
  return Regex.IsMatch(raw,@"^90\d{2}$")?"0"+raw:raw;
 }
 static Dictionary<string,int> module=new Dictionary<string,int>{{"20388",1},{"19257.M",2},{"19001.M",1},{"14249",3},{"09248",2},{"09257",2},{"09662.01",2},{"09673.01",3},{"20022",2},{"20257",2},{"20292.AC.15",1},{"22657.12",7}};
 class Pattern { public Regex Match; public string Type; public int FixedModules; }
 static List<Pattern> patterns=new List<Pattern>();
 public static bool Is751(string code){return Regex.IsMatch(code,@"^(?:19751|14751|20751)(?:\.|$)");}
 public static bool FixedSwitch(string code){return Is751(code)||Indicator(code)||Regex.IsMatch(code,@"^(?:09|14|19|20)(?:388|041)");}
 static bool Indicator(string code){return Regex.IsMatch(code,@"^(?:14|19|20)386");}
 public static bool ThreeModuleSocket(string code){return Regex.IsMatch(code,@"^(?:09|14|19|20)290");}
 static Pattern MatchRule(string code){return patterns.FirstOrDefault(p=>p.Match.IsMatch(code));}
 public static void Load(){
  var f=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"VimarRules.txt");
  if(!File.Exists(f))return;
  var types=new Dictionary<string,string>{{"PLATE",Plate},{"SWITCH",Switch},{"SOCKET",Socket},{"INCLUDE",Special},{"IGNORE",Ignore}};
  foreach(var raw in File.ReadAllLines(f,Encoding.UTF8)){
   var line=raw.Trim().ToUpperInvariant(); if(line==""||line.StartsWith("#"))continue;
   var a=Regex.Split(line,@"\s+"); int n=0;
   if(a.Length<2||a.Length>3||!types.ContainsKey(a[1])||(a.Length==3&&(!int.TryParse(a[2],out n)||n<1||n>24)))throw new Exception("Dòng sai trong VimarRules.txt — "+line);
   if(a[0].Contains("**")){
    var pattern=string.Join(".*",a[0].Split(new[]{"**"},StringSplitOptions.None).Select(Regex.Escape));
    patterns.Add(new Pattern{Match=new Regex("^"+pattern+"$",RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(100)),Type=types[a[1]],FixedModules=n});
   }else{
    // Accept the previous 20388 INCLUDE 1 entry beside an upgraded EXE.
    exact[a[0]]=a[0]=="20388"&&a[1]=="INCLUDE"&&n==1?Switch:types[a[1]];
    if(n>0)module[a[0]]=n;
   }
  }
 }
 public static string Type(string code){
  if(code=="ET257"||code=="S3157")return Ignore;
  bool sw=FixedSwitch(code)||Regex.IsMatch(code,"^(090|140|190|200|300)");
  if(sw&&code.EndsWith(".0",StringComparison.Ordinal))return Ignore;
  if(exact.ContainsKey(code))return exact[code];
  if(Indicator(code))return Switch;
  if(ThreeModuleSocket(code))return Socket;
  if(IsCentralPlate(code)||CoverModules(code)>0)return Plate;
  if(code.Contains("339")&&!FixedSwitch(code))return Socket;
  var rule=MatchRule(code);
  if(rule!=null && (rule.Type==Ignore||rule.FixedModules>0))return rule.Type;
  if(FixedSwitch(code))return Switch;
  if(rule!=null)return rule.Type;
  if(Regex.IsMatch(code,@"(642|653|654|657|648|649|662|673|674|677)\."))return Plate;
  if(Regex.IsMatch(code,"249|248|257|292|320"))return Socket;
  return sw?Switch:Ignore;
 }
 public static int Modules(string code,string desc){
  if(ThreeModuleSocket(code))return 3;
  if(IsCentralPlate(code)||Indicator(code))return 1;
  int cover=CoverModules(code);
  if(cover>0)return cover;
  if(code.Contains("339"))return 1;
  var rule=MatchRule(code);
  if(!exact.ContainsKey(code)&&rule!=null&&rule.FixedModules>0)return rule.FixedModules;
  if(FixedSwitch(code))return 1;
  var ms=Regex.Matches(desc,@"(?<![\p{L}\d.,])([1-9]\d?)\s*(?:-\s*)?M(?:ODULES?)?(?![\p{L}\d])",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
  var nums=ms.Cast<Match>().Select(m=>int.Parse(m.Groups[1].Value)).Distinct().ToList();
  if(nums.Count>1||Regex.IsMatch(desc,@"\d\s*[xX×+]\s*\d+\s*M\b"))throw new Exception(code+" có nhiều vùng module. Cần kiểm tra bố cục.");
  return nums.Count==1?nums[0]:module.ContainsKey(code)?module[code]:0;
 }
}
class Catalog {
 public CancellationToken Token;
 public Dictionary<string,byte[]> Photos=new Dictionary<string,byte[]>();
 public Dictionary<string,string> Sources=new Dictionary<string,string>(),Fail=new Dictionary<string,string>();
 Dictionary<string,int> sizes=new Dictionary<string,int>();
 public Action<string> Log=delegate{};
 readonly VimarWeb web=new VimarWeb();
 public static string ImageUrl(string html){
  Match m=Regex.Match(html,@"https://www\.vimar\.com/irj/go/km/docs/z_catalogo/MAIN_IMAGE/[^""'\s<>?#]+?\.(?:jpe?g|png)\b",RegexOptions.IgnoreCase);
  if(!m.Success)throw new Exception("Không tìm thấy ảnh chính JPG/PNG trên Vimar.");
  return m.Value;
 }
 public static int WebModules(string html){
  string t=Regex.Replace(WebUtility.HtmlDecode(html),"<[^>]+>"," ");
  var m=Regex.Match(t,@"Number of modules\s*\(module system\)\s*(\d{1,2})\b",RegexOptions.IgnoreCase);
  if(m.Success)return int.Parse(m.Groups[1].Value);
  var title=Regex.Match(html,@"<title>([^<]+)</title>",RegexOptions.IgnoreCase);
  if(title.Success)try{return Rules.Modules("",WebUtility.HtmlDecode(title.Groups[1].Value));}catch{}
  return 0;
 }
 public void Get(Part p){
  string original=p.Code;
  var c=Rules.PhotoCode(original);
  if(!Regex.IsMatch(c,@"^[A-Z0-9][A-Z0-9._-]{0,55}$")||c.Contains(".."))throw new Exception("Mã không hợp lệ: "+c);
  if(Fail.ContainsKey(c))throw new Exception(Fail[c]);
  Token.ThrowIfCancellationRequested();
  if(!Photos.ContainsKey(c)){
   Log("Đang tải từ Vimar  ·  "+c);
   string stage="trang sản phẩm";
   try{
    string page="https://www.vimar.com/en/int/catalog/product/index/code/"+Uri.EscapeDataString(c);
    string direct;int moduleCount;
    byte[] data=null;
    if(web.Lookup(c,out direct,out moduleCount)&&(moduleCount>0||p.M!=0)){
     stage="ảnh sản phẩm";
     try{data=web.Download(direct,page,Token);}
     catch(WebFailure e){if(e.Status!=404&&e.Status!=410)throw;}
    }
    if(data==null){
     stage="trang sản phẩm";
     string html=Encoding.UTF8.GetString(web.Download(page,null,Token));
     var title=Regex.Match(html,@"<title>([^<]+)</title>",RegexOptions.IgnoreCase);
     if(!title.Success||!Regex.IsMatch(title.Groups[1].Value,@"(?<![\w.])"+Regex.Escape(c)+@"(?![\w.])",RegexOptions.IgnoreCase))
       throw new Exception("Không xác nhận được mã trên trang Vimar.");
     moduleCount=WebModules(html);
     string url=ImageUrl(html);stage="ảnh sản phẩm";
     data=web.Download(url,page,Token);
    }
    Check(data);sizes[c]=moduleCount;
    Photos[c]=data;Sources[c]="Vimar · trực tuyến";
   }catch(Exception ex){
    Token.ThrowIfCancellationRequested();
    Fail[c]=c+" — Lỗi tải "+stage+". "+ex.Message;
    throw new IOException(Fail[c],ex);
   }
  }
  p.Source=Sources[c];if(p.M==0)p.M=sizes[c];
  if(c!=original){

   p.Source="Ảnh trắng "+c+" (mặc định) · "+p.Source;
  }
  if(p.M<1||p.M>24)throw new Exception("Cần ghi số module (1M, 2M…) ở C"+p.Row+" cho "+c+".");
 }
 static void Check(byte[] b){using(var m=new MemoryStream(b))using(var a=Image.FromStream(m,false,true))if(a.Width<20||a.Height<20||a.Width*(long)a.Height>50000000)throw new Exception("Kích thước ảnh ngoài giới hạn.");}
 public void Process(Set g){
  try{
   if(g.Error!="")return;
   g.Retryable=false;g.Front.Clear();g.Sections.Clear();g.Png=null;
   var plates=g.Rows.Where(p=>p.Type==Rules.Plate).ToList();
   if(plates.Count>1){
    var parts=new List<Set>();int prev=-1;
    foreach(var p in g.Rows){
     if(prev<0||p.Row>prev+1)parts.Add(new Set{Start=p.Row});
     parts.Last().Rows.Add(p);parts.Last().End=p.Row;prev=p.Row;
    }
    parts.RemoveAll(z=>z.Rows.All(p=>p.Type==Rules.Ignore));
    if(parts.Count!=plates.Count||parts.Count>6||parts.Any(z=>z.Rows.Count(p=>p.Type==Rules.Plate)!=1))
      throw new Exception("Có nhiều mặt che. Tách từng cụm thiết bị và mặt che bằng một dòng trống ở cột B.");
    foreach(var z in parts){
     Process(z);
     if(z.Png==null)throw new Exception("B"+z.Start+"–B"+z.End+"  "+z.Error);
    }
    g.Sections=parts;g.Plate=parts[0].Plate;
    g.Front=parts.SelectMany(z=>z.Front).ToList();
    Compose(g);return;
   }
   if(plates.Count!=1||plates[0].Qty!=1)throw new Exception("Cần đúng một mặt che, số lượng 1.");
   g.Plate=plates[0];
   foreach(var p in g.Rows.Where(p=>p.Type!=Rules.Ignore)){
    if(p.Qty<1||p.Qty>24)throw new Exception("Kiểm tra số lượng D"+p.Row+" của "+p.Code);
    p.M=Rules.Modules(p.Code,p.Description);
    if(p.M==0)Get(p);
    if(p.Type!=Rules.Plate)for(int i=0;i<p.Qty;i++)g.Front.Add(p);
   }
   int total=g.Front.Sum(p=>p.M);
   if(total!=g.Plate.M)throw new Exception("Tổng thiết bị "+total+"M, mặt che "+g.Plate.M+"M. Kiểm tra mã và số lượng.");
   foreach(var p in g.Rows.Where(p=>p.Type!=Rules.Ignore))Get(p);
   Compose(g);
  }catch(OperationCanceledException){throw;}catch(Exception ex){g.Error=ex.Message;g.Retryable=g.Rows.Any(p=>p.Type!=Rules.Ignore&&Fail.ContainsKey(Rules.PhotoCode(p.Code)));}
 }
 Dictionary<string,byte[]> composed=new Dictionary<string,byte[]>();
 public void Compose(Set g){
  if(g.Sections.Count>0){
   int start=0;
   foreach(var z in g.Sections){
    z.Front=g.Front.GetRange(start,z.Front.Count);start+=z.Front.Count;
    if(z.Front.Sum(p=>p.M)!=z.Plate.M)throw new Exception("Không thể chuyển thiết bị sang mặt che khác.");
    Compose(z);
   }
   g.Png=Renderer.Stack(g.Sections);return;
  }
  var key=g.Plate.Code+"|"+string.Join("|",g.Front.Select(p=>p.Code+":"+p.M));
  byte[] image;if(!composed.TryGetValue(key,out image)){image=Renderer.Make(g,Photos);composed[key]=image;}
  g.Png=image;
 }
}
}
