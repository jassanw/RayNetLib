# RayNetLib

RayNetLib is a C#-first wrapper for [raylib 6.0](https://github.com/raysan5/raylib/releases/tag/6.0) targeting .NET 11 and C# 15.

RayNetLib generates its internal P/Invoke declarations from raylib API metadata. The public API uses .NET types and conventions for drawing, input and resource management.

## Install

For a local build, see [Build from source](#build-from-source). Once the packages are on NuGet, run this command in your project directory.

```sh
dotnet package add RayNetLib --version 1.0.0
```

NuGet installs RayNetLib.Native 6.0.0 automatically.

[Release notes](CHANGELOG.md) · [Contributing](CONTRIBUTING.md) · [Reporting security issues](SECURITY.md)

## Draw a frame

Save this example as `Game.cs` and run `dotnet run --file Game.cs`. In a project that already references RayNetLib, omit the `#:package` line.

```csharp
#:package RayNetLib@1.0.0

using System;
using System.Numerics;
using RayNetLib;

using var window = new Window(800, 450, "RayNetLib");
window.SetTargetFps(60);

ReadOnlySpan<Vector2> triangle = [new(400, 80), new(610, 360), new(190, 360), new(400, 80)];

while (!window.ShouldClose)
{
    var mouse = window.MousePosition;
    bool inside = Collision.ContainsPoint(triangle[..3], mouse);

    using var frame = window.BeginFrame(new Color(23, 29, 44));
    frame.DrawLineStrip(triangle, Color.White);
    frame.DrawCircle(mouse, 9, inside ? new Color(70, 226, 175) : new Color(251, 166, 78));
    frame.DrawText("Move the pointer into the triangle", 24, 24, 20, Color.White);
}
```

The fourth point repeats the first to close the outline. The collision test closes the polygon itself, so it takes only the first three points. The slice shares the same memory.

## How RayNetLib adapts raylib

| raylib C API | RayNetLib |
| --- | --- |
| `InitWindow`, `WindowShouldClose`, `CloseWindow` | Create a `Window` on the main thread. Read `window.ShouldClose` in the loop. A `using` declaration closes the window at the end of its scope. |
| `BeginDrawing`, `ClearBackground`, `EndDrawing` | `window.BeginFrame(background)` clears the background and returns a `Frame`. Disposing the frame presents it and polls input. |
| `Vector2`, `Vector3`, `Matrix` | Use `System.Numerics.Vector2`, `Vector3` and `Matrix4x4` directly. RayNetLib handles raylib's matrix layout. |
| `DrawLineStrip` and `CheckCollisionPointPoly` take a pointer and a count | `frame.DrawLineStrip` and `Collision.ContainsPoint` take a `ReadOnlySpan<Vector2>`. Pass an array, a slice or a stack buffer. |
| `CheckCollisionLines` writes through a pointer | `Collision.TryIntersectSegments(a, b, c, d, out var point)` returns `true` for a single crossing. [Collinear segments](https://github.com/raysan5/raylib/blob/6.0/src/rshapes.c#L2156-L2182) return `false`. |
| `DrawText` takes a null-terminated UTF-8 string | `frame.DrawText` accepts a string or a `ReadOnlySpan<char>`. Use `PreparedText` to encode a label once and reuse it. |
| `LoadTexture` and `UnloadTexture` | `using var texture = window.LoadTexture("tiles.png");` releases the texture when the scope ends. Declare it after the window so it disposes first. |

`Color` is a readonly record struct. `new Color(70, 226, 175)` defaults to full opacity. `ToRgba()` packs the channels into a `uint` in `0xRRGGBBAA` order.

## Hot paths

The [`Image.EditRgba` callback](docs/PixelEdits.md) receives a writable `Span<Color>` over the original RGBA8 pixels. This example fills the first row without copying the image. The span is valid only during the callback.

```csharp
using var image = Image.Solid(128, 128, Color.White);
image.EditRgba(static pixels => pixels[..128].Fill(Color.Black));
```

You can also [draw sprites from a span](docs/Batches.md) and [process audio samples or transform points in batches](docs/Bulk.md). See the [internal benchmarks](docs/Performance.md) for timings and allocation counts.

## Build from source

Install the .NET 11 SDK. The first command [packages the official raylib binaries](docs/Native.md). Skip it if you already have the matching native package in `native/feed`. Run the commands from the repository root.
`RayNetLib.cs` contains the build settings and includes the library sources.

```sh
dotnet run --file tools/PackNative.cs
dotnet build RayNetLib.cs -c Release
dotnet pack RayNetLib.cs -c Release -o artifacts
dotnet run --file samples/Hello.cs
dotnet run --file samples/Studio.cs
```

Hello changes the pointer color inside a triangle. Studio draws a textured rotating cube. Press Space to pause Studio or Escape to exit. Add `-- --smoke` to Studio to close after five frames.

RayNetLib calls raylib directly through source-generated P/Invoke.
[RayNetLib.Native](docs/Native.md) supplies the official raylib 6.0 binaries by default. You can also compile raylib from source for local development.
The package targets Windows x64, x86 and Arm64, Linux x64 and Arm64, and macOS x64 and Arm64.
Windowed apps need a display and graphics drivers.

## Verify the package

```sh
dotnet run --file Verify.cs
dotnet run --file Verify.cs -- --window
dotnet run --file Verify.cs -- --window --audio
dotnet run --file tools/GenerateBindings.cs -- --check
dotnet run --file tools/AuditCoverage.cs -- --check
```

By default `Verify.cs` packs the library, copies the staged native package and builds a consumer against both in an isolated NuGet cache. Use `--packed` to check an existing pair. Add `--also-scalar` to repeat the pixel tests in a process with hardware intrinsics disabled.
The default checks cover geometry, images, Unicode, files, native buffers, wave data and file callbacks without opening a display.
The window checks require desktop OpenGL and exercise rendering, readback, animation, input replay and reopening. The audio checks require an output device and mute the raylib mixer. Run either option independently or combine them.
The allocation checks count bytes on the calling thread after warmup. They exclude native and GPU memory.

Run the geometry and hot path benchmarks in Release mode with BenchmarkDotNet's in-process toolchain. The separate frame probe opens a window, warms up for 100 frames and reports p50, p95 and p99 times in microseconds across 300 uncapped frames. Append `-- --long` to measure 1,500 frames.

```sh
dotnet run --file benchmarks/Geometry.cs -c Release -- --filter "*" --inProcess
dotnet run --file benchmarks/HotPaths.cs -c Release -- --filter "*" --inProcess
dotnet run --file benchmarks/Frames.cs -c Release
```

## Documentation

* [Input and drawing](docs/Desktop.md), [images and textures](docs/Graphics.md), [3D models](docs/Models.md)
* [Files and audio](docs/Media.md), [callbacks and replay](docs/Callbacks.md)
* [Native packages](docs/Native.md), [performance measurements](docs/Performance.md)
* [Roadmap](ROADMAP.md), [binding generator](eng/raylib/README.md), [API coverage](docs/raylib-6.0-coverage.csv), [C# API mapping](docs/implementation.csv)
* [Release checklist and platform limits](docs/Release.md)

## Licensing

[MIT](LICENSE) covers the original RayNetLib code by jassanw. RayNetLib is an independent wrapper. [raylib](https://www.raylib.com/) is developed by Ramon Santamaria and contributors under the [zlib license](eng/raylib/6.0/LICENSE). The pinned sources, generated bindings and distributed libraries retain their upstream attribution. See the [third-party notices](native/THIRD-PARTY-NOTICES.txt) and [distribution checklist](docs/Release.md).
