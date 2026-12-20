using System;
using System.IO;
using N = RayNetLib.Interop;

namespace RayNetLib;

public sealed unsafe class Music : IDisposable
{
    private readonly AudioDevice _device;
    private readonly void* _encoded;
    private N.Music _music;
    private bool _disposed;

    private Music(AudioDevice device, N.Music music, void* encoded = null)
    {
        if (!NativeMethods.IsMusicValid(music) || !NativeMethods.IsAudioStreamValid(music.stream))
        {
            if (music.ctxData != null || music.stream.buffer != null)
            {
                NativeMethods.UnloadMusicStream(music);
            }

            throw new InvalidDataException("Could not open the music stream.");
        }
        _device = device;
        _music = music;
        _encoded = encoded;
        device.Track(this);
    }

    private N.Music Native
    {
        get
        {
            _device.EnsureOpen();
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _music;
        }
    }

    public static Music Load(AudioDevice device, string path)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentException.ThrowIfNullOrEmpty(path);
        CheckCodec(Path.GetExtension(path));
        device.EnsureOpen();
        fixed (byte* name = Utf8.Encode(path))
        {
            return new Music(device, NativeMethods.LoadMusicStream(name));
        }
    }

    public static Music Load(AudioDevice device, ReadOnlySpan<byte> encoded, string fileType)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentException.ThrowIfNullOrEmpty(fileType);
        CheckCodec(fileType);
        if (encoded.IsEmpty)
        {
            throw new ArgumentException("Expected encoded audio.", nameof(encoded));
        }

        device.EnsureOpen();
        // Decoders can read the input until UnloadMusicStream returns.
        var copy = (byte*)NativeMethods.MemAlloc((uint)encoded.Length);
        if (copy == null)
        {
            throw new OutOfMemoryException();
        }

        try
        {
            encoded.CopyTo(new Span<byte>(copy, encoded.Length));
            fixed (byte* type = Utf8.Encode(fileType))
            {
                return new Music(device, NativeMethods.LoadMusicStreamFromMemory(type, copy, encoded.Length), copy);
            }
        }
        catch
        {
            NativeMethods.MemFree(copy);
            throw;
        }
    }

    private static void CheckCodec(string type)
    {
        if (type.Equals(".flac", StringComparison.OrdinalIgnoreCase))
        {
            throw new NotSupportedException("FLAC music streams cannot be released safely on raylib 6.0.");
        }
    }

    public bool Looping
    {
        get => Native.looping != 0;
        set { _ = Native; _music.looping = value ? (byte)1 : (byte)0; }
    }

    public float DurationSeconds => NativeMethods.GetMusicTimeLength(Native);
    public float PositionSeconds => NativeMethods.GetMusicTimePlayed(Native);
    public bool IsPlaying => NativeMethods.IsMusicStreamPlaying(Native);
    public void Play() => NativeMethods.PlayMusicStream(Native);
    public void Pause() => NativeMethods.PauseMusicStream(Native);
    public void Resume() => NativeMethods.ResumeMusicStream(Native);
    public void Stop() => NativeMethods.StopMusicStream(Native);
    public void Update() => NativeMethods.UpdateMusicStream(Native);
    public void SetVolume(float value) => NativeMethods.SetMusicVolume(Native, AudioDevice.Unit(value));
    public void SetPitch(float value) => NativeMethods.SetMusicPitch(Native, AudioDevice.Positive(value));
    public void SetPan(float value) => NativeMethods.SetMusicPan(Native, AudioDevice.Pan(value));

    public void Seek(float seconds)
    {
        if (!float.IsFinite(seconds) || seconds < 0 || seconds > DurationSeconds)
        {
            throw new ArgumentOutOfRangeException(nameof(seconds));
        }

        NativeMethods.SeekMusicStream(Native, seconds);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _device.EnsureOpen();
        NativeMethods.UnloadMusicStream(_music);
        if (_encoded != null)
        {
            NativeMethods.MemFree(_encoded);
        }

        _disposed = true;
        _device.Untrack(this);
    }
}
