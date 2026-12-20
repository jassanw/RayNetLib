using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using RayNetLib;

internal static partial class ColorChecks
{
    public static void CompareNative()
    {
        for (int channel = 0; channel < 32; channel += 8)
        {
            for (uint value = 0; value <= 255; value++)
            {
                Compare((0xf1325476u & ~(255u << channel)) | (value << channel));
            }
        }

        var random = new Random(42);
        for (int i = 0; i < 65_536; i++)
        {
            Compare((uint)random.NextInt64(1L << 32));
        }

        Console.WriteLine("RGBA parity passed for 66,560 values in each direction.");
    }

    static void Compare(uint rgba)
    {
        var native = GetColor(rgba);
        var expected = new Color(native.R, native.G, native.B, native.A);
        if (expected.ToRgba() != unchecked((uint)ColorToInt(native)) || Color.FromRgba(rgba) != expected)
        {
            throw new InvalidDataException($"RGBA mismatch for 0x{rgba:X8}.");
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeColor
    {
        public byte R, G, B, A;
    }

    [LibraryImport("raylib")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    private static partial int ColorToInt(NativeColor color);

    [LibraryImport("raylib")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    private static partial NativeColor GetColor(uint value);
}
