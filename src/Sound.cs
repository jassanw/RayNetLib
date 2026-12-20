using System;
using System.IO;
using N = RayNetLib.Interop;

namespace RayNetLib;

public sealed class Sound : IDisposable
{
    private readonly AudioDevice _device;
    private readonly N.Sound _sound;
    private readonly Sound? _source;
    private int _aliases;
    private bool _disposed;

    private Sound(AudioDevice device, N.Sound sound, Sound? source = null)
    {
        if (!NativeMethods.IsSoundValid(sound))
        {
            if (source == null)
            {
                NativeMethods.UnloadSound(sound);
            }
            else
            {
                NativeMethods.UnloadSoundAlias(sound);
            }

            throw new InvalidDataException("Could not load the sound.");
        }
        _device = device;
        _sound = sound;
        _source = source;
        if (source != null)
        {
            source._aliases++;
        }

        device.Track(this);
    }

    private N.Sound Native
    {
        get
        {
            _device.EnsureOpen();
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _sound;
        }
    }

    public static unsafe Sound Load(AudioDevice device, string path)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentException.ThrowIfNullOrEmpty(path);
        device.EnsureOpen();
        fixed (byte* name = Utf8.Encode(path))
        {
            return new Sound(device, NativeMethods.LoadSound(name));
        }
    }

    public static Sound FromWave(AudioDevice device, Wave wave)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(wave);
        device.EnsureOpen();
        return new Sound(device, NativeMethods.LoadSoundFromWave(wave.Native));
    }

    public Sound CreateAlias() => new(_device, NativeMethods.LoadSoundAlias(Native), _source ?? this);

    public int FrameCount => checked((int)Native.frameCount);
    public int Channels => checked((int)Native.stream.channels);
    public bool IsPlaying => NativeMethods.IsSoundPlaying(Native);
    public void Play() => NativeMethods.PlaySound(Native);
    public void Pause() => NativeMethods.PauseSound(Native);
    public void Resume() => NativeMethods.ResumeSound(Native);
    public void Stop() => NativeMethods.StopSound(Native);
    public void SetVolume(float value) => NativeMethods.SetSoundVolume(Native, AudioDevice.Unit(value));
    public void SetPitch(float value) => NativeMethods.SetSoundPitch(Native, AudioDevice.Positive(value));
    public void SetPan(float value) => NativeMethods.SetSoundPan(Native, AudioDevice.Pan(value));

    public unsafe void Update(ReadOnlySpan<float> samples)
    {
        var sound = Native;
        if (_source != null || _aliases != 0)
        {
            throw new InvalidOperationException("Dispose aliases before updating shared audio data.");
        }

        if (sound.stream.sampleSize != 32)
        {
            throw new NotSupportedException("Expected a float sound buffer.");
        }

        if (samples.IsEmpty || samples.Length % Channels != 0 || samples.Length / Channels > FrameCount)
        {
            throw new ArgumentException("Supply complete interleaved frames within the sound capacity.", nameof(samples));
        }

        fixed (float* data = samples)
        {
            NativeMethods.UpdateSound(sound, data, samples.Length / Channels);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _device.EnsureOpen();
        if (_aliases != 0)
        {
            throw new InvalidOperationException("Dispose all aliases before the source sound.");
        }

        if (_source == null)
        {
            NativeMethods.UnloadSound(_sound);
        }
        else
        {
            NativeMethods.UnloadSoundAlias(_sound);
            _source._aliases--;
        }
        _disposed = true;
        _device.Untrack(this);
    }
}
