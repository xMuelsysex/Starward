using namespace System.Windows.Automation

function Wait-Desktop($label, [scriptblock]$probe) {
    $clock = [Diagnostics.Stopwatch]::StartNew()
    do {
        if ($client.HasExited) { throw "Client exited during $label ($($client.ExitCode))" }
        $result = & $probe
        if ($result) { return $result }
        Start-Sleep -Milliseconds 200
    } while ($clock.Elapsed.TotalSeconds -lt $config.desktopTimeoutSeconds)
    throw "Timed out: $label"
}

function Find-Control($key, [switch]$ByName) {
    $property = if ($ByName) { [AutomationElement]::NameProperty } else { [AutomationElement]::AutomationIdProperty }
    $condition = [PropertyCondition]::new($property, $key)
    Wait-Desktop $key {
        $found = @($window.FindAll([TreeScope]::Descendants, $condition) | Where-Object { $_.Current.IsEnabled -and !$_.Current.IsOffscreen })
        if ($found.Count -gt 1) { throw "Ambiguous UIA target: $key" }
        if ($found.Count) { $found[0] }
    }
}

function Invoke-Button($id) {
    (Find-Control $id).GetCurrentPattern([InvokePattern]::Pattern).Invoke()
}

function Test-Channels($expected, $next) {
    Invoke-Button 'GameSelector.OpenChannels'
    $null = Find-Control 'Channels.Save'
    foreach ($id in 'jGHBHlcOq1','VYTpXlbWo8','hypergryph','umfgRO5gh5','6P5gHMNyK3','xV0f4r1GT0') {
        $toggle = (Find-Control $id).GetCurrentPattern([TogglePattern]::Pattern)
        $on = $toggle.Current.ToggleState -eq [ToggleState]::On
        if ($on -ne ($id -cin $expected)) { throw "Unexpected state: $id = $on" }
        if ($on -ne ($id -cin $next)) {
            $toggle.Toggle()
            $null = Wait-Desktop "toggle $id" { ($toggle.Current.ToggleState -eq [ToggleState]::On) -eq ($id -cin $next) }
        }
    }
    Invoke-Button 'Channels.Save'
    $null = Wait-Desktop 'save channels' {
        $closed = !$window.FindFirst([TreeScope]::Descendants, [PropertyCondition]::new([AutomationElement]::AutomationIdProperty, 'Channels.Save'))
        $list = $window.FindFirst([TreeScope]::Descendants, [PropertyCondition]::new([AutomationElement]::AutomationIdProperty, 'ListView_LauncherConfig'))
        $closed -and $list -and $list.FindAll([TreeScope]::Children, [PropertyCondition]::new([AutomationElement]::ControlTypeProperty, [ControlType]::ListItem)).Count -eq $next.Count
    }
}

function Invoke-Desktop {
    Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes,System.Drawing.Common
    $null = New-Item -ItemType Directory -Path "$candidate/UserData"
    "Language=zh-CN`nUserDataFolder=UserData" | Set-Content "$candidate/config.ini" -Encoding utf8NoBOM
    $exe = (Resolve-Path "$candidate/app-$($config.packageVersion)/Starward.exe").Path
    $summary.clients = @()
    $passes = if ($Suite -eq 'Smoke') { 1 } else { 2 }
    for ($pass = 1; $pass -le $passes; $pass++) {
        $window = $null
        $timer = [Diagnostics.Stopwatch]::StartNew()
        $client = Start-Process -FilePath $exe -WorkingDirectory (Split-Path $exe) -PassThru
        try {
            if ($client.Path -ne $exe) { throw 'Wrong candidate' }
            $summary.clients += @{ pid = $client.Id; path = $client.Path; started = $client.StartTime }
            $window = Wait-Desktop 'main window' {
                $client.Refresh()
                if ($client.MainWindowHandle) { [AutomationElement]::FromHandle($client.MainWindowHandle) }
            }
            if ($window.Current.ProcessId -ne $client.Id) { throw 'PID mismatch' }
            $null = Find-Control 'Main.OpenGameSelector'
            if (!(Test-Path "$candidate/UserData/StarwardDatabase.db")) { throw 'Missing isolated DB' }
            Add-Case "Desktop $pass startup" PASS $null $timer.Elapsed.TotalMilliseconds
            if ($Suite -ne 'Smoke') {
                if ($pass -eq 1) {
                    Test-Channels @('jGHBHlcOq1','VYTpXlbWo8','hypergryph') @()
                    Test-Channels @() @()
                    Add-Case 'Desktop clear and reopen channels' PASS
                } else {
                    Test-Channels @() @('hypergryph')
                    Test-Channels @('hypergryph') @('hypergryph')
                    Add-Case 'Desktop restart and restore Hypergryph' PASS
                }
            }
            Invoke-Button 'GameSelector.Back'
            $settings = Find-Control '设置' -ByName
            $settings.GetCurrentPattern([InvokePattern]::Pattern).Invoke()
            (Find-Control '常规' -ByName).GetCurrentPattern([InvokePattern]::Pattern).Invoke()
            $null = Find-Control 'ComboBox_Language'
            Add-Case "Desktop $pass settings" PASS
            if ($Suite -ne 'Smoke') {
                foreach ($lang in 'English (en-US)','简体中文 (zh-CN)') {
                    (Find-Control 'ComboBox_Language').GetCurrentPattern([ExpandCollapsePattern]::Pattern).Expand()
                    (Find-Control $lang -ByName).GetCurrentPattern([SelectionItemPattern]::Pattern).Select()
                    $label = if ($lang -like 'English*') { 'Setting' } else { '设置' }
                    $null = Wait-Desktop $label { $settings.Current.Name -ceq $label }
                    Add-Case "Desktop $pass $lang navigation" PASS
                }
            }
            if (!$client.CloseMainWindow()) { throw 'Close refused' }
            if ($pass -eq 1) {
                (Find-Control '完全退出' -ByName).GetCurrentPattern([SelectionItemPattern]::Pattern).Select()
                (Find-Control '确认' -ByName).GetCurrentPattern([InvokePattern]::Pattern).Invoke()
            }
            if (!$client.WaitForExit($config.desktopTimeoutSeconds * 1000) -or $client.ExitCode -ne 0) { throw 'Unclean exit' }
            Add-Case "Desktop $pass exit" PASS
        } catch {
            $failure = $_
            if ($window -and !$client.HasExited) {
                try {
                    $window.FindAll([TreeScope]::Descendants, [Condition]::TrueCondition) | ForEach-Object { $_.Current | Select-Object Name,AutomationId,ClassName,IsEnabled,IsOffscreen } | ConvertTo-Json | Set-Content "$run/tree.json" -Encoding utf8NoBOM
                    $rect = $window.Current.BoundingRectangle
                    $image = [Drawing.Bitmap]::new([int]$rect.Width, [int]$rect.Height)
                    $graphics = [Drawing.Graphics]::FromImage($image)
                    try {
                        $graphics.CopyFromScreen([int]$rect.X, [int]$rect.Y, 0, 0, $image.Size)
                        $image.Save("$run/window.png", [Drawing.Imaging.ImageFormat]::Png)
                    } finally { $graphics.Dispose(); $image.Dispose() }
                } catch { $summary.captureError = $_.Exception.Message }
            }
            throw $failure
        } finally {
            if (!$client.HasExited) { $summary.remainingClient = $client.Id }
            $folder = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Starward/log'
            $file = Join-Path $folder "Starward_$($client.StartTime.ToString('yyMMdd')).log"
            if (Test-Path $file) {
                $pattern = "(?ms)^\[\d{2}:\d{2}:\d{2}\.\d+\] \[\w+\] \[Starward\.exe \($($client.Id)\)\].*?(?=^\[\d{2}:\d{2}:\d{2}\.\d+\]|\z)"
                [regex]::Matches([IO.File]::ReadAllText($file), $pattern).Value | Set-Content "$run/client-$($client.Id).log" -Encoding utf8NoBOM
            }
            $client.Dispose()
        }
    }
}
