#!/usr/bin/env dotnet
#:property PublishAot=false
#:ref ../RayNetLib.cs

using System.Buffers.Binary;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using RayNetLib;

Console.WriteLine($"runtime,{RuntimeInformation.RuntimeIdentifier},{Environment.Version}");
const int passes = 2048, frames = 100;
var colors = new Color[4096];
var packed = new uint[colors.Length];
new Random(42).NextBytes(MemoryMarshal.AsBytes(colors.AsSpan()));
ulong packSum = 0, unpackSum = 0;
for (int i = 0; i < colors.Length; i++)
{
    var bytes = MemoryMarshal.AsBytes(colors.AsSpan(i, 1));
    packed[i] = BinaryPrimitives.ReadUInt32BigEndian(bytes);
    packSum += packed[i];
    unpackSum += MemoryMarshal.Read<uint>(bytes);
    if (colors[i].ToRgba() != packed[i] || Color.FromRgba(packed[i]) != colors[i])
    {
        throw new InvalidDataException($"RGBA conversion failed at sample {i}.");
    }
}

Measure("pack", passes, colors.Length, packSum, Pack);
Measure("unpack", passes, packed.Length, unpackSum, Unpack);

using var image = Image.GradientLinear(400, 240, 45, new Color(255, 0, 99, 17), new Color(8, 234, 0, 255));
var pixels = new Color[image.Width * image.Height];
var output = new uint[pixels.Length];
image.CopyColorsTo(pixels);
ulong imageSum = 0;
for (int i = 0; i < pixels.Length; i++)
{
    imageSum += ReferencePixel(i);
}

Measure("image", frames, 1, imageSum, CopyAndPack);
for (int i = 0; i < pixels.Length; i++)
{
    if (output[i] != ReferencePixel(i))
    {
        throw new InvalidDataException($"Image conversion failed at pixel {i}.");
    }
}

uint ReferencePixel(int i) =>
    BinaryPrimitives.ReadUInt32BigEndian(MemoryMarshal.AsBytes(pixels.AsSpan(i, 1)));

ulong Pack()
{
    ulong sum = 0;
    foreach (var color in colors)
    {
        sum += color.ToRgba();
    }

    return sum;
}

ulong Unpack()
{
    ulong sum = 0;
    foreach (var value in packed)
    {
        sum += Unsafe.BitCast<Color, uint>(Color.FromRgba(value));
    }

    return sum;
}

ulong CopyAndPack()
{
    image.CopyColorsTo(pixels);
    ulong sum = 0;
    for (int i = 0; i < pixels.Length; i++)
    {
        output[i] = pixels[i].ToRgba();
        sum += output[i];
    }
    return sum;
}

static void Measure(string name, int iterations, int perIteration, ulong expected, Func<ulong> run)
{
    for (int i = 0; i < 8; i++)
    {
        if (run() != expected)
        {
            throw new InvalidDataException($"{name} warmup failed.");
        }
    }

    ulong sum = 0;
    long before = GC.GetAllocatedBytesForCurrentThread();
    long start = Stopwatch.GetTimestamp();
    for (int i = 0; i < iterations; i++)
    {
        sum += run();
    }

    long end = Stopwatch.GetTimestamp();
    long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
    if (sum != expected * (ulong)iterations || bytes != 0 || end <= start)
    {
        throw new InvalidDataException($"{name} checksum {sum}, allocated {bytes} bytes, ticks {end - start}.");
    }

    int calls = iterations * perIteration;
    double ns = (end - start) * 1e9 / Stopwatch.Frequency / calls;
    Console.WriteLine(FormattableString.Invariant($"colors,{name},{calls},{sum},{bytes},{ns:F3}"));
}
