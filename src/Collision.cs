using System;
using System.Numerics;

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

    public static unsafe bool TryIntersectSegments(
        Vector2 startA, Vector2 endA, Vector2 startB, Vector2 endB, out Vector2 intersection)
    {
        Vector2 result = default;
        bool intersects = NativeMethods.CheckCollisionLines(startA, endA, startB, endB, &result);
        intersection = result;
        return intersects;
    }
}
