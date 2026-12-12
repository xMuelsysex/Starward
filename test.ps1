#Requires -Version 7.0
param(
    [ValidateSet('Quick','Unit','Integration','Performance','Stability','Package','Smoke','UI','Full')][string]$Suite = 'Quick',
    [ValidateSet('Mods','GameSelector','Hypergryph')][string]$Feature,
    [string]$DotNet = 'dotnet',
    [switch]$IsolatedDesktop
)

$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/tests/Package.ps1"
. "$PSScriptRoot/tests/Trx.ps1"
function Add-Case($name, $status, $detail = $null, $duration = 0) {
    $cases.Add([pscustomobject]@{ Name = $name; Status = $status; Detail = $detail; DurationMs = $duration })
}

function Invoke-Tests($group) {
    $project = if ($group -eq 'Quick') { 'tests/Starward.UnitTests' } else { 'tests/Starward.IntegrationTests' }
    $report = Join-Path $run "$group.json"
    & $DotNet restore $project --source $source 2>&1 | Tee-Object -FilePath $log -Append | Out-Null
    if ($LASTEXITCODE) { throw "Offline restore failed: $group" }
    & $DotNet build $project --no-restore 2>&1 | Tee-Object -FilePath $log -Append | Out-Null
    if ($LASTEXITCODE) { throw "Build failed: $group" }
    & $DotNet run --project $project --no-build -- $report $group $Feature 2>&1 | Tee-Object -FilePath $log -Append | Out-Null
    $code = $LASTEXITCODE
    $batch = @(Get-Content $report -Raw -Encoding utf8 | ConvertFrom-Json)
    foreach ($item in $batch) { $cases.Add($item) }
    if (!$batch.Count -or ($code -ne 0 -and !($batch | Where-Object Status -ne 'PASS'))) { throw "Runner failed: $group ($code)" }
}

function Save-Report {
    $summary.total = $cases.Count
    $summary.passed = @($cases | Where-Object Status -eq 'PASS').Count
    $summary.finished = [datetimeoffset]::Now
    $summary | ConvertTo-Json -Depth 6 | Set-Content "$run/summary.json" -Encoding utf8NoBOM
    ConvertTo-Json -InputObject $cases -Depth 4 | Set-Content "$run/cases.json" -Encoding utf8NoBOM
    $title = "Starward $Suite $Feature $($summary.status) $($summary.passed)/$($summary.total)"
    $cases | ConvertTo-Html -Title $title -PreContent "<h1>$title</h1><p>$($summary.commit)</p>" -Head '<meta charset="utf-8"><style>body{font:16px system-ui}td,th{padding:6px;text-align:left}tr:nth-child(even){background:#eef3fa}td{white-space:pre-wrap}</style>' | Set-Content "$run/report.html" -Encoding utf8NoBOM
    Export-Trx
    Write-Host "$title : $run"
}

Push-Location $PSScriptRoot
try {
    $run = (New-Item -ItemType Directory -Path "local-data/test-runs/$(Get-Date -Format 'yyyyMMdd-HHmmss-fffffff')-$PID").FullName
    $log = Join-Path $run 'run.log'
    $candidate = Join-Path $run 'candidate'
    $cases = [Collections.Generic.List[object]]::new()
    $summary = [ordered]@{ suite = $Suite; feature = $Feature; started = [datetimeoffset]::Now; status = 'ERROR' }
    Write-Host "Report: $run"
    try {
        $config = Get-Content 'test.config.json' -Raw -Encoding utf8 | ConvertFrom-Json
        $source = (New-Item -ItemType Directory -Path "$run/empty-source").FullName
        $summary.commit = git rev-parse HEAD
        if ($LASTEXITCODE) { throw 'Cannot identify HEAD' }
        $summary.changes = @(git status --porcelain --untracked-files=all)
        if ($LASTEXITCODE) { throw 'Cannot identify workspace changes' }
        $summary.sdk = & $DotNet --version
        if ($LASTEXITCODE) { throw 'Check global.json and -DotNet' }
        if ($Feature) {
            if ($Suite -ne 'Quick') { throw 'Use -Feature without -Suite' }
            Invoke-Tests Quick
            if ($Feature -ne 'GameSelector') { Invoke-Tests Integration }
        } else {
            if ($Suite -in 'Quick','Unit','Full') { Invoke-Tests Quick }
            if ($Suite -in 'Integration','Full') { Invoke-Tests Integration }
            if ($Suite -in 'Stability','Full') { Invoke-Tests Stability }
            if ($Suite -eq 'Performance') { Invoke-Tests Performance }
            if ($Suite -in 'Package','Smoke','UI','Full') { Build-Candidate }
            if ($Suite -in 'Smoke','UI','Full') {
                if (!$IsolatedDesktop -or ![Environment]::UserInteractive -or (Get-Process -Name Starward -ErrorAction SilentlyContinue)) {
                    Add-Case 'Desktop' 'BLOCKED' 'Requires a dedicated offline interactive desktop, -IsolatedDesktop and no existing Starward process.'
                } else {
                    . "$PSScriptRoot/tests/Desktop.ps1"
                    Invoke-Desktop
                }
            }
        }
        if (!$cases.Count -or @($cases.Name | Sort-Object -Unique).Count -ne $cases.Count) { throw 'Empty or duplicate cases' }
        $summary.status = 'PASS'
        foreach ($status in 'BLOCKED','FAIL','ERROR') { if ($cases.Status -contains $status) { $summary.status = $status } }
    } catch {
        $summary.error = $_.Exception.Message
        Add-Case 'Runner' 'ERROR' "$_`n$($_.ScriptStackTrace)"
        throw
    } finally {
        Save-Report
    }
    if ($summary.status -ne 'PASS') { throw "$Suite ended with $($summary.status)" }
} finally {
    Pop-Location
}
