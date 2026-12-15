param(
    [string]$Path = "src\Lighter\Assets\compatibility.json",
    [string]$HashPath = ""
)

$ErrorActionPreference = "Stop"
if ([string]::IsNullOrWhiteSpace($HashPath)) {
    $HashPath = "$Path.sha256"
}

$errors = @()
if (-not (Test-Path -LiteralPath $Path)) {
    Write-Error "Compatibility database not found: $Path"
    exit 1
}

$raw = Get-Content -Raw -LiteralPath $Path
try {
    $database = $raw | ConvertFrom-Json
    if (-not $database.monitors -or @($database.monitors).Count -eq 0) {
        $errors += "Database has no monitor entries."
    }

    $ids = @{}
    $index = 0
    foreach ($entry in @($database.monitors)) {
        $index++
        $prefix = "Entry ${index}"
        if ([string]::IsNullOrWhiteSpace($entry.hardwareId)) {
            $errors += "${prefix}: hardwareId is required."
        } elseif ($ids.ContainsKey($entry.hardwareId.ToLowerInvariant())) {
            $errors += "${prefix}: duplicate hardwareId '$($entry.hardwareId)'."
        } else {
            $ids[$entry.hardwareId.ToLowerInvariant()] = $true
        }

        if ([string]::IsNullOrWhiteSpace($entry.name)) {
            $errors += "${prefix}: name is required."
        }

        $delay = if ($null -eq $entry.ddcDelayMs) { 40 } else { [int]$entry.ddcDelayMs }
        $retries = if ($null -eq $entry.retries) { 3 } else { [int]$entry.retries }
        if ($delay -lt 0 -or $delay -gt 2000) { $errors += "${prefix}: ddcDelayMs must be 0-2000." }
        if ($retries -lt 1 -or $retries -gt 10) { $errors += "${prefix}: retries must be 1-10." }

        $min = if ($null -eq $entry.safeMinBrightness) { 0 } else { [int]$entry.safeMinBrightness }
        $max = if ($null -eq $entry.safeMaxBrightness) { 100 } else { [int]$entry.safeMaxBrightness }
        if ($min -lt 0 -or $min -gt 100 -or $max -lt 0 -or $max -gt 100 -or $min -gt $max) {
            $errors += "${prefix}: safe brightness range must be 0-100 with min <= max."
        }

        foreach ($vcp in @($entry.supportedVcps)) {
            if ($null -ne $vcp -and $vcp.ToString().Trim() -notmatch '^(0x)?[0-9A-Fa-f]{1,2}$') {
                $errors += "${prefix}: invalid VCP code '$vcp'."
            }
        }
    }
}
catch {
    $errors += "Invalid JSON: $($_.Exception.Message)"
}

if (-not (Test-Path -LiteralPath $HashPath)) {
    $errors += "Checksum file missing: $HashPath"
} else {
    $normalized = $raw.Replace("`r`n", "`n")
    $sha = [System.Security.Cryptography.SHA256]::Create()
    $actual = ([BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($normalized))) -replace "-", "").ToLowerInvariant()
    $expected = (Get-Content -Raw -LiteralPath $HashPath).Trim().ToLowerInvariant()
    if ($actual -ne $expected) {
        $errors += "Checksum mismatch: expected $expected, actual $actual. Recompute after editing the database."
    }
}

if ($errors.Count -gt 0) {
    $errors | ForEach-Object { Write-Host "FAIL: $_" -ForegroundColor Red }
    exit 1
}

Write-Host "Compatibility database valid: $Path"
