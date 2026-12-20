# Performance experiments

The [roadmap](../ROADMAP.md#native-distribution-and-performance) tracks P01 through P22. Use Release builds and run the comparisons separately from other builds and tests. Allocation results cover managed bytes on the calling thread. Native allocations, driver memory and output-device timing need separate evidence.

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

## P06. RGBA8 image edits

`Image.Invert()` and `Image.ReplaceColor()` now edit single-level RGBA8 images in place. The existing edit guard still rejects disposed owners and mipmaps. Other formats use the original native calls. The [raylib implementation](https://github.com/raysan5/raylib/blob/dbc56a87da87d973a9c5baa4e7438a9d20121d28/src/rtextures.c#L2767) allocates a color buffer and replaces the original image data. Keeping the storage avoids that work. Native heap use was not independently measured.

Inversion flips RGB bits in groups of four pixels and handles leftover pixels one at a time. Processing an overlapping final vector would invert some pixels twice. Replacement compares all four bytes through the runtime's `Span<uint>.Replace`. Both operations use the in-memory byte order of `Color`.

### Results

Each cell gives median microseconds per call and the range across six runs. The machine was an Intel Core i7-1365U running Windows, SDK 11.0.100 and .NET 11.0.0. The baseline DLL was built from `5217efe`, which already used the official native library. The same benchmark and native library ran in all three configurations for each architecture.

| Process | Operation | Pixels | Prior wrapper | In place, intrinsics off | In place, intrinsics on |
| --- | --- | ---: | ---: | ---: | ---: |
| x64 | Invert | 4,099 | 19.08 (15.19 to 55.05) | 3.11 (2.71 to 4.91) | 0.77 (0.41 to 0.99) |
| x64 | Replace | 4,099 | 18.98 (12.90 to 67.82) | 3.76 (3.02 to 6.46) | 0.64 (0.41 to 1.74) |
| x64 | Invert | 262,147 | 1724.20 (1278.91 to 1962.52) | 179.82 (149.11 to 226.23) | 70.11 (21.84 to 132.94) |
| x64 | Replace | 262,147 | 1861.97 (1369.62 to 3149.03) | 244.43 (196.91 to 397.65) | 39.61 (21.75 to 142.03) |
| x86 | Invert | 4,099 | 22.89 (20.31 to 27.93) | 3.10 (1.46 to 7.54) | 0.76 (0.55 to 0.91) |
| x86 | Replace | 4,099 | 31.14 (28.13 to 38.53) | 3.54 (1.71 to 5.03) | 0.71 (0.39 to 4.68) |
| x86 | Invert | 262,147 | 2190.41 (1865.58 to 2547.23) | 189.24 (97.74 to 234.14) | 49.94 (27.52 to 354.78) |
| x86 | Replace | 262,147 | 2518.83 (2176.49 to 3103.93) | 343.37 (131.14 to 401.53) | 55.06 (26.65 to 249.68) |

The accelerated implementation beat the prior wrapper across all measured ranges, including the 3 and 17 pixel cases. At 262,147 pixels on x64 the overall median improvements were 24.6× for inversion and 47.0× for replacement. The in-place implementation alone accounts for much of the gain. Enabling intrinsics improved the x64 medians by another 2.6× and 6.2× respectively. Disabling intrinsics affects the entire process. The x86 ranges overlap for some comparisons with the scalar path, and the small inputs show no consistent SIMD advantage. Treat the magnitudes as workload-specific. Arm64 performance still needs a matching host.

All 288 timed batches reported zero managed bytes and passed full pixel comparisons. Independent package tests exercise lengths 1 through 65, transparent pixels, identical RGB with different alpha, a second inversion, RGB conversion, mipmaps and disposal. The check also performs 1,000 warmed pairs with zero managed bytes. The normal JIT listing shows `vpxor` for inversion and a call to the runtime replacement helper. A separate diagnostic run with ReadyToRun disabled shows `vpcmpeqd` and `vpblendvb` in that helper. The forced scalar runs use no vector pixel loops.

### Reproduction

Build `RayNetLib.dll` in a separate checkout at `5217efe` with the official package, or extract it from a matching baseline package. From the current checkout use PowerShell 7 and the same .NET 11 runtime throughout each comparison.

```powershell
./benchmarks/ComparePixels.ps1 -Baseline path/to/previous/RayNetLib.dll
./benchmarks/ComparePixels.ps1 -Baseline path/to/previous/RayNetLib.dll -Runtime path/to/x86/dotnet.exe
dotnet run --file Verify.cs -- --also-scalar
```

The [driver](../benchmarks/ComparePixels.ps1) reverses execution order each round, disables tiering, checks the actual hardware acceleration flag and saves hashes, process logs and a CSV under `artifacts/pixels-*/`. The [workload](../benchmarks/Pixels.cs) alternates two alpha values on a single scanline. It toggles one color for replacement and validates every output pixel after an odd number of calls. Setup, warmup, readback and checksums run outside the timer. For disassembly, set `DOTNET_JitDisasm` to `*Run* *Invert* *Replace*` and `DOTNET_TieredCompilation` to `0` in a separate process. Set `DOTNET_ReadyToRun=0` there to inspect the runtime helper.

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

The published x64 executable passed polygon, image readback, inversion and replacement checks. Its raylib DLL matched the packaged official build. This covers the exercised paths on Windows x64. Other AOT workloads and platforms remain open.

## P11 and P22. Packed RGBA

The [color benchmark](../benchmarks/Colors.cs) checks 4,096 seeded colors against an independent big-endian byte reader. It measures 8,388,608 conversions in each direction. A third workload copies an existing 400 × 240 RGBA image into a caller buffer, packs the pixels and writes a second buffer. Each image sample times 100 frames and checks every pixel afterward. These are CPU copy and conversion costs, excluding rendering and GPU upload.

Run the following in PowerShell 7 at the repository root with the official native package in the feed. Keep the earlier managed package outside the feed. For x86, supply the path of a .NET 11 x86 host with `-Runtime`.

```powershell
./benchmarks/CompareColors.ps1 -SelfTest
./benchmarks/CompareColors.ps1 -Baseline path/to/RayNetLib.0.1.0-alpha.3.nupkg
```

The [driver](../benchmarks/CompareColors.ps1) swaps only the managed assembly, disables tiering and reverses order on alternate rounds. It stores hashes, process logs and raw CSV in `artifacts/colors-*/`. Missing or duplicate measurements, changed runtimes, changed work or checksums, managed allocations and invalid times fail the comparison. A median over 5% slower triggers investigation on a consistent machine. The hosted matrix checks correctness and allocation budgets without enforcing wall-clock timings.

Two managed prototypes preserved the same signatures. Explicit shifts rebuilt a color from separate byte values. The selected implementation uses the existing sequential four-byte layout and reverses the byte order on little-endian hosts. Across six alternating pairs on Windows x64, unpacking took a median 7.93 ns with shifts and 0.44 ns with the layout conversion. The ranges were 6.86 to 9.71 and 0.36 to 0.88 ns. The image timings overlapped in this prototype comparison, so the choice rests on unpacking. The generated declarations stay intact for the ABI audit.

The comparison used .NET 11.0.0 on an Intel Core i7-1365U with the official raylib 6.0 binaries for Windows. The candidate assembly matched the DLL in the alpha.4 package by SHA-256. Each value is a median of six runs with the minimum and maximum in parentheses. The reduction uses unrounded medians.

| Host | Work per iteration | alpha.3 | alpha.4 | Less time |
| --- | --- | ---: | ---: | ---: |
| x64 | Pack, ns per pixel | 4.097 (3.064 to 5.995) | 0.644 (0.521 to 0.960) | 84.3% |
| x64 | Unpack, ns per pixel | 3.805 (3.272 to 7.698) | 0.677 (0.593 to 0.885) | 82.2% |
| x64 | Copy and pack, µs per image | 520.8 (418.2 to 902.4) | 153.9 (127.3 to 263.8) | 70.4% |
| x86 | Pack, ns per pixel | 5.140 (3.304 to 7.282) | 0.738 (0.523 to 1.271) | 85.6% |
| x86 | Unpack, ns per pixel | 3.779 (3.280 to 6.609) | 0.748 (0.507 to 1.327) | 80.2% |
| x86 | Copy and pack, µs per image | 508.1 (436.2 to 592.6) | 206.0 (131.6 to 351.1) | 59.5% |

The candidate took less time in every pair. Both versions allocated zero managed bytes on the measured thread in all 72 samples. Separate `dotnet-trace` runs included startup, so only the unprofiled comparisons contributed timings. The x64 JIT disassembly shows `movbe` loads in the loops where alpha.3 called `ColorToInt` or `GetColor`. The per-pixel values measure throughput across a loop. They do not predict the latency of one isolated call or a game's frame rate.

[Package checks](../tests/ColorChecks.cs) independently compare each direction with raylib for every possible value of each channel against three fixed channels and 65,536 seeded inputs. They run alongside literal checks for channel order and default opacity. Strict package validation against alpha.3 includes parameter names.

## P21. Native heap diagnostics

Run the following from an x64 Visual Studio developer shell with the C++ desktop tools. Use the normal package setup first. The optional build accepts the same pinned source tarball as [BuildNative](Native.md#optional-source-builds) after the runtime identifier.

```powershell
dotnet run --file tools/BuildNative.cs -- --diagnostics win-x64
dotnet build tests/diagnostics/Memory.cs -c Release -o artifacts/heap-check
dotnet artifacts/heap-check/Memory.dll
dotnet artifacts/heap-check/Memory.dll --retain
```

The final command is a negative control. Require exit 1 and one extra 4,096-byte block followed by a return to baseline. A failed build, missing export or load error does not count.

The [probe](../tests/diagnostics/Heap.c) reads normal blocks from the static MSVC debug CRT linked into the diagnostic DLL. Only the [test process](../tests/diagnostics/Memory.cs) redirects RayNetLib imports to that file. It lives in `artifacts/diagnostics/win-x64`, outside both packaging paths. The exercise covers CPU storage in this DLL. It cannot establish GPU memory use, peak allocation rate or the behavior of the official binary.

On Windows x64 the warm baseline was zero blocks. A 64 × 64 RGBA8 image, 256 mono float samples and a 4,096-byte native buffer produced exactly three live blocks totaling 21,504 bytes. After 10,000 create and dispose cycles, both counters returned to zero. The retained buffer control gave exit 1 with one extra block and 4,096 bytes, then both counters returned to zero after cleanup. The manual custom CI run includes both checks.

## Input snapshots and resource cleanup

`Window.GetKeyState` returns a value containing down, pressed, released and repeated flags. To reuse observations in several systems, capture keys into caller storage once after polling or replay. Sample again when another event should be visible. Capture leaves both the key queue and character queue alone. For one flag on one key, call the individual query.

```csharp
Span<KeyState> states = stackalloc KeyState[2];
window.GetKeyStates([Key.A, Key.D], states);
int direction = (states[1].Down ? 1 : 0) - (states[0].Down ? 1 : 0);
```

The [keyboard benchmark](../benchmarks/Keys.cs) replays a key press and checks the same four flags for eight keys and eight readers in each of 10,000 simulated updates. No frame or event polling occurs inside the timer. On Windows x64, .NET 11.0.0 with tiered compilation disabled, six alternating runs gave these medians and ranges. Timings came from a shared host.

| Method | Median ms | Range ms |
| --- | ---: | ---: |
| Poll each flag for each reader | 33.24 | 31.18 to 62.28 |
| Sample the registered span once | 7.07 | 6.83 to 8.02 |
| Sample on first access with a bit mask | 7.85 | 7.49 to 8.73 |

Each snapshot variant reads 32 native flags per update in place of 256. Their ranges overlap. Explicit snapshots avoid hidden cache invalidation on replay. The consumer checks duplicate keys, a short destination, the key queue and a retained snapshot across release and the next frame.

The [resource benchmark](../benchmarks/Lifetimes.cs) measures tracking and disposing 8,192 precreated test objects. Both versions require the same reverse order and verify early, repeated and out-of-order disposal. A forward list search for each release took a median 200.18 ms (176.94 to 231.34). Removing the last reference directly took 0.278 ms (0.262 to 0.888). All six pairs and the keyboard samples allocated zero managed bytes on the calling thread. The measurement excludes object construction and native destruction. Arbitrary early removal can still scan the list. The packaged window test exercises 256 real textures, releases every other texture early, closes the window and checks repeated disposal.

## Wrapper comparison

Run `./benchmarks/CompareWrappers.ps1` in PowerShell 7 on Windows x64 with the official package staged. The [shared loop](../benchmarks/wrappers/Polygon.cs) runs one million alternating point-in-polygon hits and misses per process. It checks 500,000 hits and zero timed managed bytes. It reads the binary actually loaded in each process and records the full SHA-256 in the CSV. The two external wrappers are benchmark dependencies only.

Six rotating rounds on .NET 11.0.0, with tiered compilation disabled, gave the following results. Ranges overlap on this shared host, and Hexa loaded a different build. No general throughput ranking follows from this experiment.

| Wrapper | Native SHA-256 prefix | Median ns per query | Range ns |
| --- | --- | ---: | ---: |
| RayNetLib 1.0 candidate | C62606798C3F | 39.57 | 21.48 to 78.30 |
| Raylib-cs 8.1.0 | C62606798C3F | 26.88 | 17.13 to 83.11 |
| Hexa.NET.Raylib 1.2.2 | C5CF3C83DB6D | 30.55 | 22.27 to 38.70 |

## 1.0 evidence

* [Pixel edits and transfers](PixelEdits.md) cover P13, P14 and P19.
* [Bulk operations](Bulk.md) cover P06.4 through P06.8 and P20. Test the scalar path separately on each architecture.
* [Atlas drawing, primitive spans and HUD text](Batches.md) cover P12, P16 and P18. Allocation results and synchronization costs are reported separately.
* [Release checks](Release.md) cover package provenance, compatibility and outstanding host runs. The diagnostic native heap measures CPU allocations in a separate debug DLL. It does not measure driver allocations.

## Native milestone evidence

The Windows x64 and x86 consumers passed the package, OpenGL, input replay and muted mixer tests with RayNetLib.Native. Both libraries exported 600 functions and passed 763 ABI facts plus by-value probes. The deliberately incorrect offset failed on both. The SDK package validator compared the managed package against `a8bdef9` with parameter-name checking enabled. The only package dependency is now RayNetLib.Native.

The official package includes seven runtime assets. Static export inspection found all 600 expected names in each. The x64 and x86 Windows probes and consumers passed with the official package. Strict API validation against alpha.2 included parameter names. A separate Windows x64 source build passed its isolated consumer. The [CI matrix](../.github/workflows/native.yml) still needs to run on Windows Arm64, Linux and macOS. The previous [release audit](ReleaseAudit.md) describes a different binary provider.
