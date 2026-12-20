# Files, buffers, and audio

## File data

Use `Files.ReadAllBytes` for a managed array or `Files.Load` for a fixed-size native buffer. Dispose the buffer after use. `Edit` lends a span until the callback returns. Resizing or disposing the buffer inside the callback throws. Use `CopyTo` to reuse a destination or `new NativeBuffer(length)` for resizable storage.

```csharp
using RayNetLib;

using var bytes = Files.Load("level.bin");
bytes.Edit(static span => Console.WriteLine(Data.Crc32(span)));
string[] assets = Files.List("assets", ".png;.wav", recursive: true);
Span<int> choices = stackalloc int[3];
RayRandom.FillDistinct(choices, 1, 10);
```

`RayRandom` shares raylib's generator. Both bounds are inclusive. The range must fit a signed 32-bit count.

File reads and writes use raylib's [callbacks](Callbacks.md). On Windows, paths with non-ASCII characters bypass callbacks and use `System.IO`. Text writes reject embedded NULs. `FindText` returns a UTF-16 index or -1.

Rename, delete, copy, move, and directory enumeration bypass callbacks on all platforms. Copy and move create missing parent directories and refuse to overwrite by default. Changing `WorkingDirectory` affects the entire process.

`List` returns absolute paths. Both `List` and `Count` skip reparse points. Use `*.*` for all entries, `FILES*` for files, `DIRS*` for directories, or semicolon-separated extensions for case-insensitive matches. For dropped files, `window.TakeDroppedFiles()` copies the paths and releases the native list.

`Data.Compress` uses raw DEFLATE. `Data.Decompress` limits output to 64 MiB by default. Set `maxBytes` to change the limit.

## Play sounds and music

Open one audio device at a time. Control and dispose playback resources on the thread that opened it. The device releases outstanding resources in reverse creation order. A `Wave` needs no device. Use each wave on one thread at a time.

```csharp
using RayNetLib;

using var window = new Window(640, 360, "Press Space to play a sound");
using var audio = new AudioDevice();
using var wave = Wave.Load("hit.wav");
using var sound = Sound.FromWave(audio, wave);
using var alias = sound.CreateAlias();
using var soundtrack = Music.Load(audio, "score.ogg");
soundtrack.Play();

while (!window.ShouldClose)
{
	soundtrack.Update();
	using var frame = window.BeginFrame(Color.Black);
	if (window.IsKeyPressed(Key.Space))
	{
		alias.Play();
	}
}
```

Dispose aliases before updating or disposing the source sound. Pan ranges from -1 for left through 0 for center to 1 for right.

Call `Music.Update()` each frame during playback. For encoded bytes, supply the extension with its dot, as in `Music.Load(audio, bytes, ".ogg")`. Music retains a native copy until disposal. `Wave.Decode` decodes immediately.

Codec support and seeking depend on the native build. RayNetLib rejects FLAC streams because [raylib 6.0 can free the decoder twice](https://github.com/raysan5/raylib/blob/dbc56a87da87d973a9c5baa4e7438a9d20121d28/src/raudio.c#L1785).

Reuse a WAV music stream for repeated playback. The [raylib 6.0 WAV unload path](https://github.com/raysan5/raylib/blob/dbc56a87da87d973a9c5baa4e7438a9d20121d28/src/raudio.c#L1773) leaves the decoder allocation live. The [Windows x64 diagnostic build](Performance.md#check-native-cleanup-on-windows-x64) retained 408 bytes per load from disk or memory, even after the audio device closed. The size can vary by platform. For short clips, use `Sound`.

## Feed an audio stream

For push playback, check `NeedsData` before calling `Update`. Supply complete interleaved frames within one sub-buffer. Set its size with `audio.SetDefaultBufferSize(frames)` before creating the stream.

For callback playback, use `SetSource` for floats, `SetSource16` for signed shorts, or `SetSource8` for unsigned bytes. Match the stream format. Dispose the source registration before switching to `Update`.

```csharp
using var stream = new AudioStream(audio, sampleRate: 48000, channels: 2);
using var source = stream.SetSource(static samples => samples.Clear());
using var gain = stream.AttachProcessor(static samples => AudioSamples.ApplyGain(samples, 0.5f));
stream.Play();
```

Stream processors receive stereo floats after conversion. Device processors receive the stereo mix before master volume. These formats assume the packaged desktop runtime.

Callbacks run on the native mixer thread. Never block, allocate, perform I/O, or call raylib there. Sample spans expire on return. An exception silences the block and disables the handler. Read `Failure` and dispose the registration on the device thread.
