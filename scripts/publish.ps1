param(
    [string]$Runtime = "win-x64",
    [switch]$FrameworkDependent
)

$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root "src/Lighter/Lighter.csproj"
$output = Join-Path $root "dist"

$publishArgs = @(
    $project,
    "-c", "Release",
    "-r", $Runtime,
    "-o", $output,
    "-p:PublishSingleFile=true",
    "-p:IncludeNativeLibrariesForSelfExtract=true",
    "-p:DebugType=none"
)
if (-not $FrameworkDependent) {
    $publishArgs += "--self-contained"
    $publishArgs += "true"
}

if (Test-Path $output) {
    Remove-Item -Path $output -Recurse -Force
}

dotnet publish @publishArgs
Write-Host "Published to $output"
