param([Parameter(Mandatory)][string]$CliDll)
$ErrorActionPreference = 'Stop'
$cli = (Resolve-Path -LiteralPath $CliDll).Path
$scratch = Join-Path ([IO.Path]::GetTempPath()) ("apexsys-cli-" + [Guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($scratch)

function Invoke-Cli([int]$Code, [string[]]$Arguments) {
    $stderr = Join-Path $scratch 'stderr.txt'
    $stdout = dotnet $cli @Arguments 2> $stderr
    $exit = $LASTEXITCODE
    if ($exit -ne $Code) {
        throw "Expected exit $Code, got ${exit}: $stdout $(Get-Content -Raw $stderr)"
    }
    if ($Code -eq 0) {
        if ((Get-Item $stderr).Length -ne 0) { throw 'Unexpected diagnostics on success' }
        return (($stdout -join "`n") | ConvertFrom-Json)
    }
    if ($stdout) { throw 'Failure must not produce a partial success response' }
    return (Get-Content -Raw $stderr | ConvertFrom-Json)
}

try {
    $before = Join-Path $scratch 'before file.json'
    $after = Join-Path $scratch 'after file.json'
    $invalid = Join-Path $scratch 'invalid file.json'
    $snapshot = @{
        SchemaVersion = 1; Application = 'Hardware Lens'; Machine = 'PRIVATE-FIXTURE-PC'
        CapturedAt = '2026-01-01T00:00:00Z'; IsRedacted = $false
        Categories = @(@{ Name = 'Storage'; Devices = @(@{ Name = 'Fixture Drive'; Details = @(
            @{ Name = 'Health'; Value = 'Healthy' }, @{ Name = 'Serial Number'; Value = 'SECRET-FIXTURE-SERIAL' }
        ) }) }); Warnings = @('PRIVATE-FIXTURE-PC warning'); Sample = $null
    }
    $snapshot | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath $before -Encoding utf8
    $snapshot.Categories[0].Devices[0].Details[0].Value = 'Degraded'
    $snapshot | ConvertTo-Json -Depth 12 | Set-Content -LiteralPath $after -Encoding utf8
    '{}' | Set-Content -LiteralPath $invalid -Encoding ascii
    $hashes = @($before, $after, $invalid | ForEach-Object { (Get-FileHash -LiteralPath $_).Hash })

    $summary = Invoke-Cli 0 @('snapshot', $before)
    if (!$summary.ok -or $summary.result.categories[0].name -ne 'Storage' -or $summary.result.warningCount -ne 1) {
        throw 'Snapshot summary failed'
    }
    $comparison = (Invoke-Cli 0 @('compare', $before, $after)).result
    if ($comparison.changeCount -ne 1 -or $comparison.changes[0].after -ne 'Degraded') { throw 'Comparison failed' }
    $report = (Invoke-Cli 0 @('report', $before)).result
    if (!$report.redacted -or $report.text -match 'PRIVATE-FIXTURE-PC|SECRET-FIXTURE-SERIAL' -or $report.text -notmatch 'Healthy') {
        throw 'Report redaction failed'
    }
    if ((Invoke-Cli 1 @('snapshot', $invalid)).ok -ne $false) { throw 'Malformed snapshot was accepted' }
    if ((Invoke-Cli 2 @('simulate', 'not-a-seed')).ok -ne $false) { throw 'Invalid seed was accepted' }
    $one = (Invoke-Cli 0 @('simulate', '123')).result
    $two = (Invoke-Cli 0 @('simulate', '123')).result
    if ($one.results.Count -ne 5 -or $one.status -ne 'Completed' -or ($one | ConvertTo-Json -Depth 12) -ne ($two | ConvertTo-Json -Depth 12)) {
        throw 'Modeled benchmark did not complete deterministically'
    }
    $cutoff = (Invoke-Cli 0 @('simulate-cutoff')).result
    if (!$cutoff.cutoff -or $cutoff.peakCpuTemperature -ne 93.5) { throw 'Modeled cutoff failed' }
    foreach ($i in 0..2) {
        if ((Get-FileHash -LiteralPath @($before, $after, $invalid)[$i]).Hash -ne $hashes[$i]) { throw 'Input was modified' }
    }
    Write-Output 'ApexSys CLI checks passed (summary, compare, redaction, rejection, simulation, cutoff, unchanged inputs).'
}
finally {
    $resolved = (Resolve-Path -LiteralPath $scratch).Path
    $parent = (Resolve-Path -LiteralPath ([IO.Path]::GetTempPath())).Path.TrimEnd([IO.Path]::DirectorySeparatorChar)
    if ((Split-Path -Parent $resolved) -eq $parent -and (Split-Path -Leaf $resolved) -match '^apexsys-cli-[0-9a-f]{32}$') {
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
