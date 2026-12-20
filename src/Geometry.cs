using System.Numerics;
using N = RayNetLib.Interop;

namespace RayNetLib;

public readonly record struct BoundingBox(Vector3 Min, Vector3 Max)
{
    internal N.BoundingBox Native => new() { min = Min, max = Max };
    internal static BoundingBox FromNative(N.BoundingBox box) => new(box.min, box.max);
}

public readonly record struct Ray(Vector3 Position, Vector3 Direction)
{
    internal N.Ray Native
    {
        get
        {
            float length = Direction.Length();
            if (!float.IsFinite(length) || length == 0)
            {
                throw new ArgumentOutOfRangeException(nameof(Direction));
            }

            return new() { position = Position, direction = Direction / length };
        }
    }

    internal static Ray FromNative(N.Ray ray) => new(ray.position, ray.direction);

    public RayHit IntersectSphere(Vector3 center, float radius) =>
        RayHit.FromNative(NativeMethods.GetRayCollisionSphere(Native, center, radius));

    public RayHit Intersect(BoundingBox box) =>
        RayHit.FromNative(NativeMethods.GetRayCollisionBox(Native, box.Native));

    public RayHit IntersectTriangle(Vector3 a, Vector3 b, Vector3 c) =>
        RayHit.FromNative(NativeMethods.GetRayCollisionTriangle(Native, a, b, c));

    public RayHit IntersectQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d) =>
        RayHit.FromNative(NativeMethods.GetRayCollisionQuad(Native, a, b, c, d));
}

public readonly record struct RayHit(bool Hit, float Distance, Vector3 Point, Vector3 Normal)
{
    internal static RayHit FromNative(N.RayCollision hit) =>
        hit.hit == 0 ? default : new(true, hit.distance, hit.point, hit.normal);
}

public static partial class Collision
{
    public static bool Intersects(Rect a, Rect b) =>
        NativeMethods.CheckCollisionRecs(a.Native, b.Native);

    public static Rect Intersection(Rect a, Rect b) =>
        Rect.FromNative(NativeMethods.GetCollisionRec(a.Native, b.Native));

    public static bool CirclesIntersect(Vector2 a, float radiusA, Vector2 b, float radiusB) =>
        NativeMethods.CheckCollisionCircles(a, radiusA, b, radiusB);

    public static bool Intersects(Rect rectangle, Vector2 center, float radius) =>
        NativeMethods.CheckCollisionCircleRec(center, radius, rectangle.Native);

    public static bool CircleIntersectsLine(Vector2 center, float radius, Vector2 start, Vector2 end) =>
        NativeMethods.CheckCollisionCircleLine(center, radius, start, end);

    public static bool ContainsPoint(Rect rectangle, Vector2 point) =>
        NativeMethods.CheckCollisionPointRec(point, rectangle.Native);

    public static bool ContainsPoint(Vector2 center, float radius, Vector2 point) =>
        NativeMethods.CheckCollisionPointCircle(point, center, radius);

    public static bool ContainsPoint(Vector2 a, Vector2 b, Vector2 c, Vector2 point) =>
        NativeMethods.CheckCollisionPointTriangle(point, a, b, c);

    public static bool IsOnLine(Vector2 start, Vector2 end, Vector2 point, int threshold) =>
        NativeMethods.CheckCollisionPointLine(point, start, end, threshold);

    public static bool SpheresIntersect(Vector3 a, float radiusA, Vector3 b, float radiusB) =>
        NativeMethods.CheckCollisionSpheres(a, radiusA, b, radiusB);

    public static bool Intersects(BoundingBox a, BoundingBox b) =>
        NativeMethods.CheckCollisionBoxes(a.Native, b.Native);

    public static bool Intersects(BoundingBox box, Vector3 center, float radius) =>
        NativeMethods.CheckCollisionBoxSphere(box.Native, center, radius);
}
