# Callbacks and automation

## File and log callbacks

Register one set of callbacks per process before starting concurrent work. raylib handles any operation you leave unset.

```csharp
using RayNetLib;

using var registration = new RayCallbacks
{
	LoadData = name => name == "tile.bin" ? [1, 2, 3] : null,
	SaveText = (name, text) => { Console.WriteLine(text); return true; }
}.Register();

byte[] tile = Files.ReadAllBytes("tile.bin");
Files.WriteAllText("status.txt", $"Read {tile.Length} bytes");
```

Handlers can run on native threads. Return `null` for a failed load. The `SaveData` span expires when the handler returns. Check `registration.LastError` for handler exceptions if a [file operation](Media.md) fails.

Never call raylib or detach callbacks inside a handler. Stop callers before disposing the registration. Disposal waits for active handlers.

`RayLog.SetLevel` sets the logging threshold. Only Windows x64 supports `RayLog.Write` and `RayCallbacks.Log`. Write literal messages at levels `Trace` through `Error`. The callback receives up to 4,095 UTF-8 bytes of formatted text.

## Record and replay input

Record on the [window thread](Desktop.md). Only one list can record at a time.

```csharp
using var events = new EventList(window);
events.StartRecording();
using (var frame = window.BeginFrame(Color.Black))
{
	frame.DrawText("Recording", 12, 12, 20, Color.White);
}
events.StopRecording();
events.Export("input.rae");
```

Replay only trusted files. Events can change window state or trigger screenshots. Stop recording before replay. Load the list with `EventList.Load(window, path)` and call `window.Play(events[i])` when the replay frame reaches `events[i].Frame`.

`window.OpenUrl` accepts absolute HTTP and HTTPS addresses without shell metacharacters.
