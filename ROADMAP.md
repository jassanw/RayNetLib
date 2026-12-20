# RayNetLib roadmap to raylib 6.0 coverage

A C# developer should be able to use every public capability in [raylib.h](https://github.com/raysan5/raylib/blob/dbc56a87da87d973a9c5baa4e7438a9d20121d28/src/raylib.h) from a .NET 11 NuGet package. Generate internal declarations from upstream metadata. Design the public C# 15 API by hand around ownership, spans, value types and scoped drawing.

**Start with R01.** It pins the inputs and proves the inventory. R02 and R03 then replace our 16 handwritten imports without changing any public signature. Only expand the wrapper once that migration passes the package checks.

This is a plan. The [function inventory](docs/raylib-6.0-coverage.csv) assigns all 600 functions to work items. The generator, new APIs and CI checks below are proposed.

## Baseline and finish line

At `e4ce4cd`, [NativeMethods.cs](src/NativeMethods.cs) imports **16 of 600 functions (2.7%)**. That leaves 584 without imports. The inventory records existing uses, including internal checks like `IsWindowReady`. It makes no claim that all 16 have complete public semantics.

| Header section | Functions | Imported |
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

The CSV is a planning snapshot in header order. `header_line` refers to the pinned source, `work_item` assigns responsibility and `usage_at_e4ce4cd` records current call sites. Blank usage means no import at baseline. R01 should preserve these assignments while making the inventory reproducible. Use one maintained source for statuses and derive summary tables from it.

## Generator design

Use a file-based maintainer tool, proposed as `tools/GenerateBindings.cs`. Run it explicitly on metadata updates and check its output into Git. Normal builds and package consumers should need only the SDK and the existing NuGet restore. Emit internal partial methods with `LibraryImport` into `src/NativeMethods.g.cs` and native layouts into `src/NativeTypes.g.cs`. The existing `#:include src/*.cs` picks up both. The SDK's interop generator handles the actual stubs. Keep assembly attributes, library identity and custom adapters in handwritten files.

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

The IDs below identify planned work, not existing pull requests. Start R01 from trunk. Land R02 then R03. After R03, the desktop, data and audio work can branch as their prerequisites land. The table gives the preferred order and direct dependencies. Counts include the 16 existing uses so each native function has exactly one owner.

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

### Foundation

- [ ] **R01 · Inventory.** Add the pinned inputs, model and offline inventory command under `eng/` and `tools/`. Reproduce all 600 rows, all 16 existing uses and the support-type counts. Reject changed bytes, a duplicate function and a missing parameter in test fixtures. Run the unchanged consumer. Two clean inventory runs must produce identical bytes.
- [ ] **R02 · Layouts.** Generate `src/NativeTypes.g.cs` and add `tests/abi/`. Compare field offsets, sizes, alignments and enum values in C and C#. Include `Color`, `Matrix`, `BoneInfo.name`, `VrStereoConfig.projection` and pointer-bearing structures. A deliberately wrong offset must fail. Exercise by-value arguments and returns on a real target.
- [ ] **R03 · Imports.** First emit the existing 16 declarations and remove their handwritten duplicates in the same PR. Compare the public assembly API and package dependencies before and after. Run both consumer modes. Then expand generation across the header, recording every exception. Proposed CI command `dotnet run --file tools/GenerateBindings.cs -- --check` must fail on stale output and leave a clean checkout unchanged. Keep the native-only Raylib-cs dependency through this migration.

### Feature acceptance tests

The paths below identify the primary handwritten files under `src/`. Each row also owns its matching consumer tests, sample and benchmark cases. The proposed files stay at the top level to match the current file-based project.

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

These are proposed regression budgets. Only the current polygon and short drawing checks have a measured zero-allocation baseline on Windows x64.

- **Managed memory.** Keep the five warmed batches in `tests/Checks.cs`. Require zero calling-thread bytes in every batch of 100,000 polygon queries and every batch of 10 simple frames. Extend this rule to steady-state polling, span-based drawing, uniform updates and streaming callbacks. Measure callbacks on their executing thread. Separate cold setup, returned strings and deliberate resource allocations.
- **CPU time.** Extend `benchmarks/Geometry.cs` with representative workloads. Use Release BenchmarkDotNet runs with memory diagnostics. Alternate at least five baseline and candidate runs. Investigate a median slowdown over 5%. Block a repeatable regression above 5% when it exceeds run-to-run noise. Report noisy results as inconclusive. Compare the same work and verify outputs.
- **Native resources.** Repeat 1,000 load/use/dispose cycles after warmup. Require zero outstanding owned handles and buffers after teardown. Track native bytes and GPU usage separately. For audio, require zero callback allocations and zero additional underruns at the same buffer size and load. Never suppress GC transitions globally.
- **End to end.** Capture frame-time distributions in a fixed scene with the FPS cap and sync policy recorded. Check output pixels or samples alongside timing. Compare Raylib-cs and Hexa.NET.Raylib in separate processes for common workloads. Treat differences in native builds as a confounder.

### R17 · Release audit

- [ ] Verify the generated inventory, API compatibility and reproduction from a clean checkout. Pack with `dotnet pack RayNetLib.cs -c Release -o artifacts` and install in a fresh consumer. Inspect the package for accidental managed binding dependencies.
- [ ] Check exports, ABI probes and real consumers per promised runtime. Start with Windows x64, then Windows x86, Linux x64 and macOS x64/Arm64. Track Native AOT and browser support as separate claims that require published consumer runs. Evaluate an independent native package only if platform coverage, required build flags or shims justify it.
- [ ] Publish the three coverage counts, platform gaps, allocation results and API examples. Require zero unassigned entries and zero unreviewed exceptions. Keep the release labeled partial while any claimed behavior lacks evidence.
