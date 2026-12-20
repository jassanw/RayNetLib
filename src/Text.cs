using System.Buffers;
using System.Globalization;
using System.Text;

namespace RayNetLib;

internal ref struct TextBuffer
{
    private byte[]? _rental;
    public readonly Span<byte> Bytes;

    public TextBuffer(ReadOnlySpan<char> text, Span<byte> scratch)
    {
        if (text.Contains('\0'))
        {
            throw new ArgumentException("Embedded NUL.", nameof(text));
        }

        var size = checked(Encoding.UTF8.GetByteCount(text) + 1);
        Bytes = size <= scratch.Length ? scratch : (_rental = ArrayPool<byte>.Shared.Rent(size));
        Bytes[size - 1] = 0;
        Encoding.UTF8.GetBytes(text, Bytes);
    }

    public TextBuffer(ReadOnlySpan<byte> text, Span<byte> scratch)
    {
        if (text.Contains((byte)0) || !System.Text.Unicode.Utf8.IsValid(text))
        {
            throw new ArgumentException("Expected UTF-8 without embedded NUL.", nameof(text));
        }

        var size = checked(text.Length + 1);
        Bytes = size <= scratch.Length ? scratch : (_rental = ArrayPool<byte>.Shared.Rent(size));
        Bytes[size - 1] = 0;
        text.CopyTo(Bytes);
    }

    public void Dispose()
    {
        if (_rental != null)
        {
            ArrayPool<byte>.Shared.Return(_rental);
        }

        _rental = null;
    }
}

public static unsafe class Text
{
    internal static void Validate(ReadOnlySpan<int> codepoints)
    {
        foreach (var c in codepoints)
        {
            if (c == 0 || !Rune.IsValid(c))
            {
                throw new ArgumentOutOfRangeException(nameof(codepoints));
            }
        }
    }

    public static int[] Codepoints(ReadOnlySpan<char> text)
    {
        if (text.IsEmpty)
        {
            return [];
        }

        using var buffer = new TextBuffer(text, stackalloc byte[256]);
        fixed (byte* bytes = buffer.Bytes)
        {
            int count;
            int* points = NativeMethods.LoadCodepoints(bytes, &count);
            if (points == null)
            {
                throw new InvalidOperationException("Could not load code points.");
            }

            try { return new ReadOnlySpan<int>(points, count).ToArray(); }
            finally { NativeMethods.UnloadCodepoints(points); }
        }
    }

    public static string FromCodepoints(ReadOnlySpan<int> codepoints)
    {
        if (codepoints.IsEmpty)
        {
            return "";
        }

        Validate(codepoints);
        fixed (int* points = codepoints)
        {
            var bytes = NativeMethods.LoadUTF8(points, codepoints.Length);
            if (bytes == null)
            {
                throw new InvalidOperationException("Could not encode code points.");
            }

            try { return Utf8.Decode(bytes); }
            finally { NativeMethods.UnloadUTF8(bytes); }
        }
    }

    public static int CountCodepoints(ReadOnlySpan<char> text)
    {
        using var buffer = new TextBuffer(text, stackalloc byte[256]);
        fixed (byte* bytes = buffer.Bytes)
        {
            return NativeMethods.GetCodepointCount(bytes);
        }
    }

    public static Rune ReadFirst(ReadOnlySpan<byte> utf8, out int bytesRead)
    {
        if (Rune.DecodeFromUtf8(utf8, out var rune, out bytesRead) != OperationStatus.Done)
        {
            throw new ArgumentException("Expected a UTF-8 scalar.", nameof(utf8));
        }

        return rune;
    }

    public static Rune ReadLast(ReadOnlySpan<byte> utf8, out int bytesRead)
    {
        if (Rune.DecodeLastFromUtf8(utf8, out var rune, out bytesRead) != OperationStatus.Done)
        {
            throw new ArgumentException("Expected a UTF-8 scalar.", nameof(utf8));
        }

        return rune;
    }

    public static int Encode(Rune codepoint, Span<byte> output) => codepoint.EncodeToUtf8(output);

    public static string[] Lines(string text)
    {
        if (text.Length == 0)
        {
            return [];
        }

        using var buffer = new TextBuffer(text, stackalloc byte[256]);
        fixed (byte* input = buffer.Bytes)
        {
            int count;
            byte** lines = NativeMethods.LoadTextLines(input, &count);
            if (lines == null)
            {
                throw new InvalidOperationException("Could not load text lines.");
            }

            try
            {
                var result = new string[count];
                for (var i = 0; i < result.Length; i++)
                {
                    result[i] = Utf8.Decode(lines[i]);
                }

                return result;
            }
            finally { NativeMethods.UnloadTextLines(lines, count); }
        }
    }

    public static int ByteCount(ReadOnlySpan<char> text) => Encoding.UTF8.GetByteCount(text);
    public static bool IsEqual(ReadOnlySpan<char> left, ReadOnlySpan<char> right) => left.SequenceEqual(right);
    public static int Copy(ReadOnlySpan<char> source, Span<char> destination)
    {
        source.CopyTo(destination);
        return source.Length;
    }

    public static void Append(Span<char> destination, ref int offset, ReadOnlySpan<char> text)
    {
        text.CopyTo(destination[offset..]);
        offset += text.Length;
    }

    public static string Format(string format, params object?[] values) =>
        string.Format(CultureInfo.InvariantCulture, format, values);

    public static string Subtext(string text, int start, int length) => text.Substring(start, length);
    public static string RemoveSpaces(string text) => text.Replace(" ", "", StringComparison.Ordinal);
    public static string Replace(string text, string search, string replacement) =>
        text.Replace(search, replacement, StringComparison.Ordinal);
    public static string Insert(string text, string value, int index) => text.Insert(index, value);
    public static string Join(string delimiter, params ReadOnlySpan<string?> values) => string.Join(delimiter, values);
    public static string[] Split(string text, char delimiter) => text.Split(delimiter);
    public static int Find(ReadOnlySpan<char> text, ReadOnlySpan<char> search) => text.IndexOf(search);
    public static string Upper(string text) => text.ToUpperInvariant();
    public static string Lower(string text) => text.ToLowerInvariant();

    public static string Between(string text, string begin, string end)
    {
        var (start, stop) = Bounds(text, begin, end);
        return stop < 0 ? "" : text[start..stop];
    }

    public static string ReplaceBetween(string text, string begin, string end, string replacement)
    {
        var (start, stop) = Bounds(text, begin, end);
        return stop < 0 ? text : string.Concat(text.AsSpan(0, start), replacement, text.AsSpan(stop));
    }

    private static (int Start, int Stop) Bounds(string text, string begin, string end)
    {
        ArgumentException.ThrowIfNullOrEmpty(begin);
        ArgumentException.ThrowIfNullOrEmpty(end);
        int start = text.IndexOf(begin, StringComparison.Ordinal);
        if (start < 0)
        {
            return (-1, -1);
        }

        start += begin.Length;
        return (start, text.IndexOf(end, start, StringComparison.Ordinal));
    }

    public static string Pascal(string text) => ConvertCase(text, true);
    public static string Camel(string text) => ConvertCase(text, false);

    private static string ConvertCase(string text, bool capitalize)
    {
        var result = new StringBuilder(text.Length);
        foreach (char c in text)
        {
            if (c == '_') { capitalize = true; continue; }
            result.Append(capitalize ? char.ToUpperInvariant(c) : result.Length == 0 ? char.ToLowerInvariant(c) : c);
            capitalize = false;
        }
        return result.ToString();
    }

    public static string Snake(string text)
    {
        var result = new StringBuilder(text.Length);
        foreach (char c in text)
        {
            if (result.Length != 0 && char.IsUpper(c))
            {
                result.Append('_');
            }

            result.Append(char.ToLowerInvariant(c));
        }
        return result.ToString();
    }

    public static int ToInteger(ReadOnlySpan<char> text)
    {
        using var buffer = new TextBuffer(text, stackalloc byte[256]);
        fixed (byte* bytes = buffer.Bytes)
        {
            return NativeMethods.TextToInteger(bytes);
        }
    }

    public static float ToFloat(ReadOnlySpan<char> text)
    {
        using var buffer = new TextBuffer(text, stackalloc byte[256]);
        fixed (byte* bytes = buffer.Bytes)
        {
            return NativeMethods.TextToFloat(bytes);
        }
    }
}
