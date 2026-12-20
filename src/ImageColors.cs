using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace RayNetLib;

public sealed unsafe partial class Image
{
    private static void ClearAlphaVectorized(Span<uint> pixels, Color color, int cutoff)
    {
        var limit = Vector128.Create(cutoff);
        var replacement = Vector128.Create(Unsafe.BitCast<Color, uint>(color));
        int last = pixels.Length - Vector128<uint>.Count;
        for (int i = 0; i < last; i += Vector128<uint>.Count)
        {
            Apply(pixels[i..]);
        }

        // The final vector can overlap because clearing a pixel twice gives the same result.
        Apply(pixels[last..]);

        void Apply(Span<uint> block)
        {
            var values = Vector128.Create<uint>(block);
            var mask = Vector128.LessThanOrEqual((values >> 24).AsInt32(), limit);
            Vector128.ConditionalSelect(mask.AsUInt32(), replacement, values).CopyTo(block);
        }
    }

    private static Vector128<ushort> ScaleChannels(Vector128<ushort> channels, Vector128<ushort> factors)
    {
        // Exact floor(product / 255) for byte products, including 255 * 255.
        var product = channels * factors;
        return (product + Vector128<ushort>.One + (product >> 8)) >> 8;
    }

    private static void MultiplyPixels(Span<Color> pixels, Color tint, bool premultiply)
    {
        if (Vector128.IsHardwareAccelerated)
        {
            var vectors = MemoryMarshal.Cast<Color, Vector128<byte>>(pixels);
            var factors = Vector128.Create(Unsafe.BitCast<Color, uint>(tint)).AsByte();
            var indices = Vector128.Create((byte)3, 3, 3, 3, 7, 7, 7, 7, 11, 11, 11, 11, 15, 15, 15, 15);
            var alpha = Vector128.Create(Unsafe.BitCast<Color, uint>(Color.Black)).AsByte();
            foreach (ref var vector in vectors)
            {
                var scale = premultiply ? Vector128.Shuffle(vector, indices) | alpha : factors;
                var (lo, hi) = Vector128.Widen(vector);
                var (loScale, hiScale) = Vector128.Widen(scale);
                vector = Vector128.Narrow(ScaleChannels(lo, loScale), ScaleChannels(hi, hiScale));
            }
            pixels = pixels[(vectors.Length * 4)..];
        }

        foreach (ref var c in pixels)
        {
            Color scale = premultiply ? new Color(c.A, c.A, c.A) : tint;
            c = new Color((byte)(c.R * scale.R / 255), (byte)(c.G * scale.G / 255),
                (byte)(c.B * scale.B / 255), (byte)(c.A * scale.A / 255));
        }
    }

    private static void BrightenPixels(Span<Color> pixels, int brightness)
    {
        int delta = Math.Clamp(brightness, -255, 255);
        if (Vector128.IsHardwareAccelerated)
        {
            var vectors = MemoryMarshal.Cast<Color, Vector128<byte>>(pixels);
            byte amount = (byte)Math.Abs(delta);
            var adjustment = Vector128.Create(Unsafe.BitCast<Color, uint>(new Color(amount, amount, amount, 0))).AsByte();
            var limit = Vector128<byte>.AllBitsSet - adjustment;
            foreach (ref var vector in vectors)
            {
                vector = delta >= 0
                    ? Vector128.Min(vector, limit) + adjustment
                    : Vector128.ConditionalSelect(Vector128.LessThan(vector, adjustment), Vector128<byte>.One, vector - adjustment);
            }

            pixels = pixels[(vectors.Length * 4)..];
        }

        foreach (ref var c in pixels)
        {
            c = new Color(Channel(c.R + delta), Channel(c.G + delta), Channel(c.B + delta), c.A);
        }

        // raylib 6.0 maps negatives to 1 but preserves an exact zero.
        static byte Channel(int value) => value < 0 ? (byte)1 : (byte)Math.Min(value, 255);
    }
}
