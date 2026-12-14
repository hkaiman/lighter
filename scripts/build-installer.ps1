param(
    [string]$Version
)

$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $PSScriptRoot

if (-not $Version) {
    $Version = (Select-String -Path (Join-Path $root "src/Lighter/Lighter.csproj") -Pattern "<Version>(.*?)</Version>").Matches.Groups[1].Value
}

$iscc = (Get-Command iscc -ErrorAction SilentlyContinue).Source
if (-not $iscc) {
    $iscc = "C:\Program Files (x86)\Inno Setup 6\ISCC.exe"
}

if (-not (Test-Path $iscc)) {
    throw "Inno Setup is not installed. Install it, or run the release workflow."
}

powershell -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot "publish.ps1")

& $iscc (Join-Path $root "installer/Lighter.iss") "/DMyAppVersion=$Version"
Write-Host "Installer written to $root\dist\installer"
