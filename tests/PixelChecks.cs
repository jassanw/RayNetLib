using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using RayNetLib;

public static class PixelChecks
{
    private static readonly Color Red = new(255, 0, 0);
    private static readonly Color Blue = new(0, 0, 255);

    public static void Headless()
    {
        var directory = Directory.CreateTempSubdirectory("RayNetLib-pixels-");
        try
        {
            var raw = Path.Join(directory.FullName, "pair.raw");
            File.WriteAllBytes(raw, [42, 255, 0, 0, 255, 0, 0, 255, 255]);
            using var image = Image.LoadRaw(raw, 2, 1, PixelFormat.R8G8B8A8, headerSize: 1);
            Check(image[0, 0] == Red && image[1, 0] == Blue);
            var path = Path.Join(directory.FullName, "pair.png");
            Check(image.Save(path));
            using var copy = Image.Load(path);
            Check(copy[1, 0] == Blue);
            var code = Path.Join(directory.FullName, "pair.h");
            Check(copy.ExportAsCode(code) && new FileInfo(code).Length > 0);
            var gif = Convert.FromHexString("47494638396101000100800000FF00000000FF" +
                "2C0000000001000100000202440100" + "2C00000000010001000002024C01003B");
            var animation = Path.Join(directory.FullName, "two.gif");
            File.WriteAllBytes(animation, gif);
            CheckFrames(Image.LoadAnimation(animation));
            CheckFrames(Image.DecodeAnimation(".gif", gif));
        }
        finally { directory.Delete(recursive: true); }

        CheckGenerators();
        CheckEdits();
        CheckPixelTransforms();
        CheckAlphaThresholds();
        CheckScopedEdits();
        CheckBulkColors();
        CheckPainting();

        Span<byte> bytes = stackalloc byte[4];
        var note = new Rune(0x1d11e);
        Check(Text.Encode(note, bytes) == 4 && bytes.SequenceEqual("𝄞"u8));
        Check(Text.ReadFirst(bytes, out int used) == note && used == 4);
        Check(Text.Replace("aaa", "a", "++") == "++++++");
        Check(Text.ReplaceBetween("<b>", "<", ">", "long") == "<long>");
        Check(Text.Insert("ac", "b", 1) == "abc");
        Console.WriteLine("Raw pixels, animation frames, edits, drawing and text passed.");
    }

    private static void CheckScopedEdits()
    {
        using var image = Image.Solid(3, 2, Blue);
        Throws<ArgumentNullException>(() => image.EditRgba(null!));
        Throws<FormatException>(() => image.EditRgba(pixels =>
        {
            Check(pixels.Length == 6 && pixels[0] == Blue);
            pixels[4] = Red;
            Throws<InvalidOperationException>(image.Dispose);
            Throws<InvalidOperationException>(() => image.Resize(2, 1));
            Throws<InvalidOperationException>(() => image.ConvertTo(PixelFormat.Grayscale));
            Throws<InvalidOperationException>(image.FlipHorizontal);
            Throws<InvalidOperationException>(() => image.AlphaClear(Blue, 0.5f));
            Throws<InvalidOperationException>(() => image.EditRgba(static _ => { }));
            Task.Run(() =>
            {
                Throws<InvalidOperationException>(image.Dispose);
                Throws<InvalidOperationException>(image.GenerateMipmaps);
                Throws<InvalidOperationException>(() => image.Resize(4, 4));
            }).GetAwaiter().GetResult();
            Check(pixels[4] == Red);
            throw new FormatException();
        }));
        Check(image[1, 1] == Red);
        Action<Span<Color>> fill = static pixels => pixels.Fill(Blue);
        image.EditRgba(fill);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++)
        {
            image.EditRgba(fill);
        }

        Check(GC.GetAllocatedBytesForCurrentThread() == before && image[1, 1] == Blue);
        image.ConvertTo(PixelFormat.R8G8B8);
        Throws<InvalidOperationException>(() => image.EditRgba(fill));
        image.ConvertTo(PixelFormat.R8G8B8A8);
        image.GenerateMipmaps();
        Throws<InvalidOperationException>(() => image.EditRgba(fill));
        image.Dispose();
        Throws<ObjectDisposedException>(() => image.EditRgba(fill));
        Console.WriteLine("Scoped RGBA edits, lifetime guards and allocation checks passed.");
    }

    private static void CheckBulkColors()
    {
        var input = new Color[256 * 256 + 3];
        for (int i = 0; i < input.Length; i++)
        {
            input[i] = new Color((byte)i, (byte)(255 - i), (byte)(i * 31), (byte)(i >> 8));
        }

        Color tint = new(128, 47, 255, 254);
        foreach (int count in new[] { 1, 2, 3, 4, 5, 6, 7, input.Length })
        {
            using var image = Image.Solid(count, 1, default);
            var actual = new Color[count];
            void Reset() => image.EditRgba(pixels => input.AsSpan(0, count).CopyTo(pixels));
            Reset();
            image.AlphaPremultiply();
            image.CopyColorsTo(actual);
            for (int i = 0; i < count; i++)
            {
                var c = input[i];
                float scale = c.A / 255f;
                Check(actual[i] == new Color((byte)(c.R * scale), (byte)(c.G * scale), (byte)(c.B * scale), c.A));
            }

            Reset();
            image.Tint(tint);
            image.CopyColorsTo(actual);
            for (int i = 0; i < count; i++)
            {
                var c = input[i];
                Check(actual[i] == new Color((byte)(c.R * tint.R / 255), (byte)(c.G * tint.G / 255),
                    c.B, (byte)(c.A * tint.A / 255)));
            }

            foreach (int level in new[] { int.MinValue, -255, -128, -1, 0, 1, 128, 255, int.MaxValue })
            {
                Reset();
                image.AdjustBrightness(level);
                image.CopyColorsTo(actual);
                byte Adjust(byte value)
                {
                    int sum = value + Math.Clamp(level, -255, 255);
                    return sum < 0 ? (byte)1 : (byte)Math.Min(255, sum);
                }
                for (int i = 0; i < count; i++)
                {
                    var c = input[i];
                    Check(actual[i] == new Color(Adjust(c.R), Adjust(c.G), Adjust(c.B), c.A));
                }
            }
        }
        Console.WriteLine("RGBA tint, brightness and premultiplication passed.");
    }

    private static void CheckStride(Window window)
    {
        using var image = Image.Solid(32, 32, Blue);
        using var texture = window.Upload(image);
        Rect area = new(3, 7, 19, 15);
        var source = new Color[22 * 15];
        for (int i = 0; i < source.Length; i++)
        {
            source[i] = new Color((byte)i, (byte)(i / 22), 42);
        }

        Throws<ArgumentException>(() => texture.Update(area, source));
        Throws<ArgumentException>(() => texture.Update(area, source.AsSpan(0, 19 * 15 - 1)));
        Throws<ArgumentOutOfRangeException>(() => texture.Update(new Rect(32, 0, 1, 1), [Red]));
        Throws<ArgumentOutOfRangeException>(() => texture.Update(area, source, 18));
        Throws<ArgumentException>(() => texture.Update(area, source, int.MaxValue));
        Throws<ArgumentException>(() => texture.Update(area, source.AsSpan(4), 22));
        Throws<ArgumentOutOfRangeException>(() => texture.Update(new Rect(1.5f, 0, 1, 1), source, 1));
        texture.Update(area, source.AsSpan(3), 22);
        texture.Update(new Rect(0, 0, 1, 2), source, 22);
        texture.Update(new Rect(1, 0, 1, 1), source, int.MaxValue);
        texture.Update(new Rect(2, 0, 2, 2), source, 2);
        texture.Update(new Rect(30, 31, 2, 1), [Red, Color.White]);
        using var read = texture.Read();
        for (int y = 0; y < 32; y++)
        {
            for (int x = 0; x < 32; x++)
            {
                Color expected = (x, y) switch
                {
                    ( >= 3 and < 22, >= 7 and < 22) => source[(y - 7) * 22 + x],
                    (0, < 2) => source[y * 22],
                    (1, 0) => source[0],
                    (2 or 3, < 2) => source[y * 2 + x - 2],
                    (30, 31) => Red,
                    (31, 31) => Color.White,
                    _ => Blue
                };
                Check(read[x, y] == expected);
            }
        }

        texture.Dispose();
        Throws<ObjectDisposedException>(() => texture.Update([Red]));
        Throws<ObjectDisposedException>(() => texture.Update(area, source, 22));

        image.ConvertTo(PixelFormat.Grayscale);
        using var gray = window.Upload(image);
        var strip = new Rect(4, 1, 4, 1);
        Throws<InvalidOperationException>(() => gray.Update(strip, [Red, Red, Red, Red]));
        Throws<InvalidOperationException>(() => gray.Update(strip, source, 4));
        Throws<ArgumentException>(() => gray.UpdateBytes(strip, [255]));
        gray.UpdateBytes(strip, [0, 32, 128, 255]);
        using var grayRead = gray.Read();
        Check(grayRead[4, 1].R == 0 && grayRead[7, 1].R == 255);
        Console.WriteLine("Strided and packed texture readbacks passed.");
    }

    private static void CheckFrames(Image[] frames)
    {
        try
        {
            Check(frames.Length == 2 && frames[0][0, 0] == Red && frames[1][0, 0] == Blue);
            frames[0].Clear(Color.White);
            Check(frames[1][0, 0] == Blue);
        }
        finally
        {
            foreach (var frame in frames)
            {
                frame.Dispose();
            }
        }
    }

    private static void CheckGenerators()
    {
        using var linear = Image.GradientLinear(16, 16, 0, Red, Blue);
        using var radial = Image.GradientRadial(16, 16, 0.25f, Red, Blue);
        using var square = Image.GradientSquare(16, 16, 0.25f, Red, Blue);
        Check(linear[0, 0] != linear[15, 15]);
        Check(radial[8, 8] != radial[0, 0] && square[8, 8] != square[0, 0]);
        using var noise = Image.WhiteNoise(16, 16, 0.5f);
        using var perlin = Image.PerlinNoise(16, 16, 1, 2, 3);
        using var cellular = Image.Cellular(16, 16, 4);
        var pixels = new Color[256];
        foreach (var source in new[] { noise, perlin, cellular })
        {
            source.CopyColorsTo(pixels);
            Check(pixels.All(c => c.R == c.G && c.G == c.B && c.A == 255));
            Check(pixels.Any(c => c != pixels[0]));
        }
        using var text = Image.TextPattern(4, 2, "AB");
        Check(text[0, 0].R == 65 && text[1, 0].R == 66 && text[2, 0].R == 0);
    }

    private static void CheckEdits()
    {
        using var image = Image.Solid(9, 6, default);
        image.DrawRectangle(1, 2, 3, 2, Red);
        image.AlphaCrop(0.5f);
        Check(image.Width == 3 && image.Height == 2);
        image.PadToPowerOfTwo(Blue);
        Check(image.Width == 4 && image[3, 1] == Blue);
        image.FlipHorizontal();
        Check(image[0, 0] == Blue);
        image.RotateClockwise();
        Check(image.Width == 2 && image.Height == 4);
        image.RotateCounterclockwise();
        Check(image.Width == 4 && image[0, 1] == Blue);
        using var red = image.Channel(0);
        Check(red[0, 0].R == 0 && red[1, 0].R == 255);
        Span<Color> values = stackalloc Color[8];
        red.CopyColorsTo(values);
        Check(values[0].R == 0 && values[1].R == 255);
        image.ResizeCanvas(8, 8, 2, 1, Color.Black);
        Check(image[2, 1] == Blue && image[0, 0] == Color.Black);
        image.Resize(16, 16);
        image.Rotate(45);
        Check(image.Width > 16 && image.Height > 16);

        using var tint = Image.Solid(8, 8, Color.White);
        tint.Tint(Red);
        Check(tint[0, 0] == Red);
        tint.ReplaceColor(Red, Blue);
        Check(tint[0, 0] == Blue);
        tint.Invert();
        Check(tint[0, 0] == new Color(255, 255, 0));
        tint.AdjustBrightness(25);
        Check(tint[0, 0].B > 0);
        tint.AdjustContrast(50);
        Check(tint[0, 0].B < 25);
        tint.Grayscale();
        Check(tint.Format == PixelFormat.Grayscale);
        using var alpha = Image.Solid(8, 8, Red);
        using var mask = Image.Solid(8, 8, new Color(128, 128, 128));
        mask[0, 0] = Color.Black;
        alpha.ApplyMask(mask);
        Check(alpha[0, 0].A == 0);
        alpha.AlphaClear(Blue, 0.1f);
        Check(alpha[0, 0] == Blue);
        alpha.AlphaPremultiply();
        Check(alpha[4, 4].R is > 120 and < 135);
        alpha.Convolve([0, 0, 0, 0, 1, 0, 0, 0, 0]);
        Check(alpha[0, 0].B == 255);
        alpha.BlurGaussian(1);
        Check(alpha[1, 0].B != 0);
        alpha.Dither(5, 6, 5, 0);
        Check(alpha.Format == PixelFormat.R5G6B5);
        using var mip = Image.Solid(8, 8, Red);
        mip.GenerateMipmaps();
        Check(mip.Mipmaps == 4);
    }

    private static void CheckAlphaThresholds()
    {
        var input = new Color[257];
        var actual = new Color[input.Length];
        for (int i = 0; i < input.Length; i++)
        {
            input[i] = new Color((byte)i, 17, 219, (byte)i);
        }

        using var image = Image.Solid(input.Length, 1, default);
        Action<Span<Color>> reset = pixels => input.CopyTo(pixels);
        for (int cutoff = 0; cutoff <= 255; cutoff++)
        {
            var replacement = new Color(39, 90, 42, (byte)(255 - cutoff));
            image.EditRgba(reset);
            image.AlphaClear(replacement, cutoff / 255f);
            image.CopyColorsTo(actual);
            for (int i = 0; i < input.Length; i++)
            {
                Check(actual[i] == (input[i].A <= cutoff ? replacement : input[i]));
            }
        }

        using var gray = Image.Solid(3, 1, new Color(255, 255, 255, 127));
        gray.ConvertTo(PixelFormat.GrayAlpha);
        gray.AlphaClear(new Color(51, 51, 51, 201), 0.5f);
        Check(gray.Format == PixelFormat.GrayAlpha && gray[0, 0] == new Color(51, 51, 51, 201));
        Console.WriteLine("All 256 RGBA alpha cutoffs and gray-alpha fallback passed.");
    }

    private static void CheckPixelTransforms()
    {
        Color match = new(12, 34, 56, 0);
        Color replacement = new(78, 90, 123, 222);
        Span<Color> original = stackalloc Color[65];
        Span<Color> actual = stackalloc Color[65];
        for (int count = 1; count <= original.Length; count++)
        {
            int width = count == 65 ? 13 : count;
            using var image = Image.Solid(width, count / width, default);
            for (int i = 0; i < count; i++)
            {
                original[i] = (i % 3) switch
                {
                    0 => match,
                    1 => match with { A = 255 },
                    _ => new((byte)i, (byte)(255 - i), 128, (byte)(3 * i))
                };
                image[i % width, i / width] = original[i];
            }

            image.Invert();
            image.CopyColorsTo(actual);
            for (int i = 0; i < count; i++)
            {
                var c = original[i];
                Check(actual[i] == new Color((byte)(255 - c.R), (byte)(255 - c.G), (byte)(255 - c.B), c.A));
            }
            image.Invert();
            image.CopyColorsTo(actual);
            Check(actual[..count].SequenceEqual(original[..count]));
            image.FlipHorizontal();
            image.CopyColorsTo(actual);
            for (int i = 0; i < count; i++)
            {
                int row = i / width * width;
                Check(actual[i] == original[row + width - 1 - i % width]);
            }
            image.FlipHorizontal();
            image.AlphaClear(replacement, 0.5f);
            image.CopyColorsTo(actual);
            for (int i = 0; i < count; i++)
            {
                Check(actual[i] == (original[i].A <= 127 ? replacement : original[i]));
                image[i % width, i / width] = original[i];
            }

            image.ReplaceColor(match, replacement);
            image.CopyColorsTo(actual);
            for (int i = 0; i < count; i++)
            {
                Check(actual[i] == (original[i] == match ? replacement : original[i]));
            }

            Check(image.Format == PixelFormat.R8G8B8A8 && image.Mipmaps == 1);
        }

        using var rgb = Image.Solid(3, 1, Red);
        rgb.ConvertTo(PixelFormat.R8G8B8);
        rgb.Invert();
        Check(rgb.Format == PixelFormat.R8G8B8 && rgb[0, 0] == new Color(0, 255, 255));
        rgb.ReplaceColor(new Color(0, 255, 255), Blue);
        Check(rgb.Format == PixelFormat.R8G8B8 && rgb[2, 0] == Blue);
        rgb[0, 0] = Red;
        rgb.FlipHorizontal();
        Check(rgb.Format == PixelFormat.R8G8B8 && rgb[2, 0] == Red && rgb[0, 0] == Blue);

        using var batch = Image.Solid(17, 13, Red);
        void Edit()
        {
            batch.AlphaClear(Blue, 0.5f);
            batch.FlipHorizontal();
            batch.Invert();
            batch.ReplaceColor(new Color(0, 255, 255), Red);
        }
        Edit();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1_000; i++)
        {
            Edit();
        }

        long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
        Check(bytes == 0 && batch[16, 12] == Red);
        batch.GenerateMipmaps();
        Throws<InvalidOperationException>(batch.FlipHorizontal);
        Throws<InvalidOperationException>(() => batch.AlphaClear(Blue, 0.5f));
        Throws<InvalidOperationException>(batch.Invert);
        Throws<InvalidOperationException>(() => batch.ReplaceColor(Red, Blue));
        batch.Dispose();
        Throws<ObjectDisposedException>(batch.FlipHorizontal);
        Throws<ObjectDisposedException>(() => batch.AlphaClear(Blue, 0.5f));
        Throws<ObjectDisposedException>(batch.Invert);
        Throws<ObjectDisposedException>(() => batch.ReplaceColor(Red, Blue));
        Console.WriteLine($"RGBA inversion and replacement passed. 1,000 warmed pairs allocated {bytes} managed bytes.");
    }

    private static void Throws<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new Exception($"Expected {typeof(T).Name}");
    }

    private static void CheckPainting()
    {
        using var image = Image.Solid(32, 32, Color.Black);
        Vector2 a = new(3, 3), b = new(3, 25), c = new(25, 3);
        void Paint(Action draw, [CallerArgumentExpression(nameof(draw))] string? expression = null)
        {
            image.Clear(Color.Black);
            draw();
            Span<Color> pixels = stackalloc Color[1024];
            image.CopyColorsTo(pixels);
            Check(pixels.ContainsAnyExcept(Color.Black), expression);
        }
        Paint(() => image.DrawPixel(a, Red));
        Paint(() => image.DrawLine(3, 3, 25, 25, Blue));
        Paint(() => image.DrawLine(a, b, Red));
        Paint(() => image.DrawLine(a, c, 2, Red));
        Paint(() => image.DrawCircle(15, 15, 6, Red));
        Paint(() => image.DrawCircle(new(15, 15), 6, Red));
        Paint(() => image.DrawCircleLines(15, 15, 6, Blue));
        Paint(() => image.DrawCircleLines(new(15, 15), 6, Blue));
        Paint(() => image.DrawRectangle(a, new(4, 6), Red));
        Paint(() => image.DrawRectangle(new(1, 2, 5, 5), Blue));
        Paint(() => image.DrawRectangleLines(new(1, 2, 5, 5), 1, Blue));
        Paint(() => image.DrawTriangle(a, b, c, Red));
        Paint(() => image.DrawTriangle(a, b, c, Red, Blue, Color.White));
        Paint(() => image.DrawTriangleLines(a, b, c, Blue));
        Paint(() => image.DrawTriangleFan([a, b, c], Red));
        Paint(() => image.DrawTriangleStrip([a, b, c], Blue));
        using var stamp = Image.Solid(4, 4, Blue);
        image.Draw(stamp, new(0, 0, 4, 4), new(16, 16, 8, 8), Color.White);
        Check(image[20, 20] == Blue);
        using var sample = image.Copy(new(16, 16, 8, 8));
        Check(sample.Width == 8 && sample[0, 0] == Blue);
    }

    private static void Check(bool ok, [CallerArgumentExpression(nameof(ok))] string? expression = null)
    {
        if (!ok)
        {
            throw new Exception($"Pixel check failed: {expression}");
        }
    }

    public static void Windowed(Window window)
    {
        CheckStride(window);
        var directory = Directory.CreateTempSubdirectory("RayNetLib-graphics-");
        try
        {
            string path = Path.Join(directory.FullName, "blue.png");
            using var image = Image.Solid(8, 8, Blue);
            Check(image.Save(path));
            // Both icons belong exclusively to the short-lived test window.
            using (var large = Image.Solid(32, 32, Red))
            {
                window.SetIcon(large);
                window.SetIcons([image, large]);
                Check(large[0, 0] == Red && image[0, 0] == Blue);
            }
            using var texture = window.LoadTexture(path);
            using (var initial = texture.Read())
            {
                Check(initial[2, 2] == Blue);
            }

            texture.Update(Enumerable.Repeat(Red, 64).ToArray());
            texture.GenerateMipmaps();
            Check(texture.Mipmaps == 4);
            texture.SetWrap(TextureWrap.Clamp);
            texture.SetFilter(TextureFilter.Point);
            Rect source = new(0, 0, 8, 8);
            window.SetShapesTexture(texture, source);
            try { Check(window.ShapesTexture == texture && window.ShapesRegion == source); }
            finally { window.ResetShapesTexture(); }

            using var faces = Image.Solid(4, 24, Blue);
            using var cube = window.UploadCubemap(faces, CubemapLayout.Vertical);
            Check(cube.IsCubemap && cube.Width == 4);
            Throws<InvalidOperationException>(() => cube.Update(new Rect(0, 0, 1, 1), [Red]));
            cube.Dispose();
            Throws<ObjectDisposedException>(() => cube.Update([Red]));
            Throws<ObjectDisposedException>(() => cube.Update(new Rect(0, 0, 1, 1), [Red]));
            CheckFonts(window, directory.FullName);

            string fragment = Path.Join(directory.FullName, "palette.fs");
            File.WriteAllText(fragment, """
                #version 330
                uniform vec4 palette[2];
                out vec4 finalColor;
                void main() { finalColor = palette[0] + palette[1]; }
                """);
            using var shader = window.LoadShader(null, fragment);
            int location = shader.Uniform("palette[0]");
            Check(location >= 0 && shader.Attribute("vertexPosition") >= 0);
            shader.SetValues<Vector4>(location, [new(0, 1, 0, 0), new(0, 0, 1, 1)]);
            using var font = window.GetDefaultFont();
            using var target = window.CreateRenderTarget(128, 64);
            using (var frame = window.BeginFrame(Color.Black))
            {
                using (frame.BeginTarget(target))
                {
                    Throws<InvalidOperationException>(() => target.Texture.Update(new Rect(0, 0, 1, 1), [Red]));
                    frame.DrawTexture(texture, source, new Rect(0, 0, 128, 64), Vector2.Zero, 0, Color.Black);
                    frame.DrawTexture(texture, Vector2.Zero, 0, 1, Color.White);
                    frame.DrawTexture(texture, source, new Vector2(10, 0), Color.White);
                    frame.DrawTexture(texture, source, new Rect(20, 0, 8, 8), Vector2.Zero, 0, Color.White);
                    frame.DrawPatch(texture, new Patch(source, 2, 2, 2, 2), new Rect(30, 0, 12, 12),
                        Vector2.Zero, 0, Color.White);
                    using (frame.BeginShader(shader))
                    {
                        frame.DrawTexture(texture, 50, 0, Color.White);
                    }

                    frame.DrawText(font, "A", new Vector2(0, 20), 12, 1, Color.White);
                    frame.DrawText(font, "B", new Vector2(30, 20), Vector2.Zero, 5, 12, 1, Color.White);
                    frame.DrawGlyph(font, new Rune('C'), new(60, 20), 12, Color.White);
                    frame.DrawCodepoints(font, [68, 69], new(90, 20), 12, 1, Color.White);
                }
                frame.DrawFps(0, 0);
            }
            using var pixels = target.Texture.Read();
            // GPU readback starts at the bottom row.
            foreach (int x in new[] { 3, 13, 23, 36 })
            {
                Check(pixels[x, 60] == Red);
            }

            Check(pixels[53, 60] == new Color(0, 255, 255));
            for (int x = 0; x < 120; x += 30)
            {
                using var glyph = pixels.Copy(new(x, 30, 28, 16));
                var colors = new Color[glyph.Width * glyph.Height];
                glyph.CopyColorsTo(colors);
                Check(colors.Any(color => color.R > 0));
            }
            using var screen = window.Capture();
            Check(screen.Width > 0 && screen.Height > 0);
            var absolute = Path.Join(directory.FullName, "capture.png");
            window.TakeScreenshot(absolute);
            using var captured = Image.Load(absolute);
            Check(captured.Width == screen.Width && captured.Height == screen.Height);
            // raylib resolves relative screenshots against its startup working directory.
            string screenshot = $"pixel-test-{Guid.NewGuid():N}.png";
            try
            {
                window.TakeScreenshot(screenshot);
                using var saved = Image.Load(screenshot);
                Check(saved.Width == screen.Width && saved.Height == screen.Height);
            }
            finally { File.Delete(screenshot); }
        }
        finally { directory.Delete(recursive: true); }
        Console.WriteLine("Texture updates, patches, shader uniforms, fonts and screen readback passed.");
    }

    private static void CheckFonts(Window window, string directory)
    {
        using var font = window.GetDefaultFont();
        window.SetTextLineSpacing(4);
        Check(window.MeasureText("A", 20) > 0);
        using var rendered = window.RenderText("A", 20, Color.White);
        Check(rendered.AlphaBorder().Width > 0);
        using var surface = Image.Solid(48, 32, default);
        surface.DrawText(window, "A", 0, 0, 20, Color.White);
        Check(surface.AlphaBorder().Width > 0);
        surface.Clear(default);
        surface.DrawText(font, "B", Vector2.Zero, 20, 1, Color.White);
        Check(surface.AlphaBorder().Width > 0);

        using var bitmap = Image.Solid(9, 8, Blue);
        bitmap.DrawRectangle(1, 1, 3, 6, Color.White);
        bitmap.DrawRectangle(5, 1, 3, 6, Color.White);
        using var custom = window.LoadFont(bitmap, Blue, new Rune('A'));
        Check(custom.GlyphCount == 2 && custom.GetGlyph(new Rune('B')).Index == 1);
        string header = Path.Join(directory, "default.h");
        Check(font.ExportAsCode(header) && new FileInfo(header).Length > 0);
        string path = Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "arial.ttf");
        if (OperatingSystem.IsWindows() && File.Exists(path))
        {
            using var file = window.LoadFont(path);
            Check(file.GlyphCount > 0);
        }
    }
}
