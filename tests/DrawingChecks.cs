using System.Numerics;
using System.Runtime.CompilerServices;
using RayNetLib;

public static class DrawingChecks
{
    public static void Headless()
    {
        var a = Vector2.Zero;
        var b = new Vector2(2, 4);
        var c = new Vector2(4, 8);
        var d = new Vector2(6, 12);
        var middle = new Vector2(3, 6);
        Check(Vector2.Distance(Spline.Basis(a, b, c, d, 0.5f), middle) < 0.001f);
        Check(Spline.CatmullRom(a, b, c, d, 0.5f) == middle);
        Check(Spline.BezierCubic(a, b, c, d, 0.5f) == middle);

        var rect = new Rect(0, 0, 4, 4);
        Check(Collision.Intersects(rect, new Rect(2, 2, 6, 6)));
        Check(!Collision.Intersects(rect, new Rect(5, 5, 1, 1)));
        Check(Collision.Intersects(rect, new Vector2(5, 2), 2));
        Check(!Collision.Intersects(rect, new Vector2(7, 2), 2));
        Check(Collision.CircleIntersectsLine(middle, 1, a, d));
        Check(!Collision.CircleIntersectsLine(middle, 1, a, b));
        Check(Collision.ContainsPoint(a, 5, b) && !Collision.ContainsPoint(a, 3, b));
        Check(Collision.ContainsPoint(a, new(0, 4), new(4, 0), Vector2.One));
        Check(!Collision.ContainsPoint(a, new(0, 4), new(4, 0), middle));
        Check(Collision.IsOnLine(a, d, middle, 1) && !Collision.IsOnLine(a, d, new(5, 1), 1));

        var red = new Color(255, 0, 0);
        Check(red.ToHsv() == new Vector3(0, 1, 1));
        Check(red.Fade(0).A == 0 && red.Fade(1) == red);
        Check(red.WithAlpha(0.5f).A is 127 or 128);
        Check(Color.White.Tint(red) == red);
        Check(Color.Black.AdjustBrightness(1) == Color.White);
        Check(red.AdjustContrast(-1).R == red.AdjustContrast(-1).G);
        Check(Color.Black.Blend(red, Color.White) == red);

        var box = new BoundingBox(-Vector3.One, Vector3.One);
        Check(Collision.Intersects(box, new BoundingBox(Vector3.Zero, new(2))));
        Check(!Collision.Intersects(box, new BoundingBox(new(2), new(3))));
        var ray = new Ray(new(0.25f, 0.25f, 3), -Vector3.UnitZ);
        var hit = ray.IntersectTriangle(Vector3.Zero, Vector3.UnitX, Vector3.UnitY);
        Check(hit.Hit && hit.Distance == 3 && hit.Point == new Vector3(0.25f, 0.25f, 0));
        var quad = ray.IntersectQuad(Vector3.Zero, Vector3.UnitX, new(1, 1, 0), Vector3.UnitY);
        Check(quad.Hit && quad.Distance == hit.Distance && quad.Point == hit.Point);
        var miss = new Ray(new(2, 2, 3), -Vector3.UnitZ);
        Check(!miss.IntersectQuad(Vector3.Zero, Vector3.UnitX, new(1, 1, 0), Vector3.UnitY).Hit);
        var camera = new Camera3D(new(0, 0, 4), Vector3.Zero, Vector3.UnitY);
        Check(Vector3.Transform(Vector3.Zero, camera.ViewMatrix) == new Vector3(0, 0, -4));
        var moved = camera.Move(Vector3.UnitX, Vector3.Zero, 0);
        Check(moved.Position == new Vector3(0, 0, 3) && moved.Target == -Vector3.UnitZ);
    }

    public static void Windowed(Window window)
    {
        var camera = new Camera3D(new(0, 10, 0), Vector3.Zero, -Vector3.UnitZ, 4, CameraProjection.Orthographic);
        Check(window.UpdateCamera(camera, CameraMode.Custom) == camera);
        using var cube = window.CreateCube(new(2, 2, 2));
        var ray = new Ray(new(0, 0, 6), -Vector3.UnitZ);
        var hit = cube.Intersect(ray, Matrix4x4.CreateTranslation(0, 0, 2));
        Check(hit.Hit && MathF.Abs(hit.Distance - 3) < 0.001f);
        Check(!cube.Intersect(ray, Matrix4x4.CreateTranslation(5, 0, 2)).Hit);

        var white = Color.White;
        var center = new Vector2(32, 32);
        var a = new Vector2(8, 8);
        var b = new Vector2(8, 56);
        var c = new Vector2(56, 8);
        var d = new Vector2(56, 56);
        var rect = new Rect(8, 8, 48, 48);
        using var target = window.CreateRenderTarget(64, 64);
        void Draw(Action<Frame> draw, [CallerArgumentExpression(nameof(draw))] string? operation = null)
        {
            using (var frame = window.BeginFrame(Color.Black))
            {
                using (frame.BeginTarget(target))
                {
                    frame.Clear(Color.Black);
                    using (frame.BeginBlend(BlendMode.Additive))
                    {
                        draw(frame);
                    }
                }
            }

            CheckPixels(target, operation);
        }

        Draw(f => f.DrawPixel(32, 32, white));
        Draw(f => f.DrawPixel(center, white));
        Draw(f => f.DrawLine(8, 8, 56, 56, white));
        Draw(f => f.DrawLine(a, d, white));
        Draw(f => f.DrawLine(a, d, 3, white));
        Draw(f => f.DrawLineBezier(a, d, 2, white));
        Draw(f => f.DrawLineDashed(a, d, 4, 3, white));
        Draw(f => f.DrawCircle(32, 32, 15, white));
        Draw(f => f.DrawCircleGradient(center, 18, white, Color.Black));
        Draw(f => f.DrawCircleSector(center, 18, 0, 120, 10, white));
        Draw(f => f.DrawCircleSectorLines(center, 18, 0, 120, 10, white));
        Draw(f => f.DrawCircleLines(32, 32, 18, white));
        Draw(f => f.DrawCircleLines(center, 18, white));
        Draw(f => f.DrawEllipse(32, 32, 18, 12, white));
        Draw(f => f.DrawEllipse(center, 18, 12, white));
        Draw(f => f.DrawEllipseLines(32, 32, 18, 12, white));
        Draw(f => f.DrawEllipseLines(center, 18, 12, white));
        Draw(f => f.DrawRing(center, 12, 20, 10, 260, 20, white));
        Draw(f => f.DrawRingLines(center, 12, 20, 10, 260, 20, white));
        Draw(f => f.DrawRectangle(8, 8, 48, 48, white));
        Draw(f => f.DrawRectangle(a, new(48), white));
        Draw(f => f.DrawRectangle(new Rect(32, 32, 24, 24), new(12), 45, white));
        Draw(f => f.DrawVerticalGradient(8, 8, 48, 48, white, Color.Black));
        Draw(f => f.DrawHorizontalGradient(8, 8, 48, 48, Color.Black, white));
        Draw(f => f.DrawGradient(rect, Color.Black, white, Color.Black, white));
        Draw(f => f.DrawRectangleLines(8, 8, 48, 48, white));
        Draw(f => f.DrawRectangleLines(rect, 2, white));
        Draw(f => f.DrawRoundedRectangle(rect, 0.4f, 8, white));
        Draw(f => f.DrawRoundedRectangleLines(rect, 0.4f, 8, white));
        Draw(f => f.DrawRoundedRectangleLines(rect, 0.4f, 8, 3, white));
        Draw(f => f.DrawTriangle(a, b, c, white));
        Draw(f => f.DrawTriangleLines(a, b, c, white));
        Draw(f => f.DrawTriangleFan([center, a, b, d, c, a], white));
        Draw(f => f.DrawTriangleStrip([a, b, c, d], white));
        Draw(f => f.DrawPolygon(center, 5, 18, 20, white));
        Draw(f => f.DrawPolygonLines(center, 5, 18, 20, white));
        Draw(f => f.DrawPolygonLines(center, 5, 18, 20, 2, white));
        Draw(f => f.DrawSplineLinear([a, b, c, d], 2, white));
        Draw(f => f.DrawSplineCatmullRom([a, b, c, d], 2, white));
        Draw(f => f.DrawSplineBezierQuadratic([a, b, c], 2, white));
        Draw(f => f.DrawSplineBezierCubic([a, b, c, d], 2, white));
        Draw(f => f.DrawSegmentLinear(a, d, 2, white));
        Draw(f => f.DrawSegmentBasis(a, b, c, d, 2, white));
        Draw(f => f.DrawSegmentCatmullRom(a, b, c, d, 2, white));
        Draw(f => f.DrawSegmentBezierQuadratic(a, b, c, 2, white));
        Draw(f => f.DrawSegmentBezierCubic(a, b, c, d, 2, white));

        void Scene(Action<Frame> draw, [CallerArgumentExpression(nameof(draw))] string? operation = null)
        {
            using var scene = window.CreateRenderTarget(64, 64);
            using (var frame = window.BeginFrame(Color.Black))
            {
                using (frame.BeginTarget(scene))
                {
                    frame.Clear(Color.Black);
                    using (frame.Begin3D(camera))
                    {
                        draw(frame);
                    }
                }
            }

            CheckPixels(scene, operation);
        }
        var left = -Vector3.UnitX;
        var right = Vector3.UnitX;
        var front = Vector3.UnitZ;
        var back = -Vector3.UnitZ;
        var origin = Vector3.Zero;
        Scene(f => f.DrawLine3D(left, right, white));
        Scene(f => f.DrawPoint3D(origin, white));
        Scene(f => f.DrawCircle3D(origin, 1, Vector3.UnitX, 90, white));
        Scene(f => f.DrawTriangle3D(left, front, right, white));
        Scene(f => f.DrawTriangleStrip3D([left, front, back, right], white));
        Scene(f => f.DrawCube(origin, 1, 1, 1, white));
        Scene(f => f.DrawCubeWires(origin, 1, 1, 1, white));
        Scene(f => f.DrawCubeWires(origin, Vector3.One, white));
        Scene(f => f.DrawSphere(origin, 1, white));
        Scene(f => f.DrawSphere(origin, 1, 12, 12, white));
        Scene(f => f.DrawSphereWires(origin, 1, 12, 12, white));
        Scene(f => f.DrawCylinder(origin, 0.5f, 1, 1, 12, white));
        Scene(f => f.DrawCylinder(left, right, 0.5f, 1, 12, white));
        Scene(f => f.DrawCylinderWires(origin, 0.5f, 1, 1, 12, white));
        Scene(f => f.DrawCylinderWires(left, right, 0.5f, 1, 12, white));
        Scene(f => f.DrawCapsule(left, right, 0.5f, 10, 6, white));
        Scene(f => f.DrawCapsuleWires(left, right, 0.5f, 10, 6, white));
        Scene(f => f.DrawPlane(origin, Vector2.One, white));
        Scene(f => f.DrawRay(new Ray(origin, right), white));
        Console.WriteLine("2D and 3D primitive readbacks and mesh ray queries passed.");
    }

    private static void CheckPixels(RenderTarget target, string? operation)
    {
        using var image = target.Texture.Read();
        Span<Color> pixels = stackalloc Color[64 * 64];
        image.CopyColorsTo(pixels);
        if (!pixels.ContainsAnyExcept(Color.Black))
        {
            throw new InvalidOperationException($"No visible pixels for {operation}");
        }
    }

    private static void Check(bool ok, [CallerArgumentExpression(nameof(ok))] string? condition = null)
    {
        if (!ok)
        {
            throw new InvalidOperationException($"Drawing check failed: {condition}");
        }
    }
}
