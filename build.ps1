param([string]$Destination=".\bin")
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
. .\GraphicsRefs.ps1
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$refs=@("/r:$fx\WPF\PresentationFramework.dll","/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\WindowsBase.dll","/r:$fx\System.Xaml.dll","/r:System.Windows.Forms.dll","/r:System.Drawing.dll")
New-Item -ItemType Directory -Force -Path $Destination | Out-Null
if((Get-FileHash PresentMon.exe).Hash -ne '809c339627136cb618b1c702a330045614d90bed42a9a4c74f0d817d8142845a'){throw "PresentMon hash mismatch"}
"class SensorStamp { public const string Hash=`"$((Get-FileHash Pulse.Sensor.exe).Hash)`"; }" | Set-Content -LiteralPath 'Stamp.cs'
& "$fx\csc.exe" /nologo /target:winexe /platform:x64 /codepage:65001 /optimize+ /win32manifest:Pulse.manifest /win32icon:Pulse.ico /out:Pulse.exe @refs /resource:GameMarks.txt,Pulse.GameMarks Marks.cs HardwareMarks.cs /resource:WorkApps.txt,Pulse.WorkApps Workloads.cs @graphics /resource:GameCatalog.txt,Pulse.GameCatalog Metrics.cs Lang.cs Stamp.cs History.cs Games.cs Panel.cs ChartHistory.cs IdleCat.cs Header.cs Deck.cs Dial.cs Portrait.cs Compact.cs Layout.cs Art.cs Diagnostics.cs Updates.cs ApplyUpdate.cs UpdateDialog.cs /r:System.Runtime.Serialization.dll /r:System.IO.Compression.dll Bootstrap.cs Pulse.cs
if($LASTEXITCODE -ne 0){throw 'Build failed'}
Copy-Item 'Pulse.exe','Pulse.Sensor.exe' -Destination $Destination -Force
Get-ChildItem -LiteralPath $Destination -Filter '*.exe' | Select-Object Name,Length
