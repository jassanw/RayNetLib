#!/usr/bin/env dotnet
#:property PublishAot=false
#:property AllowUnsafeBlocks=true
#:include ../src/*.cs
#:include ../tests/BulkChecks.cs
#:package RayNetLib.Native@6.0.0-* IncludeAssets=native

using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using RayNetLib;
using N = RayNetLib.Interop;

BulkChecks.Run();
Console.WriteLine($"runtime,{RuntimeInformation.RuntimeIdentifier},{Environment.Version},vector128,{Vector128.IsHardwareAccelerated}");
var random = new Random(27);
foreach (int count in new[] { 256, 512 })
{
    var pcm = new short[count];
    random.NextBytes(MemoryMarshal.AsBytes(pcm.AsSpan()));
    var samples = new float[count];
    var decoded = new float[count];
    for (int i = 0; i < count; i++)
    {
        decoded[i] = pcm[i] / 32768f;
    }

    Measure($"pcm{count}", count, 8193, samples, decoded,
        () => Decode(pcm, samples),
        () => AudioSamples.ConvertPcm16(pcm, samples));

    var inverted = Array.ConvertAll(decoded, value => -value);
    Measure($"gain{count}", count, 8193, samples, inverted,
        () => Invert(samples),
        () => AudioSamples.ApplyGain(samples, -1f),
        () => decoded.CopyTo(samples, 0));
}

var points = new Vector2[4097];
for (int i = 0; i < points.Length; i++)
{
    points[i] = new(random.NextSingle(), random.NextSingle());
}

var transformed = new Vector2[points.Length];
var matrix = new Matrix3x2(1.5f, -0.75f, 3.14f, -2.2f, 10, 25);
Measure("points", points.Length, 1025, transformed, Array.ConvertAll(points, p => Vector2.Transform(p, matrix)),
    () => Points(points, matrix, transformed),
    () => Transform2D.Points(points, matrix, transformed));
Measure("directions", points.Length, 1025, transformed, Array.ConvertAll(points, p => Vector2.TransformNormal(p, matrix)),
    () => Directions(points, matrix, transformed),
    () => Transform2D.Directions(points, matrix, transformed));

Rect bounds = new(1, 1, 2, 2);
points[^1] = new(1, 1);
int[] hit = [0];
Measure("search", points.Length, 513, hit, [points.Length - 1], FirstHit,
    () => hit[0] = Collision.IndexOfContainedPoint(bounds, points));

void FirstHit()
{
    hit[0] = -1;
    for (int i = 0; i < points.Length; i++)
    {
        if (Collision.ContainsPoint(bounds, points[i])) { hit[0] = i; break; }
    }
}

foreach (int count in new[] { 32, 1024 })
{
    var transforms = new Matrix4x4[count];
    random.NextBytes(MemoryMarshal.AsBytes(transforms.AsSpan()));
    var result = new N.Matrix[count];
    Measure($"matrices{count}", count, 524288 / count, result, Array.ConvertAll(transforms, NativeConvert.Matrix),
        () => Matrices(transforms, result),
        () => Frame.ConvertInstances(transforms, result));
}

static void Decode(ReadOnlySpan<short> input, Span<float> output)
{
    for (int i = 0; i < input.Length; i++)
    {
        output[i] = input[i] * (1f / 32768);
    }
}

static void Invert(Span<float> samples)
{
    for (int i = 0; i < samples.Length; i++)
    {
        samples[i] *= -1f;
    }
}

static void Points(ReadOnlySpan<Vector2> input, Matrix3x2 matrix, Span<Vector2> output)
{
    for (int i = 0; i < input.Length; i++)
    {
        output[i] = Vector2.Transform(input[i], matrix);
    }
}

static void Directions(ReadOnlySpan<Vector2> input, Matrix3x2 matrix, Span<Vector2> output)
{
    for (int i = 0; i < input.Length; i++)
    {
        output[i] = Vector2.TransformNormal(input[i], matrix);
    }
}

static void Matrices(ReadOnlySpan<Matrix4x4> input, Span<N.Matrix> output)
{
    for (int i = 0; i < input.Length; i++)
    {
        output[i] = NativeConvert.Matrix(input[i]);
    }
}

static void Measure<T>(string name, int count, int iterations, T[] output, T[] expected,
    Action baseline, Action batch, Action? reset = null) where T : unmanaged
{
    for (int i = 0; i < 64; i++) { baseline(); batch(); }
    for (int round = 0; round < 6; round++)
    {
        Run(round, round % 2 == 0);
        Run(round, round % 2 != 0);
    }

    void Run(int round, bool original)
    {
        var operation = original ? baseline : batch;
        if (reset != null)
        {
            reset();
        }
        else
        {
            output.AsSpan().Clear();
        }

        long startBytes = GC.GetAllocatedBytesForCurrentThread();
        long start = Stopwatch.GetTimestamp();
        for (int i = 0; i < iterations; i++)
        {
            operation();
        }

        long end = Stopwatch.GetTimestamp();
        long bytes = GC.GetAllocatedBytesForCurrentThread() - startBytes;
        if (bytes != 0 || end <= start ||
            !MemoryMarshal.AsBytes(output.AsSpan()).SequenceEqual(MemoryMarshal.AsBytes(expected.AsSpan())))
        {
            throw new InvalidDataException($"{name} baseline={original}, round {round}, {bytes} bytes or incorrect output.");
        }

        double ns = (end - start) * 1e9 / Stopwatch.Frequency / iterations;
        string variant = original ? "baseline" : "batch";
        Console.WriteLine(FormattableString.Invariant($"bulk,{name},{variant},{round},{count},{iterations},{bytes},{ns:F3}"));
    }
}
