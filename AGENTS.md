# RayNetLib 1.2 handoff

Start from `main`. [RayNetLib 1.1.0](https://github.com/jassanw/RayNetLib/releases/tag/v1.1.0) is published and depends on RayNetLib.Native 6.0.0. The first [1.2 roadmap](ROADMAP.md) task is **clipboard verification in an isolated desktop session**.

## Where to resume

Use the .NET 11 SDK from the repository root. On a fresh checkout, stage the [official native package](docs/Native.md) first.

```sh
dotnet run --file tools/PackNative.cs
dotnet run --file tools/AuditCoverage.cs -c Release -- --check
```

1. Filter [implementation.csv](docs/implementation.csv) for empty `fixture` cells. At 1.1.0, eight of 600 functions lack a recorded consumer test.
2. Add an opt-in clipboard fixture alongside [WindowsDesktop.cs](tests/WindowsDesktop.cs). Use an isolated session with clipboard sharing disabled. Skip the test if the clipboard contains any format. Round-trip Unicode text through `Window.ClipboardText`, then seed a known image through the platform clipboard and check dimensions and pixels from `Window.GetClipboardImage()`. Dispose the image.
3. Run the fixture against the packed library. Add only passing targets to [consumer-scenarios.csv](docs/consumer-scenarios.csv), then [regenerate the mapping](eng/raylib/README.md#audit-public-operations) and review the diff. The audit checks the mapping without running the fixtures.
4. Keep physical gamepad and touch checks open until tested on real devices. Record the platform, hardware and any skipped checks in the [roadmap](ROADMAP.md).

## Compatibility and performance

- Keep `WorldToScreenBatch` and `ScreenToWorldBatch` distinct from the single-point methods to preserve C# delegate inference. Segment searches return the first hit in input order, even when the output aliases an input.
- Use the .NET and dotnet-diag skills when available. [Profile before optimizing](docs/Performance.md), verify identical output and keep repeatable gains. Compare with [published 1.1.0](https://www.nuget.org/packages/RayNetLib/1.1.0) using the same inputs, runtime and raylib binary. Keep comparisons internal to RayNetLib.
- Follow the [rendering report](docs/Rendering.md) for machine details, medians, ranges and limitations. Separate CPU submission, time through readback, frame p50/p95/p99 including swaps and polling, and managed allocations. Report GPU execution time only with a GPU profiler.

Raw logs under `artifacts/` and local skills under `.agents/` are ignored by Git.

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

Use the local `verify` skill if installed. Without a display, omit `--window` and record outstanding desktop checks. Add `--audio` for muted playback on a machine with an audio device.

Before releasing 1.2, validate public API compatibility and parameter names against 1.1.0. The [release checklist](docs/Release.md) and [publish workflow](.github/workflows/native.yml) still target 1.1.0. Update their version, baseline and tag checks during release preparation. Keep the 1.x assembly version at `1.0.0.0`.
