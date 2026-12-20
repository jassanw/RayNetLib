#!/usr/bin/env dotnet
#:property PublishAot=false
#:property TieredCompilation=false
#:property AllowUnsafeBlocks=true
#:ref ../RayNetLib.cs
#:include Rendering.cs

using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using RayNetLib;

Console.WriteLine($"runtime,{RuntimeInformation.RuntimeIdentifier},{Environment.Version},{Vector128.IsHardwareAccelerated}");
const int width = 401, height = 243;
var original = new Color[width * height];
new Random(51).NextBytes(MemoryMarshal.AsBytes(original.AsSpan()));
var scratch = new Color[original.Length];
if (args is ["--uploads-only"])
{
    Uploads();
    return;
}

using var image = Image.Solid(width, height, default);
void Reset() => image.EditRgba(p => original.CopyTo(p));
Reset();

Color Average(Span<Color> pixels)
{
    int sum = 0;
    foreach (var c in pixels[..^1])
    {
        sum += c.G;
    }

    return new Color(0, (byte)(sum / (pixels.Length - 1)), 0);
}

Color expectedLast = Average(original);
Action<Span<Color>> edit = pixels => pixels[^1] = Average(pixels);
Compare("average", "copy", "scoped", 101,
    () =>
    {
        image.CopyColorsTo(scratch);
        image.DrawPixel(width - 1, height - 1, Average(scratch));
    },
    () => image.EditRgba(edit),
    _ =>
    {
        image.CopyColorsTo(scratch);
        if (!scratch.AsSpan(..^1).SequenceEqual(original.AsSpan(..^1)) || scratch[^1] != expectedLast)
        {
            throw new InvalidDataException("Mean color mismatch.");
        }

        Reset();
    });

RunBulk();
if (args.Contains("--window"))
{
    Uploads();
}

unsafe void RunBulk()
{
    var baseline = Native.GenImageColor(width, height, default);
    try
    {
        if (baseline.Data == null || baseline.Format != (int)PixelFormat.R8G8B8A8)
        {
            throw new InvalidDataException("Missing native RGBA image.");
        }

        Color tint = new(177, 239, 141, 202);
        var exhaustive = new Span<Color>(baseline.Data, original.Length);
        for (int i = 0; i < exhaustive.Length; i++)
        {
            exhaustive[i] = new Color((byte)i, (byte)(255 - i), (byte)(i * 31), (byte)(i >> 8));
        }

        image.EditRgba(p => new ReadOnlySpan<Color>(baseline.Data, p.Length).CopyTo(p));
        Native.ImageAlphaPremultiply(ref baseline);
        image.AlphaPremultiply();
        image.CopyColorsTo(scratch);
        if (!scratch.AsSpan().SequenceEqual(new ReadOnlySpan<Color>(baseline.Data, original.Length)))
        {
            throw new InvalidDataException("Native premultiplication channel and alpha combinations differ.");
        }

        void Test(string name, Action native, Action managed)
        {
            original.CopyTo(new Span<Color>(baseline.Data, original.Length));
            Reset();
            // Restore both inputs outside the timer after each measured batch.
            var reference = new Color[original.Length];
            native();
            new ReadOnlySpan<Color>(baseline.Data, original.Length).CopyTo(reference);
            managed();
            image.CopyColorsTo(scratch);
            if (!scratch.AsSpan().SequenceEqual(reference))
            {
                throw new InvalidDataException($"{name} first pass");
            }

            original.CopyTo(new Span<Color>(baseline.Data, original.Length));
            Reset();
            const int calls = 41;
            for (int i = 0; i < calls; i++)
            {
                native();
            }

            new ReadOnlySpan<Color>(baseline.Data, original.Length).CopyTo(reference);
            original.CopyTo(new Span<Color>(baseline.Data, original.Length));
            Compare(name, "raylib", "managed", calls, native, managed, variant =>
            {
                if (variant == "raylib")
                {
                    new ReadOnlySpan<Color>(baseline.Data, original.Length).CopyTo(scratch);
                }
                else
                {
                    image.CopyColorsTo(scratch);
                }

                if (!scratch.AsSpan().SequenceEqual(reference))
                {
                    throw new InvalidDataException($"{name} mismatch");
                }

                original.CopyTo(new Span<Color>(baseline.Data, original.Length));
                Reset();
            });
        }
        Test("tint", () => Native.ImageColorTint(ref baseline, Unsafe.BitCast<Color, uint>(tint)), () => image.Tint(tint));
        Test("brightness", () => Native.ImageColorBrightness(ref baseline, -3), () => image.AdjustBrightness(-3));
        Test("premultiply", () => Native.ImageAlphaPremultiply(ref baseline), image.AlphaPremultiply);
        Color paint = new(36, 221, 17, 48);
        uint packed = Unsafe.BitCast<Color, uint>(paint);
        Test("alphaClear", () => Native.ImageAlphaClear(ref baseline, packed, 0.5f), () => image.AlphaClear(paint, 0.5f));
        Test("flipHorizontal", () => Native.ImageFlipHorizontal(ref baseline), image.FlipHorizontal);
    }
    finally { Native.UnloadImage(baseline); }
}

void Uploads()
{
    Rendering.EnvironmentInfo();
    using var window = new Window(320, 180, "RayNetLib texture timing");
    window.SetTargetFps(0);
    const int x = 31, y = 29, w = 75, h = 41;
    var area = new Rect(x, y, w, h);
    var packed = new Color[w * h];
    using var initial = Image.Solid(width, height, Color.Black);
    using var texture = window.Upload(initial);

    const int tile = 8, columns = 48, rows = 30, tiles = columns * rows;
    var regions = new Rect[tiles];
    var offsets = new int[tiles];
    var contiguous = new Color[tiles * tile * tile];
    var blank = new Color[original.Length];
    var partial = new Color[original.Length];
    var tiled = new Color[original.Length];
    for (int row = 0; row < h; row++)
    {
        int offset = (row + y) * width + x;
        original.AsSpan(offset, w).CopyTo(packed.AsSpan(row * w));
        original.AsSpan(offset, w).CopyTo(partial.AsSpan(offset));
    }

    for (int i = 0; i < tiles; i++)
    {
        int left = i % columns * tile, top = i / columns * tile;
        regions[i] = new Rect(left, top, tile, tile);
        offsets[i] = top * width + left;
        for (int row = 0; row < tile; row++)
        {
            int offset = offsets[i] + row * width;
            original.AsSpan(offset, tile).CopyTo(contiguous.AsSpan((i * tile + row) * tile));
        }
    }

    for (int row = 0; row < rows * tile; row++)
    {
        original.AsSpan(row * width, columns * tile).CopyTo(tiled.AsSpan(row * width));
    }

    void PackedTiles()
    {
        for (int i = 0; i < tiles; i++)
        {
            texture.Update(regions[i], contiguous.AsSpan(i * tile * tile, tile * tile));
        }
    }
    void StridedTiles()
    {
        for (int i = 0; i < tiles; i++)
        {
            texture.Update(regions[i], original.AsSpan(offsets[i]), width);
        }
    }

    (string Name, string Variant, int Calls, Action Update, Color[] Expected)[] cases = [
        ("upload", "full", 1, () => texture.Update(original), original),
        ("upload", "packed", 1, () => texture.Update(area, packed), partial),
        ("upload", "strided", 1, () => texture.Update(area, original.AsSpan(y * width + x), width), partial),
        ("tiles", "packed", tiles, PackedTiles, tiled),
        ("tiles", "strided", tiles, StridedTiles, tiled)
    ];
    Console.WriteLine("kind,workload,round,variant,calls,submission_us,through_readback_us,managed_bytes");
    for (int round = -3; round <= Rendering.Rounds; round++)
    {
        for (int step = 0; step < cases.Length; step++)
        {
            var test = cases[round % 2 == 0 ? step : cases.Length - 1 - step];
            texture.Update(blank);
            long start = Stopwatch.GetTimestamp();
            long ticks, bytes;
            using (var frame = window.BeginFrame(Color.Black))
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                long updateStart = Stopwatch.GetTimestamp();
                test.Update();
                ticks = Stopwatch.GetTimestamp() - updateStart;
                bytes = GC.GetAllocatedBytesForCurrentThread() - before;
                frame.DrawTexture(texture, 0, 0, Color.White);
            }

            using var read = texture.Read();
            long through = Stopwatch.GetTimestamp() - start;
            read.CopyColorsTo(scratch);
            if (!scratch.AsSpan().SequenceEqual(test.Expected))
            {
                throw new InvalidDataException($"{test.Name}/{test.Variant} texture readback mismatch.");
            }

            if (round == -3)
            {
                Rendering.Output($"{test.Name}-{test.Variant}", scratch);
            }

            Rendering.Sample(test.Name, round, test.Variant, test.Calls, ticks, through, bytes);
        }
    }
}

static void Compare(string operation, string first, string second, int iterations, Action old, Action current, Action<string> validate)
{
    for (int round = 0; round <= 6; round++)
    {
        if (round % 2 == 0) { Time(first, old, round); Time(second, current, round); }
        else { Time(second, current, round); Time(first, old, round); }
    }

    void Time(string name, Action run, int round)
    {
        long before = GC.GetAllocatedBytesForCurrentThread();
        long start = Stopwatch.GetTimestamp();
        for (int j = 0; j < iterations; j++)
        {
            run();
        }

        long end = Stopwatch.GetTimestamp();
        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        validate(name);
        if (round == 0)
        {
            return;
        }

        if (bytes != 0 || end <= start)
        {
            throw new InvalidOperationException($"{name} allocated {bytes} bytes.");
        }

        double us = (end - start) * 1e6 / Stopwatch.Frequency / iterations;
        Console.WriteLine(FormattableString.Invariant($"edits,{operation},{round},{name},{iterations},{bytes},{us:F3}"));
    }
}

internal static unsafe partial class Native
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct Raw
    {
        internal void* Data;
        internal int Width, Height, Mipmaps, Format;
    }

    [LibraryImport("raylib")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial Raw GenImageColor(int width, int height, uint color);

    [LibraryImport("raylib")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void UnloadImage(Raw image);

    [LibraryImport("raylib")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void ImageColorTint(ref Raw image, uint tint);

    [LibraryImport("raylib")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void ImageColorBrightness(ref Raw image, int brightness);

    [LibraryImport("raylib")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void ImageAlphaPremultiply(ref Raw image);

    [LibraryImport("raylib")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void ImageAlphaClear(ref Raw image, uint color, float threshold);

    [LibraryImport("raylib")]
    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]
    internal static partial void ImageFlipHorizontal(ref Raw image);
}
