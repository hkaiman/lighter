param(
    [string]$Exe = (Join-Path (Split-Path -Parent $PSScriptRoot) "dist\Lighter.exe")
)

$ErrorActionPreference = "Stop"

$process = Start-Process -FilePath $Exe -ArgumentList "--smoke-test" -PassThru

if (-not $process.WaitForExit(60000)) {
    $process.Kill()
    throw "UI smoke test timed out"
}

if ($process.ExitCode -ne 0) {
    throw "UI smoke test failed with exit code $($process.ExitCode)"
}

Write-Host "UI smoke test passed."
