#!/usr/bin/env dotnet
#:property PublishAot=false
#:property AllowUnsafeBlocks=true
#:include ../src/*.cs

using System.Diagnostics;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using RayNetLib;

// CompareInterop.ps1 builds these sources twice, with no NuGet native asset selection.
int trial = int.Parse(args[1]);
nint library = NativeLibrary.Load(Path.GetFullPath(args[0]));
NativeLibrary.SetDllImportResolver(typeof(Interop).Assembly,
    (name, _, _) => name == "raylib" ? library : 0);

const int count = 1 << 23;
const long expectedColor = (0x01020300L * count) + (255L * count / 2);
Measure(Interop.Polygon, count / 2);
if ((trial & 1) == 0)
{
    Measure(Interop.Regular, expectedColor);
    Measure(Interop.Suppressed, expectedColor);
}
else
{
    Measure(Interop.Suppressed, expectedColor);
    Measure(Interop.Regular, expectedColor);
}

void Measure(Func<int, long> operation, long expected)
{
    if (operation(count / 8) != expected / 8)
    {
        throw new Exception("Warmup checksum mismatch.");
    }

    _ = Stopwatch.GetTimestamp();
    long before = GC.GetAllocatedBytesForCurrentThread();
    long start = Stopwatch.GetTimestamp();
    long checksum = operation(count);
    long elapsed = Stopwatch.GetTimestamp() - start;
    long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
    if (checksum != expected)
    {
        throw new Exception("Timed checksum mismatch.");
    }

    double ns = elapsed * 1e9 / Stopwatch.Frequency / count;
    Console.WriteLine(FormattableString.Invariant(
        $"{trial},{Environment.Version},{operation.Method.Name},{count},{checksum},{bytes},{ns:F4}"));
}

internal static partial class Interop
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static long Polygon(int iterations)
    {
        ReadOnlySpan<Vector2> polygon = stackalloc Vector2[] { new(0, 0), new(8, 0), new(8, 8), new(0, 8) };
        int hits = 0;
        for (int i = 0; i < iterations; i++)
        {
            if (Collision.ContainsPoint(polygon, new((i & 1) == 0 ? 4 : 12, 4)))
            {
                hits++;
            }
        }

        return hits;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static long Regular(int iterations)
    {
        long sum = 0;
        for (int i = 0; i < iterations; i++)
        {
            sum += ColorToInt(new(1, 2, 3, (byte)i));
        }

        return sum;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static long Suppressed(int iterations)
    {
        long sum = 0;
        for (int i = 0; i < iterations; i++)
        {
            sum += ColorToIntSuppressed(new(1, 2, 3, (byte)i));
        }

        return sum;
    }

    [LibraryImport("raylib", EntryPoint = "ColorToInt")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    private static partial int ColorToInt(Color color);

    // Only for the audited raylib 6.0 leaf in rtextures.c. Four shifts/ORs, no locks or callbacks.
    [LibraryImport("raylib", EntryPoint = "ColorToInt")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    [SuppressGCTransition]
    private static partial int ColorToIntSuppressed(Color color);
}
