using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using N = RayNetLib.Interop;

namespace RayNetLib;

public sealed class AudioStream : IDisposable
{
    private readonly AudioDevice _device;
    private readonly N.AudioStream _stream;
    private readonly List<AudioProcessor> _processors = [];
    private AudioProcessor? _source;
    private bool _disposed;

    public AudioStream(AudioDevice device, int sampleRate, int channels = 2, int bitsPerSample = 32)
    {
        ArgumentNullException.ThrowIfNull(device);
        Wave.ValidateFormat(sampleRate, channels, bitsPerSample);
        device.EnsureOpen();
        _device = device;
        _stream = NativeMethods.LoadAudioStream((uint)sampleRate, (uint)bitsPerSample, (uint)channels);
        if (!NativeMethods.IsAudioStreamValid(_stream))
        {
            throw new InvalidOperationException("Could not create the audio stream.");
        }

        device.Track(this);
    }

    internal N.AudioStream Native
    {
        get
        {
            _device.EnsureOpen();
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _stream;
        }
    }

    public int SampleRate => (int)Native.sampleRate;
    public int BitsPerSample => (int)Native.sampleSize;
    public int Channels => (int)Native.channels;
    public bool NeedsData => NativeMethods.IsAudioStreamProcessed(Native);
    public bool IsPlaying => NativeMethods.IsAudioStreamPlaying(Native);
    public void Play() => NativeMethods.PlayAudioStream(Native);
    public void Pause() => NativeMethods.PauseAudioStream(Native);
    public void Resume() => NativeMethods.ResumeAudioStream(Native);
    public void Stop() => NativeMethods.StopAudioStream(Native);
    public void SetVolume(float value) => NativeMethods.SetAudioStreamVolume(Native, AudioDevice.Unit(value));
    public void SetPitch(float value) => NativeMethods.SetAudioStreamPitch(Native, AudioDevice.Positive(value));
    public void SetPan(float value) => NativeMethods.SetAudioStreamPan(Native, AudioDevice.Pan(value));

    public void Update(ReadOnlySpan<float> samples) => UpdateCore(MemoryMarshal.AsBytes(samples), 32);
    public void Update(ReadOnlySpan<short> samples) => UpdateCore(MemoryMarshal.AsBytes(samples), 16);
    public void Update(ReadOnlySpan<byte> samples) => UpdateCore(samples, 8);

    private unsafe void UpdateCore(ReadOnlySpan<byte> samples, int bitsPerSample)
    {
        var stream = Native;
        if (_source is not null)
        {
            throw new InvalidOperationException("Detach the source callback before pushing samples.");
        }

        if (bitsPerSample != BitsPerSample)
        {
            throw new ArgumentException("The sample type must match the stream.", nameof(samples));
        }

        int frameSize = Channels * bitsPerSample / 8;
        if (samples.IsEmpty || samples.Length % frameSize != 0)
        {
            throw new ArgumentException("Supply complete interleaved frames.", nameof(samples));
        }

        fixed (byte* data = samples)
        {
            NativeMethods.UpdateAudioStream(stream, data, samples.Length / frameSize);
        }
    }

    /// <summary>Fill interleaved float samples on demand. Dispose the registration to switch to updates.</summary>
    public AudioProcessor SetSource(AudioProcess fill) => SetSourceCore(fill, 32);
    public AudioProcessor SetSource16(Action<Span<short>> fill) => SetSourceCore(fill, 16);
    public AudioProcessor SetSource8(Action<Span<byte>> fill) => SetSourceCore(fill, 8);

    private AudioProcessor SetSourceCore(Delegate fill, int bitsPerSample)
    {
        if (BitsPerSample != bitsPerSample)
        {
            throw new InvalidOperationException("The callback type must match the stream.");
        }

        if (_source != null)
        {
            throw new InvalidOperationException("A callback source is already registered.");
        }

        return _source = new AudioProcessor(_device, this, fill, source: true);
    }

    public AudioProcessor AttachProcessor(AudioProcess process)
    {
        var processor = new AudioProcessor(_device, this, process, source: false);
        _processors.Add(processor);
        return processor;
    }

    internal void Untrack(AudioProcessor processor)
    {
        if (_source == processor)
        {
            _source = null;
        }
        else
        {
            _processors.Remove(processor);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _device.EnsureOpen();
        NativeMethods.StopAudioStream(_stream);
        _source?.Dispose();
        while (_processors.Count > 0)
        {
            _processors[^1].Dispose();
        }

        NativeMethods.UnloadAudioStream(_stream);
        _disposed = true;
        _device.Untrack(this);
    }
}
