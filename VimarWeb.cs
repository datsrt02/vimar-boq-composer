using System;
using System.Net;
using System.IO;
using System.Threading;
using System.Collections.Generic;
using System.Net.Cache;
using System.Text.RegularExpressions;
using System.Diagnostics;

namespace VimarBoq {
sealed class WebFailure : IOException {
 public readonly int Status;
 public WebFailure(int code):base("HTTP "+code+" — "+Explain(code)){Status=code;}
 static string Explain(int code){
  if(code==403)return "Vimar từ chối yêu cầu. Chờ một lúc rồi bấm Thử lại ảnh lỗi.";
  if(code==429)return "Vimar giới hạn lượt tải. Vui lòng thử lại sau.";
  if(code==404 || code==410)return "Kiểm tra mã và hậu tố trên Vimar.";
  return "Không tải được dữ liệu từ Vimar.";
 }
}
sealed class VimarWeb {
 const string Host="https://www.vimar.com/";
 const string Base=Host+"irj/go/km/docs/z_catalogo/MAIN_IMAGE/";
 readonly Dictionary<string,string[]> links=new Dictionary<string,string[]>();
 readonly CookieContainer session=new CookieContainer();
 readonly Stopwatch sinceStart=Stopwatch.StartNew();
 long next;
 bool alternate;
 public VimarWeb(){
  using(var input=typeof(VimarWeb).Assembly.GetManifestResourceStream("VimarLinks.txt")){
   if(input==null)return;
   using(var reader=new StreamReader(input)){
    string line;
    while((line=reader.ReadLine())!=null){
     var fields=line.Split(' ');
     if(fields.Length==3 && fields[2].StartsWith(fields[0].Replace('.','_')+"-",StringComparison.OrdinalIgnoreCase)
       &&Regex.IsMatch(fields[2],@"^[a-zA-Z0-9._-]+\.(?:jpg|jpeg|png)$"))links[fields[0]]=fields;
    }
   }
  }
 }
 public bool Lookup(string code,out string url,out int modules){
  string[] row;url=null;modules=0;
  if(!links.TryGetValue(code,out row))return false;
  url=Base+row[2];int.TryParse(row[1],out modules);return true;
 }
 static bool Transient(int status){return status==408||status==500||status==502||status==503||status==504;}
 public byte[] Download(string url,string page,CancellationToken token){
  if(!url.StartsWith(Host,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Địa chỉ ngoài Vimar.");
  for(int attempt=0;;attempt++){
   token.ThrowIfCancellationRequested();
   long wait=next-sinceStart.ElapsedMilliseconds;
   if(wait>0&&token.WaitHandle.WaitOne((int)wait))token.ThrowIfCancellationRequested();
   next=sinceStart.ElapsedMilliseconds+700;
   try{
    if(!alternate)try{return Native(url,page,token);}
    catch(WebException e){
     token.ThrowIfCancellationRequested();
     if(e.Response!=null)using(var resp=(HttpWebResponse)e.Response)throw new WebFailure((int)resp.StatusCode);
     if(!Transfer.Available)throw;
     alternate=true;
    }
    return Transfer.Get(url,page,token);
   }catch(WebFailure e){
    if(attempt>=1||!Transient(e.Status))throw;
   }catch(WebException e){
    if(attempt>=1||(e.Status!=WebExceptionStatus.Timeout && e.Status!=WebExceptionStatus.ConnectionClosed&&e.Status!=WebExceptionStatus.ReceiveFailure))throw;
   }
   next=sinceStart.ElapsedMilliseconds+2200;
  }
 }
 byte[] Native(string url,string page,CancellationToken token){
  var q=(HttpWebRequest)WebRequest.Create(url);q.AllowAutoRedirect=false;
  q.CachePolicy=new RequestCachePolicy(RequestCacheLevel.BypassCache);
  q.CookieContainer=session;q.KeepAlive=true;q.Timeout=18000;q.ReadWriteTimeout=18000;
  q.UserAgent="Mozilla/5.0 (Windows NT 10.0; Win64; x64) VimarBoQ/1.0.0";
  q.Accept=page==null?"text/html,application/xhtml+xml":"image/jpeg,image/png,*/*;q=0.5";
  if(page!=null)q.Referer=page;
  q.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
  using(token.Register(q.Abort))using(var r=(HttpWebResponse)q.GetResponse()){
   if(r.StatusCode!=HttpStatusCode.OK)throw new WebFailure((int)r.StatusCode);
   using(var s=r.GetResponseStream())using(var m=new MemoryStream()){
    int n;byte[] b=new byte[65536];while((n=s.Read(b,0,b.Length))>0){token.ThrowIfCancellationRequested();m.Write(b,0,n);if(m.Length>25000000)throw new Exception("Ảnh quá lớn");}return m.ToArray();
   }
  }
 }
}
}
