$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$fw="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
Add-Type -AssemblyName System.Drawing
$bmp=[Drawing.Bitmap]::new(64,64)
$g=[Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode='AntiAlias'
$g.FillEllipse([Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(15,35,48)),0,0,63,63)
$brush=[Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.Point]::new(22,12),[Drawing.Point]::new(40,52),[Drawing.Color]::FromArgb(93,187,255),[Drawing.Color]::FromArgb(108,255,190))
$points=[Drawing.Point[]]@([Drawing.Point]::new(16,13),[Drawing.Point]::new(53,13),[Drawing.Point]::new(30,42),[Drawing.Point]::new(51,42),[Drawing.Point]::new(47,51),[Drawing.Point]::new(11,51),[Drawing.Point]::new(34,22),[Drawing.Point]::new(12,22))
$g.FillPolygon($brush,$points)
$i=[Drawing.Icon]::FromHandle($bmp.GetHicon())
$st=[IO.File]::Create("$PSScriptRoot\src\zapret.ico")
$i.Save($st);$st.Dispose();$g.Dispose();$i.Dispose();$bmp.Dispose()
$libs=@('System','System.Core','System.Xml','System.Drawing','System.Windows.Forms','System.Security','System.Net.Http','System.IO.Compression','System.IO.Compression.FileSystem','System.Web.Extensions','System.Xaml')
$refs=@($libs | ForEach-Object {"/r:$fw\$_.dll"})+@('PresentationCore','PresentationFramework','WindowsBase' | ForEach-Object {"/r:$fw\WPF\$_.dll"})
$files=(Get-ChildItem src\*.cs).FullName
& "$fw\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /win32icon:src\zapret.ico /resource:src\trusted.txt,trusted /resource:src\gv.png,gv.picture /out:app\ZapretDesktop.exe @refs @files
if($LASTEXITCODE){throw 'Compilation failed'}

