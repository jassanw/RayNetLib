# RayNetLib 0.1.0-alpha.1 release audit

The public library has a mapped operation for every raylib 6.0 function. **Behavioral coverage is partial.** Keep the package in alpha until the remaining semantics, platforms and device paths have evidence.

| Measure | Count | Evidence |
| --- | ---: | --- |
| Pinned header declarations | 600 | [Phase 1 inventory](raylib-6.0-coverage.csv) |
| Generated fixed signatures | 598 | [Generated imports](../src/NativeMethods.g.cs) |
| Functions reachable from public code via fixed imports | 538 | [Compiled call paths](implementation.csv) |
| Explicit adapters | 62 | [Adapter registry](managed-adapters.csv), including 60 fixed functions and both variadics |
| Functions linked to passing consumer scenarios | 265 | [Scenario assignments](consumer-scenarios.csv) |
| Functions without a recorded scenario | 335 | Filter [implementation.csv](implementation.csv) for an empty fixture |

The counts for native calls and adapters sum to 600. The fixture count overlaps both. A fixture records participation in a tested scenario. For example, the lifecycle tests exercise native unload calls but do not measure driver memory. A passing fixture cannot establish parity for every argument, overload or failure case. The [maintainer guide](../eng/raylib/README.md) describes the static audit and how to extend the evidence.

## Platforms

| Runtime | Native exports | C layout and by-value probe | NuGet consumer |
| --- | --- | --- | --- |
| Windows x64 | 600/600 | 763 checks, Color and Vector3 round trips | Headless, OpenGL, WASAPI and native log bridge passed |
| Windows x86 | 600/600 | 763 checks, Color and Vector3 round trips | Headless, OpenGL and WASAPI passed. Native logging adapter unavailable |
| Linux x64 | 600/600 in ELF dynamic symbols | Pending | Pending |
| macOS x64 | 600/600 in the x64 Mach-O slice | Pending | Pending |
| macOS Arm64 | 600/600 in the Arm64 Mach-O slice | Pending | Pending |

Both Windows targets rejected a deliberately incorrect field offset. The package retained the Phase 1 public API and native-only Raylib-cs 8.1.0 dependency. The build used .NET SDK 11.0.100 and C# 15. The same local package was used for both Windows targets. Native AOT and browser execution have no verification claim.

## Tested scenarios

| Work items | Evidence | What passed |
| --- | --- | --- |
| R04, R05, R11 | [Desktop](../tests/DesktopChecks.cs), [consumer](../tests/Checks.cs) | Resize, monitor size, polling, camera transforms, picking, clipping, stale scopes and recovery after exceptions |
| R06 | [Data](../tests/MediaChecks.cs) | Native buffer borrowing, resize guards, 1,000 allocation and release cycles, file filters, Unicode paths, compression and checksum fixtures |
| R07 to R10 | [Graphics](../tests/GraphicsChecks.cs) | PNG round trip, 1,000 image copies and releases, texture orientation, Unicode, Windows-installed Arial from file and memory, atlas packing, shader pixels and invalid shader rejection |
| R12 | [Models](../tests/ModelChecks.cs), [animation](../tests/AnimationChecks.cs) | Mesh transfer, partial updates, disposed texture detection, instanced submission and a generated triangle with one animated joint. Verified the interpolated bone transform |
| R13 | [Callbacks](../tests/CallbackChecks.cs), [automation](../tests/EventChecks.cs) | Forced GC, callback failure containment and detachment, percent signs, recorded file round trip and key replay. The custom build intercepted the OS URL launcher before dispatch |
| R14, R15 | [Audio](../tests/MediaChecks.cs) | WAV sample round trip, alias lifetime, music seeking, 8/16/32-bit sources, muted mixer processing, handler exceptions and detachment during playback |
| R16 | [Manual timing](../tests/ManualFrames.cs), [build instructions](Desktop.md) | Stereo projection and offset comparisons. A separate Windows x64 GLFW build recorded one swap and one poll in each of three manual frames. The automatic control failed with two of each on its first frame |

## Measurements

On Windows x64 and x86 the warmed package tests measured zero calling-thread managed bytes in each of five batches of 100,000 polygon queries and five batches of ten frames. Input polling, RGBA8 copies, native buffer copies and the measured audio fill body also passed their zero-allocation checks. These measurements exclude native storage, GPU resources and the rest of the device pipeline.

A Windows x64 Release probe measured ten million polygon queries per process after one million warmup calls. Both packages produced five million hits per trial with identical probe and native library hashes. The first five paired runs had medians of 13.93 ns for Phase 1 and 17.69 ns for the candidate. A repeat with 16 pairs reversing order between pairs measured 9.55 and 9.77 ns. The ranges overlapped widely. The initial slowdown did not repeat above 5%. CPU timing remains inconclusive.

The [additional BenchmarkDotNet workloads](../benchmarks/HotPaths.cs) reported no measurable managed allocation per operation for camera projection, a 64 × 64 RGBA8 copy, a 4 KiB buffer copy and UTF-8 length. These workloads have no Phase 1 baseline.

## Open release checks

- Run the [ABI checks](../eng/raylib/README.md) and [packed consumer](../README.md#verify-the-package) on Linux and macOS. Verify live controller, touch, headset, clipboard, file drop and physical audio paths on suitable devices. Check audio underrun counters, GPU memory and native allocation balance separately.
- Add consumer scenarios for blank rows. Include custom fonts beyond the installed fixture, more model formats, material libraries and compressed texture formats. Confirm per-codec behavior and native resource release before broadening support.
- Review [managed file and data semantics](Media.md), [text conventions](Graphics.md) and [logging limits](Callbacks.md) when porting C code. C printf compatibility is incomplete. The current log adapter targets Windows x64. File callbacks do not intercept Windows Unicode paths handled by System.IO.
- Track the [WAV decoder ownership question and custom FLAC stream restriction](Media.md). Native leak freedom is unverified. Use trusted assets with the native decoders.
- Repeat timings on a quiet machine, measure fixed-scene frame distributions and check the performance budget before a stable release. The benchmark numbers here compare RayNetLib revisions only.
