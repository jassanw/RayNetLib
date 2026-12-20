using System.Buffers.Binary;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace RayNetLib;

[StructLayout(LayoutKind.Sequential)]
public readonly record struct Color(byte R, byte G, byte B, byte A = 255)
{
    public static Color White => new(255, 255, 255);

    public static Color Black => new(0, 0, 0);

    public uint ToRgba() => RgbaByteOrder(Unsafe.BitCast<Color, uint>(this));

    public static Color FromRgba(uint rgba) => Unsafe.BitCast<uint, Color>(RgbaByteOrder(rgba));

    private static uint RgbaByteOrder(uint value) =>
        BitConverter.IsLittleEndian ? BinaryPrimitives.ReverseEndianness(value) : value;

    public Vector4 ToNormalized() => NativeMethods.ColorNormalize(this);

    public static Color FromNormalized(Vector4 normalized) => NativeMethods.ColorFromNormalized(normalized);

    public Vector3 ToHsv() => NativeMethods.ColorToHSV(this);

    public static Color FromHsv(float hue, float saturation, float value) =>
        NativeMethods.ColorFromHSV(hue, saturation, value);

    public Color Tint(Color tint) => NativeMethods.ColorTint(this, tint);

    public Color AdjustBrightness(float factor) => NativeMethods.ColorBrightness(this, factor);

    public Color AdjustContrast(float factor) => NativeMethods.ColorContrast(this, factor);

    public Color WithAlpha(float alpha) => NativeMethods.ColorAlpha(this, alpha);

    public Color Fade(float alpha) => NativeMethods.Fade(this, alpha);

    public Color Blend(Color source, Color tint) => NativeMethods.ColorAlphaBlend(this, source, tint);

    public static Color Lerp(Color start, Color end, float amount) => NativeMethods.ColorLerp(start, end, amount);

    public static int PixelDataSize(int width, int height, PixelFormat format)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (format is < PixelFormat.Grayscale or > PixelFormat.Astc8x8Rgba)
        {
            throw new ArgumentOutOfRangeException(nameof(format));
        }

        long pixels = (long)width * height;
        if (format <= PixelFormat.R16G16B16A16)
        {
            return checked((int)(pixels * NativeMethods.GetPixelDataSize(1, 1, (int)format)));
        }

        if (pixels > int.MaxValue)
        {
            throw new OverflowException();
        }

        return NativeMethods.GetPixelDataSize(width, height, (int)format);
    }

    public static unsafe Color ReadPixel(ReadOnlySpan<byte> source, PixelFormat format)
    {
        if (format is < PixelFormat.Grayscale or > PixelFormat.R16G16B16A16)
        {
            throw new ArgumentOutOfRangeException(nameof(format));
        }

        int size = PixelDataSize(1, 1, format);
        Vector4 pixel = default;
        source[..size].CopyTo(new Span<byte>(&pixel, sizeof(Vector4)));
        return NativeMethods.GetPixelColor(&pixel, (int)format);
    }

    public unsafe void WritePixel(Span<byte> destination, PixelFormat format)
    {
        if (format is < PixelFormat.Grayscale or > PixelFormat.R8G8B8A8)
        {
            throw new ArgumentOutOfRangeException(nameof(format));
        }

        int size = PixelDataSize(1, 1, format);
        Vector4 pixel = default;
        NativeMethods.SetPixelColor(&pixel, this, (int)format);
        new ReadOnlySpan<byte>(&pixel, size).CopyTo(destination[..size]);
    }
}
