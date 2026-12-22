# RayNetLib

[![NuGet version](https://img.shields.io/nuget/v/RayNetLib?logo=nuget&color=004880)](https://www.nuget.org/packages/RayNetLib/)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](https://github.com/jassanw/RayNetLib/blob/main/LICENSE)

RayNetLib is a C#-first wrapper for [raylib 6.0](https://github.com/raysan5/raylib/releases/tag/6.0) targeting .NET 11 and C# 15. It generates internal P/Invoke bindings from raylib metadata. The public API uses `System.Numerics`, spans and `using` scopes.

## Install

Run this command in your project directory. To try the library from a checkout, [build from source](#build-from-source).

```sh
dotnet package add RayNetLib
```

NuGet installs [RayNetLib.Native 6.0.0](docs/Native.md) automatically. It supplies the official raylib binaries for Windows x86, x64 and Arm64, Linux x64 and Arm64, and macOS x64 and Arm64. Linux needs glibc 2.38+ and `libX11.so.6`. Drawing requires OpenGL and a display.

## Draw a frame

For a file-based app, save this as `Game.cs` and run `dotnet run --file Game.cs`. In a project that already references RayNetLib, omit the `#:package` line.

```csharp
#:package RayNetLib@1.1.0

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

`DrawLineStrip` needs the repeated point to close the triangle. `ContainsPoint` closes the polygon itself, so it takes a slice of the first three points without copying them.

## How RayNetLib adapts raylib

| raylib C API | RayNetLib |
| --- | --- |
| `InitWindow`, `WindowShouldClose`, `CloseWindow` | Create a `Window` on the main thread, read `ShouldClose` in the loop and let `using` close the window. |
| `BeginDrawing`, `ClearBackground`, `EndDrawing` | `BeginFrame(background)` clears the frame. Disposing it presents the frame and polls input. |
| `Vector2`, `Vector3`, `Matrix` | Use `System.Numerics.Vector2`, `Vector3` and `Matrix4x4`. RayNetLib converts the matrix layout. |
| `DrawLineStrip`, `CheckCollisionPointPoly` | Pass a `ReadOnlySpan<Vector2>`. Its length supplies the count. |
| `CheckCollisionLines` | `Collision.TryIntersectSegments(a, b, c, d, out var point)` returns `true` for a single crossing. Collinear segments return `false`. |
| `DrawText` | Pass a string or `ReadOnlySpan<char>`. Reuse `PreparedText` for fixed labels. |
| `LoadTexture`, `UnloadTexture` | Declare `using var texture = window.LoadTexture("tiles.png");` after the window so the texture disposes first. |

[Edit RGBA8 pixels](docs/PixelEdits.md) through a writable `Span<Color>`. This fills the first row in place. The span is valid only inside the callback.

```csharp
using var image = Image.Solid(128, 128, Color.White);
image.EditRgba(static pixels => pixels[..128].Fill(Color.Black));
```

## Build from source

Run from the repository root with the .NET 11 SDK. The first command stages the native package in `native/feed`.

```sh
dotnet run --file tools/PackNative.cs
dotnet build RayNetLib.cs -c Release
dotnet run --file samples/Hello.cs
```

[Hello](samples/Hello.cs) demonstrates the triangle test. [Studio](samples/Studio.cs) draws a rotating textured cube. Press Space to pause or Escape to exit.

## Guides

* [Input and drawing](docs/Desktop.md), [sprites and text](docs/Batches.md), [images and textures](docs/Graphics.md), [3D models](docs/Models.md)
* [Files and audio](docs/Media.md), [callbacks and replay](docs/Callbacks.md), [bulk operations](docs/Bulk.md)
* [C# API mapping](docs/implementation.csv), [binding generator](eng/raylib/README.md), [benchmarks](docs/Performance.md)
* [Contributing and testing](CONTRIBUTING.md), [roadmap](ROADMAP.md), [changelog](CHANGELOG.md), [security](SECURITY.md)

## Licensing

RayNetLib by jassanw uses the [MIT license](LICENSE). Ramon Santamaria and contributors develop [raylib](https://www.raylib.com/) under the [zlib license](eng/raylib/6.0/LICENSE). See the [third-party notices](native/THIRD-PARTY-NOTICES.txt).
