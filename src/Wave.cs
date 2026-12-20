using System;
using System.IO;
using N = RayNetLib.Interop;

namespace RayNetLib;

/// <summary>Decoded, interleaved PCM samples. Access and dispose on one thread.</summary>
public sealed unsafe class Wave : IDisposable
{
    private readonly int _thread = Environment.CurrentManagedThreadId;
    private N.Wave _wave;

    private Wave(N.Wave wave)
    {
        if (!NativeMethods.IsWaveValid(wave) || (ulong)wave.frameCount * wave.channels * wave.sampleSize > uint.MaxValue)
        {
            if (wave.data != null)
            {
                NativeMethods.UnloadWave(wave);
            }

            throw new InvalidDataException("Could not decode the wave.");
        }
        _wave = wave;
    }

    internal N.Wave Native
    {
        get
        {
            EnsureOwner();
            ObjectDisposedException.ThrowIf(_wave.data == null, this);
            return _wave;
        }
    }

    public int FrameCount => checked((int)Native.frameCount);
    public int SampleRate => checked((int)Native.sampleRate);
    public int BitsPerSample => checked((int)Native.sampleSize);
    public int Channels => checked((int)Native.channels);

    public static Wave Load(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        fixed (byte* name = Utf8.Encode(path))
        {
            return new Wave(NativeMethods.LoadWave(name));
        }
    }

    public static Wave Decode(ReadOnlySpan<byte> encoded, string fileType)
    {
        ArgumentException.ThrowIfNullOrEmpty(fileType);
        if (encoded.IsEmpty)
        {
            throw new ArgumentException("Expected encoded audio.", nameof(encoded));
        }

        fixed (byte* type = Utf8.Encode(fileType))
        {
            fixed (byte* bytes = encoded)
            {
                return new Wave(NativeMethods.LoadWaveFromMemory(type, bytes, encoded.Length));
            }
        }
    }

    public static Wave FromSamples(ReadOnlySpan<float> samples, int sampleRate, int channels = 1)
    {
        ValidateFormat(sampleRate, channels, 32);
        if (samples.IsEmpty || samples.Length % channels != 0)
        {
            throw new ArgumentException("Expected whole, interleaved frames.", nameof(samples));
        }

        ArgumentOutOfRangeException.ThrowIfGreaterThan(samples.Length, int.MaxValue / 32);
        var data = NativeMethods.MemAlloc(checked((uint)(samples.Length * sizeof(float))));
        if (data == null)
        {
            throw new OutOfMemoryException();
        }

        samples.CopyTo(new Span<float>(data, samples.Length));
        return new Wave(new N.Wave
        {
            data = data,
            sampleRate = (uint)sampleRate,
            sampleSize = 32,
            channels = (uint)channels,
            frameCount = (uint)(samples.Length / channels)
        });
    }

    internal static void ValidateFormat(int sampleRate, int channels, int bitsPerSample)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sampleRate);
        if (channels is not (1 or 2))
        {
            throw new ArgumentOutOfRangeException(nameof(channels));
        }

        if (bitsPerSample is not (8 or 16 or 32))
        {
            throw new ArgumentOutOfRangeException(nameof(bitsPerSample));
        }
    }

    public void CopySamplesTo(Span<float> destination)
    {
        int length = checked(FrameCount * Channels);
        ArgumentOutOfRangeException.ThrowIfLessThan(destination.Length, length);
        float* samples = NativeMethods.LoadWaveSamples(Native);
        if (samples == null)
        {
            throw new OutOfMemoryException();
        }

        try { new ReadOnlySpan<float>(samples, length).CopyTo(destination); }
        finally { NativeMethods.UnloadWaveSamples(samples); }
    }

    public Wave Clone() => new(NativeMethods.WaveCopy(Native));

    public void Crop(Range frames)
    {
        var (first, count) = frames.GetOffsetAndLength(FrameCount);
        ArgumentOutOfRangeException.ThrowIfZero(count);
        fixed (N.Wave* wave = &_wave)
        {
            NativeMethods.WaveCrop(wave, first, first + count);
        }
    }

    public void ConvertTo(int sampleRate, int channels, int bitsPerSample = 32)
    {
        ValidateFormat(sampleRate, channels, bitsPerSample);
        double targetFrames = Math.Ceiling(FrameCount * (double)sampleRate / SampleRate);
        if (targetFrames * channels * bitsPerSample > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(sampleRate), "Converted wave exceeds native arithmetic limits.");
        }

        fixed (N.Wave* wave = &_wave)
        {
            NativeMethods.WaveFormat(wave, sampleRate, bitsPerSample, channels);
        }

        if (SampleRate != sampleRate || Channels != channels || BitsPerSample != bitsPerSample)
        {
            throw new InvalidOperationException("Wave conversion failed.");
        }
    }

    public void Export(string path)
    {
        fixed (byte* name = Utf8.Encode(path))
        {
            if (!NativeMethods.ExportWave(Native, name))
            {
                throw new IOException($"Could not export '{path}'.");
            }
        }
    }

    public void ExportAsCode(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        if (System.Text.Encoding.UTF8.GetByteCount(path) >= 256)
        {
            throw new ArgumentOutOfRangeException(nameof(path));
        }

        if ((long)FrameCount * Channels * BitsPerSample / 8 > (int.MaxValue - 2000) / 12)
        {
            throw new InvalidOperationException("Wave exceeds native code export capacity.");
        }

        fixed (byte* name = Utf8.Encode(path))
        {
            if (!NativeMethods.ExportWaveAsCode(Native, name))
            {
                throw new IOException($"Could not export '{path}'.");
            }
        }
    }

    private void EnsureOwner()
    {
        if (_thread != Environment.CurrentManagedThreadId)
        {
            throw new InvalidOperationException("Use the wave on its creating thread.");
        }
    }

    public void Dispose()
    {
        if (_wave.data == null)
        {
            return;
        }

        EnsureOwner();
        NativeMethods.UnloadWave(_wave);
        _wave = default;
    }
}
