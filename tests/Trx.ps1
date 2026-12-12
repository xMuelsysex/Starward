function Export-Trx {
    $ns = 'http://microsoft.com/schemas/VisualStudio/TeamTest/2010'
    $list = '8c84fa94-04c1-424b-9868-57a2d4851a1d'
    $doc = [xml]"<TestRun xmlns='$ns'><Times/><Results/><TestDefinitions/><TestEntries/><TestLists/><ResultSummary><Counters/></ResultSummary></TestRun>"
    function Add-Node($parent, $tag, $attributes) {
        $node = $doc.CreateElement($tag, $ns)
        foreach ($key in $attributes.Keys) { $node.SetAttribute($key, [string]$attributes[$key]) }
        $null = $parent.AppendChild($node)
        return $node
    }
    $root = $doc.DocumentElement
    $root.SetAttribute('id', [guid]::NewGuid().ToString())
    $root.SetAttribute('name', "Starward $Suite $Feature")
    $nodes = @{}
    foreach ($node in $root.ChildNodes) { $nodes[$node.LocalName] = $node }
    $nodes.Times.SetAttribute('start', $summary.started.ToString('o'))
    $nodes.Times.SetAttribute('finish', $summary.finished.ToString('o'))
    $null = Add-Node $nodes.TestLists TestList @{ id=$list; name='Regression' }
    $counts = @{ Passed=0; Failed=0; Error=0; NotExecuted=0 }
    foreach ($case in $cases) {
        $test = [guid]::NewGuid()
        $execution = [guid]::NewGuid()
        $outcome = @{ PASS='Passed'; FAIL='Failed'; BLOCKED='NotExecuted'; ERROR='Error' }[$case.Status]
        $counts[$outcome]++
        $unit = Add-Node $nodes.TestDefinitions UnitTest @{ id=$test; name=$case.Name; storage='test.ps1' }
        $null = Add-Node $unit Execution @{ id=$execution }
        $null = Add-Node $unit TestMethod @{ className="Starward.$Suite"; name=$case.Name; codeBase='test.ps1'; adapterTypeName='executor://starward/console' }
        $null = Add-Node $nodes.TestEntries TestEntry @{ testId=$test; executionId=$execution; testListId=$list }
        $result = Add-Node $nodes.Results UnitTestResult @{
            testId=$test; executionId=$execution; testListId=$list; testName=$case.Name; outcome=$outcome
            testType='13cdc9d9-ddb5-4fa4-a97d-d965ccfc6d4b'; computerName=[Environment]::MachineName
            duration=[timespan]::FromMilliseconds($case.DurationMs).ToString('c')
        }
        if ($case.Detail) {
            $errorInfo = Add-Node (Add-Node $result Output @{}) ErrorInfo @{}
            (Add-Node $errorInfo Message @{}).InnerText = $case.Detail
        }
    }
    $nodes.ResultSummary.SetAttribute('outcome', $(if ($summary.status -eq 'PASS') { 'Completed' } else { 'Failed' }))
    $counters = $nodes.ResultSummary.FirstChild
    $counters.SetAttribute('total', [string]$cases.Count)
    $counters.SetAttribute('executed', [string]($cases.Count - $counts.NotExecuted))
    foreach ($key in 'passed','failed','error','notExecuted') { $counters.SetAttribute($key, [string]$counts[$key]) }
    $doc.Save("$run/results.trx")
}
