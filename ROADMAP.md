# Roadmap

## 1.1 performance

Check results against raylib and preserve the 1.0.0 API. [Compare time and managed allocations](docs/Performance.md) with the published package.

- [x] **2D cameras.** Project and unproject points without building a full matrix for each call.
- [x] **Line intersections.** Test segments in C# while preserving raylib's endpoint and parallel-line rules.
- [x] **SIMD image processing.** Speed up [RGBA8 alpha clearing and horizontal flips](docs/PixelEdits.md). Check odd row widths and every alpha cutoff against scalar results.
- [x] **Batch geometry.** [Project points in spans and find the first intersecting segment](docs/Bulk.md#project-a-batch-of-points) without allocating.
- [x] **Rendering benchmarks.** [Measured sprites, text and texture uploads](docs/Rendering.md) against 1.0.0 on Windows x64. Small RGBA8 tile updates used 14–16% less CPU submission time. Readback and frame latency showed no repeatable gain. GPU execution time remains unmeasured.

## Verify the remaining desktop operations

The [raylib to C# mapping](docs/implementation.csv) lists the public operation for each raylib 6.0 function. Filter for an empty `fixture` to find operations without a recorded consumer test.

* Repeat [window and cursor checks](tests/WindowsDesktop.cs) on other platforms. Windows x64 passed focus, position, two-monitor switching, maximize, minimize, restore, borderless, fullscreen, cursor capture and mouse positioning.
* Test clipboard text and images in an isolated session.
* Use physical devices to check gamepad axes, mappings and vibration, plus touch positions and IDs.

Record passing [consumer scenarios](docs/consumer-scenarios.csv) by platform and [regenerate the mapping](eng/raylib/README.md#audit-public-operations).

## Validate native resources and performance

* Recheck [WAV and FLAC decoder cleanup](docs/Media.md) when upgrading raylib. Keep FLAC streaming disabled until native cleanup is safe.
* Measure frame times, GPU memory and audio underruns on real devices. Compare the [bulk operations](docs/Bulk.md) on Arm64 and x64 with the same inputs.

See the [release checklist](docs/Release.md) for package, compatibility and platform checks.
