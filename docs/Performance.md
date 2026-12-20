# Measuring performance

[Stage the native package](Native.md) and run Release builds from the repository root. Keep the machine, runtime, native binary and input fixed when comparing RayNetLib revisions.

## Choose a workload

```sh
dotnet run --file benchmarks/Geometry.cs -c Release -- --filter "*" --inProcess
dotnet run --file benchmarks/HotPaths.cs -c Release -- --filter "*" --inProcess
dotnet run --file benchmarks/GeometryWorkload.cs -c Release
dotnet run --file benchmarks/Bulk.cs -c Release
dotnet run --file benchmarks/PixelEdits.cs -c Release
dotnet run --file benchmarks/Lifetimes.cs -c Release
```

The first two commands use BenchmarkDotNet. [Bulk](../benchmarks/Bulk.cs) compares individual calls with batches for audio, transforms, 2D camera projection and collision searches. Segment searches place the only hit last to time a full scan. [PixelEdits](../benchmarks/PixelEdits.cs) measures CPU image edits. [Lifetimes](../benchmarks/Lifetimes.cs) measures resource tracking and disposal order, excluding native destruction.

[GeometryWorkload](../benchmarks/GeometryWorkload.cs) measures 2D projection, unprojection, segment tests with mixed results and guaranteed crossings, and a cursor pick that combines them. Each row reports the operation count, checksum, managed bytes and nanoseconds per operation.

These workloads need a display and OpenGL.

```sh
dotnet run --file benchmarks/PixelEdits.cs -c Release -- --window
dotnet run --file benchmarks/Batches.cs -c Release
dotnet run --file benchmarks/Keys.cs -c Release
dotnet run --file benchmarks/Frames.cs -c Release
```

* [PixelEdits](../benchmarks/PixelEdits.cs) checks full, packed and strided texture updates. Use `-- --uploads-only` to skip CPU image edits. Each case starts with a cleared texture and checks all pixels after the update, including those outside the region.
* [Batches](../benchmarks/Batches.cs) checks drawing and text before timing. Append `-- --check` to skip timings. Each sprite still issues a native draw.
* [Keys](../benchmarks/Keys.cs) compares repeated polling with snapshots and on-demand caching under replay.
* [Frames](../benchmarks/Frames.cs) warms up for 100 frames and reports p50, p95 and p99 in microseconds over 300 uncapped frames. Append `-- --long` for 1,500. Timing includes buffer swaps and event polling. Use a GPU profiler for GPU time.

## Compare revisions

Verify identical results before interpreting timings. Alternate execution order for at least five pairs and report medians, ranges and allocations. Investigate repeatable slowdowns above 5%. Keep raw logs and hashes. Shared CI runners check correctness and allocations without enforcing wall-clock limits.

The PowerShell drivers take a previous managed package for rendering and colors and a previous managed assembly for text and pixels.

```powershell
./benchmarks/CompareColors.ps1 -SelfTest
./benchmarks/CompareColors.ps1 -Baseline path/to/previous.nupkg
./benchmarks/CompareUtf8.ps1 -Baseline path/to/previous/RayNetLib.dll
./benchmarks/ComparePixels.ps1 -Baseline path/to/previous/RayNetLib.dll
./benchmarks/CompareRendering.ps1 -Baseline path/to/RayNetLib.1.0.0.nupkg -Pairs 12
```

`CompareRendering.ps1` builds the three rendering probes sequentially and copies the output, replacing only `RayNetLib.dll` with the package assembly. It alternates which revision runs first for each probe. The default is six pairs. The driver checks the runtime and pixel hashes and saves raw logs, binary hashes, host details and per-run medians in `artifacts/rendering-*`. See the [1.1 rendering results](Rendering.md).

The probes disable tiered compilation to measure optimized code from the start. With tiering enabled on .NET 11.0.1, the first measured round of `TryDrawText` sometimes allocated 6,144 bytes for 256 formatted integers. The zero-allocation check applies to the optimized path.

* **Submission** measures just the drawing calls or texture updates, including formatting or stride packing. The allocation counter covers the same work. Each sample reports the total for the stated call count.
* **Through readback** starts before `BeginFrame` and ends when `Read` returns. It includes submission, frame disposal, swap, polling and any driver waits. Pixel comparison and hashing run afterward. Upload cases draw the texture and read the texture itself. Drawing cases read the render target.
* **Frame percentiles** cover ordinary visible frames without timed readbacks. An untimed render target checks the same scene before warmup.

`dotnet run --file Verify.cs -- --also-scalar` repeats pixel and bulk checks with hardware intrinsics disabled. Calling-thread allocation counts exclude native memory, GPU memory and allocations on other threads.

## Check native cleanup on Windows x64

Use an x64 Visual Studio developer shell. The [diagnostic build](../tests/diagnostics/Heap.c) counts live blocks in its own debug CRT heap. It stays outside the package.

```sh
dotnet run --file tools/BuildNative.cs -- --diagnostics win-x64
dotnet build tests/diagnostics/Memory.cs -c Release -o artifacts/heap-check
dotnet artifacts/heap-check/Memory.dll
dotnet artifacts/heap-check/Memory.dll --retain
```

The first run should return to the starting count. The `--retain` control must exit 1 with one extra 4,096-byte block, then release it. A load failure does not count.

With an audio device available, run `dotnet artifacts/heap-check/Memory.dll --wav` to isolate streaming decoder cleanup. It performs eight file loads and eight memory loads with playback muted. It exits 1 if live allocations remain after device disposal. See the [known raylib 6.0 limitation](Media.md).
