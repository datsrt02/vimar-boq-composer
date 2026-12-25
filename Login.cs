using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using System.Threading.Tasks;

namespace VimarBoq {
 static class Brand {
    public static readonly Icon AppIcon=Icon.ExtractAssociatedIcon(typeof(Brand).Assembly.Location);
    static readonly Image Logo=Image.FromStream(typeof(Brand).Assembly.GetManifestResourceStream("VTD.png"));
    public static void PaintLogo(object sender, PaintEventArgs e) {
        e.Graphics.InterpolationMode=InterpolationMode.HighQualityBicubic;
        e.Graphics.PixelOffsetMode=PixelOffsetMode.HighQuality;
        e.Graphics.DrawImage(Logo,new Rectangle(0,0,220,82),66,333,734,274,GraphicsUnit.Pixel);
    }
 }
 sealed class LoginForm : Form {
    readonly Color blue=Color.FromArgb(0,120,153);
    readonly Color muted=Color.FromArgb(76,96,113);
    readonly Color error=Color.FromArgb(162,35,46);
    readonly TextBox password;
    readonly Label feedback;
    readonly Button enter;
    bool checking;

    public LoginForm() {
        SuspendLayout();
        Text="Vimar BoQ Composer";
        Icon=Brand.AppIcon;
        AutoScaleMode=AutoScaleMode.None;
        ClientSize=new Size(408,346);
        StartPosition=FormStartPosition.CenterScreen;
        FormBorderStyle=FormBorderStyle.FixedDialog;
        MaximizeBox=MinimizeBox=false;
        BackColor=Color.White;
        ForeColor=Color.FromArgb(24,40,57);
        Font=new Font("Segoe UI",10);
        var art=new Panel {Bounds=new Rectangle(94,22,220,82),AccessibleName="VTD"};
        art.Paint+=Brand.PaintLogo;
        Controls.Add(art);
        Controls.Add(new Label{Text="Vimar BoQ Composer",Bounds=new Rectangle(10,113,388,32),
            Font=new Font("Segoe UI",15,FontStyle.Bold),TextAlign=ContentAlignment.MiddleCenter});
        Controls.Add(new Label{Text="Mật khẩu",Bounds=new Rectangle(32,166,344,22),
            Font=new Font("Segoe UI",10,FontStyle.Bold)});
        var border=new Panel{Bounds=new Rectangle(32,193,344,40),BackColor=blue,Padding=new Padding(1)};
        var inner=new Panel{Dock=DockStyle.Fill,BackColor=Color.White};
        border.Controls.Add(inner);
        password=new TextBox{Name="Password",AccessibleName="Mật khẩu",TabIndex=0,
            Bounds=new Rectangle(10,7,322,26),BorderStyle=BorderStyle.None,Font=new Font("Segoe UI",12),
            UseSystemPasswordChar=true,MaxLength=256,ForeColor=ForeColor};
        inner.Controls.Add(password);
        inner.Click+=(s,e)=>password.Focus();
        password.Enter+=(s,e)=>border.BackColor=blue;
        password.Leave+=(s,e)=>border.BackColor=Color.FromArgb(150,169,181);
        Controls.Add(border);
        feedback=new Label{Name="Status",Bounds=new Rectangle(30,238,348,29),ForeColor=muted,
            Font=new Font("Segoe UI",9.5f),Text="Nhập mật khẩu để mở phần mềm."};
        Controls.Add(feedback);
        var cancel=MakeButton("Thoát",32,104,Color.FromArgb(235,241,245),ForeColor);
        cancel.DialogResult=DialogResult.Cancel;
        enter=MakeButton("Đăng nhập",148,228,blue,Color.White);
        border.TabIndex=0; enter.TabIndex=1; cancel.TabIndex=2;
        AcceptButton=enter;
        CancelButton=cancel;
        enter.Click+=ValidateInput;
        Shown+=(s,e)=>password.Focus();
        FormClosing+=(s,e)=>password.Clear();
        ResumeLayout(true);
    }
    Button MakeButton(string text,int x,int w,Color bg,Color fg) {
        var b=new Button {Text=text,Bounds=new Rectangle(x,274,w,42),FlatStyle=FlatStyle.Flat,
            Font=new Font("Segoe UI",10,FontStyle.Bold),Cursor=Cursors.Hand,BackColor=bg,ForeColor=fg};
        b.FlatAppearance.BorderSize=0;
        Controls.Add(b);
        return b;
    }
    [DllImport("bcrypt.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int BCryptOpenAlgorithmProvider(out IntPtr handle, string algorithm, string implementation, uint flags);
    [DllImport("bcrypt.dll",ExactSpelling=true)]
    static extern int BCryptDeriveKeyPBKDF2(IntPtr handle, byte[] input, int inputSize, byte[] salt, int saltSize,
        ulong iterations, [Out] byte[] output, int outputSize, uint flags);
    [DllImport("bcrypt.dll",ExactSpelling=true)]
    static extern int BCryptCloseAlgorithmProvider(IntPtr handle, uint flags);

    // Windows CNG runs PBKDF2-HMAC-SHA256 natively. Keep the same .NET fallback.
    static void Derive(byte[] input, byte[] salt, byte[] output) {
        const uint hmacFlag=8;
        const int iterations=600000;
        IntPtr handle;
        if(BCryptOpenAlgorithmProvider(out handle,"SHA256",null,hmacFlag)==0) {
            try {
                if(BCryptDeriveKeyPBKDF2(handle,input,input.Length,salt,salt.Length,iterations,output,output.Length,0)==0)return;
            } finally {BCryptCloseAlgorithmProvider(handle,0);}
        }
        using(var kdf=new Rfc2898DeriveBytes(input,salt,iterations,HashAlgorithmName.SHA256)) {
            var derived=kdf.GetBytes(output.Length);
            Buffer.BlockCopy(derived,0,output,0,output.Length);
            Array.Clear(derived,0,derived.Length);
        }
    }
    static bool Verify(string value) {
        byte[] salt=Convert.FromBase64String("CsoPc0caliB8kc3jaR1hvg==");
        byte[] expected=Convert.FromBase64String("u6QprGK4wi87taxoVZfU93vMOk8+Y3SO1AtZkZAncIo=");
        var input=Encoding.UTF8.GetBytes(value);
        var actual=new byte[expected.Length];
        try {
            Derive(input,salt,actual);
            int diff=0;
            for(int i=0;i<actual.Length;i++) diff|=expected[i]^actual[i];
            return diff==0;
        } finally {
            Array.Clear(input,0,input.Length);
            Array.Clear(actual,0,actual.Length);
        }
    }
    async void ValidateInput(object sender, EventArgs e) {
        if(checking)return;
        if(password.TextLength==0){
            feedback.ForeColor=error;
            feedback.Text="Vui lòng nhập mật khẩu.";
            password.Focus();
            return;
        }
        checking=true;
        string input=password.Text;
        password.ReadOnly=true;
        enter.Enabled=false;
        feedback.ForeColor=muted;
        feedback.Text="Đang kiểm tra mật khẩu…";
        bool ok=false;
        string failure="Mật khẩu không đúng. Vui lòng thử lại.";
        try {ok=await Task.Run(()=>Verify(input));}
        catch(CryptographicException){failure="Không thể xác thực. Vui lòng mở lại ứng dụng.";}
        finally {input=null;}
        if(IsDisposed || Disposing || !Visible || DialogResult!=DialogResult.None)return;
        password.Clear();
        if(ok){ DialogResult=DialogResult.OK; return; }
        feedback.ForeColor=error;
        feedback.Text=failure;
        checking=false;
        password.ReadOnly=false;
        enter.Enabled=true;
        password.Focus();
    }
 }
}
