#!/usr/bin/env dotnet
#:property PublishAot=false
#:ref ../RayNetLib.cs
#:include ../tests/BatchChecks.cs

using System.Diagnostics;
using System.Numerics;
using RayNetLib;

using var window = new Window(320, 180, "RayNetLib batches", WindowFlags.Hidden);
window.SetTargetFps(0);
BatchChecks.Windowed(window);
if (args is ["--check"])
{
    return;
}

using var source = Image.Checkerboard(16, 8, 4, 4, Color.White, new Color(20, 160, 240));
using var atlas = window.Upload(source);
using var target = window.CreateRenderTarget(320, 180);
var sprites = new Sprite[10_000];
var rects = new Rect[sprites.Length];
var positions = new Vector2[sprites.Length];
var ink = new Color(210, 160, 90);
for (int i = 0; i < sprites.Length; i++)
{
    int x = (i % 150) * 2, y = (i / 150) * 2;
    positions[i] = new(x, y);
    rects[i] = new(x, y, 2, 2);
    sprites[i] = new(new Rect((i & 1) * 8, 0, 8, 8), rects[i], ink);
}

Console.WriteLine("workload,round,variant,draw_calls,submission_us,through_readback_us,managed_bytes");
Measure("atlas", sprites.Length, f =>
{
    foreach (ref readonly var s in sprites.AsSpan())
    {
        f.DrawTexture(atlas, s.Source, s.Destination, s.Origin, s.Rotation, s.Tint);
    }
}, f => f.DrawSprites(atlas, sprites));
Measure("rectangles", rects.Length, f =>
{
    foreach (var r in rects)
    {
        f.DrawRectangle(r, ink);
    }
}, f => f.DrawRectangles(rects, ink));
Measure("pixels", positions.Length, f =>
{
    foreach (var p in positions)
    {
        f.DrawPixel(p, ink);
    }
}, f => f.DrawPixels(positions, ink));

const int labels = 256;
const string label = "Café 0042";
var prepared = new PreparedText(label);
Measure("prepared", labels, f =>
{
    for (int i = 0; i < labels; i++)
    {
        f.DrawText(label, i % 224, i % 158, 10, ink);
    }
}, f =>
{
    for (int i = 0; i < labels; i++)
    {
        f.DrawPreparedText(prepared, i % 224, i % 158, 10, ink);
    }
});
Measure("formatted", labels, f =>
{
    for (int i = 0; i < labels; i++)
    {
        f.DrawText($"Café {i:D4}", i % 224, i % 158, 10, ink);
    }
}, f =>
{
    Span<byte> buffer = stackalloc byte[32];
    for (int i = 0; i < labels; i++)
    {
        if (!f.TryDrawText(i % 224, i % 158, 10, ink, buffer, $"Café {i:D4}"))
        {
            throw new InvalidDataException();
        }
    }
});

void Measure(string name, int count, Action<Frame> individual, Action<Frame> batch)
{
    var expected = new Color[320 * 180];
    var observed = new Color[expected.Length];
    for (int round = -3; round <= 6; round++)
    {
        for (int step = 0; step < 2; step++)
        {
            bool old = ((round + step) & 1) != 0;
            var draw = old ? individual : batch;
            long ticks, bytes;
            long frameStart = Stopwatch.GetTimestamp();
            using (var frame = window.BeginFrame(Color.Black))
            {
                using (frame.BeginTarget(target))
                {
                    frame.Clear(Color.Black);
                    long before = GC.GetAllocatedBytesForCurrentThread();
                    long start = Stopwatch.GetTimestamp();
                    draw(frame);
                    ticks = Stopwatch.GetTimestamp() - start;
                    bytes = GC.GetAllocatedBytesForCurrentThread() - before;
                }
            }

            using var image = target.Texture.Read();
            long frameTicks = Stopwatch.GetTimestamp() - frameStart;
            image.CopyColorsTo(observed);
            if (round == -3 && step == 0)
            {
                if (observed.AsSpan().IndexOfAnyExcept(Color.Black) < 0)
                {
                    throw new InvalidDataException($"{name} produced no pixels.");
                }

                observed.CopyTo(expected, 0);
            }
            else if (!observed.AsSpan().SequenceEqual(expected))
            {
                throw new InvalidDataException($"{name} output changed.");
            }

            if (round <= 0)
            {
                continue;
            }

            if (ticks <= 0 || (!old && bytes != 0))
            {
                throw new InvalidDataException($"{name} timing or allocation failure, {bytes} bytes.");
            }

            double throughReadback = frameTicks * 1e6 / Stopwatch.Frequency;
            double us = ticks * 1e6 / Stopwatch.Frequency;
            string variant = old ? "individual" : "batch";
            Console.WriteLine(FormattableString.Invariant($"{name},{round},{variant},{count},{us:F2},{throughReadback:F2},{bytes}"));
        }
    }
}
