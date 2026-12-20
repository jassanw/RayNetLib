$ErrorActionPreference = 'Stop'
$dir = Join-Path $PWD ('artifacts/wrappers-' + [guid]::NewGuid().ToString('N'))
$variants = 'Managed','Hexa','RayCs'
foreach ($variant in $variants) {
    dotnet build "benchmarks/wrappers/$variant.cs" -c Release -o "$dir/$variant" -p:TreatWarningsAsErrors=true
    if ($LASTEXITCODE) { throw "Build failed for $variant." }
}
$csv = "$dir/results.csv"
'round,wrapper,operation,rid,runtime,sha256,hits,bytes,ns' | Set-Content $csv
$previous = $env:DOTNET_TieredCompilation
try {
    $env:DOTNET_TieredCompilation = '0'
    for ($i = 0; $i -lt 6; $i++) {
        for ($j = 0; $j -lt 3; $j++) {
            $variant = $variants[($i + $j) % 3]
            $result = dotnet "$dir/$variant/$variant.dll"
            if ($LASTEXITCODE -or $result.Count -ne 1 -or $result -cnotmatch '^polygon,[^,]+,[^,]+,[A-F0-9]{64},500000,0,[0-9]+\.[0-9]+$') {
                throw "Unexpected result from $variant. $result"
            }
            "$i,$variant,$result" | Add-Content $csv
        }
    }
} finally { $env:DOTNET_TieredCompilation = $previous }
$csv
Import-Csv $csv | Group-Object wrapper,sha256 | ForEach-Object {
    if ($_.Count -ne 6) { throw 'Native hash changed during comparison.' }
    $times = [double[]]$_.Group.ns | Sort-Object
    "$($_.Name) median $(($times[2]+$times[3])/2) ns, range $($times[0]) to $($times[5])"
}
