# RayNetLib

RayNetLib is a C#-first wrapper for [raylib 6.0](https://github.com/raysan5/raylib/releases/tag/6.0) targeting .NET 11 and C# 15.

RayNetLib uses `System.Numerics` for vectors and matrices. Drawing methods accept spans, so you can pass a slice of an array without copying it or supplying a separate count. Use `using` to close a window, end a frame or release a texture.

The [C# API guide](https://github.com/jassanw/RayNetLib#how-raynetlib-adapts-raylib) maps familiar raylib calls to their C# equivalents.

NuGet installs RayNetLib.Native automatically.

Save this file as `Game.cs` and run `dotnet run --file Game.cs` with the .NET 11 SDK.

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

Keep the window and its drawing operations on the main thread. Disposing the frame presents it and polls input. Dispose textures before closing their window.

The package includes official raylib builds for Windows x86, x64 and Arm64, Linux x64 and Arm64, and macOS x64 and Arm64. Linux needs glibc 2.38 or newer and libX11.so.6. Drawing needs a display and an OpenGL driver. See the [platform notes](https://github.com/jassanw/RayNetLib/blob/v1.0.0/docs/Native.md) for alternatives.

[Source and examples](https://github.com/jassanw/RayNetLib) · [Release notes and limitations](https://github.com/jassanw/RayNetLib/blob/v1.0.0/CHANGELOG.md)

jassanw licenses the original RayNetLib code under MIT. Ramon Santamaria and contributors develop raylib under the zlib license. See LICENSE, raylib/LICENSE and THIRD-PARTY-NOTICES.txt in the package.
