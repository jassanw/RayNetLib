using System;
using System.Collections.Generic;
using System.Threading;

namespace RayNetLib;

public sealed class AudioDevice : IDisposable
{
    private static AudioDevice? s_active;
    private readonly int _threadId = Environment.CurrentManagedThreadId;
    private readonly ResourceList _resources = new();
    private bool _disposed;

    public AudioDevice()
    {
        if (Interlocked.CompareExchange(ref s_active, this, null) != null)
        {
            throw new InvalidOperationException("An audio device is already open.");
        }

        try
        {
            NativeMethods.InitAudioDevice();
            if (!NativeMethods.IsAudioDeviceReady())
            {
                throw new InvalidOperationException("The audio device is unavailable.");
            }
        }
        catch
        {
            Volatile.Write(ref s_active, null);
            throw;
        }
    }

    public float MasterVolume
    {
        get { EnsureOpen(); return NativeMethods.GetMasterVolume(); }
        set { EnsureOpen(); NativeMethods.SetMasterVolume(Unit(value)); }
    }

    public void SetDefaultBufferSize(int frames)
    {
        EnsureOpen();
        ArgumentOutOfRangeException.ThrowIfNegative(frames);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(frames, int.MaxValue / 16);
        NativeMethods.SetAudioStreamBufferSizeDefault(frames);
    }

    public AudioProcessor AttachProcessor(AudioProcess process) => new(this, null, process, source: false);

    internal static float Unit(float value) => value is >= 0 and <= 1
        ? value : throw new ArgumentOutOfRangeException(nameof(value));

    internal static float Pan(float value) => value is >= -1 and <= 1
        ? value : throw new ArgumentOutOfRangeException(nameof(value));

    internal static float Positive(float value) => value > 0 && float.IsFinite(value)
        ? value : throw new ArgumentOutOfRangeException(nameof(value));

    internal void Track(IDisposable resource) => _resources.Add(resource);
    internal void Untrack(IDisposable resource) => _resources.Remove(resource);

    internal void EnsureOpen()
    {
        if (_threadId != Environment.CurrentManagedThreadId)
        {
            throw new InvalidOperationException("Control audio resources from the thread that opened the device.");
        }

        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        EnsureOpen();
        _resources.DisposeAll();
        NativeMethods.SetAudioStreamBufferSizeDefault(0);
        NativeMethods.CloseAudioDevice();
        _disposed = true;
        Volatile.Write(ref s_active, null);
    }
}
