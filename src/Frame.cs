using System;
using System.Buffers;
using System.Numerics;
using System.Text;

namespace RayNetLib;

public readonly ref partial struct Frame
{
    private const int StackTextBufferSize = 256;

    private readonly Window? _window;
    private readonly ulong _generation;

    internal Frame(Window window, ulong generation)
    {
        _window = window;
        _generation = generation;
    }

    public void Dispose() => _window?.EndFrame(_generation);

    /// <summary>Clear the active color and depth buffers before drawing. Does not flush queued geometry.</summary>
    public void Clear(Color background)
    {
        EnsureActive();
        NativeMethods.ClearBackground(background);
    }

    public unsafe void DrawLineStrip(ReadOnlySpan<Vector2> points, Color color)
    {
        EnsureActive();
        if (points.Length < 2)
        {
            return;
        }

        fixed (Vector2* pointBuffer = points)
        {
            NativeMethods.DrawLineStrip(pointBuffer, points.Length, color);
        }
    }

    public void DrawCircle(Vector2 center, float radius, Color color)
    {
        EnsureActive();
        NativeMethods.DrawCircleV(center, radius, color);
    }

    public unsafe void DrawText(ReadOnlySpan<char> text, int x, int y, int fontSize, Color color)
    {
        EnsureActive();
        if (text.Contains('\0'))
        {
            throw new ArgumentException("Drawing text cannot contain NUL characters.", nameof(text));
        }

        int byteCount = checked(Encoding.UTF8.GetByteCount(text) + 1);
        byte[]? rented = null;
        Span<byte> utf8 = byteCount <= StackTextBufferSize
            ? stackalloc byte[byteCount]
            : (rented = ArrayPool<byte>.Shared.Rent(byteCount));

        try
        {
            int bytesWritten = Encoding.UTF8.GetBytes(text, utf8);
            utf8[bytesWritten] = 0;
            fixed (byte* textBuffer = utf8)
            {
                NativeMethods.DrawText(textBuffer, x, y, fontSize, color);
            }
        }
        finally
        {
            if (rented is not null)
            {
                ArrayPool<byte>.Shared.Return(rented);
            }
        }
    }

    private void EnsureActive()
    {
        if (_window is null)
        {
            throw new InvalidOperationException("The frame is no longer active.");
        }

        _window.EnsureFrameActive(_generation);
    }
}
