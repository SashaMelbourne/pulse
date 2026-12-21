$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$libs=@('LibreHardwareMonitorLib','BlackSharp.Core','DiskInfoToolkit','HidSharp','RAMSPDToolkit-NDD','System.Buffers','System.Memory','System.Numerics.Vectors','System.Runtime.CompilerServices.Unsafe')
if((Get-FileHash PawnIO_setup.exe).Hash -ne '1F519A22E47187F70A1379A48CA604981C4FCF694F4E65B734AAA74A9FBA3032'){throw 'PawnIO hash mismatch'}
if((Get-AuthenticodeSignature PawnIO_setup.exe).Status -ne 'Valid'){throw 'Invalid PawnIO signature'}
$resources = $libs | ForEach-Object { "/resource:lhm\$_.dll,lib.$_.dll" }
if ((Get-FileHash PresentMon.exe).Hash -ne '809c339627136cb618b1c702a330045614d90bed42a9a4c74f0d817d8142845a'){throw 'PresentMon hash mismatch'}
& "$fx\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /out:Pulse.SensorHost.exe /r:System.ServiceProcess.dll /r:lhm\LibreHardwareMonitorLib.dll @resources Sensor.cs Frames.cs FrameWindow.cs
if($LASTEXITCODE -ne 0){throw 'Sensor failed to compile.'}
& "$fx\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /win32icon:Pulse.ico /win32manifest:Sensor.manifest /out:Pulse.Sensor.exe /r:System.Windows.Forms.dll /r:System.ServiceProcess.dll /resource:Pulse.SensorHost.exe,Pulse.SensorHost.exe /resource:PresentMon.exe,PresentMon.exe /resource:PawnIO_setup.exe,PawnIO_setup.exe SensorSetup.cs Lang.cs
if($LASTEXITCODE -ne 0){throw 'Setup failed to compile.'}
Get-FileHash -LiteralPath 'Pulse.Sensor.exe'
