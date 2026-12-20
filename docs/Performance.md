# Performance experiments

The [roadmap](../ROADMAP.md#native-distribution-and-performance) tracks P01 through P10. Use Release builds and run the comparisons separately from other builds and tests. Allocation results cover managed bytes on the calling thread. Native allocations, driver memory and output-device timing need separate evidence.

## P01 and P05. Encoding text

The baseline is `a8bdef9`. Each shader name lookup and each call to `Text.Lines` created a temporary terminated UTF-8 array. The candidate reuses the existing `TextBuffer` with 256 bytes of stack storage and an `ArrayPool<byte>` rental for longer inputs. The prototype that fell back to a new array still allocated for long inputs. The public signatures and native entry points stay the same.

Run [CompareUtf8.ps1](../benchmarks/CompareUtf8.ps1) with the managed DLL extracted from the old package. The script builds the candidate and substitutes only the managed library in a second directory. It uses the same native binary in both processes. The workload checks lookup locations, line contents, a running checksum and the call count. A hidden OpenGL window is required.

```powershell
./benchmarks/CompareUtf8.ps1 -Baseline path/to/previous/RayNetLib.dll
```

Windows x64, .NET 11.0.0, six alternating pairs per workload. Both runs used the same native DLL from the new MSVC build. Times are median nanoseconds per operation with the observed minimum and maximum. Each process warmed up for 10,000 calls.

| Operation | Calls per process | Baseline bytes | Candidate bytes | Baseline ns | Candidate ns |
| --- | ---: | ---: | ---: | --- | --- |
| Uniform and attribute lookup pair | 100,000 | 80 | 0 | 1,136 (780 to 8,320) | 991 (782 to 2,508) |
| Split two short lines | 20,000 | 176 | 128 | 1,323 (882 to 3,576) | 1,390 (873 to 1,778) |
| Split two lines with 256 accented characters | 20,000 | 1,168 | 616 | 6,234 (4,704 to 31,822) | 5,021 (4,138 to 28,754) |

The allocation reduction repeated across all six pairs. The long input needed 523 UTF-8 bytes including the separator, second line and terminator. Pooling avoids a fresh array for that storage. The returned strings and array still allocate. The short-input time increased by about 5% in this run. The ranges overlap widely and the direction changed between the pilot and this run. No timing improvement or repeatable slowdown is established. The [consumer](../tests/Utf8Checks.cs) guards shader lookup allocations and checks embedded NULs, Unicode and line boundaries.

## P02 through P04. Runtime and interop

```powershell
./benchmarks/CompareInterop.ps1 -Native artifacts/native/runtimes/win-x64/native/raylib.dll
```

The script builds the same library sources with SDK 11, targeting .NET 10 with C# 14 and .NET 11 with C# 15. Both processes load one explicit native file. Tiered compilation is disabled for this comparison. Separate disassembly runs leave `net10.asm` and `net11.asm` beside the CSV. Each measured operation runs 8,388,608 times and consumes a checksum. The polygon check uses the public library. The other two benchmarks call native `ColorToInt` directly. The [pinned C function](https://github.com/raysan5/raylib/blob/dbc56a87da87d973a9c5baa4e7438a9d20121d28/src/rtextures.c#L4854-L4864) combines four bytes with a fixed amount of work. The suppressed import lives only in the benchmark.

| Runtime | Polygon ns | Normal call ns | Suppressed call ns |
| --- | --- | --- | --- |
| .NET 10.0.15 | 16.89 (11.28 to 21.66) | 5.08 (4.01 to 10.08) | 3.90 (3.36 to 10.96) |
| .NET 11.0.0 | 18.24 (14.00 to 39.42) | 4.70 (3.77 to 6.78) | 4.31 (3.69 to 8.32) |

All 36 timed batches produced the expected checksums and measured zero managed bytes. The .NET 11 x64 JIT listing shows a native call in each loop. The regular and suppressed benchmark methods occupied 180 and 90 bytes respectively. The small code size does not establish a timing win. This was a shared Windows machine with concurrent build activity. The timings overlap, so the shipping imports retain their normal GC transitions.

## P07 through P09. Safety and deployment

The focused ownership review followed the temporary UTF-8 buffer through each synchronous call. The shader methods release the rental on return and on exceptions. The line splitter copies returned text and releases native lines before the input rental expires. A broader ownership review remains open.

For the C# preview experiment, use a separate copy of the sources and an isolated output directory.

```sh
dotnet build RayNetLib.cs -c Release --no-incremental -p:LangVersion=preview "-p:Features=FileBasedProgram%3Bupdated-memory-safety-rules"
```

The .NET 11.0.100 compiler emitted 573 errors under the updated rules, including CS9377 for type-level unsafe contexts and CS9389 for extern members without an explicit safety classification. The generator and handwritten declarations would need coordinated changes. Keep the package on C# 15. These are preview migration diagnostics, not a count of memory defects.

For Native AOT, place both packages in `native/feed` and use a fresh NuGet cache. Local development packages and CI use the same managed version. A shared cache may otherwise select an older build. Use a Visual Studio x64 developer shell on Windows.

```powershell
dotnet publish tests/AotSmoke.cs -c Release -r win-x64 -o artifacts/aot
./artifacts/aot/AotSmoke.exe
```

The published x64 executable passed polygon and image readback checks. Its raylib DLL matched the packaged native build. This covers the two exercised paths on Windows x64. Other AOT workloads and platforms remain open.

## Native milestone evidence

The Windows x64 and x86 consumers passed the package, OpenGL, input replay and muted mixer tests with RayNetLib.Native. Both libraries exported 600 functions and passed 763 ABI facts plus by-value probes. The deliberately incorrect offset failed on both. The SDK package validator compared the managed package against `a8bdef9` with parameter-name checking enabled. The only package dependency is now RayNetLib.Native.

The five-target build and verification matrix is defined in [CI](../.github/workflows/native.yml). The Windows host could validate the workflow structure, the missing-target gate and a misplaced x86 binary. The Linux and macOS builds, C probes and consumers still require their hosts. The previous [release audit](ReleaseAudit.md) describes a different binary provider.
