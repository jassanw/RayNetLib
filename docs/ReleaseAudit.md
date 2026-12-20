# RayNetLib 0.1.0-alpha.1 release audit

This is the historical baseline at `a8bdef9`. For the switch to RayNetLib.Native, see the [native build guide](Native.md) and [performance experiments](Performance.md).

The public library has a mapped operation for every raylib 6.0 function. **Behavioral coverage is partial.** The alpha audit recommended additional platform and device evidence before publication. Use the [1.0 release checklist](Release.md) for the current gates.

| Measure | Count | Evidence |
| --- | ---: | --- |
| Pinned header declarations | 600 | [Phase 1 inventory](raylib-6.0-coverage.csv) |
| Generated fixed signatures | 598 | [Generated imports](../src/NativeMethods.g.cs) |
| Functions reachable from public code via fixed imports | 538 | [Compiled call paths](implementation.csv) |
| Explicit adapters | 62 | [Adapter registry](managed-adapters.csv), including 60 fixed functions and both variadics |
| Functions linked to passing consumer scenarios | 581 | [Scenario assignments](consumer-scenarios.csv) |
| Functions without a recorded scenario | 19 | Filter [implementation.csv](implementation.csv) for an empty fixture |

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
| R04, R05, R11 | [Desktop](../tests/DesktopChecks.cs), [input](../tests/InputChecks.cs), [drawing](../tests/DrawingChecks.cs), [consumer](../tests/Checks.cs) | Resize, monitor size, polling, camera transforms, picking, primitive readbacks, clipping, stale scopes and recovery after exceptions |
| R06 | [Data](../tests/MediaChecks.cs) | Native buffer borrowing, resize guards, 1,000 allocation and release cycles, file filters, Unicode paths, compression and checksum fixtures |
| R07 to R10 | [Graphics](../tests/GraphicsChecks.cs), [pixels](../tests/PixelChecks.cs) | Window icons, screenshots, animated GIF, bitmap font validation, PNG round trip, 1,000 image copies and releases, texture orientation, Unicode, Windows-installed Arial from file and memory, atlas packing, shader pixels and invalid shader rejection |
| R12 | [Models](../tests/ModelChecks.cs), [animation](../tests/AnimationChecks.cs) | Mesh generation, OBJ and C export, material file loading, mesh transfer, partial updates, disposed texture detection, instanced submission and a generated triangle with one animated joint. Verified the interpolated bone transform |
| R13 | [Callbacks](../tests/CallbackChecks.cs), [automation](../tests/EventChecks.cs) | Forced GC, callback failure containment and detachment, percent signs, recorded file round trip and key replay. The custom build intercepted the OS URL launcher before dispatch |
| R14, R15 | [Audio](../tests/MediaChecks.cs) | WAV sample round trip, alias lifetime, music seeking, 8/16/32-bit sources, muted mixer processing at both stereo pan endpoints, handler exceptions and detachment during playback |
| R16 | [Manual timing](../tests/ManualFrames.cs), [build instructions](Desktop.md) | Stereo projection and offset comparisons. A separate Windows x64 GLFW build recorded one swap and one poll in each of three manual frames. The automatic control failed with two of each on its first frame |

The input fixture replays keyboard, mouse, gesture and gamepad button events. The key label for B was available on x64 and empty on x86. Both queues returned the expected key. The file drop fixture verifies draining an empty queue. These checks do not establish physical device behavior.

The 19 rows without fixtures cover eight window changes (fullscreen, borderless, maximize, minimize, restore, position, monitor and focus), three clipboard operations, cursor capture and release, mouse positioning, three controller operations (axis, mappings and vibration) and two touch point queries.

## Measurements

On Windows x64 and x86 the warmed package tests measured zero calling-thread managed bytes in each of five batches of 100,000 polygon queries and five batches of ten frames. Input polling, RGBA8 copies, native buffer copies and the measured audio fill body also passed their zero-allocation checks. These measurements exclude native storage, GPU resources and the rest of the device pipeline.

A Windows x64 Release probe measured ten million polygon queries per process after one million warmup calls. Both packages produced five million hits per trial with identical probe and native library hashes. The first five paired runs had medians of 13.93 ns for Phase 1 and 17.69 ns for the candidate. A repeat with 16 pairs reversing order between pairs measured 9.55 and 9.77 ns. The ranges overlapped widely. The initial slowdown did not repeat above 5%. CPU timing remains inconclusive.

The [additional BenchmarkDotNet workloads](../benchmarks/HotPaths.cs) reported no measurable managed allocation per operation for camera projection, a 64 × 64 RGBA8 copy, a 4 KiB buffer copy and UTF-8 length. These workloads have no Phase 1 baseline.

The [frame probe](../benchmarks/Frames.cs) drew a circle, a line strip and UTF-8 text in a 320 × 180 window on Windows x64. It measured wall time from before `BeginFrame` through disposal, including swap and event polling. The FPS cap was off and the application did not request VSync. Driver and desktop compositor scheduling were uncontrolled.

Each row summarizes six paired processes with alternating order and 100 warmup frames per process. Values are medians of per-process percentiles in milliseconds. The same probe binary and native library ran with each package. Every measured batch allocated zero managed bytes on the drawing thread.

| Frames per run | Phase 1 p50 / p95 / p99 | Candidate p50 / p95 / p99 |
| --- | --- | --- |
| 300 | 0.702 / 1.792 / 2.753 | 0.665 / 1.632 / 2.939 |
| 300, reversed starting order | 0.584 / 1.312 / 2.029 | 0.755 / 1.549 / 2.498 |
| 1,500 with `--long` | 0.590 / 1.486 / 2.417 | 0.614 / 1.439 / 2.176 |

The p99 increase in both short trials reversed in the longer trial. The long trial's median rose 4.2%, with the candidate faster in four of six individual pairs. Timing is inconclusive given the variation across processes. Keep the 5% regression check open.

## Open release checks

- Run the [ABI checks](../eng/raylib/README.md) and [packed consumer](../README.md#verify-the-package) on Linux and macOS. Verify live controller, touch, headset, clipboard, file drop and physical audio paths on suitable devices. Check audio underrun counters, GPU memory and native allocation balance separately.
- Add consumer scenarios for blank rows. Include custom fonts beyond the installed fixture, more model formats, textured material libraries and compressed texture formats. Confirm per-codec behavior and native resource release before broadening support.
- Review [managed file and data semantics](Media.md), [text conventions](Graphics.md) and [logging limits](Callbacks.md) when porting C code. C printf compatibility is incomplete. The current log adapter targets Windows x64. File callbacks do not intercept Windows Unicode paths handled by System.IO.
- Track the [WAV decoder ownership question and custom FLAC stream restriction](Media.md). Native leak freedom is unverified. Use trusted assets with the native decoders.
- Repeat the frame and geometry measurements on a quiet machine and check the performance budget before a stable release. The benchmark numbers here compare RayNetLib revisions only.
