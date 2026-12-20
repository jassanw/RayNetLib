using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace RayNetLib;

public static partial class Collision
{
    public static int IndexOfContainedPoint(Rect rectangle, ReadOnlySpan<Vector2> points)
    {
        float right = rectangle.X + rectangle.Width;
        float bottom = rectangle.Y + rectangle.Height;
        int i = 0;
        if (Vector128.IsHardwareAccelerated && points.Length >= 2)
        {
            var min = Vector128.Create(rectangle.X, rectangle.Y, rectangle.X, rectangle.Y);
            var max = Vector128.Create(right, bottom, right, bottom);
            var pairs = MemoryMarshal.Cast<Vector2, Vector128<float>>(points);
            foreach (var pair in pairs)
            {
                var inside = Vector128.GreaterThanOrEqual(pair, min) & Vector128.LessThan(pair, max);
                uint mask = inside.ExtractMostSignificantBits();
                if ((mask & 3) == 3)
                {
                    return i;
                }

                if ((mask & 12) == 12)
                {
                    return i + 1;
                }

                i += 2;
            }
        }
        for (; i < points.Length; i++)
        {
            var p = points[i];
            if (p.X >= rectangle.X && p.X < right && p.Y >= rectangle.Y && p.Y < bottom)
            {
                return i;
            }
        }
        return -1;
    }
}
