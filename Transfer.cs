using System;
using System.IO;
using System.Threading;
using System.Diagnostics;
using System.Linq;
namespace VimarBoq {
static class Transfer {
 // Optional, installed HTTPS client for Windows systems where Schannel is unavailable.
 // Only use absolute paths under Program Files. Never use a local executable from a workbook folder.
 static readonly string Python=FindPython();
 public static bool Available {get{return Python!=null;}}
 static string FindPython(){
  string root=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
  if(String.IsNullOrEmpty(root)||!Path.IsPathRooted(root))return null;
  string store=Path.Combine(root,"WindowsApps");
  foreach(var search in new[]{
   new[]{root,"Python3*","python.exe"},
   new[]{store,"PythonSoftwareFoundation.Python.3.*_x64__qbz5n2kfra8p0","python.exe"},
   new[]{store,"OpenAI.CodexPrimaryRuntime.*_x64__3k8sg7r9htsxt",@"dependencies\python\python.exe"}}){
    try{
     foreach(var folder in Directory.GetDirectories(search[0],search[1]).OrderByDescending(p=>p)){
      var file=Path.Combine(folder,search[2]);
      if(File.Exists(file))return file;
     }
    }catch(IOException){}catch(UnauthorizedAccessException){}
  }
  return null;
 }
 const string Download=@"import sys,urllib.request as u,urllib.parse
class FixedHost(u.HTTPRedirectHandler):
 def redirect_request(self,*args): return None
url=sys.stdin.readline().strip()
p=urllib.parse.urlsplit(url)
if p.scheme!='https' or p.netloc!='www.vimar.com': sys.exit(2)
ref=sys.stdin.readline().strip()
req=u.Request(url,headers={'User-Agent':'Mozilla/5.0 (Windows NT 10.0; Win64; x64) VimarBoQ/1.0.0'})
req.add_header('Accept', 'image/png,image/jpeg,*/*;q=0.5' if ref else 'text/html,application/xhtml+xml')
if ref:req.add_header('Referer',ref)
with u.build_opener(FixedHost()).open(req,timeout=18) as response:
 data=response.read(25000001)
 if len(data)>25000000: sys.exit(3)
 sys.stdout.buffer.write(data)";
 public static byte[] Get(string url,string page,CancellationToken token){
  string folder=Path.GetDirectoryName(Python);
  var start=new ProcessStartInfo(Python,"-I -B -S -c \""+Download+"\""){
   WorkingDirectory=folder,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true};
  using(var job=Process.Start(start))
  using(token.Register(()=>{try{if(!job.HasExited)job.Kill();}catch{}}))
  using(var buf=new MemoryStream()){
   job.StandardInput.WriteLine(url);job.StandardInput.WriteLine(page??"");job.StandardInput.Close();
   var err=job.StandardError.ReadToEndAsync();
   job.StandardOutput.BaseStream.CopyTo(buf);job.WaitForExit();token.ThrowIfCancellationRequested();
   if(job.ExitCode!=0||buf.Length==0){
    string tail=err.Result.Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries).LastOrDefault();
    var status=System.Text.RegularExpressions.Regex.Match(tail??"",@"HTTP Error (\d{3})");
    if(status.Success)throw new WebFailure(int.Parse(status.Groups[1].Value));
    throw new IOException("Kiểm tra kết nối Internet. "+tail);
   }
   return buf.ToArray();
  }
 }
}
}
