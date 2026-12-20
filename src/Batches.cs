using System.Numerics;
using System.Runtime.CompilerServices;
using Utf8Writer = System.Text.Unicode.Utf8;

namespace RayNetLib;

/// <summary>One atlas region drawn with the same coordinates and rotation as DrawTexture.</summary>
public readonly record struct Sprite(Rect Source, Rect Destination, Color Tint,
    Vector2 Origin = default, float Rotation = 0);

/// <summary>Immutable, terminated UTF-8 for a label drawn repeatedly.</summary>
public sealed class PreparedText(string text)
{
    private readonly byte[] _bytes = Utf8.Encode(text);

    internal ReadOnlySpan<byte> Bytes => _bytes;
}

public readonly ref partial struct Frame
{
    /// <summary>Submit sprites in input order, checking the atlas once per span.</summary>
    public void DrawSprites(Texture atlas, ReadOnlySpan<Sprite> sprites)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(atlas);
        var surface = atlas.Surface;
        foreach (ref readonly var sprite in sprites)
        {
            NativeMethods.DrawTexturePro(surface, sprite.Source.Native, sprite.Destination.Native,
                sprite.Origin, sprite.Rotation, sprite.Tint);
        }
    }

    public void DrawRectangles(ReadOnlySpan<Rect> rectangles, Color color)
    {
        EnsureActive();
        foreach (var rect in rectangles)
        {
            NativeMethods.DrawRectangleRec(rect.Native, color);
        }
    }

    public void DrawPixels(ReadOnlySpan<Vector2> positions, Color color)
    {
        EnsureActive();
        foreach (var position in positions)
        {
            NativeMethods.DrawPixelV(position, color);
        }
    }

    public unsafe void DrawPreparedText(PreparedText text, int x, int y, int fontSize, Color color)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(text);
        fixed (byte* bytes = text.Bytes)
        {
            NativeMethods.DrawText(bytes, x, y, fontSize, color);
        }
    }

    /// <summary>Format an interpolated label into caller scratch space. Returns false without drawing if it does not fit.</summary>
    public bool TryDrawText(int x, int y, int fontSize, Color color, Span<byte> scratch,
        [InterpolatedStringHandlerArgument(nameof(scratch))] ref Utf8Writer.TryWriteInterpolatedStringHandler text)
    {
        EnsureActive();
        if (!Utf8Writer.TryWrite(scratch, ref text, out int written))
        {
            return false;
        }

        DrawTextUtf8(scratch[..written], x, y, fontSize, color);
        return true;
    }
}
