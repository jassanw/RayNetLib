param(
    [Parameter(Mandatory)][string]$Baseline,
    [ValidateRange(6, 100)][int]$Pairs = 6
)

$ErrorActionPreference = 'Stop'
if ($Pairs % 2) { throw 'Use an even number of pairs to balance execution order.' }
$root = Join-Path $PWD ('artifacts/rendering-' + [guid]::NewGuid().ToString('N'))
$package = (Resolve-Path -LiteralPath $Baseline).Path
$probes = [ordered]@{ Batches = @(); PixelEdits = @('--uploads-only'); Frames = @('--long') }
foreach ($probe in $probes.Keys) {
    dotnet build "benchmarks/$probe.cs" -c Release -o "$root/current" -p:TreatWarningsAsErrors=true
    if ($LASTEXITCODE) { throw "Build failed for $probe." }
}

Copy-Item -LiteralPath "$root/current" -Destination "$root/baseline" -Recurse
$zip = [IO.Compression.ZipFile]::OpenRead($package)
try {
    $dll = $zip.GetEntry('lib/net11.0/RayNetLib.dll')
    if (!$dll) { throw 'Expected a .NET 11 RayNetLib package.' }
    [IO.Compression.ZipFileExtensions]::ExtractToFile($dll, "$root/baseline/RayNetLib.dll", $true)
}
finally { $zip.Dispose() }
$hashes = Get-FileHash -LiteralPath "$root/baseline/RayNetLib.dll","$root/current/RayNetLib.dll",$package
if ($hashes[0].Hash -eq $hashes[1].Hash) { throw 'Expected different managed assemblies.' }
$hashes += Get-ChildItem "$root/current/runtimes/*/native/*","$root/current/*.dll" -File |
    Where-Object Name -ne RayNetLib.dll | Get-FileHash
$hashes | ForEach-Object { "$($_.Hash) $($_.Path)" } | Set-Content "$root/hashes.txt"
dotnet --info | Set-Content "$root/host.txt"
Write-Host "Rendering logs in $root"

function Get-RenderMedian([double[]]$Values) {
    $sorted = $Values | Sort-Object
    $mid = $Values.Length / 2
    ($sorted[$mid - 1] + $sorted[$mid]) / 2
}

$reference = @{}
$samples = foreach ($trial in 1..$Pairs) {
    $order = if ($trial % 2) { 'baseline','current' } else { 'current','baseline' }
    foreach ($probe in $probes.Keys) {
        foreach ($revision in $order) {
            $options = $probes[$probe]
            $lines = dotnet "$root/$revision/$probe.dll" @options
            $rc = $LASTEXITCODE
            $lines | Set-Content "$root/$trial-$revision-$probe.log"
            if ($rc) { throw "$probe failed for $revision in trial $trial." }

            $hostInfo = @($lines -cmatch '^host,')
            $outputs = @($lines -cmatch '^output,[\w-]+,[A-F0-9]{64}$')
            $expected = if ($probe -eq 'Frames') { 1 } else { 5 }
            if ($hostInfo.Count -ne 1 -or $outputs.Count -ne $expected) { throw "Missing $probe metadata." }
            if (!$reference.hostInfo) { $reference.hostInfo = $hostInfo[0] }
            if (!$reference[$probe]) { $reference[$probe] = $outputs -join ';' }
            if ($hostInfo[0] -cne $reference.hostInfo -or ($outputs -join ';') -cne $reference[$probe]) {
                throw "Runtime or output changed for $probe."
            }

            if ($probe -eq 'Frames') {
                $frame = @($lines -cmatch '^1500,')
                if ($frame.Count -ne 1 -or $frame[0] -cnotmatch '^1500,(\d+\.\d+),(\d+\.\d+),(\d+\.\d+),0$') {
                    throw 'Incomplete frame run or unexpected allocations.'
                }
                "frames,scene,$revision,$trial,1500,0,,,$($Matches[1]),$($Matches[2]),$($Matches[3])"
                continue
            }

            $rows = $lines -cmatch '^render,' | ConvertFrom-Csv -Header kind,work,round,path,calls,cpu,readback,bytes
            $groups = @($rows | Group-Object work,path,calls)
            $expected = if ($probe -eq 'Batches') { 10 } else { 5 }
            if ($groups.Count -ne $expected) { throw "Missing $probe cases." }
            foreach ($group in $groups) {
                $data = $group.Group
                if ($data.Count -ne 24 -or ($data.round -join ',') -ne (1..24 -join ',')) {
                    throw "Incomplete rounds for $($group.Name)."
                }
                $first = $data[0]
                $cpu = Get-RenderMedian $data.cpu
                $readback = Get-RenderMedian $data.readback
                $bytes = ($data.bytes | Measure-Object -Maximum).Maximum
                "$($first.work),$($first.path),$revision,$trial,$($first.calls),$bytes,$cpu,$readback,,,"
            }
        }
    }
}

$csv = "$root/medians.csv"
'workload,path,revision,trial,calls,bytes,submission,readback,p50,p95,p99' | Set-Content $csv
$samples | Add-Content $csv
Import-Csv $csv | Group-Object workload,path,revision | ForEach-Object {
    if ($_.Count -ne $Pairs) { throw "Incomplete comparison for $($_.Name)." }
    $runs = $_.Group
    $metrics = foreach ($field in 'submission','readback','p50','p95','p99') {
        if ($runs[0].$field) {
            $values = [double[]]$runs.$field
            $range = $values | Measure-Object -Minimum -Maximum
            "$field $(Get-RenderMedian $values) [$($range.Minimum)-$($range.Maximum)]"
        }
    }
    "$($_.Name) $($metrics -join ', ') us, $($runs.bytes | Sort-Object -Unique) B"
}
