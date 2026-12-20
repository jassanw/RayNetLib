using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using RayNetLib;

public static class MediaChecks
{
    public static void Headless()
    {
        CheckBuffers();
        CheckData();
        var directory = Directory.CreateTempSubdirectory("RayNetLib-media-");
        try
        {
            CheckFiles(directory.FullName);
            using var wave = MakeWave(directory.FullName);
            Check(wave.FrameCount == 48000 && wave.Channels == 1);
        }
        finally { directory.Delete(recursive: true); }
        Console.WriteLine("Data, files, native buffers and wave checks passed.");
    }

    private static void CheckBuffers()
    {
        using var buffer = new NativeBuffer(3);
        buffer.Edit(static data => data.Fill(0x34));
        buffer.Resize(5);
        Check(buffer.ToArray().AsSpan().SequenceEqual(new byte[] { 0x34, 0x34, 0x34, 0, 0 }));
        buffer.Edit(_ =>
        {
            Throws<InvalidOperationException>(() => buffer.Resize(2));
            Throws<InvalidOperationException>(() => buffer.Dispose());
        });
        buffer.Resize(0);
        buffer.Resize(4);
        Span<byte> destination = stackalloc byte[4];
        buffer.CopyTo(destination);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 10_000; i++)
        {
            buffer.CopyTo(destination);
        }

        Check(GC.GetAllocatedBytesForCurrentThread() == before);
        Check(destination.SequenceEqual(stackalloc byte[4] { 0, 0, 0, 0 }));
        buffer.Dispose();
        buffer.Dispose();
        Throws<ObjectDisposedException>(() => buffer.ToArray());
        for (int i = 0; i < 1_000; i++)
        {
            using var scratch = new NativeBuffer(4);
            scratch.CopyTo(destination);
        }
    }

    private static void CheckData()
    {
        var compressed = Data.Compress("hello"u8);
        Check(Data.Decompress(compressed).AsSpan().SequenceEqual("hello"u8));
        Check(Data.Decompress([0xcb, 0x48, 0xcd, 0xc9, 0xc9, 0x07, 0]).AsSpan().SequenceEqual("hello"u8));
        Throws<InvalidDataException>(() => Data.Decompress(compressed, 4));
        Throws<InvalidDataException>(() => Data.Decompress([0xff, 0xff]));
        Check(Data.ToBase64("hello"u8) == "aGVsbG8=");
        Check(Data.FromBase64("aGVsbG8=").AsSpan().SequenceEqual("hello"u8));
        Throws<FormatException>(() => Data.FromBase64("bad?"));
        Check(Data.Crc32("123456789"u8) == 0xcbf43926);
        Span<byte> digest = stackalloc byte[32];
        int written = Data.Md5("abc"u8, digest);
        Check(Convert.ToHexStringLower(digest[..written]) == "900150983cd24fb0d6963f7d28e17f72");
        written = Data.Sha1("abc"u8, digest);
        Check(Convert.ToHexStringLower(digest[..written]) == "a9993e364706816aba3e25717850c26c9cd0d89d");
        written = Data.Sha256("abc"u8, digest);
        Check(Convert.ToHexStringLower(digest[..written]) == "ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad");
        Throws<ArgumentException>(() => Data.Sha256([], new byte[31]));

        RayRandom.SetSeed(42);
        int value = RayRandom.Next(-3, 12);
        RayRandom.SetSeed(42);
        Check(value == RayRandom.Next(-3, 12) && value is >= -3 and <= 12);
        Span<int> numbers = stackalloc int[6];
        RayRandom.FillDistinct(numbers, 1, 6);
        numbers.Sort();
        Check(numbers.SequenceEqual([1, 2, 3, 4, 5, 6]));
        Throws<ArgumentOutOfRangeException>(() => RayRandom.FillDistinct(new int[4], 1, 3));
    }

    private static void CheckFiles(string root)
    {
        var file = Path.Join(root, "media.bin");
        var child = Path.Join(root, "声");
        var text = Path.Join(child, "résumé.txt");
        var copy = Path.Join(child, "media.BIN");
        Check(Files.DirectoryExists(root) && !Files.Exists(file));
        Check(Directory.Exists(Files.ApplicationDirectory));
        Check(Directory.Exists(Files.WorkingDirectory));
        Files.CreateDirectory(child);
        Files.WriteAllBytes(file, []);
        Check(Files.ReadAllBytes(file).Length == 0 && Files.ReadAllText(file).Length == 0);
        Files.WriteAllBytes(file, [0, 1, 2, 255]);
        using var data = Files.Load(file);
        Throws<InvalidOperationException>(() => data.Resize(2));
        Check(Files.GetLength(file) == 4 && Files.IsFile(file) && Files.Exists(file));
        Check(Files.GetLastWriteTimeUtc(file) == File.GetLastWriteTimeUtc(file));
        Check(data.ToArray().AsSpan().SequenceEqual(new byte[] { 0, 1, 2, 255 }));
        Files.Copy(file, copy);
        Files.WriteAllText(text, "greetings 🌎");
        Check(Files.FindText(text, "🌎") == 10);
        Files.ReplaceText(text, "greetings", "hello");
        Check(Files.ReadAllText(text) == "hello 🌎");
        Check(Files.GetDirectory(text) == child && Files.GetParent(child) == root);
        Check(Files.GetName(text) == "résumé.txt" && Files.GetNameWithoutExtension(text) == "résumé");
        Check(Files.GetExtension(text) == ".txt" && Files.HasExtension(text, ".TXT;.bin"));
        Check(Files.IsNameValid("media.bin") && !Files.IsNameValid("a/b"));
        Check(Files.Count(root, "DIRS*") == 1 && Files.Count(root, "FILES*", true) == 3);
        Check(Files.List(root, ".bin", recursive: true).Length == 2);
        Check(Files.List(root, ".txt;.bin", recursive: true).Length == 3);
        Check(Files.Count(root) == 2);
        var listing = Files.List(root);
        Check(listing.Length == 2 && listing.Contains(child) && listing.Contains(file));
        var before = Files.WorkingDirectory;
        try
        {
            Files.WorkingDirectory = root;
            Check(Files.GetLength("media.bin") == 4);
            Files.ExportAsCode("payload.h", [0x12, 0xab, 0xff]);
            var exported = File.ReadAllText("payload.h");
            Check(exported.Contains("PAYLOAD_DATA_SIZE") && string.Concat(exported.Where(c => !char.IsWhiteSpace(c))).Contains("0x12,0xab,0xff"));
            Throws<ArgumentException>(() => Files.ExportAsCode("empty.h", []));
        }
        finally { Files.WorkingDirectory = before; }
        Check(Files.WorkingDirectory == before && Files.Exists(Path.Join(root, "payload.h")));
        var moved = Path.Join(root, "moved.bin");
        Files.Move(copy, moved);
        Check(!Files.Exists(copy) && Files.Exists(moved));
        Files.Rename(moved, copy);
        Check(Files.ReadAllBytes(copy).SequenceEqual(data.ToArray()));
        using var copied = Files.Load(copy);
        Throws<InvalidOperationException>(() => copied.Resize(2));
        Files.Delete(copy);
        Throws<IOException>(() => Files.Load(copy));
        Throws<ArgumentException>(() => Files.WriteAllText(text, "bad\0data"));
    }

    private static Wave MakeWave(string root)
    {
        var tone = new float[48000];
        for (int i = 0; i < tone.Length; i++)
        {
            tone[i] = 0.25f * MathF.Sin(2 * MathF.PI * 440 * i / 48000);
        }

        using var source = Wave.FromSamples(tone, 48000);
        Task.Run(() => Throws<InvalidOperationException>(() => source.Clone())).GetAwaiter().GetResult();
        var copy = source.Clone();
        copy.Crop(100..200);
        var samples = new float[100];
        copy.CopySamplesTo(samples);
        Check(samples.AsSpan().SequenceEqual(tone.AsSpan(100, 100)));
        Throws<ArgumentOutOfRangeException>(() => copy.Crop(0..101));
        copy.ConvertTo(48000, channels: 2, bitsPerSample: 16);
        Check(copy.Channels == 2 && copy.BitsPerSample == 16);
        var header = Path.Join(root, "clip.h");
        copy.ExportAsCode(header);
        var code = File.ReadAllText(header);
        Check(code.Contains("CLIP_FRAME_COUNT") && code.Contains("CLIP_DATA[400]"));
        copy.Dispose();
        copy.Dispose();
        Throws<ObjectDisposedException>(() => copy.Clone());
        source.ConvertTo(48000, channels: 1, bitsPerSample: 16);
        string path = Path.Join(root, "tone.wav");
        source.Export(path);
        using var decoded = Wave.Decode(File.ReadAllBytes(path), ".wav");
        decoded.CopySamplesTo(samples = new float[tone.Length]);
        Check(samples.Zip(tone).All(pair => MathF.Abs(pair.First - pair.Second) < 0.001f));
        return Wave.Load(path);
    }

    public static void Windowed(Window window)
    {
        bool pending = window.HasDroppedFiles;
        string[] dropped = window.TakeDroppedFiles();
        Check((dropped.Length > 0) == pending);
        Check(!window.HasDroppedFiles && window.TakeDroppedFiles().Length == 0);
    }

    public static void Audio()
    {
        var directory = Directory.CreateTempSubdirectory("RayNetLib-audio-");
        try
        {
            using var wave = MakeWave(directory.FullName);
            using var device = new AudioDevice { MasterVolume = 0 };
            Check(device.MasterVolume == 0);
            Throws<NotSupportedException>(() => Music.Load(device, "unsupported.flac"));
            Throws<NotSupportedException>(() => Music.Load(device, new byte[] { 1 }, ".FLAC"));
            Throws<InvalidOperationException>(() => new AudioDevice());
            Task.Run(() => Throws<InvalidOperationException>(() => _ = device.MasterVolume)).GetAwaiter().GetResult();
            string path = Path.Join(directory.FullName, "tone.wav");
            using var sound = Sound.FromWave(device, wave);
            using var alias = sound.CreateAlias();
            Throws<InvalidOperationException>(() => sound.Dispose());
            alias.SetVolume(0.4f);
            alias.SetPitch(1.25f);
            alias.SetPan(-1);
            Throws<ArgumentOutOfRangeException>(() => alias.SetPan(-1.01f));
            Throws<ArgumentOutOfRangeException>(() => alias.SetVolume(1.01f));
            Throws<ArgumentOutOfRangeException>(() => alias.SetPitch(0));
            alias.Play();
            Check(alias.IsPlaying);
            alias.Pause();
            alias.Resume();
            alias.Stop();
            alias.Dispose();
            sound.Update(new float[sound.Channels * 16]);
            Throws<ArgumentException>(() => sound.Update(new float[(sound.FrameCount + 1) * sound.Channels]));
            using var loaded = Sound.Load(device, path);
            Check(loaded.FrameCount == sound.FrameCount);

            byte[] encoded = File.ReadAllBytes(path);
            using var music = Music.Load(device, encoded, ".wav");
            Array.Clear(encoded);
            GC.Collect();
            music.SetVolume(0.75f);
            music.SetPitch(0.8f);
            music.SetPan(-0.25f);
            Throws<ArgumentOutOfRangeException>(() => music.SetPan(1.01f));
            Throws<ArgumentOutOfRangeException>(() => music.SetPitch(float.PositiveInfinity));
            Throws<ArgumentOutOfRangeException>(() => music.SetVolume(float.NaN));
            music.Play();
            music.Update();
            Check(music.IsPlaying && Math.Abs(music.DurationSeconds - 1) < 0.01f);
            music.Pause();
            music.Resume();
            music.Seek(0.5f);
            Check(music.PositionSeconds >= 0.45f);
            music.Stop();
            using var fromFile = Music.Load(device, path);
            Check(fromFile.DurationSeconds == music.DurationSeconds);
            CheckStream(device);
            device.Dispose();
            Throws<ObjectDisposedException>(() => loaded.Play());
            Throws<ObjectDisposedException>(() => music.Update());
        }
        finally { directory.Delete(recursive: true); }
        Console.WriteLine("Muted audio, alias, music and stream checks passed.");
    }

    private static void CheckStream(AudioDevice device)
    {
        device.SetDefaultBufferSize(1024);
        using var stream = new AudioStream(device, 48000);
        Check(stream.NeedsData);
        stream.Update(new float[2048]);
        Throws<ArgumentException>(() => stream.Update(new float[3]));
        Throws<ArgumentException>(() => stream.Update(new short[4]));

        int filled = 0, filtered = 0, mixed = 0, left = 0, right = 0;
        stream.SetVolume(0.5f);
        stream.SetPitch(1.25f);
        stream.SetPan(-1);
        Throws<ArgumentOutOfRangeException>(() => stream.SetPan(float.NaN));
        Throws<ArgumentOutOfRangeException>(() => stream.SetPitch(-1));
        Throws<ArgumentOutOfRangeException>(() => stream.SetVolume(-1));
        long allocations = 0, maxTicks = 0;
        int lateBlocks = 0;
        using var source = stream.SetSource(samples =>
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            samples.Fill(0.125f);
            if (filled > 4)
            {
                long elapsed = System.Diagnostics.Stopwatch.GetTimestamp() - start;
                if (elapsed > maxTicks)
                {
                    Interlocked.Exchange(ref maxTicks, elapsed);
                }

                if (elapsed * 48000 > samples.Length / 2 * System.Diagnostics.Stopwatch.Frequency)
                {
                    Interlocked.Increment(ref lateBlocks);
                }

                Interlocked.Add(ref allocations, GC.GetAllocatedBytesForCurrentThread() - before);
            }
            Interlocked.Increment(ref filled);
        });
        using var processor = stream.AttachProcessor(samples =>
        {
            if (!samples.IsEmpty && samples[^1] > 0.01f)
            {
                Interlocked.Increment(ref filtered);
            }

            samples.Fill(0.25f);
        });
        using var observer = device.AttachProcessor(samples =>
        {
            if (samples.Length < 2)
            {
                return;
            }

            if (samples[^2] == 0.125f && samples[^1] == 0)
            {
                Interlocked.Increment(ref left);
            }

            if (samples[^2] == 0 && samples[^1] == 0.125f)
            {
                Interlocked.Increment(ref right);
            }

            if (samples[^1] > 0.01f)
            {
                Interlocked.Increment(ref mixed);
            }
        });
        Throws<InvalidOperationException>(() => stream.Update(new float[2]));
        stream.Play();
        Check(stream.IsPlaying);
        Check(SpinWait.SpinUntil(() => Volatile.Read(ref left) > 2, 5000));
        stream.Pause();
        Check(!stream.IsPlaying);
        stream.SetPan(1);
        stream.Resume();
        Check(stream.IsPlaying);
        Check(SpinWait.SpinUntil(() => Volatile.Read(ref right) > 2, 5000));
        stream.SetPan(0);
        GC.Collect();
        Check(SpinWait.SpinUntil(() => Volatile.Read(ref filled) > 10 && Volatile.Read(ref filtered) > 4 &&
            Volatile.Read(ref mixed) > 4, 5000));
        Check(source.Failure == null && observer.Failure == null && processor.Failure == null);
        Check(Interlocked.Read(ref allocations) == 0);
        processor.Dispose();
        observer.Dispose();
        int lastFilter = Volatile.Read(ref filtered);
        int lastMix = Volatile.Read(ref mixed);
        int lastFill = Volatile.Read(ref filled);
        Check(SpinWait.SpinUntil(() => Volatile.Read(ref filled) > lastFill + 4, 5000));
        Check(Volatile.Read(ref filtered) == lastFilter && Volatile.Read(ref mixed) == lastMix);
        source.Dispose();
        lastFill = Volatile.Read(ref filled);
        Console.WriteLine($"Audio source body: {lastFill - 5} warmed blocks, {allocations} managed bytes, " +
            $"{lateBlocks} exceeded their block duration, longest {System.Diagnostics.Stopwatch.GetElapsedTime(0, maxTicks).TotalMicroseconds:F2} µs.");
        using var failure = stream.SetSource(_ => throw new InvalidOperationException("contained"));
        Check(SpinWait.SpinUntil(() => failure.Failure is InvalidOperationException, 5000));
        Check(Volatile.Read(ref filled) == lastFill);
        stream.Stop();
        Check(!stream.IsPlaying);
        stream.Dispose();
        Throws<ObjectDisposedException>(() => stream.Play());

        using var mono8 = new AudioStream(device, 48000, channels: 1, bitsPerSample: 8);
        Throws<InvalidOperationException>(() => mono8.SetSource(_ => { }));
        int calls8 = 0, calls16 = 0;
        using var source8 = mono8.SetSource8(data =>
        {
            data.Fill(128);
            Interlocked.Increment(ref calls8);
        });
        using var mono16 = new AudioStream(device, 48000, channels: 1, bitsPerSample: 16);
        using var source16 = mono16.SetSource16(data =>
        {
            data.Clear();
            Interlocked.Increment(ref calls16);
        });
        mono8.Play();
        mono16.Play();
        Check(SpinWait.SpinUntil(() => Volatile.Read(ref calls8) > 1 && Volatile.Read(ref calls16) > 1, 5000));
        Check(source8.Failure == null && source16.Failure == null);
    }

    private static void Check(bool ok, [CallerArgumentExpression(nameof(ok))] string? expression = null)
    {
        if (!ok)
        {
            throw new InvalidOperationException($"Media check failed: {expression}");
        }
    }

    private static void Throws<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidOperationException($"Expected {typeof(T).Name}.");
    }
}
