param(
    [string]$OutputDirectory = "hardware-lab-reports",
    [int]$TimeoutSeconds = 45,
    [string]$Executable = ""
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($Executable)) {
    $Executable = Join-Path $root "dist\Lighter.exe"
}
if (-not (Test-Path -LiteralPath $Executable)) {
    Write-Error "Lighter executable not found: $Executable. Run scripts\publish.ps1 first."
    exit 1
}

if (-not [IO.Path]::IsPathRooted($OutputDirectory)) {
    $OutputDirectory = Join-Path $root $OutputDirectory
}
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null

$timestamp = (Get-Date).ToUniversalTime().ToString("yyyyMMdd-HHmmss")
$jsonPath = Join-Path $OutputDirectory "compatibility-$timestamp.json"
$mdPath = Join-Path $OutputDirectory "hardware-report-$timestamp.md"

# Launch fresh with lab-report; if Lighter is already running the IPC server handles it.
$process = Start-Process -FilePath $Executable -ArgumentList "--lab-report", "`"$jsonPath`"" -PassThru
$deadline = (Get-Date).AddSeconds($TimeoutSeconds)
while (-not (Test-Path -LiteralPath $jsonPath) -and (Get-Date) -lt $deadline) {
    Start-Sleep -Milliseconds 250
}
if (-not (Test-Path -LiteralPath $jsonPath)) {
    Write-Error "Timed out waiting for lab report: $jsonPath"
    exit 1
}

$raw = Get-Content -Raw -LiteralPath $jsonPath
try {
    $db = $raw | ConvertFrom-Json
} catch {
    Write-Error "Lab report is not valid JSON: $($_.Exception.Message)"
    exit 1
}

$lines = @(
    "# Lighter hardware lab report",
    "",
    "- Timestamp (UTC): $((Get-Date).ToUniversalTime().ToString('O'))",
    "- App executable: $Executable",
    "- Automated tests: probe only; no power-off or destructive actions",
    "",
    "| Hardware ID | Name | Firmware | Connection | Source | Verified |",
    "|---|---|---|---|---|---|"
)
foreach ($m in @($db.monitors)) {
    $lines += "| $($m.hardwareId) | $($m.name) | $($m.firmware) | $($m.connection) | $($m.source) | $($m.verified) |"
    foreach ($test in @($m.testResults)) {
        $lines += "  - $test"
    }
}
$lines | Set-Content -Path $mdPath -Encoding UTF8

Write-Host "Saved hardware lab report:"
Write-Host "  $mdPath"
Write-Host "  $jsonPath"
Write-Host "Update docs\hardware-testing.md manually with verified results before the v2.0 gate."
