# Files, buffers and sound

Use `Files.ReadAllBytes` for a managed copy, or `Files.Load` for an owned native buffer. `Edit` lends a span for the duration of the delegate. A resize or disposal attempted inside the delegate throws. Use `CopyTo` to reuse a destination without allocating a managed array. File buffers are fixed in size. A buffer created with `new NativeBuffer(length)` can grow or shrink and zeroes new bytes. Dispose both with `using`.

```csharp
using RayNetLib;

using var bytes = Files.Load("level.bin");
bytes.Edit(static span => Console.WriteLine(Data.Crc32(span)));
string[] assets = Files.List("assets", ".png;.wav", recursive: true);
Span<int> choices = stackalloc int[3];
RayRandom.FillDistinct(choices, 1, 10);
```

`RayRandom` uses raylib's shared generator. Both ends of a range are inclusive. Seed once before use. The wrapper rejects reversed ranges and ranges whose length exceeds a signed 32-bit count.

## Managed equivalents and differences

- The native binary and text load/save functions use raylib's file callbacks. On Windows a path with non-ASCII characters uses `System.IO` directly because raylib opens narrow CRT filenames. Use plain ASCII virtual paths for callback tests. Text must contain no embedded NUL. `FindText` returns a zero-based UTF-16 index, or -1 when absent. `ReplaceText` uses ordinal matching.
- Rename, delete, copy and move use `System.IO.File`. Copy and move create parent directories and default to preserving an existing destination. These operations bypass virtual files. This also avoids [raylib 6.0's copy and move status mismatch](https://github.com/raysan5/raylib/blob/dbc56a87da87d973a9c5baa4e7438a9d20121d28/src/rcore.c#L2257-L2290).
- Path helpers use platform rules, 64-bit file lengths and UTC timestamps. `WorkingDirectory` changes the process directory. `ApplicationDirectory` returns the .NET app base directory. `IsNameValid` checks invalid filename characters, empty names and dot entries. It does not establish that the file can be created.
- `List` and `Count` use managed directory enumeration. `*.*` includes files and directories, `FILES*` includes files, `DIRS*` includes directories, and semicolon-separated extensions match files without regard to case. Results are absolute paths. Enumeration skips reparse points, detects IO errors with exceptions and leaves no native list to free. For drag and drop use `window.HasDroppedFiles` and `window.TakeDroppedFiles()`, which copies the paths and releases the native list.
- `Data.Compress` and `Decompress` use raw DEFLATE through `DeflateStream` with a configurable decompressed length limit, 64 MiB by default. Encoded bytes can differ between compressors. `ToBase64` and `FromBase64` use `Convert`. `Crc32` uses raylib. `Md5`, `Sha1` and `Sha256` use the .NET hash APIs and write standard digest bytes into a caller-supplied destination. No raylib static hash buffers are exposed.

## Audio lifetime

Open one device at a time. Control it and all of its playback resources from its opening thread. Dispose aliases before their source sounds. The device disposes outstanding registrations, streams, music and sounds in reverse creation order. Wave data has its own lifetime and requires no device. Use one thread per wave and dispose it explicitly.

```csharp
using RayNetLib;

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
    if (hit) alias.Play();
}
```

Call `Music.Update` regularly while playing. For in-memory music, pass the file extension including its dot, such as `".wav"`. The loader copies the encoded bytes into native memory until playback resources are released. `Wave.Decode` decodes its input synchronously. The available codecs and seek behavior depend on the native build. Test assets and codec support on the deployment target.

RayNetLib rejects FLAC music streams because the [raylib 6.0 FLAC unload path](https://github.com/raysan5/raylib/blob/dbc56a87da87d973a9c5baa4e7438a9d20121d28/src/raudio.c#L1785) frees a decoder that its close call already releases. This concerns custom builds with FLAC enabled.

One native ownership question remains open. The pinned [WAV stream loader](https://github.com/raysan5/raylib/blob/dbc56a87da87d973a9c5baa4e7438a9d20121d28/src/raudio.c#L1549) allocates a decoder context. The [WAV unload branch](https://github.com/raysan5/raylib/blob/dbc56a87da87d973a9c5baa4e7438a9d20121d28/src/raudio.c#L1773) calls `drwav_uninit` without an explicit free of that context. RayNetLib leaves decoder memory to raylib and releases its own encoded input after unload. Account for native memory separately when testing repeated WAV streaming.

## Streams and processors

```csharp
using var stream = new AudioStream(audio, sampleRate: 48000, channels: 2);
using var source = stream.SetSource(static samples => samples.Clear());
using var gain = stream.AttachProcessor(static samples =>
{
    for (int i = 0; i < samples.Length; i++) samples[i] *= 0.5f;
});
stream.Play();
```

Sound, music and stream pan range from -1 (left) through 0 (center) to 1 (right).

Use interleaved 8-bit unsigned, 16-bit signed or 32-bit float data for `Update`. Check `NeedsData` and keep each update within one native sub-buffer. To control sub-buffer size call `audio.SetDefaultBufferSize(frames)` before creating the stream. In callback mode `SetSource` fills interleaved 32-bit floats. Select `SetSource16` for signed shorts and `SetSource8` for unsigned bytes. A stream processor receives stereo floats after format conversion. `audio.AttachProcessor` receives the stereo mix before device volume. These assumptions match the bundled desktop runtime.

Callbacks run on the native mixer thread. Avoid allocation, locking, I/O and calls back into raylib. The spans expire on return. Keep control operations on the device thread. An exception silences the affected block, leaves the exception on the registration's `Failure` property and disables further user calls for that registration. Dispose the registration to detach it. The [native mixer lock](https://github.com/raysan5/raylib/blob/dbc56a87da87d973a9c5baa4e7438a9d20121d28/src/raudio.c#L2250-L2369) synchronizes detachment with the last invocation.

The optional audio checks mute only raylib's master volume. They inspect samples inside the mixer and compare the timed source fill body to its block duration. Timing excludes callback entry, conversion, mixing and output device scheduling. A passing check does not certify physical speaker output, callback deadlines, underrun counts, every codec or compatibility with custom channel counts.
