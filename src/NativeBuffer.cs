using System;
using System.Buffers;

namespace RayNetLib;

/// <summary>A raylib allocation. Access the bytes inside Edit, or copy them with CopyTo.</summary>
public sealed unsafe class NativeBuffer : IDisposable
{
    private readonly object _gate = new();
    private enum Storage { Resizable, NativeFile, CopiedFile }
    private readonly Storage _storage;
    private byte* _data;
    private int _length;
    private bool _borrowed;
    private bool _disposed;

    public NativeBuffer(int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        if (length != 0)
        {
            _data = (byte*)NativeMethods.MemAlloc((uint)length);
            if (_data == null)
            {
                throw new OutOfMemoryException();
            }
        }
        _length = length;
    }

    internal NativeBuffer(byte* file, int length)
    {
        _data = file;
        _length = length;
        _storage = Storage.NativeFile;
    }

    internal NativeBuffer(ReadOnlySpan<byte> file) : this(file.Length)
    {
        _storage = Storage.CopiedFile;
        file.CopyTo(new Span<byte>(_data, _length));
    }

    public int Length
    {
        get
        {
            lock (_gate)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                return _length;
            }
        }
    }

    public void Edit(Action<Span<byte>> edit)
    {
        ArgumentNullException.ThrowIfNull(edit);
        Edit(static (bytes, action) => action(bytes), edit);
    }

    public void Edit<T>(SpanAction<byte, T> edit, T state)
    {
        ArgumentNullException.ThrowIfNull(edit);
        lock (_gate)
        {
            EnsureIdle();
            _borrowed = true;
            try { edit(new Span<byte>(_data, _length), state); }
            finally { _borrowed = false; }
        }
    }

    public void CopyTo(Span<byte> destination)
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            new ReadOnlySpan<byte>(_data, _length).CopyTo(destination);
            GC.KeepAlive(this);
        }
    }

    public byte[] ToArray()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            var copy = new ReadOnlySpan<byte>(_data, _length).ToArray();
            GC.KeepAlive(this);
            return copy;
        }
    }

    public void Resize(int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        lock (_gate)
        {
            EnsureIdle();
            if (_storage != Storage.Resizable)
            {
                throw new InvalidOperationException("File data cannot be resized.");
            }

            if (_length == length)
            {
                return;
            }

            if (length == 0)
            {
                NativeMethods.MemFree(_data);
                _data = null;
            }
            else
            {
                var next = (byte*)NativeMethods.MemRealloc(_data, (uint)length);
                if (next == null)
                {
                    throw new OutOfMemoryException();
                }

                if (length > _length)
                {
                    new Span<byte>(next + _length, length - _length).Clear();
                }

                _data = next;
            }
            _length = length;
        }
    }

    private void EnsureIdle()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_borrowed)
        {
            throw new InvalidOperationException("The buffer is in use.");
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            EnsureIdle();
            Release();
            GC.SuppressFinalize(this);
        }
    }

    private void Release()
    {
        _disposed = true;
        if (_data == null)
        {
            return;
        }

        if (_storage == Storage.NativeFile)
        {
            NativeMethods.UnloadFileData(_data);
        }
        else
        {
            NativeMethods.MemFree(_data);
        }

        _data = null;
    }

    ~NativeBuffer() => Release();
}
