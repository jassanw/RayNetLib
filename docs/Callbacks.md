# Callbacks and automation

raylib stores file and log callbacks process-wide. Install one group before starting concurrent work, stop callers before detaching it, and keep the registration in a `using` scope. Unspecified callbacks retain raylib's built-in behavior.

```csharp
using RayNetLib;

using var registration = new RayCallbacks
{
    LoadData = name => name == "tile.bin" ? [1, 2, 3] : null,
    SaveText = (name, text) => { Console.WriteLine(text); return true; }
}.Register();

byte[] tile = Files.ReadAllBytes("tile.bin");
Files.WriteAllText("status.txt", $"Read {tile.Length} bytes");
if (registration.LastError is { } failure) throw failure;
```

Handlers may run on native threads. The registration roots them, waits for active handlers on disposal and records exceptions in `LastError`. Keep callbacks short. Never detach or re-enter raylib from inside a handler. The span passed to `SaveData` is valid only for the duration of that call. A null load result means failure.

`RayLog.SetLevel` configures the native threshold. The string-only `RayLog.Write` and `RayCallbacks.Log` adapters currently support Windows x64. They use the Windows x64 calling convention and UCRT. Writes always use a fixed string format. Messages delivered to the managed sink are bounded to 4,095 UTF-8 bytes. The wrapper does not expose fatal logging or arbitrary C varargs.

```csharp
using var events = new EventList(window);
events.StartRecording();
using (var frame = window.BeginFrame(Color.Black))
    frame.DrawText("Recording", 12, 12, 20, Color.White);
events.StopRecording();
events.Export("input.rae");
```

Use `EventList.Load` for raylib text event files. It parses entries in managed code and checks device indices and native capacity. Call `window.Play(events[i])` at the recorded frame. Play only trusted inputs. Events can change window state and request a screenshot. `OpenUrl` accepts plain HTTP and HTTPS addresses with restrictions on platform shell characters. The consumer tests reject a file URL without launching a browser.
