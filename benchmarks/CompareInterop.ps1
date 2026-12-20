# From the repository root with SDK 11, both runtimes and a matching raylib 6.0 binary.
param([Parameter(Mandatory)][string]$Native)
$ErrorActionPreference = 'Stop'
$library = (Resolve-Path -LiteralPath $Native).Path
$proof = (New-Item -ItemType Directory -Path "artifacts/interop-$([guid]::NewGuid().ToString('N'))").FullName
Write-Output "Evidence in $proof"
$report = Join-Path $proof 'timings.csv'
'trial,runtime,operation,calls,checksum,managedBytes,nsPerCall' | Set-Content $report
$hash = (Get-FileHash -LiteralPath $library).Hash
"SDK $(dotnet --version)", "Native $library", "SHA256 $hash", "TieredCompilation=0" | Set-Content "$proof/environment.txt"

$previous = $env:DOTNET_TieredCompilation, $env:DOTNET_JitDisasm, $env:DOTNET_JitStdOutFile
try {
    # Request optimized code from the first call and collect disassembly outside the timed processes.
    $env:DOTNET_TieredCompilation = '0'
    foreach ($major in 10, 11) {
        $out = Join-Path $proof "net$major"
        dotnet build benchmarks/Interop.cs -c Release -o $out "-p:TargetFramework=net$major.0" "-p:LangVersion=$($major+4).0" -p:TreatWarningsAsErrors=true
        if ($LASTEXITCODE) { throw "Build failed for .NET $major." }
        $dump = Join-Path $proof "net$major.asm"
        $env:DOTNET_JitDisasm = 'Interop:*'
        $env:DOTNET_JitStdOutFile = $dump
        dotnet "$out/Interop.dll" $library 0 | Out-Null
        if ($LASTEXITCODE) { throw "Disassembly run failed for .NET $major." }
        foreach ($case in 'Polygon', 'Regular', 'Suppressed') {
            if (!(Select-String -SimpleMatch "Interop:$case(" -LiteralPath $dump -Quiet)) { throw "No disassembly for $case." }
        }
        $env:DOTNET_JitDisasm = $null
        $env:DOTNET_JitStdOutFile = $null
    }
    foreach ($trial in 1..6) {
        $order = if ($trial % 2) { 10, 11 } else { 11, 10 }
        foreach ($major in $order) {
            $rows = @(dotnet "$proof/net$major/Interop.dll" $library $trial)
            if ($LASTEXITCODE -or $rows.Count -ne 3 -or ($rows -notmatch "^$trial,$major\.")) {
                throw "Invalid run for .NET $major in trial $trial."
            }
            $rows | Add-Content $report
        }
    }
}
finally {
    $env:DOTNET_TieredCompilation, $env:DOTNET_JitDisasm, $env:DOTNET_JitStdOutFile = $previous
}
if ((Get-FileHash -LiteralPath $library).Hash -ne $hash) { throw 'Native library changed during the run.' }
Import-Csv $report | Group-Object runtime, operation | ForEach-Object {
    $times = @($_.Group | ForEach-Object { [double]$_.nsPerCall } | Sort-Object)
    if ($times.Count -ne 6) { throw "Incomplete timings for $($_.Name)." }
    $bytes = ($_.Group | Measure-Object managedBytes -Maximum).Maximum
    "$($_.Name) median $(($times[2]+$times[3])/2) ns, range $($times[0]) to $($times[-1]) ns, max $bytes managed bytes per batch"
}
