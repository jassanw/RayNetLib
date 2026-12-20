using System.Runtime.InteropServices;

namespace RayNetLib;

[StructLayout(LayoutKind.Sequential)]
public readonly record struct Color(byte R, byte G, byte B, byte A = 255)
{
    public static Color White => new(255, 255, 255);

    public static Color Black => new(0, 0, 0);

    public uint ToRgba() => unchecked((uint)NativeMethods.ColorToInt(this));

    public static Color FromRgba(uint rgba) => NativeMethods.GetColor(rgba);
}
