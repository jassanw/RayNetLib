using System.Numerics;
using System.Text;
using N = RayNetLib.Interop;

namespace RayNetLib;

public readonly record struct Glyph(int Index, int Codepoint, Vector2 Offset, int Advance, Rect AtlasRegion);
public enum GlyphStyle { Default, Bitmap, SignedDistanceField }

public sealed unsafe class FontData : IDisposable
{
    private N.GlyphInfo* _glyphs;
    private readonly int _size;
    public int Count { get; }

    public FontData(ReadOnlySpan<byte> data, int size, ReadOnlySpan<int> codepoints = default,
        GlyphStyle style = GlyphStyle.Default)
    {
        Font.ValidateInput(data, size, codepoints);
        _size = size;
        int count;
        fixed (byte* bytes = data)
        {
            fixed (int* points = codepoints)
            {
                _glyphs = NativeMethods.LoadFontData(bytes, data.Length, size, points, codepoints.Length, (int)style, &count);
            }
        }

        if (_glyphs == null)
        {
            throw new InvalidDataException("Could not load glyphs.");
        }

        Count = count;
    }

    public Image CreateAtlas(out Rect[] regions, int padding = 4, bool skylinePacking = false)
    {
        ObjectDisposedException.ThrowIf(_glyphs == null, this);
        ArgumentOutOfRangeException.ThrowIfNegative(padding);
        _ = checked((_size + 2 * padding) * (_size + 2 * padding) * Count);
        regions = new Rect[Count];
        N.Rectangle* locations = null;
        var atlas = NativeMethods.GenImageFontAtlas(_glyphs, &locations, Count, _size, padding, skylinePacking ? 1 : 0);
        try
        {
            if (locations == null)
            {
                NativeMethods.UnloadImage(atlas);
                throw new InvalidOperationException("Could not pack the font atlas.");
            }
            for (int i = 0; i < Count; i++)
            {
                regions[i] = Rect.FromNative(locations[i]);
            }

            return new(atlas);
        }
        finally { NativeMethods.MemFree(locations); }
    }

    public void Dispose()
    {
        if (_glyphs == null)
        {
            return;
        }

        NativeMethods.UnloadFontData(_glyphs, Count);
        _glyphs = null;
    }
}

public sealed unsafe class Font : IDisposable
{
    private N.Font _font;
    private readonly Window _window;
    private readonly bool _borrowed;

    internal Font(Window window, N.Font font, bool borrowed = false)
    {
        if (!NativeMethods.IsFontValid(font) || font.texture.id == 0 ||
            (!borrowed && font.texture.id == NativeMethods.GetFontDefault().texture.id))
        {
            if (!borrowed)
            {
                NativeMethods.UnloadFont(font);
            }

            throw new InvalidDataException("raylib could not load the requested font.");
        }
        _window = window;
        _font = font;
        _borrowed = borrowed;
        window.Track(this);
    }

    internal static void ValidateInput(ReadOnlySpan<byte> data, int size, ReadOnlySpan<int> points)
    {
        if (data.IsEmpty)
        {
            throw new ArgumentException("Empty font.", nameof(data));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size);
        _ = checked(size * size * Math.Max(points.Length, 95));
        Text.Validate(points);
    }

    internal N.Font Native
    {
        get
        {
            ObjectDisposedException.ThrowIf(_font.texture.id == 0, this);
            _window.EnsureOpen();
            return _font;
        }
    }

    public int BaseSize => Native.baseSize;
    public int GlyphCount => Native.glyphCount;

    public Glyph GetGlyph(Rune codepoint)
    {
        var font = Native;
        var info = NativeMethods.GetGlyphInfo(font, codepoint.Value);
        return new(NativeMethods.GetGlyphIndex(font, codepoint.Value), info.value, new(info.offsetX, info.offsetY),
            info.advanceX, Rect.FromNative(NativeMethods.GetGlyphAtlasRec(font, codepoint.Value)));
    }

    public Vector2 Measure(ReadOnlySpan<char> text, float size, float spacing = 1)
    {
        using var buffer = new TextBuffer(text, stackalloc byte[256]);
        fixed (byte* bytes = buffer.Bytes)
        {
            return NativeMethods.MeasureTextEx(Native, bytes, size, spacing);
        }
    }

    public Vector2 MeasureCodepoints(ReadOnlySpan<int> codepoints, float size, float spacing = 1)
    {
        Text.Validate(codepoints);
        var font = Native;
        if (codepoints.IsEmpty)
        {
            return Vector2.Zero;
        }

        fixed (int* points = codepoints)
        {
            return NativeMethods.MeasureTextCodepoints(font, points, codepoints.Length, size, spacing);
        }
    }

    public Image Render(ReadOnlySpan<char> text, float size, float spacing, Color color)
    {
        using var buffer = new TextBuffer(text, stackalloc byte[256]);
        fixed (byte* bytes = buffer.Bytes)
        {
            return new(NativeMethods.ImageTextEx(Native, bytes, size, spacing, color));
        }
    }

    public bool ExportAsCode(string path)
    {
        fixed (byte* file = Utf8.Encode(path))
        {
            return NativeMethods.ExportFontAsCode(Native, file);
        }
    }

    public void Dispose()
    {
        if (_font.texture.id == 0)
        {
            return;
        }

        if (!_borrowed)
        {
            _window.EnsureGpuRelease(this);
            NativeMethods.UnloadFont(_font);
        }
        else
        {
            _window.EnsureOpen();
        }

        _font = default;
        _window.Untrack(this);
    }
}

public sealed unsafe partial class Window
{
    public Font GetDefaultFont()
    {
        EnsureOpen();
        return new(this, NativeMethods.GetFontDefault(), borrowed: true);
    }

    public Font LoadFont(string path)
    {
        EnsureOpen();
        // LoadFont otherwise decodes the file as a magenta-keyed bitmap and bypasses our bounds check.
        var extension = Path.GetExtension(path.AsSpan());
        if (extension.Equals(".ttf", StringComparison.OrdinalIgnoreCase) ||
            extension.Equals(".otf", StringComparison.OrdinalIgnoreCase) ||
            extension.Equals(".fnt", StringComparison.OrdinalIgnoreCase))
        {
            fixed (byte* file = Utf8.Encode(path))
            {
                return new(this, NativeMethods.LoadFont(file));
            }
        }
        using var image = Image.Load(path);
        if (image.Format != PixelFormat.R8G8B8A8)
        {
            image.ConvertTo(PixelFormat.R8G8B8A8);
        }

        return LoadFont(image, new Color(255, 0, 255), new Rune(32));
    }

    public Font LoadFont(string path, int size, ReadOnlySpan<int> codepoints = default)
    {
        EnsureOpen();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size);
        _ = checked(size * size * Math.Max(codepoints.Length, 95));
        Text.Validate(codepoints);
        fixed (byte* file = Utf8.Encode(path))
        {
            fixed (int* points = codepoints)
            {
                return new(this, NativeMethods.LoadFontEx(file, size, points, codepoints.Length));
            }
        }
    }

    public Font LoadFont(Image image, Color key, Rune firstCharacter)
    {
        EnsureOpen();
        ValidateBitmapFont(image, key, firstCharacter);
        return new(this, NativeMethods.LoadFontFromImage(image.Native, key, firstCharacter.Value));
    }

    private static void ValidateBitmapFont(Image image, Color key, Rune firstCharacter)
    {
        if (image.Format != PixelFormat.R8G8B8A8)
        {
            throw new ArgumentException("Use an RGBA8 bitmap font.", nameof(image));
        }

        int width = image.Width, height = image.Height;
        var pixels = new ReadOnlySpan<Color>(image.Native.data, checked(width * height));
        int first = pixels.IndexOfAnyExcept(key);
        if (first < 0 || first < width || first % width == 0)
        {
            throw new ArgumentException("A bitmap font needs glyphs and a leading key-color border.", nameof(image));
        }

        // Match raylib's row scan before it writes into its two fixed 256-glyph arrays.
        int left = first % width, top = first / width;
        int lineHeight = 0;
        while (top + lineHeight < height && pixels[(top + lineHeight) * width + left] != key)
        {
            lineHeight++;
        }

        int count = 0;
        for (int y = top; y < height; y += lineHeight + top)
        {
            var row = pixels.Slice(y * width, width);
            int x = left;
            while (x < width && row[x] != key)
            {
                if (++count > 256 || y + lineHeight > height || !Rune.IsValid(firstCharacter.Value + count - 1))
                {
                    throw new ArgumentException("Invalid glyph bounds, codepoint or count.", nameof(image));
                }

                while (x < width && row[x] != key)
                {
                    x++;
                }

                x += left;
            }
        }
    }

    public Font LoadFont(string extension, ReadOnlySpan<byte> data, int size, ReadOnlySpan<int> codepoints = default)
    {
        EnsureOpen();
        Font.ValidateInput(data, size, codepoints);
        fixed (byte* type = Utf8.Encode(extension))
        {
            fixed (byte* bytes = data)
            {
                fixed (int* points = codepoints)
                {
                    return new(this, NativeMethods.LoadFontFromMemory(type, bytes, data.Length, size, points, codepoints.Length));
                }
            }
        }
    }

    public void SetTextLineSpacing(int spacing)
    {
        EnsureOpen();
        NativeMethods.SetTextLineSpacing(spacing);
    }

    public int MeasureText(ReadOnlySpan<char> text, int size)
    {
        EnsureOpen();
        using var buffer = new TextBuffer(text, stackalloc byte[256]);
        fixed (byte* bytes = buffer.Bytes)
        {
            return NativeMethods.MeasureText(bytes, size);
        }
    }

    public Image RenderText(ReadOnlySpan<char> text, int size, Color color)
    {
        EnsureOpen();
        using var buffer = new TextBuffer(text, stackalloc byte[256]);
        fixed (byte* bytes = buffer.Bytes)
        {
            return new(NativeMethods.ImageText(bytes, size, color));
        }
    }
}

public sealed unsafe partial class Image
{
    public void DrawText(Window window, ReadOnlySpan<char> text, int x, int y, int size, Color color)
    {
        using var mutation = new Mutation(this);
        window.EnsureOpen();
        using var buffer = new TextBuffer(text, stackalloc byte[256]);
        fixed (byte* bytes = buffer.Bytes)
        {
            fixed (N.Image* image = &Editable)
            {
                NativeMethods.ImageDrawText(image, bytes, x, y, size, color);
            }
        }
    }

    public void DrawText(Font font, ReadOnlySpan<char> text, Vector2 position, float size, float spacing, Color color)
    {
        using var mutation = new Mutation(this);
        using var buffer = new TextBuffer(text, stackalloc byte[256]);
        fixed (byte* bytes = buffer.Bytes)
        {
            fixed (N.Image* image = &Editable)
            {
                NativeMethods.ImageDrawTextEx(image, font.Native, bytes, position, size, spacing, color);
            }
        }
    }
}

public readonly unsafe ref partial struct Frame
{
    public void DrawFps(int x, int y)
    {
        EnsureActive();
        NativeMethods.DrawFPS(x, y);
    }

    public void DrawTextUtf8(ReadOnlySpan<byte> text, int x, int y, int size, Color color)
    {
        EnsureActive();
        using var buffer = new TextBuffer(text, stackalloc byte[256]);
        fixed (byte* bytes = buffer.Bytes)
        {
            NativeMethods.DrawText(bytes, x, y, size, color);
        }
    }

    public void DrawText(Font font, ReadOnlySpan<char> text, Vector2 position, float size, float spacing, Color color)
    {
        EnsureActive();
        using var buffer = new TextBuffer(text, stackalloc byte[256]);
        fixed (byte* bytes = buffer.Bytes)
        {
            NativeMethods.DrawTextEx(font.Native, bytes, position, size, spacing, color);
        }
    }

    public void DrawText(Font font, ReadOnlySpan<char> text, Vector2 position, Vector2 origin, float rotation,
        float size, float spacing, Color color)
    {
        EnsureActive();
        using var buffer = new TextBuffer(text, stackalloc byte[256]);
        fixed (byte* bytes = buffer.Bytes)
        {
            NativeMethods.DrawTextPro(font.Native, bytes, position, origin, rotation, size, spacing, color);
        }
    }

    public void DrawGlyph(Font font, Rune codepoint, Vector2 position, float size, Color color)
    {
        EnsureActive();
        NativeMethods.DrawTextCodepoint(font.Native, codepoint.Value, position, size, color);
    }

    public void DrawCodepoints(Font font, ReadOnlySpan<int> text, Vector2 position, float size, float spacing, Color color)
    {
        EnsureActive();
        Text.Validate(text);
        if (text.IsEmpty)
        {
            return;
        }

        fixed (int* points = text)
        {
            NativeMethods.DrawTextCodepoints(font.Native, points, text.Length, position, size, spacing, color);
        }
    }
}
