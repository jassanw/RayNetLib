# RayNetLib 1.1 handoff

Continue on `perf/geometry-1.1`. The next [roadmap](ROADMAP.md) item is **rendering benchmarks**. The 1.0.0 release is published. The 1.1 work is still in development.

## Where to resume

Start by running the existing workloads on a desktop with OpenGL. Use the .NET 11 SDK from the repository root. On a fresh checkout, stage the [official native package](docs/Native.md) first.

```sh
dotnet run --file tools/PackNative.cs
dotnet run --file benchmarks/Batches.cs -c Release
dotnet run --file benchmarks/PixelEdits.cs -c Release -- --window
dotnet run --file benchmarks/Frames.cs -c Release -- --long
```

1. Check sprite and text output in `Batches.cs` and texture upload readback in `PixelEdits.cs`. Extend these workloads where coverage is missing. Each sprite currently issues a native draw.
2. Compare this branch with the published RayNetLib 1.0.0 package using the same inputs, runtime and raylib 6.0 binary. Follow [Measuring performance](docs/Performance.md). Keep comparisons internal to RayNetLib.
3. Report CPU submission time, time through readback, frame p50/p95/p99 and managed allocations separately. Frame times include swaps and event polling. Only report GPU execution time if measured with a GPU profiler.
4. Use the .NET and dotnet-diag skills when available. Profile before optimizing, verify identical output and keep changes with repeatable gains. Record the machine, runtime, medians, ranges and limitations. Update the roadmap with the outcome.

## Completed on this branch

- `84a5317` optimized single-point camera transforms and segment intersections and added mandatory C# braces.
- `253ff16` accelerated RGBA8 alpha clearing and horizontal flips. Solid fills stayed native after inconsistent results.
- `4f1ab40` added [batch geometry](docs/Bulk.md). Keep `WorldToScreenBatch` and `ScreenToWorldBatch` distinct from the single-point methods to preserve C# delegate inference. Segment searches return the first hit in input order. Short searches showed inconsistent gains.

Previous performance measurements were on Windows x64. The x86 geometry checks also passed. The raw logs under `artifacts/` and local skills under `.agents/` are ignored by Git.

## Verification

Keep the file-based .NET 11 / C# 15 structure, C#-first API and existing signatures and parameter names. Use braces even for one-line control statements. Follow [CONTRIBUTING.md](CONTRIBUTING.md) and run builds sequentially.

```sh
dotnet run --file tools/CheckBraces.cs -c Release
dotnet build RayNetLib.cs -c Release -p:TreatWarningsAsErrors=true
dotnet run --file tools/GenerateBindings.cs -- --check
dotnet run --file tools/AuditCoverage.cs -c Release -- --check
dotnet run --file tests/Generator.cs
dotnet run --file Verify.cs -- --window --also-scalar
```

Use the local `verify` skill if installed. Without a display, omit `--window` and record the outstanding desktop checks. Check public API compatibility against 1.0.0 before release. See the [release checklist](docs/Release.md).
