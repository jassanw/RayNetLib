#!/usr/bin/env dotnet
#:property PublishAot=false
#:property TieredCompilation=false
#:ref ../RayNetLib.cs
#:include Rendering.cs

using System.Diagnostics;
using RayNetLib;

Rendering.EnvironmentInfo();
using var window = new Window(320, 180, "RayNetLib frame timing");
window.SetTargetFps(0);
var background = new Color(23, 29, 44);
using (var target = window.CreateRenderTarget(320, 180))
{
    using (var frame = window.BeginFrame(background))
    {
        using var scope = frame.BeginTarget(target);
        frame.Clear(background);
        Draw(frame);
    }

    using var image = target.Texture.Read();
    var pixels = new Color[320 * 180];
    image.CopyColorsTo(pixels);
    if (pixels.AsSpan().IndexOfAnyExcept(background) < 0)
    {
        throw new InvalidDataException("Frame produced no pixels.");
    }

    Rendering.Output("frames", pixels);
}

int frames = args is ["--long"] ? 1500 : 300;
var ticks = new long[frames];
for (int i = 0; i < 100; i++)
{
    Render();
}

_ = Stopwatch.GetTimestamp();
long before = GC.GetAllocatedBytesForCurrentThread();
for (int i = 0; i < frames; i++)
{
    long start = Stopwatch.GetTimestamp();
    Render();
    ticks[i] = Stopwatch.GetTimestamp() - start;
}
long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
Array.Sort(ticks);
Console.WriteLine("frames,p50_us,p95_us,p99_us,managed_bytes");
Console.WriteLine(FormattableString.Invariant($"{frames},{Percentile(50):F2},{Percentile(95):F2},{Percentile(99):F2},{bytes}"));
return bytes == 0 ? 0 : 1;

double Percentile(int p) => ticks[(frames * p / 100) - 1] * 1_000_000d / Stopwatch.Frequency;

void Render()
{
    using var frame = window.BeginFrame(background);
    Draw(frame);
}

static void Draw(Frame frame)
{
    frame.DrawCircle(new(32, 40), 10, Color.White);
    frame.DrawLineStrip([new(20, 90), new(160, 65), new(300, 90)], Color.White);
    frame.DrawText("RayNetLib • UTF-8", 48, 32, 20, Color.White);
}
