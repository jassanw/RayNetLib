using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;

namespace RayNetLib;

public readonly record struct Rect(float X, float Y, float Width, float Height)
{
    internal Interop.Rectangle Native => new() { x = X, y = Y, width = Width, height = Height };
    internal static Rect FromNative(Interop.Rectangle value) => new(value.x, value.y, value.width, value.height);
}

public enum PixelFormat
{
    Grayscale = 1, GrayAlpha, R5G6B5, R8G8B8, R5G5B5A1, R4G4B4A4, R8G8B8A8,
    R32, R32G32B32, R32G32B32A32, R16, R16G16B16, R16G16B16A16,
    Dxt1Rgb, Dxt1Rgba, Dxt3Rgba, Dxt5Rgba, Etc1Rgb, Etc2Rgb, Etc2EacRgba,
    PvrtRgb, PvrtRgba, Astc4x4Rgba, Astc8x8Rgba
}

internal static class NativeConvert
{
    public static Matrix4x4 Matrix(Interop.Matrix m) => new(
        m.m0, m.m1, m.m2, m.m3,
        m.m4, m.m5, m.m6, m.m7,
        m.m8, m.m9, m.m10, m.m11,
        m.m12, m.m13, m.m14, m.m15);

    public static Interop.Matrix Matrix(Matrix4x4 m) => new()
    {
        m0 = m.M11, m1 = m.M12, m2 = m.M13, m3 = m.M14,
        m4 = m.M21, m5 = m.M22, m6 = m.M23, m7 = m.M24,
        m8 = m.M31, m9 = m.M32, m10 = m.M33, m11 = m.M34,
        m12 = m.M41, m13 = m.M42, m14 = m.M43, m15 = m.M44
    };
}

internal static class Utf8
{
    public static byte[] Encode(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Contains('\0'))
        {
            throw new ArgumentException("Embedded NUL would truncate the text.", nameof(value));
        }

        var result = new byte[checked(Encoding.UTF8.GetByteCount(value) + 1)];
        Encoding.UTF8.GetBytes(value, result);
        return result;
    }

    public static unsafe string Decode(byte* value) => Marshal.PtrToStringUTF8((nint)value) ?? string.Empty;
}
