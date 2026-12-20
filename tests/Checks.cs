#!/usr/bin/env dotnet
#:property PublishAot=false
#:property AllowUnsafeBlocks=true
#:include ColorChecks.cs
#:include GeometryChecks.cs
#:include BatchChecks.cs
#:include BulkChecks.cs
#:package RayNetLib@1.1.0
#:include MediaChecks.cs
#:include CallbackChecks.cs
#:include AnimationChecks.cs
#:include GraphicsChecks.cs
#:include ModelChecks.cs
#:include DesktopChecks.cs
#:include EventChecks.cs
#:include InputChecks.cs
#:include DrawingChecks.cs
#:include PixelChecks.cs
#:include Utf8Checks.cs

using System.Numerics;
using System.Runtime.CompilerServices;
using RayNetLib;

[assembly: DisableRuntimeMarshalling]

int ridIndex = Array.IndexOf(args, "--rid");
if (ridIndex >= 0)
{
    var actual = System.Runtime.InteropServices.RuntimeInformation.RuntimeIdentifier;
    Check(actual == args[ridIndex + 1]);
    Console.WriteLine($"Package consumer runtime {actual}.");
}

GeometryChecks.CompareNative();
BulkChecks.Run();
if (args.Contains("--scalar-pixels"))
{
    Check(!System.Runtime.Intrinsics.Vector128.IsHardwareAccelerated);
    PixelChecks.Headless();
    Console.WriteLine("Scalar pixel checks passed with hardware intrinsics disabled.");
    return;
}

ColorChecks.CompareNative();
var color = new Color(0xf1, 0x32, 0x54, 0x76);
Check(color.ToRgba() == 0xf1325476u);
Check(Color.FromRgba(0xf1325476u) == color);
Check(new Color(1, 2, 3).A == 255);
Throws<ArgumentException>(() => new Window(320, 180, "title\0suffix"));
Throws<InvalidOperationException>(() => default(Frame).Clear(Color.Black));
Throws<InvalidOperationException>(() => default(Frame).DrawCircle(Vector2.Zero, 1, Color.White));

ReadOnlySpan<Vector2> square = stackalloc Vector2[] { new(0, 0), new(8, 0), new(8, 8), new(0, 8) };
Check(Collision.ContainsPoint(square, new(1, 7)));
Check(!Collision.ContainsPoint(square[..3], new(1, 7)));
Check(!Collision.ContainsPoint(square[..2], new(1, 1)));
Check(!Collision.ContainsPoint([], default));
Check(Collision.TryIntersectSegments(new(-2, 3), new(4, 3), new(1, 0), new(1, 5), out var point));
Check(point == new Vector2(1, 3));
Check(!Collision.TryIntersectSegments(new(0, 0), new(1, 0), new(0, 1), new(1, 1), out _));
Check(!Collision.TryIntersectSegments(new(0, 0), new(1, 0), new(1, 0), new(2, 0), out _));

Check(CountHits(square) == 50_000);
for (int batch = 0; batch < 5; batch++)
{
    long before = GC.GetAllocatedBytesForCurrentThread();
    int hits = CountHits(square);
    long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
    Console.WriteLine($"100,000 polygon queries, {hits:N0} hits, {bytes} managed bytes");
    Check(hits == 50_000);
    Check(bytes == 0);
}

DesktopChecks.Headless();
DrawingChecks.Headless();
PixelChecks.Headless();
GraphicsChecks.Headless();
Utf8Checks.Headless();
MediaChecks.Headless();
CallbackChecks.Headless();
if (args.Contains("--audio"))
{
    MediaChecks.Audio();
}

if (args.Contains("--window"))
{
    CheckWindow();
}

Console.WriteLine("RayNetLib package checks passed.");

static int CountHits(ReadOnlySpan<Vector2> polygon)
{
    int hits = 0;
    for (int i = 0; i < 100_000; i++)
    {
        if (Collision.ContainsPoint(polygon, new Vector2(i % 2 == 0 ? 4 : 12, 4)))
        {
            hits++;
        }
    }

    return hits;
}

static void CheckWindow()
{
    using var window = new Window(320, 180, "RayNetLib • UTF-8");
    window.SetTargetFps(120);
    Check(!window.ShouldClose);
    _ = window.MousePosition;
    Throws<InvalidOperationException>(() => new Window(320, 180, "Second"));
    Task.Run(() => Throws<InvalidOperationException>(() => _ = window.ShouldClose)).GetAwaiter().GetResult();

    Throws<ArgumentException>(() =>
    {
        using var frame = window.BeginFrame(Color.Black);
        frame.DrawText("hidden\0suffix", 0, 0, 12, Color.White);
    });

    var first = window.BeginFrame(Color.Black);
    Throws<InvalidOperationException>(() => window.BeginFrame(Color.Black));
    first.DrawText(new string('é', 600), 0, 0, 12, Color.White);
    first.Dispose();

    using (var next = window.BeginFrame(Color.Black))
    {
        first.Dispose();
        try
        {
            first.DrawCircle(Vector2.Zero, 1, Color.White);
            throw new Exception("A stale frame allowed drawing.");
        }
        catch (InvalidOperationException) { }
        next.DrawCircle(new(20, 20), 8, Color.White);
    }

    Draw(window);
    for (int batch = 0; batch < 5; batch++)
    {
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 10; i++)
        {
            Draw(window);
        }

        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Console.WriteLine($"10 frames, {bytes} managed bytes");
        Check(bytes == 0);
    }

    DesktopChecks.Windowed(window);
    DrawingChecks.Windowed(window);
    BatchChecks.Windowed(window);
    PixelChecks.Windowed(window);
    EventChecks.Windowed(window);
    InputChecks.Windowed(window);
    GraphicsChecks.Windowed(window);
    Utf8Checks.Windowed(window);
    ModelChecks.Windowed(window);
    MediaChecks.Windowed(window);
    AnimationChecks.Windowed(window);
    using var image = Image.Solid(2, 2, Color.White);
    var textures = new Texture[256];
    for (int i = 0; i < textures.Length; i++)
    {
        textures[i] = window.Upload(image);
    }

    for (int i = 1; i < textures.Length; i += 2)
    {
        textures[i].Dispose();
    }

    window.Dispose();
    foreach (var texture in textures)
    {
        texture.Dispose();
        Throws<ObjectDisposedException>(() => _ = texture.Width);
    }
    Throws<ObjectDisposedException>(() => _ = window.ShouldClose);
    using var reopened = new Window(320, 180, "Reopened");
    Draw(reopened);
}

static void Draw(Window window)
{
    using var frame = window.BeginFrame(new Color(23, 29, 44));
    frame.DrawCircle(new(32, 40), 10, Color.White);
    frame.DrawLineStrip([new(20, 90), new(160, 65), new(300, 90)], Color.White);
    frame.DrawText("RayNetLib • UTF-8", 48, 32, 20, Color.White);
}

static void Check(bool passed, [CallerArgumentExpression(nameof(passed))] string? expression = null)
{
    if (!passed)
    {
        throw new InvalidOperationException($"Failed check: {expression}");
    }
}

static void Throws<T>(Action action) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException($"Expected {typeof(T).Name}.");
}
