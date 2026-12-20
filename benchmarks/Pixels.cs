#!/usr/bin/env dotnet
#:property PublishAot=false
#:ref ../RayNetLib.cs

using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using RayNetLib;

Console.WriteLine($"runtime,{RuntimeInformation.RuntimeIdentifier},{Vector128.IsHardwareAccelerated}");
foreach (int count in new[] { 3, 17, 4099, 262147 })
{
    Measure(count, invert: true);
    Measure(count, invert: false);
}

static void Measure(int count, bool invert)
{
    string operation = invert ? "invert" : "replace";
    Color source = new(23, 79, 253);
    Color other = source with { A = 51 };
    Color target = new(192, 17, 103, 87);
    using var image = Image.Checkerboard(count, 1, 1, 1, source, other);
    if (image.Format != PixelFormat.R8G8B8A8)
    {
        throw new InvalidDataException("Expected RGBA8.");
    }

    int calls = Math.Min(500_000, 10_000_000 / count) | 1;
    Run(Math.Clamp(calls / 10, 4, 10_000) & ~1);
    long before = GC.GetAllocatedBytesForCurrentThread();
    long start = Stopwatch.GetTimestamp();
    Run(calls);
    long end = Stopwatch.GetTimestamp();
    long bytes = GC.GetAllocatedBytesForCurrentThread() - before;

    var pixels = new Color[count];
    image.CopyColorsTo(pixels);
    uint checksum = 0;
    for (int i = 0; i < count; i++)
    {
        Color original = (i & 1) == 0 ? source : other;
        Color expected = invert
            ? new((byte)(255 - original.R), (byte)(255 - original.G), (byte)(255 - original.B), original.A)
            : original == source ? target : other;
        if (pixels[i] != expected)
        {
            throw new InvalidDataException($"{operation} pixel {i} of {count}: expected {expected}, got {pixels[i]}.");
        }

        checksum = unchecked(checksum * 31 + pixels[i].ToRgba());
    }
    double ns = (end - start) * 1e9 / Stopwatch.Frequency / calls;
    Console.WriteLine(FormattableString.Invariant($"pixels,{operation},{count},{calls},{checksum},{bytes},{ns:F2}"));

    void Run(int iterations)
    {
        if (invert)
        {
            for (int i = 0; i < iterations; i++)
            {
                image.Invert();
            }

            return;
        }

        for (int i = 0; i < iterations / 2; i++)
        {
            image.ReplaceColor(source, target);
            image.ReplaceColor(target, source);
        }
        if ((iterations & 1) != 0)
        {
            image.ReplaceColor(source, target);
        }
    }
}
