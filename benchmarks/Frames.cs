#!/usr/bin/env dotnet
#:property PublishAot=false
#:ref ../RayNetLib.cs

using System.Diagnostics;
using RayNetLib;

// Use only the Phase 1 API so both packages can run the same probe binary.
using var window = new Window(320, 180, "RayNetLib frame timing");
window.SetTargetFps(0);
int frames = args is ["--long"] ? 1500 : 300;
var ticks = new long[frames];
for (int i = 0; i < 100; i++)
{
    Render(window);
}

_ = Stopwatch.GetTimestamp();
long before = GC.GetAllocatedBytesForCurrentThread();
for (int i = 0; i < frames; i++)
{
    long start = Stopwatch.GetTimestamp();
    Render(window);
    ticks[i] = Stopwatch.GetTimestamp() - start;
}
long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
Array.Sort(ticks);
Console.WriteLine("frames,p50_us,p95_us,p99_us,managed_bytes");
Console.WriteLine(FormattableString.Invariant($"{frames},{Percentile(50):F2},{Percentile(95):F2},{Percentile(99):F2},{bytes}"));
return bytes == 0 ? 0 : 1;

double Percentile(int p) => ticks[(frames * p / 100) - 1] * 1_000_000d / Stopwatch.Frequency;

static void Render(Window window)
{
    using var frame = window.BeginFrame(new Color(23, 29, 44));
    frame.DrawCircle(new(32, 40), 10, Color.White);
    frame.DrawLineStrip([new(20, 90), new(160, 65), new(300, 90)], Color.White);
    frame.DrawText("RayNetLib • UTF-8", 48, 32, 20, Color.White);
}
