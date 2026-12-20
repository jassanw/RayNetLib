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

    /// <summary>Returns the first intersecting segment in input order, or -1 and a zero point on a miss.</summary>
    public static int IndexOfIntersectingSegment(Vector2 start, Vector2 end,
        ReadOnlySpan<(Vector2 Start, Vector2 End)> segments, out Vector2 intersection)
    {
        int i = 0;
        if (Vector128.IsHardwareAccelerated && segments.Length >= Vector128<float>.Count)
        {
            var direction = end - start;
            var dx = Vector128.Create(direction.X);
            var dy = Vector128.Create(direction.Y);
            var x = Vector128.Create(start.X);
            var y = Vector128.Create(start.Y);
            for (; i <= segments.Length - Vector128<float>.Count; i += Vector128<float>.Count)
            {
                var group = segments.Slice(i, Vector128<float>.Count);
                var sx = Vector128.Create(group[0].Start.X, group[1].Start.X, group[2].Start.X, group[3].Start.X);
                var sy = Vector128.Create(group[0].Start.Y, group[1].Start.Y, group[2].Start.Y, group[3].Start.Y);
                var bx = Vector128.Create(group[0].End.X, group[1].End.X, group[2].End.X, group[3].End.X) - sx;
                var by = Vector128.Create(group[0].End.Y, group[1].End.Y, group[2].End.Y, group[3].End.Y) - sy;
                var determinant = dx * by - dy * bx;
                var valid = Vector128.GreaterThanOrEqual(Vector128.Abs(determinant), Vector128.Create(SegmentEpsilon));
                var deltaX = sx - x;
                var deltaY = sy - y;
                var t = (deltaX * by - deltaY * bx) / determinant;
                var u = (deltaX * dy - deltaY * dx) / determinant;
                uint hits = (valid & OnSegment(t) & OnSegment(u)).ExtractMostSignificantBits();
                if (hits != 0)
                {
                    int lane = BitOperations.TrailingZeroCount(hits);
                    intersection = start + t[lane] * direction;
                    return i + lane;
                }
            }
        }

        for (; i < segments.Length; i++)
        {
            var segment = segments[i];
            if (TryIntersectSegments(start, end, segment.Start, segment.End, out var point))
            {
                intersection = point;
                return i;
            }
        }

        intersection = default;
        return -1;

        static Vector128<float> OnSegment(Vector128<float> value) =>
            Vector128.GreaterThanOrEqual(value, Vector128<float>.Zero) &
            Vector128.LessThanOrEqual(value, Vector128<float>.One);
    }

}
