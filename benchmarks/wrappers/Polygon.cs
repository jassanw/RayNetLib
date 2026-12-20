using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

internal static class Polygon
{
    public static void Main()
    {
        Vector2[] points = [new(0, 0), new(8, 0), new(8, 8), new(0, 8)];
        const int size = 1_000_000;
        if (Count(points, 20_000) != 10_000) throw new Exception("Warmup mismatch.");
        using var process = Process.GetCurrentProcess();
        string native = process.Modules.Cast<ProcessModule>().Single(m =>
            Path.GetFileNameWithoutExtension(m.ModuleName).ToLowerInvariant() is "raylib" or "libraylib").FileName;
        string hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(native)));
        long before = GC.GetAllocatedBytesForCurrentThread();
        long start = Stopwatch.GetTimestamp();
        int hits = Count(points, size);
        long end = Stopwatch.GetTimestamp();
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        if (hits != size / 2 || bytes != 0) throw new Exception($"hits={hits}, bytes={bytes}");
        double ns = Stopwatch.GetElapsedTime(start, end).TotalNanoseconds / size;
        Console.WriteLine(FormattableString.Invariant($"polygon,{RuntimeInformation.RuntimeIdentifier},{Environment.Version},{hash},{hits},{bytes},{ns:F3}"));
    }

    static int Count(Vector2[] polygon, int size)
    {
        int count = 0;
        for (int i = 0; i < size; i++)
            if (Binding.Contains(polygon, new((i & 1) == 0 ? 4 : 12, 4))) count++;
        return count;
    }
}
