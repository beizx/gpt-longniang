param([string]$Tag='now')
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$fw="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$work=Join-Path $env:LOCALAPPDATA "GPTLongniang\test-$Tag"
New-Item -ItemType Directory -Force $work|Out-Null
$code=[IO.File]::ReadAllText("$PSScriptRoot\Pet.cs").Replace('menu.IsOpen=true;','probeMenu=menu;menu.IsOpen=true;').Replace('Place();Connect();Tick();','Place();').Replace('void Save(){','void Save(){if(!preview)return;').Replace('static readonly Random Dice=new Random();','static readonly Random Dice=new Random(42);')
[IO.File]::WriteAllText("$work\probePet.cs",$code,[Text.Encoding]::UTF8)
$flags=@('/nologo','/target:winexe','/optimize+','/main:Runner','/codepage:65001',"/out:$work\probe.exe",'/r:System.Windows.Forms.dll,System.Drawing.dll,System.Web.Extensions.dll,System.Xaml.dll')
foreach($a in 'WindowsBase','PresentationCore','PresentationFramework','UIAutomationProvider','UIAutomationTypes'){$flags+="/r:$fw\WPF\$a.dll"}
$i=0
foreach($name in '发呆','招手','星星眼','打盹','委屈','气鼓鼓'){$flags+="/resource:..\表情包\GPT龙娘·$name.png,pet$i";$i++}
foreach($n in 'moves','walk16','fly16','transitions','hearts','cheer','action0','action1','action2','action3','action4','unmask','between0','between1','between2','between3','between4','between5','between6','between7','return0','return1','return2','return3','return4'){$flags+="/resource:$n.png,$n"}
for($j=0;$j -lt 26;$j++){
    $name=Get-ChildItem '..\气泡表情包' -Filter ("{0:00}·*.png" -f ($j+1)) | Select-Object -First 1 -ExpandProperty Name
    $flags+="/resource:..\气泡表情包\$name,sticker$j"
}
& "$fw\csc.exe" @flags "$work\probePet.cs" MenuProbe.cs Motion.cs Quota.cs Plus.cs Chatter.cs Reactions.cs Gallery.cs
if($LASTEXITCODE){throw '编译失败'}
[IO.File]::WriteAllText("$work\results.txt","")
$process=Start-Process "$work\probe.exe" -WindowStyle Hidden -PassThru
if(!$process.WaitForExit(65000)){throw '菜单测试超时'}
Get-Content "$work\results.txt"
