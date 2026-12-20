param([Parameter(Mandatory)][string]$Baseline)
$ErrorActionPreference = 'Stop'
$dll = (Resolve-Path -LiteralPath $Baseline).Path
$root = Join-Path $PWD ('artifacts/utf8-' + [guid]::NewGuid().ToString('N'))
$current = Join-Path $root 'candidate'
$original = Join-Path $root 'baseline'
dotnet build benchmarks/Utf8.cs -c Release --no-incremental -o $current -p:TreatWarningsAsErrors=true
if ($LASTEXITCODE) { exit $LASTEXITCODE }
Copy-Item -LiteralPath $current -Destination $original -Recurse
Copy-Item -LiteralPath $dll -Destination (Join-Path $original 'RayNetLib.dll') -Force
$hashes = Get-FileHash -LiteralPath (Join-Path $current 'RayNetLib.dll'), (Join-Path $original 'RayNetLib.dll')
if ($hashes[0].Hash -eq $hashes[1].Hash) { throw 'Baseline and candidate assemblies are identical.' }
$hashes | ForEach-Object { "$($_.Hash) $($_.Path)" } | Set-Content (Join-Path $root 'hashes.txt')
$csv = Join-Path $root 'measurements.csv'
'variant,trial,workload,calls,checksum,bytesPerCall,nsPerCall' | Set-Content $csv
$expected = @{}
foreach ($trial in 1..6) {
    $order = if ($trial % 2) { 'baseline','candidate' } else { 'candidate','baseline' }
    foreach ($variant in $order) {
        $output = dotnet (Join-Path $root "$variant/Utf8.dll")
        if ($LASTEXITCODE) { $output; exit $LASTEXITCODE }
        $rows = @($output -match '^utf8,')
        if ($rows.Count -ne 3 -or ($rows -notmatch '^utf8,(locations|short|long),')) { throw "Incomplete probe output for $variant." }
        foreach ($line in $rows) {
            $tag, $work, $calls, $sum, $bytes, $ns = $line.Split(',')
            if ($expected.ContainsKey($work) -and $expected[$work] -ne "$calls,$sum") {
                throw "Different results for $work."
            }
            $expected[$work] = "$calls,$sum"
            "$variant,$trial,$work,$calls,$sum,$bytes,$ns" | Add-Content $csv
        }
    }
}
$csv
Import-Csv $csv | Group-Object workload,variant | ForEach-Object {
    if ($_.Count -ne 6) { throw "Incomplete samples for $($_.Name)." }
    $times = @($_.Group | ForEach-Object { [double]$_.nsPerCall } | Sort-Object)
    $bytes = $_.Group.bytesPerCall | Sort-Object -Unique
    "$($_.Name) $bytes B/call, median $(($times[2]+$times[3])/2) ns, range $($times[0]) to $($times[5]) ns"
}
