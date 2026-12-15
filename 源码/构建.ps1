param([switch]$TestBuild)
$ErrorActionPreference='Stop'
$fw=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$directory=Split-Path -Parent $PSScriptRoot
$out=Join-Path $directory '开机自启管理.exe'
$icon=Join-Path $PSScriptRoot 'Launch.ico'
if(!(Test-Path -LiteralPath $icon)){
    Add-Type -AssemblyName System.Drawing
    $blocks=@()
    foreach($sz in 16,24,32,48,64,128,256){
        $bmp=[Drawing.Bitmap]::new($sz,$sz)
        $g=[Drawing.Graphics]::FromImage($bmp)
        $g.SmoothingMode='AntiAlias'
        $g.ScaleTransform(($sz/64.0),($sz/64.0))
        $shape=[Drawing.Drawing2D.GraphicsPath]::new()
        $shape.AddArc(1,1,28,28,180,90)
        $shape.AddArc(35,1,28,28,270,90)
        $shape.AddArc(35,35,28,28,0,90)
        $shape.AddArc(1,35,28,28,90,90)
        $shape.CloseFigure()
        $gradient=[Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.Rectangle]::new(0,0,64,64),[Drawing.Color]::FromArgb(26,195,168),[Drawing.Color]::FromArgb(1,117,118),[single]55)
        $g.FillPath($gradient,$shape)
        $pen=[Drawing.Pen]::new([Drawing.Color]::White,5)
        $pen.StartCap='Round'
        $pen.EndCap='Round'
        $pen.LineJoin='Round'
        $g.DrawLine($pen,16,19,29,19)
        $g.DrawLine($pen,16,32,24,32)
        $g.DrawLine($pen,16,45,29,45)
        $tri=[Drawing.PointF[]]@([Drawing.PointF]::new(36,20),[Drawing.PointF]::new(52,32),[Drawing.PointF]::new(36,44))
        $g.FillPolygon([Drawing.Brushes]::White,$tri)
        $g.DrawPolygon([Drawing.Pen]::new([Drawing.Color]::White,1),$tri)
        $mem=[IO.MemoryStream]::new()
        $bmp.Save($mem,[Drawing.Imaging.ImageFormat]::Png)
        $blocks+=@([pscustomobject]@{Size=$sz;Data=$mem.ToArray()})
        $mem.Dispose();$pen.Dispose();$shape.Dispose();$gradient.Dispose();$g.Dispose();$bmp.Dispose()
    }
    $bw=[IO.BinaryWriter]::new([IO.File]::Create($icon))
    try{
       $bw.Write([uint16]0);$bw.Write([uint16]1);$bw.Write([uint16]$blocks.Count)
       $pos=6+16*$blocks.Count
       foreach($b in $blocks){
           $bw.Write([byte]($b.Size%256));$bw.Write([byte]($b.Size%256));$bw.Write([uint16]0)
           $bw.Write([uint16]1);$bw.Write([uint16]32);$bw.Write([int]$b.Data.Length);$bw.Write([int]$pos)
           $pos+=$b.Data.Length
       }
       foreach($b in $blocks){$bw.Write([byte[]]$b.Data)}
    }finally{$bw.Dispose()}
}
$flags=@('/nologo','/optimize+','/platform:x64','/codepage:65001',"/win32icon:$icon","/resource:$PSScriptRoot\Theme.xaml,Theme.xaml",'/r:System.Web.Extensions.dll','/r:Microsoft.CSharp.dll','/r:System.Security.dll','/r:System.ServiceProcess.dll','/r:System.Management.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Xaml.dll',"/r:$fw\WPF\WindowsBase.dll","/r:$fw\WPF\PresentationCore.dll","/r:$fw\WPF\PresentationFramework.dll")
$files=@("$PSScriptRoot\Core.cs","$PSScriptRoot\Desktop.cs","$PSScriptRoot\Queue.cs","$PSScriptRoot\Catalog.cs")
if($TestBuild){
    $out=Join-Path $PSScriptRoot 'QueueTests.exe'
    $flags+=@('/target:exe','/main:Morning.Tests')
    $files+="$PSScriptRoot\Tests.cs"
}else{$flags+='/target:winexe'}
& "$fw\csc.exe" @flags "/out:$out" @files
if($LASTEXITCODE -ne 0){throw "编译失败 $LASTEXITCODE"}
Get-Item -LiteralPath $out | Select-Object FullName,Length,LastWriteTime

