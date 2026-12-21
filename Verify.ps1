$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
. .\GraphicsRefs.ps1
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$refs=@("/r:$fx\WPF\PresentationFramework.dll","/r:$fx\WPF\PresentationCore.dll","/r:$fx\WPF\WindowsBase.dll","/r:$fx\System.Xaml.dll","/r:System.Windows.Forms.dll","/r:System.Drawing.dll")
New-Item -ItemType Directory -Force -Path test12 | Out-Null
if (!(Test-Path -LiteralPath 'Stamp.cs')) {throw 'Build first'}
& "$fx\csc.exe" /nologo /target:exe /platform:x64 /optimize+ /win32manifest:Pulse.manifest /codepage:65001 /out:test12\VerifyLayout.exe /main:Pulse.VerifyLayout @refs /resource:GameMarks.txt,Pulse.GameMarks Marks.cs HardwareMarks.cs /resource:WorkApps.txt,Pulse.WorkApps Workloads.cs @graphics /resource:GameCatalog.txt,Pulse.GameCatalog Metrics.cs Lang.cs Stamp.cs History.cs Games.cs Panel.cs ChartHistory.cs IdleCat.cs Header.cs Deck.cs Dial.cs Art.cs Portrait.cs Compact.cs Layout.cs Diagnostics.cs Updates.cs ApplyUpdate.cs UpdateDialog.cs /r:System.Runtime.Serialization.dll /r:System.IO.Compression.dll Bootstrap.cs Pulse.cs VerifyLayout.cs
if($LASTEXITCODE -ne 0){throw 'UI test build failed'}
& .\test12\VerifyLayout.exe
if($LASTEXITCODE -ne 0){throw 'UI tests failed'}
& "$fx\csc.exe" /nologo /target:exe /platform:x64 /optimize+ /codepage:65001 /out:test12\VerifyLow.exe /main:VerifyLow FrameWindow.cs /resource:WorkApps.txt,Pulse.WorkApps Workloads.cs @graphics /resource:GameCatalog.txt,Pulse.GameCatalog Metrics.cs Lang.cs Stamp.cs History.cs Games.cs VerifyLow.cs
if($LASTEXITCODE -ne 0){throw 'FPS test build failed'}
& .\test12\VerifyLow.exe
if($LASTEXITCODE -ne 0){throw 'FPS tests failed'}


& "$fx\csc.exe" /nologo /target:exe /platform:x64 /optimize+ /win32manifest:Pulse.manifest /codepage:65001 /nowarn:0649 /out:test12\VerifyDial.exe @refs /resource:GameMarks.txt,Pulse.GameMarks Marks.cs HardwareMarks.cs /resource:WorkApps.txt,Pulse.WorkApps Workloads.cs @graphics /resource:GameCatalog.txt,Pulse.GameCatalog Metrics.cs Lang.cs Stamp.cs History.cs Games.cs Panel.cs ChartHistory.cs IdleCat.cs Header.cs Deck.cs Dial.cs Art.cs Portrait.cs Compact.cs VerifyDial.cs
if($LASTEXITCODE -ne 0){throw 'Control test build failed'}
& .\test12\VerifyDial.exe
if($LASTEXITCODE -ne 0){throw 'Control tests failed'}

& "$fx\csc.exe" /nologo /target:exe /platform:x64 /optimize+ /codepage:65001 /out:test12\VerifySensor.exe /main:VerifySensor /resource:WorkApps.txt,Pulse.WorkApps Workloads.cs @graphics /resource:GameCatalog.txt,Pulse.GameCatalog Metrics.cs Lang.cs Stamp.cs History.cs Games.cs VerifySensor.cs
if($LASTEXITCODE -ne 0){throw 'Sensor test build failed'}
& .\test12\VerifySensor.exe
if($LASTEXITCODE -ne 0){throw 'Sensor tests failed'}

& "$fx\csc.exe" /nologo /target:exe /platform:x64 /optimize+ /win32manifest:Pulse.manifest /codepage:65001 /nowarn:0649 /out:test12\VerifyRecording.exe /main:VerifyRecording @refs /resource:GameMarks.txt,Pulse.GameMarks Marks.cs HardwareMarks.cs /resource:WorkApps.txt,Pulse.WorkApps Workloads.cs @graphics /resource:GameCatalog.txt,Pulse.GameCatalog Metrics.cs Lang.cs Stamp.cs History.cs Games.cs Panel.cs ChartHistory.cs IdleCat.cs Header.cs Deck.cs Dial.cs Art.cs Portrait.cs Compact.cs VerifyRecording.cs
if($LASTEXITCODE -ne 0){throw 'Recording test build failed'}
& .\test12\VerifyRecording.exe
if($LASTEXITCODE -ne 0){throw 'Recording tests failed'}

& "$fx\csc.exe" /nologo /target:exe /platform:x64 /optimize+ /codepage:65001 /out:test12\VerifyAmdCpu.exe VerifyAmdCpu.cs
if($LASTEXITCODE){throw "CPU test build failed"}
& .\test12\VerifyAmdCpu.exe
if($LASTEXITCODE){throw "CPU tests failed"}

& "$fx\csc.exe" /nologo /target:exe /platform:x64 /optimize+ /codepage:65001 /out:test12\VerifyGraphics.exe /main:VerifyGraphics /resource:WorkApps.txt,Pulse.WorkApps Workloads.cs @graphics /resource:GameCatalog.txt,Pulse.GameCatalog Metrics.cs Lang.cs Stamp.cs History.cs Games.cs VerifyGraphics.cs
if($LASTEXITCODE){throw "GPU test build failed"}
& .\test12\VerifyGraphics.exe
if($LASTEXITCODE){throw "GPU tests failed"}

& "$fx\csc.exe" /nologo /target:exe /platform:x64 /optimize+ /codepage:65001 /out:test12\VerifyUpdates.exe /main:Pulse.VerifyUpdates @refs /r:System.Runtime.Serialization.dll /r:System.IO.Compression.dll Lang.cs Updates.cs ApplyUpdate.cs VerifyUpdates.cs
if($LASTEXITCODE){throw "Update test build failed"}
& .\test12\VerifyUpdates.exe
if($LASTEXITCODE){throw "Update tests failed"}
