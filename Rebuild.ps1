$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
function Get-VerifiedPulseDependency([string]$Url,[string]$FileName,[string]$Expected) {
    if (!(Test-Path -LiteralPath $FileName)) {
        Invoke-WebRequest -Uri $Url -UseBasicParsing -OutFile $FileName
    }
    if ((Get-FileHash -LiteralPath $FileName -Algorithm SHA256).Hash -ne $Expected) {
        throw "Unexpected SHA-256 for $FileName"
    }
}
Get-VerifiedPulseDependency 'https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/releases/download/v0.9.6/LibreHardwareMonitor.zip' 'lhm.zip' '086d9f1b5a99e643edc2cfaaac16051685b551e4c5ac0b32a57c58c0e529c001'
Get-VerifiedPulseDependency 'https://github.com/GameTechDev/PresentMon/releases/download/v2.6.1/PresentMon-2.6.1-x64.exe' 'PresentMon.exe' '809c339627136cb618b1c702a330045614d90bed42a9a4c74f0d817d8142845a'
Get-VerifiedPulseDependency 'https://github.com/namazso/PawnIO.Setup/releases/download/2.2.0/PawnIO_setup.exe' 'PawnIO_setup.exe' '1f519a22e47187f70a1379a48ca604981c4fcf694f4e65b734aaa74a9fba3032'
Expand-Archive -LiteralPath 'lhm.zip' -DestinationPath 'lhm' -Force
& .\compileSensor.ps1
& .\build.ps1 -Destination '.\bin'
Copy-Item 'games.txt' 'bin\games.example.txt' -Force
Copy-Item 'Как пользоваться.txt' 'bin\Guide.ru.txt' -Force
Copy-Item 'Guide.en.txt','Guide.zh-CN.txt' -Destination 'bin' -Force
New-Item -ItemType Directory -Force 'bin\Licenses' | Out-Null
Copy-Item 'Лицензии\Компоненты.txt' 'bin\Licenses\Components.txt' -Force
foreach ($name in @('HidSharp','LibreHardwareMonitor-notices','Microsoft.NET','MPL-2.0','PresentMon')) {
    Copy-Item "Лицензии\$name.txt" 'bin\Licenses' -Force
}
