param(
    [Parameter(Mandatory)][string]$Baseline,
    [string]$Runtime = 'dotnet'
)

$ErrorActionPreference = 'Stop'
$previous = (Resolve-Path -LiteralPath $Baseline).Path
$root = Join-Path $PWD ('artifacts/pixels-' + [guid]::NewGuid().ToString('N'))
$current = Join-Path $root 'current'
$original = Join-Path $root 'native'
dotnet build benchmarks/Pixels.cs -c Release --no-incremental -o $current -p:TreatWarningsAsErrors=true
if ($LASTEXITCODE) { exit $LASTEXITCODE }
Copy-Item -LiteralPath $current -Destination $original -Recurse
Copy-Item -LiteralPath $previous -Destination (Join-Path $original 'RayNetLib.dll') -Force
$hashes = Get-FileHash -LiteralPath (Join-Path $original 'RayNetLib.dll'), (Join-Path $current 'RayNetLib.dll')
if ($hashes[0].Hash -eq $hashes[1].Hash) { throw 'Expected a pre-optimization baseline.' }
$hashes += Get-ChildItem -Path "$current/runtimes/*/native/*" -File | Get-FileHash
$hashes | ForEach-Object { "$($_.Hash) $($_.Path)" } | Set-Content (Join-Path $root 'hashes.txt')

$csv = Join-Path $root 'measurements.csv'
$csv
'variant,trial,operation,pixels,calls,checksum,bytes,nsPerCall' | Set-Content $csv
$expected = @{}
$intrinsics = $env:DOTNET_EnableHWIntrinsic
$tiering = $env:DOTNET_TieredCompilation
try {
    $env:DOTNET_TieredCompilation = '0'
    foreach ($trial in 1..6) {
        $order = if ($trial % 2) { 'native','scalar','simd' } else { 'simd','scalar','native' }
        foreach ($variant in $order) {
            $env:DOTNET_EnableHWIntrinsic = if ($variant -eq 'scalar') { '0' } else { '1' }
            $dir = if ($variant -eq 'native') { $original } else { $current }
            $output = & $Runtime (Join-Path $dir 'Pixels.dll')
            if ($LASTEXITCODE) { $output; throw "Probe failed for $variant." }
            $output | Set-Content (Join-Path $root "$trial-$variant.log")
            $hardware = $variant -ne 'scalar'
            $hostInfo = @($output -cmatch '^runtime,')
            if ($hostInfo.Count -ne 1 -or $hostInfo[0] -notmatch "^runtime,([^,]+),$hardware$") {
                throw "Unexpected SIMD state for $variant. $hostInfo"
            }
            if (!$expected.ContainsKey('rid')) { $expected['rid'] = $Matches[1] }
            if ($expected['rid'] -ne $Matches[1]) { throw 'Runtime changed during benchmark.' }
            $rows = @($output -cmatch '^pixels,(invert|replace),(3|17|4099|262147),')
            if ($rows.Count -ne 8) { throw "Incomplete $variant benchmark." }
            $seen = @{}
            foreach ($row in $rows) {
                $tag, $op, $length, $calls, $sum, $bytes, $ns = $row.Split(',')
                $key = "$op,$length"
                if ($seen.ContainsKey($key) -or $bytes -ne '0' -or [double]$ns -le 0) {
                    throw "Invalid measurement for $variant $row."
                }
                $seen[$key] = $true
                if ($trial -eq 1 -and $variant -eq 'native') { $expected[$key] = "$calls,$sum" }
                if ($expected[$key] -ne "$calls,$sum") { throw "Different results for $key." }
                "$variant,$trial,$op,$length,$calls,$sum,$bytes,$ns" | Add-Content $csv
            }
        }
    }
}
finally {
    $env:DOTNET_EnableHWIntrinsic = $intrinsics
    $env:DOTNET_TieredCompilation = $tiering
}

Import-Csv $csv | Group-Object operation,pixels,variant | ForEach-Object {
    if ($_.Count -ne 6) { throw "Incomplete samples for $($_.Name)." }
    $times = @($_.Group | ForEach-Object { [double]$_.nsPerCall } | Sort-Object)
    "$($_.Name) median $(($times[2]+$times[3])/2) ns, range $($times[0]) to $($times[5]) ns"
}
