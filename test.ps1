#Requires -Version 7.0
param(
    [ValidateSet('Quick')][string]$Suite = 'Quick',
    [string]$DotNet = 'dotnet'
)

$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $run = New-Item -ItemType Directory -Path "local-data/test-runs/$(Get-Date -Format 'yyyyMMdd-HHmmss-fffffff')-$PID" -Force
    $log = Join-Path $run.FullName 'run.log'
    $report = Join-Path $run.FullName 'cases.json'
    $project = 'tests/Starward.UnitTests/Starward.UnitTests.csproj'
    $summary = [ordered]@{ suite = $Suite; started = [datetimeoffset]::Now; status = 'ERROR' }
    Write-Host "Report: $run"
    try {
        $summary.commit = git rev-parse HEAD
        if ($LASTEXITCODE) { throw 'Cannot identify HEAD' }
        $summary.changes = @(git status --porcelain --untracked-files=all)
        if ($LASTEXITCODE) { throw 'Cannot identify workspace changes' }
        $summary.sdk = & $DotNet --version
        if ($LASTEXITCODE) { throw 'Check global.json and -DotNet' }
        # Only use the existing NuGet cache and an empty local source.
        & $DotNet restore $project --source $run.FullName 2>&1 | Tee-Object -FilePath $log
        if ($LASTEXITCODE) { throw 'Offline restore failed' }
        & $DotNet build $project --no-restore 2>&1 | Tee-Object -FilePath $log -Append
        if ($LASTEXITCODE) { throw 'Test project build failed' }
        & $DotNet run --project $project --no-build -- $report 2>&1 | Tee-Object -FilePath $log -Append
        $code = $LASTEXITCODE
        $cases = Get-Content $report -Raw -Encoding utf8 | ConvertFrom-Json
        $summary.total = @($cases).Count
        $summary.passed = @($cases | Where-Object Status -eq 'PASS').Count
        if (($cases.Name | Sort-Object -Unique).Count -ne $summary.total) { throw 'Duplicate case names' }
        if ($code -eq 0 -and $summary.total -gt 0 -and $summary.passed -eq $summary.total) {
            $summary.status = 'PASS'
        } elseif ($code -eq 1) {
            $summary.status = 'FAIL'
        } else {
            throw 'Runner error; inspect cases.json and run.log'
        }
    } catch {
        $summary.error = $_.Exception.Message
        throw
    } finally {
        $summary.finished = [datetimeoffset]::Now
        $summary | ConvertTo-Json | Set-Content (Join-Path $run.FullName 'summary.json') -Encoding utf8NoBOM
    }
    if ($summary.status -ne 'PASS') { throw 'Quick regression failed' }
} finally {
    Pop-Location
}
