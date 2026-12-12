function Get-BuildInput {
    $head = git rev-parse HEAD
    if ($LASTEXITCODE) { throw 'Missing Git HEAD' }
    $diff = git diff --no-ext-diff --binary HEAD -- src build.ps1 global.json '*.props' '*.targets' 'launcher.config.json' 'shade.config.json' 'mod.config.json'
    if ($LASTEXITCODE) { throw 'Cannot inspect source diff' }
    $extra = git ls-files --others --exclude-standard -- src build.ps1 global.json '*.props' '*.targets' 'launcher.config.json' 'shade.config.json' 'mod.config.json'
    if ($LASTEXITCODE -or $extra) { throw "Untracked package inputs: $extra" }
    return (@($head) + @($diff)) -join "`n"
}

function Build-Candidate {
    $version = $config.packageVersion
    if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Invalid package version' }
    $summary.version = $version
    $inputBefore = Get-BuildInput
    $inputBefore | Set-Content "$run/build-input.txt" -Encoding utf8NoBOM
    $output = Join-Path $run 'publish'
    if (Test-Path $output) { throw 'Refusing to reuse build output' }
    $oldPath = $env:PATH
    $oldSources = $env:RestoreSources
    try {
        $env:PATH = (Split-Path (Get-Command $DotNet).Source) + ';' + $oldPath
        $env:RestoreSources = $source
        & './build.ps1' -Architecture x64 -Version $version -Output $output 2>&1 | Tee-Object -FilePath $log -Append | Out-Null
        if ($LASTEXITCODE) { throw 'Package build failed' }
    } finally {
        $env:PATH = $oldPath
        $env:RestoreSources = $oldSources
        if ((Get-BuildInput) -cne $inputBefore) { throw 'Package inputs changed during build' }
    }
    Add-Case 'Package: managed and native build' 'PASS'
    $files = Get-ChildItem -LiteralPath $output -File -Recurse -Force
    $files.FullName | Set-Content "$run/manifest.txt" -Encoding utf8NoBOM
    foreach ($file in $files) {
        $relative = [IO.Path]::GetRelativePath($output, $file.FullName)
        if ($relative -match '(^|[\\/])(config\.ini|.*\.(db(-[a-z]+)?|sqlite|log)|\.cache|UserData|local-data|DatabaseBackup|Screenshots|Starward\..*Tests\.dll)([\\/]|$)') {
            throw "Unexpected runtime content: $relative"
        }
    }
    Add-Case 'Package: runtime file exclusion' 'PASS'
    $zip = Join-Path $run 'candidate.zip'
    [IO.Compression.ZipFile]::CreateFromDirectory($output, $zip, [IO.Compression.CompressionLevel]::Fastest, $false)
    [IO.Compression.ZipFile]::ExtractToDirectory($zip, $candidate)
    foreach ($file in $files) {
        $copy = Get-Item -LiteralPath (Join-Path $candidate ([IO.Path]::GetRelativePath($output, $file.FullName)))
        if ($copy.Length -ne $file.Length) { throw "Size mismatch: $copy" }
    }
    Add-Case 'Package: ZIP roundtrip' 'PASS'
    $app = "$candidate/app-$version"
    foreach ($path in @("$candidate/Starward.exe", "$app/Starward.exe", "$app/Starward.dll", "$app/Assets/Image/icon_arknights.jpg", "$app/Starward.Language.dll")) {
        if ((Get-Item -LiteralPath $path).Length -le 0) { throw "Empty file: $path" }
        Add-Case "Package: $([IO.Path]::GetRelativePath($candidate, $path))" 'PASS'
    }
    if ((Get-Content "$candidate/version.ini" -Raw -Encoding utf8).Trim() -cne "version=$version" -or
        [Diagnostics.FileVersionInfo]::GetVersionInfo("$app/Starward.dll").ProductVersion -cne $version) { throw 'Inconsistent version' }
    Add-Case 'Package: version' 'PASS'
    foreach ($file in 'launcher.config.json','shade.config.json','mod.config.json') {
        if ([Convert]::ToBase64String([IO.File]::ReadAllBytes((Join-Path $PWD $file))) -cne [Convert]::ToBase64String([IO.File]::ReadAllBytes("$app/$file"))) { throw "Config mismatch: $file" }
        Add-Case "Package: $file" 'PASS'
    }
}
