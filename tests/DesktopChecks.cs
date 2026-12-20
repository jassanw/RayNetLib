using System.Numerics;
using System.Runtime.CompilerServices;
using RayNetLib;

public static class DesktopChecks
{
    public static void Headless()
    {
        var camera = new Camera2D(new(31, 27), new(11, -3), 17f, 2.5f);
        var point = new Vector2(-2, 5);
        var screen = camera.WorldToScreen(point);
        Check(Vector2.Distance(camera.ScreenToWorld(screen), point) < 0.0001f);
        Check(Vector2.Distance(Vector2.Transform(point, camera.Matrix), screen) < 0.0001f);
        Check(new Camera2D().WorldToScreen(point) == point);
        Throws<ArgumentOutOfRangeException>(() => default(Camera2D).ScreenToWorld(point));
        Check(Spline.Linear(Vector2.Zero, new(2, 6), 0.5f) == new Vector2(1, 3));
        Check(Spline.BezierQuadratic(Vector2.Zero, new(1, 2), new(2, 0), 0.5f) == new Vector2(1, 1));
        var rectangle = new Rect(-1, -1, 4, 4);
        Check(Collision.ContainsPoint(rectangle, new(2, 2)));
        Check(!Collision.ContainsPoint(rectangle, new(3, 2)));
        Check(Collision.Intersection(rectangle, new Rect(2, 1, 5, 6)) == new Rect(2, 1, 1, 2));
        Check(Collision.CirclesIntersect(Vector2.Zero, 2, Vector2.One, 1));

        var red = new Color(255, 0, 0);
        Check(red == Color.FromHsv(0, 1, 1));
        Check(red != new Color(255, 0, 0, 254));
        Check(red != new Color(254, 0, 0));
        Check(red != new Color(255, 1, 0));
        Check(red != new Color(255, 0, 1));
        Check(red.ToNormalized() == new Vector4(1, 0, 0, 1));
        Check(Color.FromNormalized(red.ToNormalized()) == red);
        Check(Color.Lerp(red, Color.Black, 1) == Color.Black);
        Check(Color.PixelDataSize(100, 7, PixelFormat.R8G8B8A8) == 2800);
        Span<byte> buffer = stackalloc byte[6];
        buffer.Fill(0x77);
        var rgba = new Color(1, 2, 3, 4);
        rgba.WritePixel(buffer[1..], PixelFormat.R8G8B8A8);
        Check(buffer.SequenceEqual((ReadOnlySpan<byte>)[0x77, 1, 2, 3, 4, 0x77]));
        Check(Color.ReadPixel(buffer[1..], PixelFormat.R8G8B8A8) == rgba);
        Throws<ArgumentOutOfRangeException>(() => red.WritePixel(new byte[3], PixelFormat.R8G8B8A8));
        Throws<ArgumentOutOfRangeException>(() => Color.ReadPixel([], PixelFormat.R32G32B32A32));
        Throws<ArgumentOutOfRangeException>(() => Color.ReadPixel([], PixelFormat.Dxt1Rgb));
        Throws<OverflowException>(() => Color.PixelDataSize(int.MaxValue, 2, PixelFormat.R8G8B8A8));

        var camera3D = new Camera3D(new(0, 0, 5), Vector3.Zero, Vector3.UnitY);
        var center = camera3D.WorldToScreen(Vector3.Zero, 320, 180);
        Check(Vector2.Distance(center, new(160, 90)) < 0.001f);
        var ray = camera3D.ScreenToRay(center, 320, 180);
        var hit = ray.IntersectSphere(Vector3.Zero, 1);
        Check(hit.Hit && Math.Abs(hit.Distance - 4) < 0.001f && Vector3.Distance(hit.Point, Vector3.UnitZ) < 0.001f);
        Check(!ray.IntersectSphere(new(4, 0, 0), 1).Hit);
        var box = new BoundingBox(-Vector3.One, Vector3.One);
        Check(ray.Intersect(box).Hit);
        Check(Collision.Intersects(box, Vector3.Zero, 1));
        Check(!Collision.SpheresIntersect(Vector3.Zero, 1, Vector3.One * 5, 1));
        Throws<ArgumentOutOfRangeException>(() => default(Ray).Intersect(box));
        Throws<ArgumentOutOfRangeException>(() => camera3D.ScreenToRay(Vector2.Zero, 0, 0));
        Console.WriteLine("Desktop geometry, pixel and camera checks passed.");
    }

    public static void Windowed(Window window)
    {
        Check(window.Width > 0 && window.Height > 0 && window.RenderWidth > 0 && window.RenderHeight > 0);
        window.SetTitle("RayNetLib • 新");
        Throws<ArgumentException>(() => window.SetTitle("bad\0name"));
        Check(window.MonitorCount > 0);
        var monitor = window.GetMonitor(window.CurrentMonitor);
        Check(monitor.Width > 0 && monitor.Height > 0);
        Throws<ArgumentOutOfRangeException>(() => window.GetMonitor(-1));
        Throws<ArgumentOutOfRangeException>(() => window.IsKeyDown((Key)(-1)));
        Throws<ArgumentOutOfRangeException>(() => window.IsMouseButtonDown((MouseButton)999));
        Throws<ArgumentOutOfRangeException>(() => window.GetGamepadName(-1));
        Throws<ArgumentOutOfRangeException>(() => window.GetTouch(-1));
        Throws<InvalidOperationException>(window.SwapScreenBuffer);
        Throws<InvalidOperationException>(window.PollInputEvents);
        int width = window.Width, height = window.Height;
        Resize(window, width + 32, height + 16);
        Resize(window, width, height);

        var camera = new Camera3D(new(0, 0, 5), Vector3.Zero, Vector3.UnitY);
        var screen = window.WorldToScreen(Vector3.Zero, camera);
        Check(window.ScreenToRay(screen, camera).IntersectSphere(Vector3.Zero, 1).Hit);
        var device = new StereoDevice(2160, 1200, 0.133793f, 0.0669f, 0.041f, 0.07f, 0.07f,
            new(1, 0.22f, 0.24f, 0), new(0.996f, -0.004f, 1.014f, 0));
        using var stereo = new StereoConfig(window, device);
        Check(stereo.LeftProjection != stereo.RightProjection);
        Check(stereo.LeftViewOffset != stereo.RightViewOffset);
        using (var frame = window.BeginFrame(Color.Black))
        {
            using var mode = frame.BeginStereo(stereo);
            Throws<InvalidOperationException>(stereo.Dispose);
            using var scene = frame.Begin3D(camera);
            frame.DrawCube(Vector3.Zero, Vector3.One, Color.White);
        }
        stereo.Dispose();
        Throws<ObjectDisposedException>(() => _ = stereo.LeftProjection);

        using (var frame = window.BeginFrame(Color.Black))
        {
            try
            {
                frame.DrawLineDashed(Vector2.Zero, new(40_000_000, 0), 1, 0, Color.White);
                throw new Exception("A non-progressing dashed line was accepted.");
            }
            catch (ArgumentOutOfRangeException) { }
            var outer = frame.Begin2D(new Camera2D());
            var inner = frame.BeginScissor(0, 0, 90, 90);
            try
            {
                outer.Dispose();
                throw new Exception("Accepted out-of-order disposal.");
            }
            catch (InvalidOperationException) { }
            inner.Dispose();
            var clip = frame.BeginScissor(0, 0, 30, 30);
            inner.Dispose();
            frame.DrawSplineBasis([new(0, 0), new(6, 10), new(20, 30), new(27, 5)], 2, Color.White);
            frame.DrawTriangleStrip([], Color.White);
            clip.Dispose();
            outer.Dispose();
            try
            {
                using var scene = frame.Begin3D(camera);
                frame.DrawGrid(10, 1);
                throw new OperationCanceledException();
            }
            catch (OperationCanceledException) { }
            try
            {
                frame.DrawGrid(10, 1);
                throw new Exception("A 3D drawing call escaped its scope.");
            }
            catch (InvalidOperationException) { }
            frame.DrawRectangle(new Rect(0, 0, 10, 10), Color.White);
        }
        _ = Poll(window);
        long before = GC.GetAllocatedBytesForCurrentThread();
        var sum = Poll(window);
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Check(allocated == 0 && double.IsFinite(sum));
        Console.WriteLine("Window, input, clipping, stereo and 3D checks passed. Input polling allocated 0 managed bytes.");
    }

    private static double Poll(Window window)
    {
        double result = 0;
        for (int i = 0; i < 10_000; i++)
        {
            if (window.IsKeyDown(Key.A))
            {
                result++;
            }

            if (window.IsMouseButtonPressed(MouseButton.Left))
            {
                result++;
            }

            result += window.MousePosition.X + window.FrameTime;
        }
        return result;
    }

    private static void Resize(Window window, int width, int height)
    {
        window.SetSize(width, height);
        for (int i = 0; i < 20 && (window.Width != width || window.Height != height); i++)
        {
            using var frame = window.BeginFrame(Color.Black);
        }
        Check(window.Width == width && window.Height == height);
    }

    private static void Check(bool condition, [CallerArgumentExpression(nameof(condition))] string? expression = null)
    {
        if (!condition)
        {
            throw new InvalidOperationException($"Desktop check failed: {expression}");
        }
    }

    private static void Throws<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidOperationException($"Expected {typeof(T).Name}.");
    }
}
