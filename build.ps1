param([switch]$Test,[switch]$Crop,[switch]$Rules)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$compiler="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$opts=@('/resource:Links.txt,VimarLinks.txt','/nologo','/optimize+','/codepage:65001','/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Xml.Linq.dll','/platform:anycpu')
if($Rules){$opts+="/out:NewTests.exe";$opts+="NewTests.cs"}elseif($Crop){$opts+="/out:CropTests.exe";$opts+="CropTests.cs"}elseif($Test){$opts+='/out:Test.exe';$opts+='Test.cs'}else{
    $opts+=@('/target:winexe','/out:VimarComposer.exe','/win32icon:VTD.ico','/resource:VTD.png,VTD.png','UI.cs','Login.cs')
}
& $compiler @opts Core.cs VimarWeb.cs Book.cs Render.cs Transfer.cs
if($LASTEXITCODE){throw 'Build failed'}
