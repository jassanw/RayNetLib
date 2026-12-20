# RayNetLib

RayNetLib is a .NET 11 and C# 15 wrapper for [raylib 6.0](https://github.com/raysan5/raylib/releases/tag/6.0).
The alpha package covers desktop input, 2D and 3D drawing, images, textures, shaders, text, models, files, automation, audio and streaming. Public wrappers use scoped drawing, disposable resource owners, spans and System.Numerics. Native declarations stay internal.

In the source checkout, `ROADMAP.md` describes the binding generator design, delivery order and performance goals.
`docs/raylib-6.0-coverage.csv` maps each raylib 6.0 function to a work item.
`eng/raylib/README.md` explains how to regenerate and verify the internal bindings.
The generated sources are checked in, so building the package requires no generator step.
See `docs/implementation.csv` for the C# operation associated with each symbol and `docs/ReleaseAudit.md` for platform results and open gaps. Full behavioral parity remains unverified.

| Source checkout guide | Topics |
| --- | --- |
| `docs/Native.md` | Build, package and validate desktop native assets |
| `docs/Performance.md` | Allocation measurements, runtime comparisons, memory safety and Native AOT |
| `docs/Desktop.md` | Input, drawing modes, camera transforms, stereo and manual timing |
| `docs/Graphics.md` | Image processing, GPU ownership, fonts, text and shader uniforms |
| `docs/Models.md` | Mesh transfer, instancing, model loading and animation |
| `docs/Media.md` | File buffers, data conversions, music and audio callbacks |
| `docs/Callbacks.md` | Native log and file callbacks, input recording and replay |

## Draw a frame

Reference the package in a .NET 11 app. For a file-based app, add `#:package RayNetLib@0.1.0-alpha.3` above the following code once your NuGet source contains the package.

```csharp
using RayNetLib;

using var window = new Window(800, 450, "RayNetLib");
window.SetTargetFps(60);

while (!window.ShouldClose)
{
	using var frame = window.BeginFrame(new Color(23, 29, 44));
	frame.DrawCircle(window.MousePosition, 12, new Color(70, 226, 175));
	frame.DrawText("Move the mouse", 24, 24, 20, Color.White);
}
```

Create one window on the main thread. Use it and dispose it on that thread.
`BeginFrame` clears the background. Disposing the frame presents it and polls input.
Keep the frame inside the loop so each iteration ends before the next one starts.

Positions use `System.Numerics.Vector2`. Pass arrays, slices or stack buffers to
`DrawLineStrip` and `Collision.ContainsPoint`. A line strip connects consecutive points.
Repeat the first point at the end to close the outline. Polygon hit testing closes the polygon for you.
`Collision.TryIntersectSegments` returns a single crossing point. Following
[raylib's intersection rules](https://github.com/raysan5/raylib/blob/6.0/src/rshapes.c#L2156-L2182),
it returns `false` for collinear segments, even when they share an endpoint.
`Color` defaults to opaque when you supply RGB. `ToRgba()` returns `0xRRGGBBAA`.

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
