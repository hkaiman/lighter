param(
    [switch]$SkipPublish,
    [switch]$SkipSmoke
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
$failed = $false

function Fail([string]$message) {
    Write-Host "FAIL: $message" -ForegroundColor Red
    $script:failed = $true
}

try {
    Write-Host "Lighter release gate"
    Write-Host "--------------------"

    $csproj = Get-Content -Raw "src\Lighter\Lighter.csproj"
    $version = ([regex]::Match($csproj, "<Version>(.*?)</Version>")).Groups[1].Value
    $iss = Get-Content -Raw "installer\Lighter.iss"
    $issVersion = ([regex]::Match($iss, '#define MyAppVersion "(.*?)"')).Groups[1].Value
    if ([string]::IsNullOrWhiteSpace($version)) { Fail "csproj version missing" }
    if ($version -ne $issVersion) { Fail "version mismatch: csproj=$version installer=$issVersion" }
    Write-Host "Version: $version"

    $compatPath = "src\Lighter\Assets\compatibility.json"
    $hashPath = "$compatPath.sha256"
    if (-not (Test-Path $compatPath) -or -not (Test-Path $hashPath)) {
        Fail "compatibility database or checksum missing"
    } else {
        $content = (Get-Content -Raw $compatPath).Replace("`r`n", "`n")
        $sha = [System.Security.Cryptography.SHA256]::Create()
        $actual = ([BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($content))) -replace "-", "").ToLowerInvariant()
        $expected = (Get-Content -Raw $hashPath).Trim().ToLowerInvariant()
        if ($actual -ne $expected) { Fail "compatibility checksum mismatch" } else { Write-Host "Compatibility checksum: OK" }
    }

    $readme = Get-Content -Raw "README.md"
    if ($readme -notmatch [regex]::Escape($version)) { Fail "README does not mention v$version" } else { Write-Host "README version reference: OK" }

    Write-Host "`nBuild..."
    dotnet build Lighter.sln -c Release
    if ($LASTEXITCODE -ne 0) { Fail "build failed" }

    Write-Host "`nTests..."
    dotnet test Lighter.sln -c Release --no-build
    if ($LASTEXITCODE -ne 0) { Fail "tests failed" }

    if (-not $SkipPublish) {
        Write-Host "`nPublish..."
        & powershell -ExecutionPolicy Bypass -File "scripts\publish.ps1" -Runtime win-x64
        if ($LASTEXITCODE -ne 0) { Fail "publish failed" }
    }

    if (-not $SkipSmoke) {
        Write-Host "`nSmoke test..."
        $exe = Join-Path $root "dist\Lighter.exe"
        $p = Start-Process -FilePath $exe -ArgumentList "--smoke-test" -PassThru
        if (-not $p.WaitForExit(60000)) { $p.Kill(); Fail "smoke test timed out" }
        elseif ($p.ExitCode -ne 0) { Fail "smoke test exited $($p.ExitCode)" }
        else { Write-Host "Smoke test: OK" }
    }

    Write-Host "`nAutomated gate: $(if ($failed) { 'FAILED' } else { 'PASSED' })"
    Write-Host "Manual v2.0 hardware gate still requires updating docs\hardware-testing.md with real monitor/dock results, sleep/wake, HDR/10-bit and KPI sign-off."
    if ($failed) { exit 1 }
}
finally {
    Pop-Location
}
