using System.Numerics;
using System.Runtime.CompilerServices;
using RayNetLib;

public static class BatchChecks
{
    public static void Windowed(Window window)
    {
        using var source = Image.Checkerboard(16, 8, 4, 4, Color.White, new Color(20, 160, 240));
        using var atlas = window.Upload(source);
        using var target = window.CreateRenderTarget(320, 180);
        Sprite[] sprites = [
            default,
            new(new Rect(0, 0, 8, 8), new Rect(30, 24, 80, 60), new Color(230, 32, 100, 210)),
            new(new Rect(8, 0, -8, 8), new Rect(64, 48, 90, 50), new Color(12, 200, 80, 175), new(4, 6), 20),
            default
        ];
        Rect[] rects = [default, new(10, 4, 22, 12), new(21, 8, 15, 31), default];
        Vector2[] pixels = [default, new(18, 17), new(24, 33), new(18, 17), default];
        var ink = new Color(120, 244, 130, 178);
        const string label = "Café • 地";
        var prepared = new PreparedText(label);

        Color[] Render(Action<Frame> draw)
        {
            using (var frame = window.BeginFrame(Color.Black))
            {
                using (frame.BeginTarget(target))
                {
                    frame.Clear(Color.Black);
                    draw(frame);
                }
            }

            using var image = target.Texture.Read();
            var result = new Color[320 * 180];
            image.CopyColorsTo(result);
            return result;
        }

        var clear = Render(f =>
        {
            f.DrawSprites(atlas, []);
            f.DrawRectangles([], ink);
            f.DrawPixels([], ink);
            Span<byte> tiny = stackalloc byte[2];
            Check(!f.TryDrawText(4, 5, 20, ink, tiny, $"Too long {42}"));
        });
        Check(clear.AsSpan().SequenceEqual(Render(_ => { })));

        void Compare(Action<Frame> individual, Action<Frame> bulk)
        {
            var expected = Render(individual);
            Check(!clear.AsSpan().SequenceEqual(expected));
            Check(expected.AsSpan().SequenceEqual(Render(bulk)));
        }

        Compare(f =>
        {
            using var clip = f.BeginScissor(36, 42, 62, 48);
            foreach (var s in sprites.AsSpan(1, 2))
            {
                f.DrawTexture(atlas, s.Source, s.Destination, s.Origin, s.Rotation, s.Tint);
            }
        }, f =>
        {
            using var clip = f.BeginScissor(36, 42, 62, 48);
            f.DrawSprites(atlas, sprites.AsSpan(1, 2));
        });
        Compare(f =>
        {
            foreach (var r in rects.AsSpan(1, 2))
            {
                f.DrawRectangle(r, ink);
            }
        }, f => f.DrawRectangles(rects.AsSpan(1, 2), ink));
        Compare(f =>
        {
            foreach (var p in pixels.AsSpan(1, 3))
            {
                f.DrawPixel(p, ink);
            }
        }, f => f.DrawPixels(pixels.AsSpan(1, 3), ink));
        Compare(f => f.DrawText(label, 8, 8, 20, ink), f => f.DrawPreparedText(prepared, 8, 8, 20, ink));
        Compare(f => f.DrawText("Café 0042", 8, 8, 20, ink), f =>
        {
            Span<byte> scratch = stackalloc byte[10];
            Check(f.TryDrawText(8, 8, 20, ink, scratch, $"Café {42:D4}"));
        });

        try { _ = new PreparedText("Nul\0suffix"); throw new InvalidDataException(); }
        catch (ArgumentException) { }
        using (var frame = window.BeginFrame(Color.Black))
        {
            Span<byte> scratch = stackalloc byte[40];
            try { frame.TryDrawText(0, 0, 20, ink, scratch, $"Nul{0:D}\0suffix"); throw new InvalidDataException(); }
            catch (ArgumentException) { }
            using var scope = frame.BeginTarget(target);
            try { frame.DrawSprites(target.Texture, []); throw new InvalidDataException(); }
            catch (InvalidOperationException) { }
        }
        atlas.Dispose();
        using (var frame = window.BeginFrame(Color.Black))
        {
            try { frame.DrawSprites(atlas, sprites); throw new InvalidDataException(); }
            catch (ObjectDisposedException) { }
        }
        var stale = window.BeginFrame(Color.Black);
        stale.Dispose();
        try { stale.DrawPixels([], ink); throw new InvalidDataException(); }
        catch (InvalidOperationException) { }
        Console.WriteLine("Atlas, primitive spans, prepared and formatted text readback passed.");
    }

    private static void Check(bool result, [CallerArgumentExpression(nameof(result))] string? expression = null)
    {
        if (!result)
        {
            throw new InvalidDataException(expression);
        }
    }
}
