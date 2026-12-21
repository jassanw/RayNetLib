# Roadmap

## 1.2 plan

Start with the eight raylib functions that lack recorded consumer tests in [implementation.csv](docs/implementation.csv). The 1.1.0 release has fixtures for 592 of 600 functions. Coverage varies by platform.

### Desktop and device checks

- [ ] **Clipboard first.** In an isolated desktop session, write and read Unicode text and read a known image. Verify the image dimensions and pixels. Keep these checks opt-in so routine verification leaves the user's clipboard alone.
- [ ] **Gamepad.** Verify axis movement, custom mappings and vibration on a physical controller. Record the controller model and platform.
- [ ] **Touch.** Verify positions and point IDs with multiple simultaneous touches. Check that lifting one finger leaves the remaining contact identifiable.
- [ ] **Window and cursor behavior.** Extend the [Windows desktop checks](tests/WindowsDesktop.cs) to Linux and macOS. Windows x64 passed focus, positioning, two-monitor switching, maximize, minimize, restore, borderless, fullscreen, cursor capture and mouse positioning.

For each passing target, record the [consumer scenario](docs/consumer-scenarios.csv) and [regenerate the mapping](eng/raylib/README.md#audit-public-operations). Leave untested targets out of the results.

### Native resources and performance

- [ ] Compare [bulk operations](docs/Bulk.md) on Arm64 and x64 with the same inputs. Use the [published 1.1.0 package](https://www.nuget.org/packages/RayNetLib/1.1.0) as the baseline on each machine. Report [timings and managed allocations](docs/Performance.md) separately.
- [ ] Measure frame latency, GPU memory and audio underruns on real devices. Record the hardware, driver and workload with each result.
- [ ] When upgrading raylib, recheck [WAV and FLAC decoder cleanup](docs/Media.md). Raylib 6.0 retains WAV decoder memory after disposal. Keep FLAC streaming disabled until native cleanup is safe.

### Release preparation

- [ ] Update the [release checklist](docs/Release.md), [workflow](.github/workflows/native.yml) and package metadata for 1.2.0 before tagging.
- [ ] Check public signatures and parameter names against 1.1.0. Compile existing consumer examples and verify the package on all seven desktop targets, including Native AOT on Windows x64 and Linux x64.

## 1.1 performance

[Released as 1.1.0](https://github.com/jassanw/RayNetLib/releases/tag/v1.1.0) with the 1.0 public API and RayNetLib.Native 6.0.0.

- [x] **2D cameras.** Project and unproject points without building a full matrix for each call.
- [x] **Line intersections.** Test segments in C# while preserving raylib's endpoint and parallel-line rules.
- [x] **SIMD image processing.** Speed up [RGBA8 alpha clearing and horizontal flips](docs/PixelEdits.md). Check odd row widths and every alpha cutoff against scalar results.
- [x] **Batch geometry.** [Project points in spans and find the first intersecting segment](docs/Bulk.md#project-a-batch-of-points) without allocating.
- [x] **Rendering benchmarks.** [Measured sprites, text and texture uploads](docs/Rendering.md) against 1.0.0 on Windows x64. In the 12-pair comparison, small RGBA8 tile updates used 14–16% less CPU submission time. Readback and frame latency showed no repeatable gain. GPU execution time remains unmeasured.
