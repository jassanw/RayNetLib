[CmdletBinding(DefaultParameterSetName='compare')]
param(
    [Parameter(ParameterSetName='compare', Mandatory)][string]$Baseline,
    [Parameter(ParameterSetName='compare')][string]$Runtime = 'dotnet',
    [Parameter(ParameterSetName='test', Mandatory)][switch]$SelfTest
)

$ErrorActionPreference = 'Stop'
$operations = 'pack','unpack','image'

function Read-ColorRun([string[]]$Lines, [hashtable]$Reference) {
    $info = @($Lines -cmatch '^runtime,')
    if ($info.Count -ne 1 -or $info[0] -cnotmatch '^runtime,[a-z0-9-]+,11\.0\.\d+$') {
        throw 'Expected one .NET 11 runtime.'
    }
    if ($Reference -and $Reference.runtime -cne $info[0]) { throw 'Runtime changed.' }
    $result = @{runtime = $info[0]}
    foreach ($line in $Lines -cmatch '^colors,') {
        if ($line -cnotmatch '^colors,(pack|unpack|image),([1-9]\d*),(-?\d+),0,(\d+(?:\.\d+)?)$') {
            throw "Invalid measurement or managed allocation: $line"
        }
        $op = $Matches[1]
        $duration = [double]$Matches[4]
        if ($result.ContainsKey($op) -or $duration -le 0 -or ![double]::IsFinite($duration)) {
            throw "Duplicate or invalid timing: $line"
        }
        $result[$op] = @{work = "$($Matches[2]),$($Matches[3])"; ns = $duration}
        if ($Reference -and $Reference[$op].work -cne $result[$op].work) { throw "Different results for $op." }
    }
    if ($result.Count -ne 4) { throw 'Missing workload.' }
    $result
}

function Get-ColorMedian([double[]]$Values) {
    if ($Values.Count -ne 6) { throw 'Expected six samples.' }
    $v = $Values | Sort-Object
    ($v[2] + $v[3]) / 2
}

function Test-ColorRegression([double]$Before, [double]$After) {
    $After -gt 1.05 * $Before
}

if ($SelfTest) {
    $good = 'runtime,win-x64,11.0.0','colors,pack,2,23,0,5.1','colors,unpack,2,45,0,3.1','colors,image,1,12,0,100'
    $reference = Read-ColorRun $good
    $null = Read-ColorRun $good $reference
    foreach ($bad in @(
        $good[0..2], ($good + $good[1]), ($good -replace 'win-x64','win-x86'),
        ($good -replace '2,23','1,23'), ($good -replace '23,0','24,0'),
        ($good -replace '23,0','23,8'), ($good -replace '5\.1','0')
    )) {
        try { $null = Read-ColorRun $bad $reference }
        catch { continue }
        throw "Bad measurement accepted: $bad"
    }
    if ((Get-ColorMedian @(9,3,2,7,1,5)) -ne 4) { throw 'Wrong median.' }
    if ((Test-ColorRegression 100 105) -or !(Test-ColorRegression 100 106)) { throw 'Wrong threshold.' }
    'Color measurement controls passed.'
    return
}

$root = Join-Path $PWD ('artifacts/colors-' + [guid]::NewGuid().ToString('N'))
$old = Join-Path $root 'baseline'
$new = Join-Path $root 'candidate'
$package = (Resolve-Path -LiteralPath $Baseline).Path
dotnet build benchmarks/Colors.cs -c Release --no-incremental -o $new -p:TreatWarningsAsErrors=true
if ($LASTEXITCODE) { throw 'Build failed.' }
Copy-Item -LiteralPath $new -Destination $old -Recurse
$zip = [IO.Compression.ZipFile]::OpenRead($package)
try {
    $dll = $zip.GetEntry('lib/net11.0/RayNetLib.dll')
    if (!$dll) { throw 'Expected a .NET 11 RayNetLib package.' }
    [IO.Compression.ZipFileExtensions]::ExtractToFile($dll, "$old/RayNetLib.dll", $true)
}
finally { $zip.Dispose() }
$hashes = Get-FileHash -LiteralPath "$old/RayNetLib.dll","$new/RayNetLib.dll"
if ($hashes[0].Hash -eq $hashes[1].Hash) { throw 'Identical managed assemblies.' }
$hashes += Get-ChildItem -Path "$new/runtimes/*/native/*" -File | Get-FileHash
$hashes | ForEach-Object { "$($_.Hash) $($_.Path)" } | Set-Content "$root/hashes.txt"
$csv = "$root/measurements.csv"
$csv
'variant,round,operation,calls,checksum,bytes,nsPerCall' | Set-Content $csv
$tiering = $env:DOTNET_TieredCompilation
$reference = $null
try {
    $env:DOTNET_TieredCompilation = '0'
    foreach ($round in 1..6) {
        $order = if ($round % 2) { 'baseline','candidate' } else { 'candidate','baseline' }
        foreach ($variant in $order) {
            $lines = & $Runtime "$root/$variant/Colors.dll"
            $rc = $LASTEXITCODE
            $lines | Set-Content "$root/$round-$variant.log"
            if ($rc) { throw "$variant failed in round $round." }
            $run = Read-ColorRun $lines $reference
            if (!$reference) { $reference = $run; $reference.runtime }
            foreach ($line in $lines -cmatch '^colors,') {
                "$variant,$round,$($line.Substring(7))" | Add-Content $csv
            }
        }
    }
}
finally { $env:DOTNET_TieredCompilation = $tiering }

$results = Import-Csv $csv
$regressions = @()
foreach ($op in $operations) {
    $rows = $results | Where-Object operation -eq $op
    $medians = foreach ($variant in 'baseline','candidate') {
        [double[]]$times = ($rows | Where-Object variant -eq $variant).nsPerCall
        $median = Get-ColorMedian $times
        $range = $times | Measure-Object -Minimum -Maximum
        Write-Host "$op $variant $median ns/call (range $($range.Minimum) to $($range.Maximum))"
        $median
    }
    if (Test-ColorRegression $medians[0] $medians[1]) { $regressions += $op }
}
if ($regressions.Count) { throw "Investigate median regressions over 5% on this host: $regressions" }
