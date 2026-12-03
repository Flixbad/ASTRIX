$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Set-Location $root

Write-Host "==> Publish self-contained win-x64"
dotnet publish src/Astrix.App/Astrix.App.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -o publish/win-x64

New-Item -ItemType Directory -Force -Path publish/win-x64/assets | Out-Null
Copy-Item assets/astrix-logo.png, assets/astrix.ico publish/win-x64/assets/ -Force

$iscc = Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 6\ISCC.exe"
if (-not (Test-Path $iscc)) {
    $iscc = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
}
if (-not (Test-Path $iscc)) {
    throw "ISCC.exe introuvable. Installe Inno Setup 6."
}

Write-Host "==> Compile installer"
& $iscc installer\AstrixSetup.iss
Write-Host "OK: installer\Output\ASTRIX-Setup-1.0.0.exe"
