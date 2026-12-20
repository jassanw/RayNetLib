using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using RayNetLib;

internal static partial class GeometryChecks
{
    public static void CompareNative()
    {
        var random = new Random(110);
        Vector2 Point() => new(random.Next(-1024, 1025), random.Next(-1024, 1025));

        foreach (float angle in new[] { 0f, 17, -90, 180, 270, 360 })
        {
            foreach (float zoom in new[] { 1f, -2.5f, 0.125f })
            {
                CheckCamera(new(new(31, 27), new(11, -3), angle, zoom), new(-2, 5));
            }
        }

        foreach (float zoom in new[] { float.Epsilon, float.MaxValue, -float.MaxValue })
        {
            CheckCamera(new(Vector2.One, new(2, 3), 17, zoom), Vector2.One);
        }

        foreach (float zoom in new[] { 0f, float.NaN, float.PositiveInfinity, float.NegativeInfinity })
        {
            var camera = new Camera2D(default, default, Zoom: zoom);
            ExpectInvalidZoom(() => camera.WorldToScreen(Vector2.One));
            ExpectInvalidZoom(() => camera.ScreenToWorld(Vector2.One));
        }

        const float epsilon = 1f / (1 << 23);
        foreach (float height in new[] { 0f, MathF.BitDecrement(epsilon), epsilon, -epsilon, 1f, float.NaN })
        {
            CheckSegments(Vector2.Zero, Vector2.UnitX, Vector2.UnitX, new(1, height));
        }

        CheckSegments(Vector2.One, Vector2.One, Vector2.Zero, Vector2.UnitX);
        CheckSegments(new(0, 1), new(2, 1), new(3, 0), new(3, 2));
        CheckSegments(new(461, 445), new(-633, 237), new(-136, 630), new(77, -503));

        for (int i = 0; i < 8192; i++)
        {
            var zoom = (0.25f + random.NextSingle() * 8) * (i % 2 == 0 ? 1 : -1);
            CheckCamera(new(Point(), Point(), random.NextSingle() * 720 - 360, zoom), Point());
            CheckSegments(Point(), Point(), Point(), Point());
        }
        Console.WriteLine("Camera projections and segment intersections matched raylib.");
    }

    static void ExpectInvalidZoom(Action project)
    {
        try { project(); }
        catch (ArgumentOutOfRangeException e) when (e.ParamName == nameof(Camera2D.Zoom)) { return; }
        throw new InvalidDataException("Expected invalid camera zoom to be rejected.");
    }

    static void CheckCamera(Camera2D camera, Vector2 point)
    {
        var native = new NativeCamera(camera.Offset, camera.Target, camera.Rotation, camera.Zoom);
        Compare(camera.WorldToScreen(point), GetWorldToScreen2D(point, native));
        Compare(camera.ScreenToWorld(point), GetScreenToWorld2D(point, native));

        void Compare(Vector2 actual, Vector2 expected)
        {
            if (!Near(actual.X, expected.X) || !Near(actual.Y, expected.Y))
            {
                throw new InvalidDataException($"{camera} at {point}: expected {expected}, got {actual}.");
            }
        }
    }

    static bool Near(float actual, float expected) =>
        actual.Equals(expected) || (float.IsFinite(expected) &&
            MathF.Abs(actual - expected) <= 1e-5f * MathF.Max(1, MathF.Abs(expected)));

    static void CheckSegments(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        Vector2 expected = default;
        bool native = CheckCollisionLines(a, b, c, d, ref expected);
        bool hit = Collision.TryIntersectSegments(a, b, c, d, out var point);
        bool matches = hit ? point == expected : point == default;
        if (native && hit && !matches)
        {
            // The integer fixtures have exact cross products. Apple Clang fuses the final multiply-add.
            var direction = b - a;
            var other = d - c;
            float t = Cross(c - a, other) / Cross(direction, other);
            var separate = a + t * direction;
            var fused = Vector2.FusedMultiplyAdd(direction, new Vector2(t), a);
            matches = (expected == fused && point == separate) || (expected == separate && point == fused);
        }

        if (hit != native || !matches)
        {
            throw new InvalidDataException($"{a} to {b}, {c} to {d}: expected {native} {expected}, got {hit} {point}.");
        }

        static float Cross(Vector2 left, Vector2 right) => left.X * right.Y - left.Y * right.X;
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct NativeCamera(Vector2 Offset, Vector2 Target, float Rotation, float Zoom);

    [LibraryImport("raylib")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    private static partial Vector2 GetWorldToScreen2D(Vector2 point, NativeCamera camera);

    [LibraryImport("raylib")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    private static partial Vector2 GetScreenToWorld2D(Vector2 point, NativeCamera camera);

    [LibraryImport("raylib")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    [return: MarshalAs(UnmanagedType.U1)]
    private static partial bool CheckCollisionLines(Vector2 a, Vector2 b, Vector2 c, Vector2 d, ref Vector2 point);
}
