using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using RayNetLib;

internal static class Rendering
{
    internal const int Rounds = 24;

    internal static void EnvironmentInfo() =>
        Console.WriteLine($"host,{RuntimeInformation.RuntimeIdentifier},{Environment.Version}");

    internal static void Output(string workload, ReadOnlySpan<Color> pixels)
    {
        var hash = SHA256.HashData(MemoryMarshal.AsBytes(pixels));
        Console.WriteLine($"output,{workload},{Convert.ToHexString(hash)}");
    }

    internal static void Sample(string workload, int round, string variant, int calls,
        long submission, long readback, long bytes, bool allowAllocation = false)
    {
        if (round <= 0)
        {
            return;
        }

        if (submission <= 0 || readback < submission || (!allowAllocation && bytes != 0))
        {
            throw new InvalidDataException($"{workload}/{variant} timing or allocation failure, {bytes} bytes.");
        }

        double us = submission * 1e6 / Stopwatch.Frequency;
        double through = readback * 1e6 / Stopwatch.Frequency;
        Console.WriteLine(FormattableString.Invariant($"render,{workload},{round},{variant},{calls},{us:F2},{through:F2},{bytes}"));
    }
}
