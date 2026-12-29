using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;
using System.Threading.Tasks;
using System.Net;
using System.Reflection;

[assembly: AssemblyTitle("Vimar BoQ Composer")]
[assembly: AssemblyDescription("Công cụ ghép ảnh thiết bị Vimar trong bảng dự toán Excel")]
[assembly: AssemblyProduct("Vimar BoQ Composer")]
[assembly: AssemblyVersion("1.2.0.0")]
[assembly: AssemblyFileVersion("1.2.0.0")]
[assembly: AssemblyInformationalVersion("1.2")]
namespace VimarBoq {
class Program {
 [STAThread] public static void Main(string[] args){
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
  try{
   using(var prompt=new LoginForm()){
    if(prompt.ShowDialog()!=DialogResult.OK)return;
   }
   Rules.Load();
   Application.Run(new MainForm(args.Length>0?args[0]:null));
  }
  catch(Exception e){MessageBox.Show(e.Message,"Vimar BoQ Composer",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
 }
}
class MainForm:Form {
 static Color ink=Color.FromArgb(24,40,57),muted=Color.FromArgb(76,96,113),teal=Color.FromArgb(0,110,104),fog=Color.FromArgb(239,244,247),pale=Color.FromArgb(224,239,237);
 TextBox path,detail; ComboBox sheet,order,codeColumn,qtyColumn,imageColumn;CheckBox replace;Button retry,load,go,export,png,left,right;
 ListView list; PictureBox preview;Label note,summary,title,blank,sub;ProgressBar bar;Panel panel,main;
 Book book;Catalog cat;CancellationTokenSource stop;bool busy,loading;
 ComboBox quality;Label outputSize;
 ImageQuality SelectedQuality {get{return (ImageQuality)quality.SelectedItem;}}
 Set Active {get{return list.SelectedItems.Count==0?null:list.SelectedItems[0].Tag as Set;}}
 const AnchorStyles T=AnchorStyles.Top|AnchorStyles.Left,L=T|AnchorStyles.Right,A=L|AnchorStyles.Bottom,R=AnchorStyles.Right|AnchorStyles.Top,B=AnchorStyles.Left|AnchorStyles.Bottom;
 U Add<U>(Control owner,int x,int y,int w,int h,AnchorStyles an=T)where U:Control,new(){
  var u=new U();u.SetBounds(x,y,w,h);owner.Controls.Add(u);u.Anchor=an;return u;
 }
 Label TextAt(Control p,string text,int x,int y,int w,int h,Color c,float size=10,bool bold=false,AnchorStyles an=T){
  var t=Add<Label>(p,x,y,w,h,an);t.Text=text;t.ForeColor=c;t.Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular);t.TextAlign=ContentAlignment.MiddleLeft;t.AutoEllipsis=true;t.UseMnemonic=false;return t;}
 Button Btn(Control p,string name,int x,int y,int w,int h,AnchorStyles an,bool primary=false){
  var u=Add<Button>(p,x,y,w,h,an);u.Text=name;u.FlatStyle=FlatStyle.Flat;u.FlatAppearance.BorderSize=0;
  u.BackColor=primary?teal:pale;u.ForeColor=primary?Color.White:teal;u.Cursor=Cursors.Hand;u.Font=new Font("Segoe UI",10,FontStyle.Bold);return u;}
 ComboBox ColumnPicker(Control parent,int x,string label,string initial){
  var box=Add<ComboBox>(parent,x,60,76,28);
  box.AccessibleName=label;
  box.DropDownStyle=ComboBoxStyle.DropDown;
  box.IntegralHeight=false;box.DropDownHeight=230;
  foreach(string prefix in new[]{"","A"})for(char c='A';c<='Z';c++)
   box.Items.Add(prefix+c);
  box.Text=initial;
  box.TextChanged+=(o,e)=>{if(!loading&&!busy&&book!=null)Reset();};
  return box;
 }
 public MainForm(string startup){
  SuspendLayout();Text="Vimar BoQ Composer   •   v1.2";Icon=Brand.AppIcon;ClientSize=new Size(1110,740);
  Font=new Font("Segoe UI",10);ForeColor=ink;BackColor=fog;StartPosition=FormStartPosition.CenterScreen;AutoScaleMode=AutoScaleMode.None;MinimumSize=new Size(985,680);
  var header=Add<Panel>(this,0,0,1110,65,L);header.BackColor=ink;
  TextAt(header,"BoQ  /  Vimar Composer",23,7,410,46,Color.White,18,true);
  TextAt(header,"GHÉP ẢNH THIẾT BỊ     •     PHIÊN BẢN  1.2",779,14,310,38,Color.FromArgb(152,220,210),9,true,R).TextAlign=ContentAlignment.MiddleRight;
  var top=Add<Panel>(this,20,82,1070,102,L);top.BackColor=Color.White;
  load=Btn(top,"Chọn Excel…",16,13,132,37,T);
  path=Add<TextBox>(top,161,20,445,29,L);path.ReadOnly=true;path.BackColor=Color.White;path.BorderStyle=BorderStyle.FixedSingle;path.Text="Chọn file .xlsx hoặc kéo thả vào đây";
  sheet=Add<ComboBox>(top,621,19,225,32,R);sheet.DropDownStyle=ComboBoxStyle.DropDownList;
  go=Btn(top,"Phân tích và ghép",861,12,193,39,R,true);
  retry=Btn(top,"Thử lại ảnh lỗi",16,56,156,33,T);
  retry.Click+=async(o,e)=>await Run(true);
  TextAt(top,"Cột mã",190,57,65,30,ink);
  codeColumn=ColumnPicker(top,255,"Cột mã",InputColumns.Default.Code);
  TextAt(top,"Cột số lượng",350,57,100,30,ink);
  qtyColumn=ColumnPicker(top,450,"Cột số lượng",InputColumns.Default.Quantity);
  TextAt(top,"Cột chèn ảnh",545,57,102,30,ink);
  imageColumn=ColumnPicker(top,647,"Cột chèn ảnh",InputColumns.Default.Image);
  replace=Add<CheckBox>(top,750,57,168,31);replace.Text="Thay ảnh cũ";replace.Checked=true;
  main=Add<Panel>(this,20,200,492,462,T|AnchorStyles.Bottom);main.BackColor=Color.White;
  summary=TextAt(main,"Danh sách bộ thiết bị",16,8,455,35,ink,12,true);
  list=Add<ListView>(main,14,51,464,171,A);list.View=View.Details;list.FullRowSelect=true;list.MultiSelect=false;list.HideSelection=false;list.BorderStyle=BorderStyle.FixedSingle;list.HeaderStyle=ColumnHeaderStyle.Nonclickable;list.ShowItemToolTips=true;
  list.Columns.Add("STT",50);list.Columns.Add("Tên bộ",222);list.Columns.Add("M",43);list.Columns.Add("Kết quả",123);
  var icons=new ImageList();icons.ImageSize=new Size(1,26);list.SmallImageList=icons;
  TextAt(main,"CHI TIẾT NHẬN DIỆN",16,231,450,30,muted,9,true,B);
  detail=Add<TextBox>(main,16,266,462,181,B);detail.ReadOnly=true;detail.BackColor=Color.White;detail.ForeColor=ink;detail.BorderStyle=BorderStyle.None;detail.Multiline=true;detail.ScrollBars=ScrollBars.Vertical;detail.Font=new Font("Segoe UI",9.5f);
  detail.Text="Mỗi bộ cần ô gộp dọc ở cột chèn ảnh hoặc cột A.\r\n\r\nChọn ba cột khác nhau cho mã, số lượng và ảnh.\r\nCó thể nhập trực tiếp tên cột, ví dụ AA.\r\n\r\nỨng dụng chỉ ghi ảnh vào bản sao.";
  panel=Add<Panel>(this,528,200,562,462,A);panel.BackColor=Color.White;
  title=TextAt(panel,"Xem trước",18,7,527,36,ink,12,true,L);
  preview=Add<PictureBox>(panel,18,49,526,284,A);preview.SizeMode=PictureBoxSizeMode.Zoom;preview.BackColor=Color.White;
  blank=TextAt(panel,"Ảnh ghép sẽ hiển thị ở đây",18,49,526,284,muted,11,false,A);blank.TextAlign=ContentAlignment.MiddleCenter;blank.BackColor=fog;blank.BringToFront();
  sub=TextAt(panel,"THỨ TỰ TỪ TRÁI SANG PHẢI",18,345,504,32,muted,9,true,B|AnchorStyles.Right);
  order=Add<ComboBox>(panel,18,388,275,33,B|AnchorStyles.Right);order.DropDownStyle=ComboBoxStyle.DropDownList;
  left=Btn(panel,"←",303,383,48,36,AnchorStyles.Bottom|AnchorStyles.Right);right=Btn(panel,"→",356,383,48,36,AnchorStyles.Bottom|AnchorStyles.Right);
  png=Btn(panel,"Lưu PNG…",415,383,129,36,AnchorStyles.Bottom|AnchorStyles.Right);
  TextAt(panel,"Chọn một thiết bị rồi dùng mũi tên để đổi vị trí.",18,425,525,26,muted,9,false,B|AnchorStyles.Right);
  note=TextAt(this,"Chọn file Excel để bắt đầu.",21,676,488,31,muted,10,false,B|AnchorStyles.Right);
  bar=Add<ProgressBar>(this,22,713,485,5,B|AnchorStyles.Right);
  const AnchorStyles bottomRight=AnchorStyles.Bottom|AnchorStyles.Right;
  TextAt(this,"Chất lượng ảnh",528,672,128,29,ink,10,true,bottomRight);
  quality=Add<ComboBox>(this,660,674,187,28,bottomRight);
  quality.AccessibleName="Chất lượng ảnh";quality.DropDownStyle=ComboBoxStyle.DropDownList;
  quality.FormattingEnabled=true;
  quality.Format+=(o,e)=>{
   var level=(ImageQuality)e.ListItem;
   string label=level==ImageQuality.High?"Cao":level==ImageQuality.Medium?"Trung bình":"Thấp";
   e.Value=label+" ("+(int)level+"%)";
  };
  quality.Items.AddRange(new object[]{ImageQuality.High,ImageQuality.Medium,ImageQuality.Low});
  quality.SelectedItem=ImageQuality.High;
  outputSize=TextAt(this,"Áp dụng cho PNG và Excel",528,701,320,26,muted,9,false,bottomRight);
  quality.SelectedIndexChanged+=(o,e)=>UpdateOutputSize();
  export=Btn(this,"Xuất Excel mới…",868,677,222,46,bottomRight,true);
  load.Click+=(o,e)=>{using(var fd=new OpenFileDialog{Filter="Sổ làm việc Excel (*.xlsx)|*.xlsx"})if(fd.ShowDialog()==DialogResult.OK)OpenFile(fd.FileName);};
  sheet.SelectedIndexChanged+=(o,e)=>{if(!loading&&!busy)Reset();};
  go.Click+=async(o,e)=>{if(busy){if(stop!=null)stop.Cancel();return;}await Run();};
  export.Click+=async(o,e)=>await Save();
  list.SelectedIndexChanged+=(o,e)=>{if(!busy)SelectGroup();};
  order.SelectedIndexChanged+=(o,e)=>Enable();
  left.Click+=(o,e)=>Shift(-1);right.Click+=(o,e)=>Shift(1);
  png.Click+=(o,e)=>SavePng();replace.CheckedChanged+=(o,e)=>Enable();
  AllowDrop=true;DragEnter+=(o,e)=>{if(!busy&&e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
  DragDrop+=(o,e)=>{if(!busy)OpenFile(((string[])e.Data.GetData(DataFormats.FileDrop))[0]);};
  FormClosing+=(o,e)=>{if(busy){e.Cancel=true;if(stop!=null)stop.Cancel();}};
  ResumeLayout(true);Enable();
  if(startup!=null)Shown+=(o,e)=>OpenFile(startup);
 }
 void Warn(Exception ex){MessageBox.Show(this,ex.Message,"Kiểm tra dữ liệu",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
 void Enable(){
  load.Enabled=sheet.Enabled=codeColumn.Enabled=qtyColumn.Enabled=imageColumn.Enabled=replace.Enabled=list.Enabled=quality.Enabled=!busy;
  retry.Enabled=!busy&&cat!=null&&book!=null&&book.Groups.Any(z=>z.Retryable);
  go.Enabled=busy?stop!=null:book!=null;go.Text=busy&&stop!=null?"Dừng":"Phân tích và ghép";
  export.Enabled=!busy&&book!=null&&book.Groups.Any(g=>g.ModuleMismatch||g.CanInsert(replace.Checked));
  order.Enabled=png.Enabled=!busy&&Active!=null&&Active.Png!=null;
  int i=order.SelectedIndex;
  left.Enabled=order.Enabled&&i>0&&Active.SectionIndex(i)==Active.SectionIndex(i-1);
  right.Enabled=order.Enabled&&i>=0&&i<order.Items.Count-1&&Active.SectionIndex(i)==Active.SectionIndex(i+1);
 }
 void Reset(){cat=null;list.Items.Clear();if(book!=null)book.Groups.Clear();bar.Value=0;summary.Text="Danh sách bộ thiết bị";SelectGroup();note.Text="Kiểm tra ba cột rồi bấm Phân tích và ghép.";Enable();}
 public void OpenFile(string f){
  try{
   if(!f.EndsWith(".xlsx",StringComparison.OrdinalIgnoreCase))throw new Exception("Vui lòng chọn file .xlsx.");
   var next=new Book(f);loading=true;book=next;path.Text=book.FileName;path.SelectionStart=path.Text.Length;path.ScrollToCaret();sheet.Items.Clear();
   foreach(var n in book.Sheets.Keys)sheet.Items.Add(n);
   sheet.SelectedIndex=book.Sheets.ContainsKey("BoQ_CTOC")?sheet.Items.IndexOf("BoQ_CTOC"):0;Reset();
  }catch(Exception ex){Warn(ex);}finally{loading=false;}
 }
 public async Task Run(bool onlyFailed=false){
  string name=sheet.Text;
  InputColumns columns;
  try{columns=new InputColumns(codeColumn.Text,qtyColumn.Text,imageColumn.Text);}
  catch(ArgumentException e){Warn(e);return;}
  if(!onlyFailed){
   codeColumn.Text=columns.Code;qtyColumn.Text=columns.Quantity;imageColumn.Text=columns.Image;
   Reset();
  }
  var selected=onlyFailed?Active:null;
  busy=true;stop=new CancellationTokenSource();Enable();bar.Value=0;
  note.Text=onlyFailed?"Đang thử lại ảnh lỗi…":"Đang phân tích…";
  var model=onlyFailed?cat:new Catalog();
  model.Token=stop.Token;
  model.Log=msg=>BeginInvoke((Action)(()=>note.Text=msg));
  bool cancelled=false;
  try{
   await Task.Run(()=>{
    if(!onlyFailed)book.Analyze(name,columns);
    else model.Fail.Clear();
    int i=0;
    var pending=book.Groups.Where(z=>!onlyFailed||z.Retryable).ToList();
    foreach(var g in pending){
     model.Token.ThrowIfCancellationRequested();
     if(onlyFailed)g.Error="";
     try{model.Process(g);}
     catch(OperationCanceledException){g.Retryable=true;g.Error="Đã dừng tải. Bấm Thử lại ảnh lỗi.";throw;}
     int pc=++i*100/pending.Count;BeginInvoke((Action)(()=>bar.Value=pc));
    }
   });
   cat=model;
  }catch(OperationCanceledException){cancelled=true;if(!onlyFailed)book.Groups.Clear();}
  catch(Exception e){if(!onlyFailed)book.Groups.Clear();Warn(e);}
  finally{
   list.Items.Clear();
   foreach(var g in book.Groups){
    var it=new ListViewItem(new[]{g.Id,g.Name,g.PlateLabel,g.Status}){Tag=g,ToolTipText=g.Name+"\r\n"+g.Error};
    if(g.ModuleMismatch){it.BackColor=Color.FromArgb(255,235,112);it.ForeColor=ink;}
    else it.ForeColor=g.Error==""?teal:Color.Firebrick;
    list.Items.Add(it);
   }
   int count=book.Groups.Count(g=>g.Png!=null);
   summary.Text=count+" / "+book.Groups.Count+" bộ đã ghép    ·    "+(book.Groups.Count-count)+" cần kiểm tra";
   note.Text=cancelled?"Đã dừng. File gốc chưa thay đổi.":cat==null?"Không thể phân tích trang tính.":
    cat.Photos.Count+" mã đã tải   •   "+cat.Fail.Count+" mã thiếu ảnh"+(cat.Fail.Count>0?"   •   Bấm Thử lại ảnh lỗi.":"");
   if(list.Items.Count>0){
    var index=Math.Max(0,book.Groups.IndexOf(selected));list.Items[index].Selected=true;list.Items[index].EnsureVisible();
   }
   busy=false;stop.Dispose();stop=null;SelectGroup();Enable();
  }
 }
 void UpdateOutputSize(){
  outputSize.Text="Áp dụng cho PNG và Excel";
  if(preview.Image==null)return;
  Size size=Renderer.OutputSize(preview.Image.Size,SelectedQuality);
  outputSize.Text="PNG và Excel   •   "+size.Width+" × "+size.Height+" px";
 }
 void ShowImage(Set g){
  var old=preview.Image;preview.Image=null;if(old!=null)old.Dispose();
  blank.Visible=g==null||g.Png==null;
  blank.BackColor=g!=null&&g.ModuleMismatch?Color.FromArgb(255,246,174):fog;
  if(blank.Visible)blank.Text=g==null?"Ảnh ghép sẽ hiển thị ở đây":g.Error;
  else using(var m=new MemoryStream(g.Png))using(var img=Image.FromStream(m))preview.Image=new Bitmap(img);
  UpdateOutputSize();
 }
 void SelectGroup(int pos=0){
  var g=Active;order.Items.Clear();ShowImage(g);title.Text=g==null?"Xem trước":g.Id+"   /   "+g.Name;
  detail.Text=g==null?"Chọn từng bộ để xem mã, số lượng và nguồn ảnh.":g.Info;
  sub.Text="THỨ TỰ TỪ TRÁI SANG PHẢI";
  if(g!=null&&g.Png!=null){int i=0;foreach(var p in g.Front){string where=g.Sections.Count==0?"":"Mặt "+(1+g.SectionIndex(i))+"  •  ";order.Items.Add(where+(++i)+"    "+p.Label);}
   order.SelectedIndex=pos;sub.Text="MẶT "+g.Codes+"    •    "+g.PlateLabel+"M    /    "+g.Area;}
  Enable();
 }
 void Shift(int dir){
  var g=Active;int i=order.SelectedIndex,j=i+dir;if(i<0||j<0||j>=g.Front.Count||g.SectionIndex(i)!=g.SectionIndex(j))return;var p=g.Front[i];
  g.Front[i]=g.Front[j];g.Front[j]=p;
  try{cat.Compose(g);SelectGroup(j);}catch(Exception e){g.Front[j]=g.Front[i];g.Front[i]=p;Warn(e);}
 }
 void SavePng(){
  var g=Active;using(var fd=new SaveFileDialog{Filter="Ảnh PNG|*.png",FileName="Vimar_"+g.ImageCell+".png"})
   if(fd.ShowDialog()==DialogResult.OK)try{if(!fd.FileName.EndsWith(".png",StringComparison.OrdinalIgnoreCase))throw new Exception("Cần đuôi .png.");File.WriteAllBytes(fd.FileName,Renderer.OutputPng(g.Png,SelectedQuality));note.Text="Đã lưu "+Path.GetFileName(fd.FileName)+" • "+quality.Text;}catch(Exception ex){Warn(ex);}
 }
 async Task Save(){
  ImageQuality level=SelectedQuality;
  bool repl=replace.Checked;int valid=book.Groups.Count(g=>g.CanInsert(repl));
  int yellow=book.Groups.Count(g=>g.ModuleMismatch),skip=book.Groups.Count-valid-yellow;
  string image=book.Columns.Image;
  string range=image=="A"?"A":"A–"+image;
  string result="Chèn "+valid+" ảnh vào cột "+image+"."+(yellow>0?" Tô vàng "+yellow+" bộ lệch số M ở cột "+string.Join(", ",new[]{range}.Concat(book.Columns.ExtraHighlights))+".":"");
  if(skip+yellow>0&&MessageBox.Show(this,result+(skip>0?" Giữ nguyên "+skip+" bộ khác.":"")+"\r\nTiếp tục?","Xuất Excel",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
  using(var fd=new SaveFileDialog{Filter="Excel|*.xlsx",InitialDirectory=Path.GetDirectoryName(book.FileName),FileName=Path.GetFileNameWithoutExtension(book.FileName)+"_Vimar.xlsx",OverwritePrompt=false}){
   if(fd.ShowDialog()!=DialogResult.OK)return;string dest=fd.FileName;
   try{busy=true;Enable();note.Text="Đang lưu bản sao…";await Task.Run(()=>book.Export(dest,repl,level));note.Text="Đã lưu bản sao. "+result;MessageBox.Show(this,"Đã tạo bản Excel mới. "+result+(valid>0?"\r\nChất lượng ảnh • "+quality.Text:"")+"\r\n\r\n"+dest,"Hoàn tất",MessageBoxButtons.OK,MessageBoxIcon.Information);}
   catch(Exception e){note.Text="Chưa lưu bản sao.";Warn(e);}finally{busy=false;Enable();}
  }
 }
}
}
