# Desktop drawing and input

A `Window` owns a single desktop context. Create it on the main thread and keep all input, frame and GPU work on that thread. Pass creation flags to the constructor. A window owns the native title buffer across updates. The platform handle returned by `Handle` is borrowed until close.

```csharp
using System.Numerics;
using RayNetLib;

using var window = new Window(800, 450, "Pick a sphere", WindowFlags.Resizable);
window.SetTargetFps(60);
var camera = new Camera3D(new(2, 3, 6), Vector3.Zero, Vector3.UnitY);

while (!window.ShouldClose)
{
    if (window.IsKeyPressed(Key.F)) window.ToggleFullscreen();
    var ray = window.ScreenToRay(window.MousePosition, camera);
    var hit = ray.IntersectSphere(Vector3.Zero, 1);

    using var frame = window.BeginFrame(Color.Black);
    using (frame.Begin3D(camera))
    {
        frame.DrawGrid(10, 1);
        frame.DrawSphere(Vector3.Zero, 1, hit.Hit ? new Color(255, 130, 35) : Color.White);
    }
    using (frame.BeginScissor(0, 0, window.Width, 40))
    {
        frame.DrawText("Hover over the sphere", 12, 10, 18, Color.White);
    }
}
```

## Input and monitors

Use `Width` and `Height` for screen coordinates. `RenderWidth`, `RenderHeight` and `DpiScale` describe the rendering surface. `GetMonitor(index)` returns a snapshot, including a managed copy of its name. Monitor indexes and connected devices can change.

`ReadKey()` consumes one queued key or returns `Key.None`. `TryReadCharacter` consumes a Unicode scalar. Use `IsKeyDown` for the current state and `IsKeyPressed` for a transition. Mouse, keyboard, gamepad, touch and gesture queries live on `Window`. Check `IsGamepadAvailable` before requesting a name or an axis and use indexes below `TouchCount` for touch positions. Device support, mappings and vibration vary by backend. Monitor metadata, key names and clipboard text allocate managed strings. Numeric polling uses value types.

## Scoped rendering

Use a `using` block for each drawing mode. Start a render target before other modes. Begin stereo before the camera. Camera modes are mutually exclusive. End nested modes in reverse order. Disposing a frame closes remaining modes. A copied scope cannot end a later scope.

`Camera2D` works in screen coordinates. `Camera3D` uses vertical field of view in degrees for perspective projection and world-space height for orthographic projection. Camera values are immutable. Assign the result of `window.UpdateCamera` or `camera.Move` to keep changes. The overloads on `Camera3D` accept explicit viewport dimensions. Use `RayHit.Hit` before consuming distance, point or normal.

Line strips and spline draws borrow the supplied span for one native call. Too few points draw nothing. Quadratic and cubic Bézier chains require two or three new points after the starting point for every complete segment. `Color` equality compares all four bytes. `Color.ReadPixel` accepts uncompressed formats. `WritePixel` accepts the [integer formats supported by raylib](https://github.com/raysan5/raylib/blob/6.0/src/rtextures.c#L4804-L4874). Pass normalized values to floating-point color conversions.

## Stereo and manual timing

`StereoConfig` owns a stereo configuration for a specific window. Pass physical distances in meters. Use `LeftProjection`, `RightProjection`, the view offsets and lens parameters to configure distortion rendering. Dispose the stereo scope before its configuration.

The packaged library uses automatic timing. Frame disposal presents the frame and polls events. Calling `SwapScreenBuffer` or `PollInputEvents` explicitly in automatic mode throws.

Select `FrameControl.Manual` **only** when loading a [custom raylib build](https://github.com/raysan5/raylib/blob/6.0/src/raylib.h) with `SUPPORT_CUSTOM_FRAME_CONTROL` enabled. This option declares how the binary was built. It cannot reconfigure or detect the native build. With an ordinary binary, manual calls would duplicate raylib's own swap and poll. End a frame, swap once, perform any timing with `WaitTime` in seconds, then poll once before the next frame. The wrapper rejects out-of-order calls.

Run the custom control check from the repository root, substituting the absolute path to your trusted custom library.

```sh
dotnet run --file tests/ManualFrames.cs -- /absolute/path/to/custom/libraylib.so
```

To measure the native calls on Windows x64, use a Visual Studio x64 developer shell with PowerShell 7. Point `$source` to the `src` directory from a trusted checkout of the [pinned raylib revision](https://github.com/raysan5/raylib/tree/dbc56a87da87d973a9c5baa4e7438a9d20121d28). The script checks the header hash, makes a private copy under `artifacts`, adds counters at the GLFW swap and input-poll entry points, replaces the OS URL launcher with a local comparison and builds a test DLL. The URL check never opens a browser. Keep this DLL out of the package.

```powershell
$source = 'C:\src\raylib\src'
$manual = ./tests/abi/BuildManualFrames.ps1 -Source $source
dotnet run --file tests/ManualFrames.cs -- $manual
```

Expect one native swap and one native poll on each of three frames. A library without counters tests the managed call order only. For a negative control, repeat with automatic timing compiled in. This run must fail with two swaps and two polls on its first frame.

```powershell
$automatic = ./tests/abi/BuildManualFrames.ps1 -Source $source -Automatic
dotnet run --file tests/ManualFrames.cs -- $automatic
```

The standard [desktop checks](../tests/DesktopChecks.cs) exercise input polling, window resizing, matrix conversion, clipping, 3D drawing, stereo configuration and automatic-mode guards. They cannot certify live gamepad or touch hardware, a headset, final screen pixels or custom-build swap timing.
