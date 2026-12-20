using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace RayNetLib;

public static partial class Collision
{
    public static unsafe bool ContainsPoint(ReadOnlySpan<Vector2> polygon, Vector2 point)
    {
        if (polygon.Length < 3)
        {
            return false;
        }

        fixed (Vector2* points = polygon)
        {
            return NativeMethods.CheckCollisionPointPoly(point, points, polygon.Length);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool TryIntersectSegments(
        Vector2 startA, Vector2 endA, Vector2 startB, Vector2 endB, out Vector2 intersection)
    {
        // Adapted from raylib 6.0 CheckCollisionLines, which uses C's FLT_EPSILON.
        const float machineEpsilon = 1f / (1 << 23);
        Vector2 a = endA - startA;
        Vector2 b = endB - startB;
        float determinant = Cross(a, b);
        if (MathF.Abs(determinant) >= machineEpsilon)
        {
            Vector2 delta = startB - startA;
            float t = Cross(delta, b) / determinant;
            float u = Cross(delta, a) / determinant;
            if (t is >= 0 and <= 1 && u is >= 0 and <= 1)
            {
                intersection = startA + t * a;
                return true;
            }
        }

        intersection = default;
        return false;

        static float Cross(Vector2 left, Vector2 right) => left.X * right.Y - left.Y * right.X;
    }
}
