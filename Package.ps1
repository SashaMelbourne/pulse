param([string]$WixBin="$env:WIX\bin")
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$WixBin=(Resolve-Path $WixBin).Path
& .\Rebuild.ps1
& .\Verify.ps1
$version=([xml](Get-Content Installer.wxs -Raw)).Wix.Product.Version
if ($version -ne [Reflection.AssemblyName]::GetAssemblyName((Resolve-Path bin/Pulse.exe).Path).Version.ToString(3)) {throw 'Installer and app versions differ'}
$files=@('Pulse.exe','Pulse.Sensor.exe','Guide.ru.txt','Guide.en.txt','Guide.zh-CN.txt','games.example.txt')
$files+=@('Components','HidSharp','LibreHardwareMonitor-notices','Microsoft.NET','MPL-2.0','PresentMon') | ForEach-Object {"Licenses/$_.txt"}
$dist=New-Item -ItemType Directory -Force 'dist'
$msi="Pulse-$version-setup-win-x64.msi"
$zip="Pulse-$version-portable-win-x64.zip"
& "$WixBin\candle.exe" -nologo -arch x64 -out 'dist\Installer.wixobj' Installer.wxs
if($LASTEXITCODE){throw 'candle failed'}
& "$WixBin\light.exe" -nologo -spdb -sval -out "dist\$msi" 'dist\Installer.wixobj'
if($LASTEXITCODE){throw 'light failed'}
$path=Join-Path $dist.FullName $zip
if (Test-Path -LiteralPath $path) {Remove-Item -LiteralPath $path}
$archive=[IO.Compression.ZipFile]::Open($path,[IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($item in $files) {
        $source=(Resolve-Path -LiteralPath "bin/$item").Path
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$source,$item) | Out-Null
    }
} finally {$archive.Dispose()}
Get-FileHash "dist\$msi","dist\$zip" | ForEach-Object {$_.Hash.ToLowerInvariant()+'  '+[IO.Path]::GetFileName($_.Path)} | Set-Content dist\SHA256SUMS.txt -Encoding ascii
Get-Content 'dist\SHA256SUMS.txt'
