#!/usr/bin/env dotnet
#:property PublishAot=false
#:ref ../RayNetLib.cs

using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using RayNetLib;

const int size = 1024;
var points = new Vector2[size];
var endpoints = new Vector2[size];
var random = new Random(123);
for (int i = 0; i < size; i++)
{
    points[i] = new(random.Next(-640, 641), random.Next(-360, 361));
    endpoints[i] = new(random.Next(-640, 641), random.Next(-360, 361));
}
var camera = new Camera2D(new(320, 180), new(20, 75), 35, 1.25f);
var origin = new Vector2(-320, 0);
var end = new Vector2(320, 0);
Console.WriteLine($"runtime,{RuntimeInformation.RuntimeIdentifier},{Environment.Version}");
Measure("project", Project);
Measure("unproject", Unproject);
Measure("intersect", Intersect);
Measure("cross", Cross);
Measure("pick", Pick);

double Project()
{
    double sum = 0;
    foreach (var point in points)
    {
        var screen = camera.WorldToScreen(point);
        sum += screen.X + screen.Y;
    }
    return sum;
}

double Unproject()
{
    double sum = 0;
    foreach (var point in points)
    {
        var world = camera.ScreenToWorld(point);
        sum += world.X + world.Y;
    }
    return sum;
}

double Intersect()
{
    double sum = 0;
    for (int i = 0; i < size; i++)
    {
        if (Collision.TryIntersectSegments(origin, end, points[i], endpoints[i], out var point))
        {
            sum += point.X + point.Y + 1;
        }
    }

    return sum;
}

double Cross()
{
    double sum = 0;
    for (int i = 0; i < size; i++)
    {
        float x = points[i].X * 0.5f;
        if (Collision.TryIntersectSegments(origin, end, new(x, -1), new(x, 1), out var point))
        {
            sum += point.X + 1;
        }
    }
    return sum;
}

double Pick()
{
    double sum = 0;
    for (int i = 0; i < size; i++)
    {
        var cursor = camera.ScreenToWorld(points[i]);
        if (Collision.TryIntersectSegments(origin, cursor, points[i], endpoints[i], out var hit))
        {
            var screen = camera.WorldToScreen(hit);
            sum += screen.X + screen.Y;
        }
    }
    return sum;
}

static void Measure(string name, Func<double> run)
{
    const int passes = 2048;
    double expected = run();
    if (!double.IsFinite(expected) || expected == 0)
    {
        throw new InvalidDataException(name);
    }

    long warmup = Stopwatch.GetTimestamp();
    do
    {
        for (int i = 0; i < 64; i++)
        {
            run();
        }
    } while (Stopwatch.GetElapsedTime(warmup).TotalMilliseconds < 200);

    double sum = 0;
    long before = GC.GetAllocatedBytesForCurrentThread();
    long start = Stopwatch.GetTimestamp();
    for (int i = 0; i < passes; i++)
    {
        sum += run();
    }

    long stop = Stopwatch.GetTimestamp();
    long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
    double ns = Stopwatch.GetElapsedTime(start, stop).TotalNanoseconds / (size * passes);
    if (bytes != 0 || Math.Abs(sum / passes - expected) > 1e-8 * Math.Abs(expected))
    {
        throw new InvalidDataException($"{name}: {bytes} bytes, expected {expected}, got {sum / passes}.");
    }

    Console.WriteLine(FormattableString.Invariant($"{name},{size * passes},{sum:R},{bytes},{ns:F3}"));
}
