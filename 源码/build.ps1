param([string]$OutputName='GPT龙娘.exe')
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
New-Item -ItemType Directory -Force '..\表情包','..\气泡表情包' | Out-Null
Add-Type -AssemblyName PresentationCore,WindowsBase
$framework="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$source=[Windows.Media.Imaging.BitmapFrame]::Create([Uri](Join-Path $PSScriptRoot 'sheet.png'))
$names='发呆','招手','星星眼','打盹','委屈','气鼓鼓'
$arguments=@('/nologo','/target:winexe','/optimize+','/codepage:65001',"/out:..\$OutputName",'/win32icon:pet.ico','/r:System.Security.dll,System.Windows.Forms.dll,System.Drawing.dll,System.Web.Extensions.dll,System.Xaml.dll')
foreach($assembly in 'WindowsBase','PresentationCore','PresentationFramework'){$arguments+="/r:$framework\WPF\$assembly.dll"}
for($i=0;$i -lt 6;$i++){
    $x=@(284,758,1244)[$i%3]
    $y=230+512*[math]::Floor($i/3)
    $frame=[Windows.Media.Imaging.CroppedBitmap]::new($source,[Windows.Int32Rect]::new($x-220,$y-220,440,448))
    $path="..\表情包\GPT龙娘·$($names[$i]).png"
    $encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($frame))
    $stream=[IO.File]::Create((Join-Path $PSScriptRoot $path))
    try{$encoder.Save($stream)}finally{$stream.Dispose()}
    $arguments+="/resource:$path,pet$i"
    if($i -eq 0){
        $icon=[IO.BinaryWriter]::new([IO.File]::Create("$PSScriptRoot\pet.ico"))
        $sizes=16,24,32,48,64,128,256
        $icon.Write([int16]0);$icon.Write([int16]1);$icon.Write([int16]$sizes.Count)
        $data=[IO.MemoryStream]::new()
        foreach($size in $sizes){
            $png=[Windows.Media.Imaging.PngBitmapEncoder]::new()
            $face=[Windows.Media.Imaging.CroppedBitmap]::new($frame,[Windows.Int32Rect]::new(60,0,320,320))
            $scaled=[Windows.Media.Imaging.TransformedBitmap]::new($face,[Windows.Media.ScaleTransform]::new($size/320,$size/320))
            $png.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($scaled))
            $tmp=[IO.MemoryStream]::new();$png.Save($tmp)
            $icon.Write([byte]($size%256));$icon.Write([byte]($size%256));$icon.Write([int16]0)
            $icon.Write([int16]1);$icon.Write([int16]32);$icon.Write([int]$tmp.Length)
            $icon.Write([int](6+16*$sizes.Count+$data.Length));$tmp.WriteTo($data);$tmp.Dispose()
        }
        $icon.Write($data.ToArray());$icon.Dispose();$data.Dispose()
    }
}
$cs='Pet.cs','Quota.cs','Plus.cs','Motion.cs','Chatter.cs','Reactions.cs','Gallery.cs','Services.cs','ServicePanel.cs'
$bake=$arguments | Where-Object {$_ -notlike '/out:*'}
$bake+='/out:..\atlas.build.exe'
& "$framework\csc.exe" @bake /resource:emotes.png,emotes /resource:emotes2.png,emotes2 /resource:book.png,book /resource:whale.png,whale @cs
if($LASTEXITCODE){throw '编译失败'}
$export=Start-Process -FilePath (Join-Path $PSScriptRoot "..\atlas.build.exe") -ArgumentList '--stickers' -WindowStyle Hidden -Wait -PassThru
if($export.ExitCode){throw '表情包导出失败'}
Remove-Item -LiteralPath (Join-Path $PSScriptRoot '..\atlas.build.exe')
for($j=0;$j -lt 26;$j++){
    $name=Get-ChildItem '..\气泡表情包' -Filter ("{0:00}·*.png" -f ($j+1)) | Select-Object -First 1 -ExpandProperty Name
    $arguments+="/resource:..\气泡表情包\$name,sticker$j"
}
$atlases=@()
foreach($atlas in 'moves','walk16','fly16','transitions','hearts','cheer','action0','action1','action2','action3','action4','unmask','between0','between1','between2','between3','between4','between5','between6','between7','return0','return1','return2','return3','return4'){$atlases+="/resource:$atlas.png,$atlas"}
& "$framework\csc.exe" @bake /main:PackSprites @atlases @cs Pack.cs
if($LASTEXITCODE){throw '切帧工具编译失败'}
$packer=Start-Process -FilePath (Join-Path $PSScriptRoot '..\atlas.build.exe') -WorkingDirectory $PSScriptRoot -ArgumentList 'sprites.resources' -WindowStyle Hidden -Wait -PassThru
if($packer.ExitCode){throw '动画打包失败'}
Remove-Item -LiteralPath (Join-Path $PSScriptRoot '..\atlas.build.exe')
$arguments+='/resource:sprites.resources,sprites.resources'
& "$framework\csc.exe" @arguments @cs
if($LASTEXITCODE){throw '编译失败'}
