# RayNetLib

RayNetLib wraps [raylib 6.0](https://github.com/raysan5/raylib/releases/tag/6.0) for .NET 11 and C# 15. It uses `System.Numerics`, spans and `using` scopes for native resources. NuGet installs RayNetLib.Native automatically.

Save as `Game.cs` and run `dotnet run --file Game.cs`. In a project that references RayNetLib, omit the `#:package` line.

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

Draw on the main thread. Disposing the frame presents it and polls input. Dispose textures before closing the window.

[Supported platforms](https://github.com/jassanw/RayNetLib/blob/release/1.0/docs/Native.md) include Windows x86, x64 and Arm64, Linux x64 and Arm64, and macOS x64 and Arm64. Linux requires glibc 2.38+ and `libX11.so.6`. Drawing requires OpenGL and a display.

[C# API guide](https://github.com/jassanw/RayNetLib#how-raynetlib-adapts-raylib) · [Release notes](https://github.com/jassanw/RayNetLib/blob/release/1.0/CHANGELOG.md)

RayNetLib by jassanw uses MIT. Raylib by Ramon Santamaria and contributors uses zlib. See `LICENSE`, `raylib/LICENSE` and `THIRD-PARTY-NOTICES.txt` in this package.
