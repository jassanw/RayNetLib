# RayNetLib roadmap to raylib 6.0 coverage

A C# developer should be able to use every public capability in [raylib.h](https://github.com/raysan5/raylib/blob/dbc56a87da87d973a9c5baa4e7438a9d20121d28/src/raylib.h) from a .NET 11 NuGet package. Generate internal declarations from upstream metadata. Design the public C# 15 API by hand around ownership, spans, value types and scoped drawing.

**R01 through R16 are implemented. The release is still an alpha.** The [operation map](docs/implementation.csv) covers all 600 names with 536 native call paths and 64 explicit adapters. The [release audit](docs/ReleaseAudit.md) records consumer scenarios for 581 symbols. The other 19 have no recorded scenario. The map distinguishes the native declarations, C# operations and observed behavior.

**R17 remains open for additional runtime and behavioral verification.** The [function inventory](docs/raylib-6.0-coverage.csv) assigns all 600 functions to work items. The [maintainer guide](eng/raylib/README.md) explains regeneration, ABI checks and auditing.

## Baseline and finish line

At `e4ce4cd`, the wrapper imported **16 of 600 functions (2.7%)**. The table records that baseline, including internal checks like `IsWindowReady`. Some of those uses cover only part of the native behavior.

| Header section | Functions | Imported at baseline |
| --- | ---: | ---: |
| Core, excluding input | 169 | 8 |
| Input | 39 | 1 |
| Gestures | 8 | 0 |
| Camera updates | 2 | 0 |
| Shapes | 69 | 4 |
| Textures, images and colors | 115 | 2 |
| Text and fonts | 59 | 1 |
| Models and 3D shapes | 73 | 0 |
| Audio | 66 | 0 |
| **Total** | **600** | **16** |

Use the pinned header's 600 `RLAPI` declarations as the denominator. Also track 35 structs, 6 aliases, 21 enums, 6 callback types and 57 defines separately. Classify the defines, including header guards and build macros, before deciding which belong in the public API. Track standalone `raymath.h`, `rlgl.h` and companion libraries as separate extensions. Camera and gesture functions declared in `raylib.h` count here.

Keep three independent counts for every release.

1. **Native coverage.** Record the symbol, declaration, calling convention, argument layouts and export availability per runtime. Classify the implementation as generated, handwritten adapter, native shim, managed equivalent or pending.
2. **Public coverage.** Map each function to a documented C# operation. Multiple native functions can share an operation. A managed equivalent counts only when tests demonstrate equivalent behavior, including failure cases. Count a release function through the owner's `Dispose`. Document any semantic differences.
3. **Verified coverage.** Link each operation to a passing consumer scenario and its tested platforms. An unsupported capability, missing export, untested hardware path or intentional omission remains visible. Publish gaps alongside the denominator. Claim full coverage only when all 600 behaviors are reachable and verified for the claimed target, with the supporting types accounted for.

The CSV follows header order. `header_line` refers to the pinned source, `work_item` assigns responsibility and `usage_at_e4ce4cd` records historical call sites. Blank usage means no import at baseline. Edit assignments in [coverage.json](eng/raylib/6.0/coverage.json) and regenerate the CSV.

## Generator design

Run [GenerateBindings.cs](tools/GenerateBindings.cs) explicitly on metadata updates and check its output into Git. The existing `#:include src/*.cs` picks up the generated layouts and internal `LibraryImport` declarations. The SDK's interop generator handles the actual stubs. Normal builds need only the SDK and the existing NuGet restore. Keep assembly attributes, library identity and custom adapters in handwritten files.

### Pin and validate inputs

Use raylib 6.0 commit [dbc56a87](https://github.com/raysan5/raylib/tree/dbc56a87da87d973a9c5baa4e7438a9d20121d28). Store the immutable upstream files, their license, hashes and a reviewed corrections file under `eng/raylib/6.0/`. Preserve original bytes across Git checkouts.

| Input | SHA-256 of upstream bytes |
| --- | --- |
| [src/raylib.h](https://github.com/raysan5/raylib/blob/dbc56a87da87d973a9c5baa4e7438a9d20121d28/src/raylib.h) | `047e7255f93f8c34039cab906ad76136706b5c7b4c5b5b065d84141963ee9b6b` |
| [tools/rlparser/output/raylib_api.json](https://github.com/raysan5/raylib/blob/dbc56a87da87d973a9c5baa4e7438a9d20121d28/tools/rlparser/output/raylib_api.json#L4699) | `d4e2dd0727a8edf4d4f828e23f86e3bb74e373861edd0eabef4a634ae74936d6` |

**Known input defect.** The JSON at line 4699 contains unescaped quotes around the three filter examples in the `LoadDirectoryFilesEx` description. Verify the original hash, escape only those quotes in memory and require exactly one match. Parse strictly with `System.Text.Json`. Fail on any other malformed input. Drop the correction when a future upstream version fixes it.

After this single correction, all 600 function names and declaration texts matched the header in order after normalizing whitespace and rendering the variadic marker as `...`. Both Windows binaries in Raylib-cs 8.1.0 export all 600 names. This establishes symbol availability. Layout, calling behavior and other platforms need independent checks.

### Draw the boundary

| Native pattern | Generated internal representation | Public design and required evidence |
| --- | --- | --- |
| `const Vector2 *` plus count | Typed pointer and native count | `ReadOnlySpan<Vector2>`. Derive count from the slice and pin only during the call. Verify empty, sliced and stack-backed inputs. |
| `Vector2 *` output and C `bool` | Pointer and explicit one-byte boolean | `TryIntersectSegments(..., out Vector2 point)`. Test hits, misses and collinear contact. |
| UTF-8 input | `byte*` with reviewed retention policy | Short text uses bounded stack space, longer conversions borrow pooled buffers. Validate NUL handling. Keep retained titles alive until replacement or close. |
| Structs, arrays, aliases | Exact native order, sizes, offsets, inline arrays and pointer depth | Prefer `System.Numerics` where proven. Verify matrix order with a non-symmetric transform. Preserve semantic types such as texture and render target. |
| Load, borrow, transfer and unload | Blittable handles or value layouts | One disposable owner per resource. Track borrowed views, invalidation on mutation, ownership transfer and context affinity. Test double disposal and use after close. |
| Static output buffers, callbacks and variadics | Explicit adapter policy per symbol | Copy transient results before reuse. Root callbacks until detachment and quiescence. Never unwind managed exceptions through C. Review `TraceLog`, `TextFormat` and `TraceLogCallback` separately. |

Generate all fixed signatures the type model can represent. Require a reviewed decision for the two variadic functions and the callback that receives `va_list`. A managed formatting API can cover common calls. Full C formatting semantics require parity fixtures or a small tested native bridge. Never forward arbitrary user text as a printf format string.

Pin the C ABI mapping per target, including `cdecl`, C `long`, one-byte booleans, pointer width, opaque types and reserved C# identifiers. Compare managed sizes and offsets to a C probe compiled from the same header. Reject duplicate names, unknown types, missing ownership decisions at public exposure and stale overrides. On upgrades, diff added, removed and changed signatures, types, constants and exports before regenerating.

## Delivery order

The IDs below identify work items. Desktop, data and audio work can proceed as their prerequisites land. The table gives the preferred order and direct dependencies. Counts include the 16 existing uses so each native function has exactly one owner.

| ID | Depends on | Functions | Outcome |
| --- | --- | ---: | --- |
| R01 | Trunk | Inventory | Pinned metadata and a reproducible coverage report |
| R02 | R01 | ABI checks | Native type generation and C layout comparison |
| R03 | R02 | Import migration | Generated declarations replace the original 16 |
| R04 | R03 | 107 | Window, monitor, timing, keyboard, pointer, gamepad, touch and gestures |
| R05 | R04 | 92 | 2D cameras, drawing scopes, geometry, splines, collision and colors |
| R06 | R03 | 52 | Owned buffers, files, paths, randomness, compression, encoding and checksums |
| R07 | R06, R04 | 78 | CPU images, pixel operations, screen capture, clipboard images and icons |
| R08 | R05, R07 | 25 | Textures, render targets, readback and textured shapes |
| R09 | R08 | 63 | Fonts, Unicode, text layout, text utilities and image text |
| R10 | R08 | 12 | Shaders, uniforms and scoped shader drawing |
| R11 | R05 | 38 | 3D cameras, primitives, projection, picking and collision |
| R12 | R10, R11 | 44 | Meshes, models, materials, billboards and animation |
| R13 | R04, R06 | 16 | File callbacks, logging, automation and URL launching |
| R14 | R06 | 47 | Audio device, waves, sounds, aliases and music |
| R15 | R13, R14 | 19 | Audio streaming and real-time callbacks |
| R16 | R11 | 7 | Stereo rendering and custom frame control |
| R17 | R04 through R16 | Release audit | Runtime matrix, coverage report and public API review |

### How to ship each item

Split a large row into small PRs by user operation. For example, land window dimensions and monitor queries before gamepad input. Keep a load function, its release path and its failure tests together. Parallel branches own separate handwritten files. Regenerate shared outputs after merging metadata changes.

Use this checklist for every PR. Record the affected CSV rows, exact commands and proof paths in the PR.

- [ ] Confirm dependencies, scope and proposed public signatures. Get maintainer review before merging changes to user-facing interactions or resource contracts.
- [ ] Add positive, failure and lifetime tests. Verify a failing case before the change. Keep unsafe code inside the implementation.
- [ ] Test the actual packed consumer from its checkout with `dotnet run --file Verify.cs`. Add `-- --window` for rendering. Extend `tests/Checks.cs`, focused fixtures and the project-local `verify` feature map for the new behavior. Capture the action and observable result in `artifacts/verify/`.
- [ ] Run the performance checks below against trunk first, then the candidate, with the same native build and machine. Record a missing baseline for a new operation and use the closest direct native call as a control.
- [ ] Update native, public and verified coverage. Never use a generated declaration or an export lookup as evidence that a feature works.

### Phase 1 · Foundation

- [x] **R01 · Inventory.** Pin the inputs, reproduce the 600 rows and 16 baseline uses byte for byte, and [reject malformed fixtures](tests/Generator.cs).
- [x] **R02 · Layouts.** Compare sizes, alignments, offsets and enum values against a [C probe](tests/abi/Check.cs). Windows x64 passed 763 checks and by-value calls for `Color` and `Vector3`. The probe rejected a deliberately wrong `BoneInfo.name` offset.
- [x] **R03 · Imports.** Migrate the original 16 calls, expand to 598 fixed signatures and check all 600 exports. Preserve the public API and native-only dependency. Check both packed consumer modes and confirm `dotnet run --file tools/GenerateBindings.cs -- --check` rejects stale files without writing.

### Feature acceptance tests

These are the original acceptance targets and proposed file names. See the [release audit](docs/ReleaseAudit.md) for what ran, including gaps and the actual fixture paths.

| Item | Primary files | Real consumer scenario and pass condition | Hot path to measure |
| --- | --- | --- | --- |
| R04 | Window.cs, Input.cs | Resize a window and compare reported size. Replay a key transition. Exercise gamepad and touch on supported devices. Reject a second window and cross-thread access. | Input polling and frame timing |
| R05 | Frame.cs, Collision.cs, Color.cs, Camera2D.cs | Transform a world point to screen and back. Draw a clipped spline. Verify the triangle sample changes color inside and outside. Check short slices and exception-safe scope exit. | Batched lines and polygon hits |
| R06 | NativeBuffer.cs, Files.cs, Data.cs | Round-trip a binary file and Unicode path in a temporary directory. Verify filters, compressed data, checksum fixtures and exactly one native release per allocation. | Reused buffer access and repeated load/free |
| R07 | Image.cs, Pixels.cs | Generate a small known pattern, crop, resize, export, reload and compare pixels. Reject access to stale data after mutation. Verify capture, icon and clipboard operations separately. | Pixel reads and image transforms |
| R08 | Texture.cs, RenderTarget.cs | Upload the pattern, draw to a target, read back orientation and colors, then dispose before window close. Reject drawing a disposed texture. | Sprite drawing and subregion updates |
| R09 | Font.cs, Text.cs, Frame.cs | Render known glyphs from a licensed fixture, compare bounds, exercise UTF-8 and UTF-16 input, embedded NULs, long strings and repeated static-buffer calls. | Short text, pooled text and pre-encoded text |
| R10 | Shader.cs, Frame.cs | Compile a shader, set scalar, matrix and texture uniforms, then compare output pixels. Invalid source must produce a diagnosable failure. | Reused uniform locations and updates |
| R11 | Camera3D.cs, Scene3D.cs, Collision.cs | Project a known point, cast a picking ray and check the hit, distance and normal. Draw a grid and restore 2D drawing after an exception. | Projection and ray queries |
| R12 | Mesh.cs, Model.cs, Material.cs, Animation.cs | Transfer a generated mesh to a model, draw instances and advance a known animation. Check transformed bounds and resource release order. | Instance submission and animation updates |
| R13 | Callbacks.cs, Automation.cs, Platform.cs | Keep file hooks alive across a forced GC, detach and confirm silence. Replay recorded input and capture a log containing percent signs. Exercise URL launching only with an isolated local handler. | Event dispatch and callback registration lifetime |
| R14 | AudioDevice.cs, Wave.cs, Sound.cs, Music.cs | Play a known tone and alias, seek music and capture playback. Verify the waveform, playback state and shutdown order. | Music updates and volume changes |
| R15 | AudioStream.cs, AudioProcessor.cs | Stream a known waveform, capture transformed samples, detach under load and confirm no callback runs after disposal. | Callback allocation, deadline misses and underruns |
| R16 | Stereo.cs, FrameControl.cs | Compare left and right targets, verify scope restoration and count one swap and poll per manually driven frame using a compatible native build. | Frame pacing and stereo scope entry |

For device-dependent checks record the actual hardware or simulator and its limits. A missing display, controller, audio device or custom native build leaves that path unverified. Keep ordinary `EndDrawing` and manual swap/poll mutually exclusive.

## Performance and release criteria

These are proposed regression budgets. See the [release audit](docs/ReleaseAudit.md) for measured workloads and outstanding checks.

- **Managed memory.** Keep the five warmed batches in `tests/Checks.cs`. Require zero calling-thread bytes in every batch of 100,000 polygon queries and every batch of 10 simple frames. Extend this rule to steady-state polling, span-based drawing, uniform updates and streaming callbacks. Measure callbacks on their executing thread. Separate cold setup, returned strings and deliberate resource allocations.
- **CPU time.** Extend `benchmarks/Geometry.cs` with representative workloads. Use Release BenchmarkDotNet runs with memory diagnostics. Alternate at least five baseline and candidate runs. Investigate a median slowdown over 5%. Block a repeatable regression above 5% when it exceeds run-to-run noise. Report noisy results as inconclusive. Compare the same work and verify outputs.
- **Native resources.** Repeat 1,000 load/use/dispose cycles after warmup. Require zero outstanding owned handles and buffers after teardown. Track native bytes and GPU usage separately. For audio, require zero callback allocations and zero additional underruns at the same buffer size and load. Never suppress GC transitions globally.
- **End to end.** Capture frame-time distributions in a fixed scene with the FPS cap and sync policy recorded. Check output pixels or samples alongside timing. Compare Raylib-cs and Hexa.NET.Raylib in separate processes for common workloads. Treat differences in native builds as a confounder.

### R17 · Release audit

- [x] Verify the generated inventory, API compatibility and reproduction from a clean checkout. Pack with `dotnet pack RayNetLib.cs -c Release -o artifacts` and install in a fresh consumer. Inspect the package for accidental managed binding dependencies.
- [ ] Check exports, ABI probes and real consumers per promised runtime. Cover Windows x86, x64 and Arm64, Linux x64 and Arm64, and macOS x64 and Arm64. Track Native AOT and browser support as separate claims that require published consumer runs. M1 and M2 move desktop builds to the [independent native package](docs/Native.md).
- [x] Publish the three coverage counts, platform gaps, allocation results and API examples in the repository. Require zero unassigned entries and zero unreviewed exceptions. Keep the release labeled partial while any claimed behavior lacks evidence.

## Native distribution and performance

**M1 passed on Windows x64 and x86. M2 packages seven official binaries. Windows Arm64, Linux and macOS still need matching host runs.** The [measurement report](docs/Performance.md) covers P01 through P05, a focused P07 review, the P08 compiler experiment and a Windows x64 P09 smoke test. Broader ownership and AOT checks and P10 remain open.

Keep .NET 11 and C# 15 as the shipping target. Use the public API and package at `a8bdef9` as the compatibility baseline. Keep the native binaries identical across managed performance comparisons. Document the runtime, inputs, expected output, allocations and spread. Accept a throughput change only if it repeats outside the noise across at least five alternating pairs. A reduction in measured allocations with identical behavior can stand on its own. Retain the existing 5% regression investigation threshold.

| Milestone | Deliverable | Acceptance |
| --- | --- | --- |
| M1 | Build pinned raylib 6.0 for win-x64 and win-x86, distribute it through RayNetLib.Native and remove the Raylib-cs dependency | Check exports and ABI. Install the two packages in a fresh cache, compare the managed API and run the window and muted mixer scenarios. |
| M2 | Add win-arm64, linux-x64, linux-arm64, osx-x64 and osx-arm64. Package the official archives by default and retain custom compilation | Each matching host must load the packaged library, pass the C probe and run the headless consumer. Prevent promotion of incomplete packages. |

Preserve upstream codec defaults and automatic frame control. M3 and FLAC changes are outside these milestones.

| ID | Work | Decision evidence |
| --- | --- | --- |
| P01 | Audit allocations and unnecessary copies in hot paths | Identify the allocating call, count bytes on its executing thread and check output before and after. |
| P02 | Compare .NET 10 and .NET 11 | Build the same workload against both targets and pin the native library. |
| P03 | Inspect JIT output | Capture disassembly for representative calls and identify the code actually executed. |
| P04 | Evaluate selective GC transition suppression | Review one bounded leaf in the pinned C source. Compare normal and suppressed imports in isolation before changing the generator. |
| P05 | Reduce UTF-8 conversion costs | Check short and long inputs, Unicode, null termination and the original text API. |
| P06 | Evaluate SIMD for bulk pixels, audio, geometry and collision queries | Compare scalar and vector paths, including tails, on supported CPUs and keep the fallback. |
| P07 | Review ownership and unsafe boundaries | Trace allocation, borrowing, transfer, failure and disposal through public lifetime tests. |
| P08 | Evaluate C# memory safety preview | Run an isolated compiler experiment. Keep preview requirements out of the NuGet library. |
| P09 | Verify Native AOT | Publish and execute a trimmed consumer. Record tested RIDs and diagnostics. |
| P10 | Compare Raylib-cs and Hexa.NET.Raylib | Run equivalent public operations in separate processes. Record package versions, native hashes and output checks. |

## P06. SIMD for bulk operations

P06.1 through P06.3 cover RGBA8 inversion and exact replacement. The [pixel measurements](docs/Performance.md#p06-rgba8-image-edits) record the Windows x64 and x86 evidence for P06.7 through P06.9. Audio, geometry, collision and Arm64 measurements remain open.

Start with existing public methods. Keep a scalar reference and the same native library for every comparison. An API addition needs a use case that cannot be expressed efficiently through the existing API.

| ID | Work | Evidence required to ship |
| --- | --- | --- |
| P06.1 | Establish scalar, native raylib and accelerated baselines | Time the same inputs and public calls. Verify all output bytes outside the timer. Record CPU, runtime, binary hashes, distribution and managed bytes. |
| P06.2 | Dispatch and scalar fallback | Prefer vectorized .NET span operations. Use portable intrinsics only for missing operations. Check the emitted instructions and run with hardware intrinsics disabled. |
| P06.3 | Bulk pixel edits | Start with RGBA8 inversion and exact color replacement. Preserve alpha semantics, format conversion, mipmap guards and disposal. Check odd sizes and full images. |
| P06.4 | Audio sample processing | Measure gain and format conversion on mono and interleaved blocks. Specify clipping, rounding and nonfinite inputs. Check callback allocations and deadlines. |
| P06.5 | Geometry transforms | Compare batched point and direction transforms against System.Numerics. Test matrix order, translation, in-place updates and overlapping slices. |
| P06.6 | Collision queries | Measure batches of point and shape tests against existing queries. Preserve boundary, degenerate shape and first-hit behavior. Include mixed hits and misses. |
| P06.7 | Differential and edge tests | Cover empty inputs where valid, short inputs, every vector tail, guard values and invalid owners. Require exact integer results. Specify tolerances, NaNs, infinities and signed zero before changing float paths. |
| P06.8 | Performance and allocation checks | Run at least five alternating pairs after warmup. Require repeatable gains outside noise, investigate regressions over 5%, and measure native memory separately from managed bytes. |
| P06.9 | Cross-platform validation | Run the packaged tests on x86, x64 and Arm64 with SIMD enabled and disabled. Record host-specific timings and JIT output before claiming a gain on each architecture. |

## 1.0 implementation and validation

The first P22 regression checks cover packed colors. The first [P21 diagnostics](docs/Performance.md#p21-native-heap-diagnostics) cover image, wave and buffer lifetimes on Windows x64. In alpha.4, P11 moves `Color.ToRgba` and `Color.FromRgba` to C# with [parity tests and timing results](docs/Performance.md#p11-and-p22-packed-rgba) for Windows x64 and x86. The [1.0 experiments](docs/Performance.md#10-evidence) cover the subsequent implementation. The [release checklist](docs/Release.md) tracks distribution and hosted verification.

| Area | Release implementation | Remaining validation |
| --- | --- | --- |
| P06.4 to P06.9, P20 | [Audio, transforms, collision and matrix conversion](docs/Bulk.md) | Matching Arm64 hardware and platform-specific timings |
| P07, P09, P10 | Ownership checks, Native AOT smoke and [comparison consumers](docs/Performance.md#wrapper-comparison) | Hosted AOT and broader hardware coverage |
| P12, P16, P18 | [Ordered span drawing, prepared labels and UTF-8 formatting](docs/Batches.md) | CPU timings overlap. Each sprite still uses a native call. |
| P13, P14, P19 | [Scoped pixels, strided texture rectangles and bulk color edits](docs/PixelEdits.md) | GPU time varies by driver |
| P15, P17 | [Key snapshots and reverse disposal](docs/Performance.md#input-snapshots-and-resource-cleanup) | Replay and ownership tests are part of the desktop consumer |
| P21, P22 | Debug heap control, deterministic workload checks, release compatibility and artifact checks | Actual seven-host run and device-specific rendering and audio evidence |

Run the regression checks before optimizing an operation. Start with P22 and P21, then P11, P13, P14 and P16. Continue with P06.4 through P06.9, P19 and P20. Address rendering and input with P12, P15, P17 and P18. Close with P07, P09, P10 and matching host runs. Keep public signatures and parameter names compatible with the previous package.

| ID | Work | Acceptance |
| --- | --- | --- |
| P11 | Replace simple native calls with equivalent C# operations | Start with packed RGBA conversions. Compare each direction independently with raylib, including high bits and transparency. Require exact behavior and a repeatable win. |
| P12 | Draw sprites from an atlas in batches | Preserve draw order, clipping, tint and validation. Measure CPU submission, native calls and GPU work separately for up to 10,000 sprites. Keep the official binaries usable. |
| P13 | Edit RGBA8 pixels in place through a scoped API | Prevent invalidation during a borrow, including disposal, resize, nested edits and exceptional exits. Compare results and copy counts with the existing APIs. |
| P14 | Support texture subregions with a source stride | Validate row widths, offsets and overflow. Compare full uploads with packed and strided regions using GPU readback, bytes uploaded and frame times. |
| P15 | Reuse input observations within a frame | Compare repeated polling, registered keys and on-demand caching. Preserve event order, edges and replay behavior across frames. |
| P16 | Reduce repeated text conversion and formatting | Compare prepared UTF-8 and formatted HUD text with the current overloads. Verify Unicode, NUL rejection, allocation counts and rendering. |
| P17 | Improve resource tracking during teardown | Measure large load and unload cycles. Preserve dependent resource order and idempotent disposal. Use P21 to detect regressions. |
| P18 | Draw primitive collections from spans | Check empty, sliced and overlapping shapes. Compare images, submission time and allocations with individual draw calls. |
| P19 | Extend bulk color operations | Start with tint, brightness and alpha. Check every channel against raylib, including tails, clamping and rounding. Require scalar and accelerated tests. |
| P20 | Reduce matrix conversion costs | Measure instancing batches. Verify non-symmetric transforms, memory layout and matrix order, including Arm64. |
| P21 | Diagnose native resource lifetimes | Measure live allocations before and after repeated creation and disposal. Detect a deliberately retained resource. Distinguish counts, native heap bytes and GPU estimates. Keep instrumentation optional. |
| P22 | Automate performance regression checks | Require correct outputs, warmed allocation budgets and comparable runtimes. Compare release pairs on a consistent host, investigate changes over 5% and retain raw measurements. Extend coverage to rendering, audio and deterministic game replay. |
