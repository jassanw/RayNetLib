# RayNetLib

RayNetLib is a C#-first wrapper for [raylib 6.0](https://github.com/raysan5/raylib/releases/tag/6.0) targeting .NET 11 and C# 15.

The API follows .NET conventions with `using` scopes for frames and resources, `Span<T>` for buffers, and `System.Numerics` for vectors and matrices.

## Install

For a local build, see [Build from source](#build-from-source). Once the packages are on NuGet, run this command in your project directory.

```sh
dotnet package add RayNetLib --version 1.0.0
```

NuGet installs RayNetLib.Native 6.0.0 automatically.

[Release notes](CHANGELOG.md) · [Contributing](CONTRIBUTING.md) · [Reporting security issues](SECURITY.md)

## Draw a frame

Save the following as `Game.cs` and run `dotnet run --file Game.cs` with .NET 11 and a NuGet source containing both packages.

```csharp
#:package RayNetLib@1.0.0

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

## Hot paths

Use [scoped image edits](docs/PixelEdits.md) to change RGBA8 pixels in place. [Drawing batches](docs/Batches.md) accept spans and preserve draw order. [Bulk operations](docs/Bulk.md) process audio samples, points and collision queries. See [performance experiments](docs/Performance.md) for measured results and limits.

```csharp
using var image = Image.Solid(128, 128, Color.White);
image.EditRgba(static pixels => pixels[..128].Fill(Color.Black));
```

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
