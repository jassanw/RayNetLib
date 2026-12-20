# Desktop drawing and input

Open one window at a time on the main thread. Keep input, drawing, and GPU operations on that thread. The borrowed `window.Handle` expires when the window closes.

```csharp
using System.Numerics;
using RayNetLib;

using var window = new Window(800, 450, "Pick a sphere", WindowFlags.Resizable);
window.SetTargetFps(60);
var camera = new Camera3D(new(2, 3, 6), Vector3.Zero, Vector3.UnitY);

while (!window.ShouldClose)
{
	if (window.IsKeyPressed(Key.F))
	{
		window.ToggleFullscreen();
	}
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

## Input and coordinates

Use `IsKeyDown` for a held key and `IsKeyPressed` for a new press. `ReadKey()` removes a queued key or returns `Key.None`. For text input, `TryReadCharacter` reads one Unicode scalar.

When several systems read the same keys, call `window.GetKeyStates(keys, states)` once per frame. Provide one `KeyState` per key and share the snapshot until the next update.

Check `IsGamepadAvailable` before querying a gamepad. Keep touch indices below `TouchCount`. Device support, mappings, and vibration depend on the backend.

Use `Width` and `Height` for screen coordinates. Check `RenderWidth`, `RenderHeight`, and `DpiScale` for high-DPI rendering. `GetMonitor(index)` returns a snapshot. Monitor indices can change.

## Drawing scopes

Nest `using` blocks so drawing modes close in reverse order. Start the [render target](Graphics.md) first, then stereo, then one camera. For stereo, specify distances in meters and keep the window's `StereoConfig` alive until the scope ends.

Perspective cameras use vertical field of view in degrees. Orthographic cameras use height in world units. Assign the result of `window.UpdateCamera` or `camera.Move` to keep changes. Check `RayHit.Hit` before reading the distance, point, or normal.

## Frame timing

With the packaged binaries, disposing a frame presents it and polls events. Explicit calls to `SwapScreenBuffer` or `PollInputEvents` throw in automatic mode.

Use `FrameControl.Manual` only with a custom build that enables `SUPPORT_CUSTOM_FRAME_CONTROL`. RayNetLib cannot detect the native setting. A mismatch can cause duplicate swaps and polls.

In manual mode, dispose the frame, call `window.SwapScreenBuffer()`, optionally wait with `window.WaitTime(seconds)`, then call `window.PollInputEvents()` once before the next frame.

Run the [manual timing check](../tests/ManualFrames.cs) with an absolute path to your trusted build.

```sh
dotnet run --file tests/ManualFrames.cs -- /absolute/path/to/custom/libraylib.so
```

Without native counters, the check verifies only the managed call order. On Windows x64, [BuildManualFrames.ps1](../tests/abi/BuildManualFrames.ps1) adds counters to a test DLL. Run it in a Visual Studio x64 developer shell with PowerShell 7 and the [pinned raylib source](https://github.com/raysan5/raylib/tree/dbc56a87da87d973a9c5baa4e7438a9d20121d28).

```powershell
$manual = ./tests/abi/BuildManualFrames.ps1 -Source 'C:\src\raylib\src'
dotnet run --file tests/ManualFrames.cs -- $manual
```

Expect one swap and one poll per frame. Adding `-Automatic` to the build command should make the check fail with two of each.
