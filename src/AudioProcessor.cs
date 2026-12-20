using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace RayNetLib;

/// <summary>Runs on the mixer thread. Do not block, allocate, or call back into raylib.</summary>
public delegate void AudioProcess(Span<float> samples);

public sealed unsafe class AudioProcessor : IDisposable
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void NativeCallback(void* buffer, uint frames);

    private readonly AudioDevice _device;
    private readonly AudioStream? _stream;
    private readonly Delegate _process;
    private readonly int _sampleBytes;
    private readonly bool _source;
    private readonly int _channels;
    private readonly NativeCallback _callback;
    private readonly delegate* unmanaged[Cdecl]<void*, uint, void> _entry;
    private Exception? _failure;
    private bool _disposed;

    internal AudioProcessor(AudioDevice device, AudioStream? stream, Delegate process, bool source)
    {
        ArgumentNullException.ThrowIfNull(process);
        device.EnsureOpen();
        _device = device;
        _stream = stream;
        _process = process;
        _source = source;
        // raylib converts to stereo float before invoking stream and mix processors.
        _channels = source ? stream!.Channels : 2;
        _sampleBytes = source ? stream!.BitsPerSample / 8 : sizeof(float);
        _callback = Invoke;
        _entry = (delegate* unmanaged[Cdecl]<void*, uint, void>)Marshal.GetFunctionPointerForDelegate(_callback);
        if (stream == null)
        {
            NativeMethods.AttachAudioMixedProcessor(_entry);
        }
        else if (source)
        {
            NativeMethods.SetAudioStreamCallback(stream.Native, _entry);
        }
        else
        {
            NativeMethods.AttachAudioStreamProcessor(stream.Native, _entry);
        }

        device.Track(this);
    }

    public Exception? Failure => Volatile.Read(ref _failure);

    private void Invoke(void* buffer, uint frames)
    {
        Span<byte> block = default;
        byte silence = _sampleBytes == 1 ? (byte)128 : (byte)0;
        try
        {
            block = new Span<byte>(buffer, checked((int)frames * _channels * _sampleBytes));
            if (_source)
            {
                block.Fill(silence);
            }

            if (Failure != null)
            {
                return;
            }

            switch (_process)
            {
                case AudioProcess floats: floats(MemoryMarshal.Cast<byte, float>(block)); break;
                case Action<Span<short>> shorts: shorts(MemoryMarshal.Cast<byte, short>(block)); break;
                case Action<Span<byte>> bytes: bytes(block); break;
            }
        }
        catch (Exception error)
        {
            block.Fill(silence);
            Volatile.Write(ref _failure, error);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _device.EnsureOpen();
        // All three native detach paths synchronize with the mixer lock.
        if (_stream == null)
        {
            NativeMethods.DetachAudioMixedProcessor(_entry);
        }
        else if (_source)
        {
            NativeMethods.SetAudioStreamCallback(_stream.Native, null);
        }
        else
        {
            NativeMethods.DetachAudioStreamProcessor(_stream.Native, _entry);
        }

        GC.KeepAlive(_callback);
        _disposed = true;
        _stream?.Untrack(this);
        _device.Untrack(this);
    }
}
