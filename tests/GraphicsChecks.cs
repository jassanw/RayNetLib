using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using RayNetLib;

public static class GraphicsChecks
{
    private static readonly Color Red = new(255, 0, 0);
    private static readonly Color Blue = new(0, 0, 255);

    public static void Headless()
    {
        using var image = Image.Checkerboard(8, 8, 2, 2, Red, Blue);
        image[2, 2] = Color.White;
        image.Crop(new Rect(2, 2, 4, 4));
        image.Resize(8, 8, nearest: true);
        Check(image[0, 0] == Color.White && image.Width == 8 && image.Height == 8);
        Throws<ArgumentOutOfRangeException>(() => image.Copy(new Rect(-1, 0, 12, 4)));
        Throws<ArgumentOutOfRangeException>(() => _ = image[8, 0]);
        Throws<ArgumentOutOfRangeException>(() => image.Resize(131072, 1, nearest: true));
        Throws<ArgumentException>(() => image.Convolve([1, 2]));
        Throws<ArgumentException>(() => image.CopyColorsTo(new Color[63]));
        using var line = Image.Solid(65536, 1, Color.White);
        Throws<ArgumentOutOfRangeException>(() => line.Rotate(45));
        using var gray = image.Copy();
        gray.ConvertTo(PixelFormat.Grayscale);
        using var stamp = gray.Copy();
        Throws<ArgumentOutOfRangeException>(() => gray.Draw(stamp, new(0, 0, 4, 4), new(12, 0, 4, 4), Color.White));
        Throws<ArgumentOutOfRangeException>(() => gray.Draw(stamp, new(0, 0, 4, 4), new(0.5f, 0, 4, 4), Color.White));
        using var decoded = Image.Decode(".png", image.Encode());
        Span<Color> original = stackalloc Color[64];
        Span<Color> roundTrip = stackalloc Color[64];
        image.CopyColorsTo(original);
        decoded.CopyColorsTo(roundTrip);
        Check(original.SequenceEqual(roundTrip));
        Check(decoded.CopyPaletteTo(stackalloc Color[8]) == 3);
        decoded.FlipVertical();
        Check(decoded[0, 7] == Color.White && image[0, 0] == Color.White);
        decoded.Dispose();
        Throws<ObjectDisposedException>(() => decoded.Clear(Red));
        for (int i = 0; i < 1_000; i++)
        {
            using var copy = image.Copy();
            Check(copy[0, 0] == Color.White);
        }
        image.CopyColorsTo(roundTrip);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1_000; i++)
        {
            image.CopyColorsTo(roundTrip);
            Check(roundTrip[0] == Color.White);
        }
        Check(GC.GetAllocatedBytesForCurrentThread() == before);

        const string sample = "aé𝄞";
        Check(Text.CountCodepoints(sample) == 3);
        Check(Text.FromCodepoints(Text.Codepoints(sample)) == sample);
        Check(Text.ReadFirst("é!"u8, out int first).Value == 233 && first == 2);
        Check(Text.ReadLast("a𝄞"u8, out int last).Value == 0x1D11E && last == 4);
        Check(Text.Lines("one\ntwo").SequenceEqual(["one", "two"]));
        Throws<ArgumentException>(() => Text.ReadFirst([0xFF], out _));
        Throws<ArgumentException>(() => Text.Codepoints("a\0b"));
        Check(Text.Format("{0}%", 100) == "100%");
        Check(Text.Between("x[tag]y", "[", "]") == "tag");
        Check(Text.ReplaceBetween("x[tag]y", "[", "]", "z") == "x[z]y");
        Check(Text.Upper("abc") == "ABC" && Text.Lower("ABC") == "abc");
        Check(Text.Pascal("red_blue") == "RedBlue" && Text.Camel("Red_blue") == "redBlue");
        Check(Text.Snake("redBlue") == "red_blue" && Text.ToInteger("123") == 123 && Text.ToFloat("1.5") == 1.5f);
        Check(Text.ByteCount(sample) == 7 && Text.IsEqual(sample, sample));
        Check(Text.Find("héllo", "l") == 2 && Text.Insert("ab", "x", 1) == "axb");
        Check(Text.Subtext("foo", 1, 2) == "oo" && Text.RemoveSpaces("f o o") == "foo");
        Check(Text.Join(",", Text.Split("a,b", ',')) == "a,b" && Text.Replace("abba", "b", "!") == "a!!a");
        Span<char> chars = stackalloc char[5];
        int offset = Text.Copy("ab", chars);
        Text.Append(chars, ref offset, "cde");
        Check(chars.SequenceEqual("abcde") && offset == 5);
        Console.WriteLine("Graphics checks passed for images, native release cycles, pixel allocations and Unicode.");
    }

    public static void Windowed(Window window)
    {
        var magenta = new Color(255, 0, 255);
        using var empty = Image.Solid(515, 3, magenta);
        Throws<ArgumentException>(() => window.LoadFont(empty, magenta, new Rune('A')));
        for (int x = 1; x < 515; x += 2)
        {
            empty[x, 1] = Color.White;
        }

        Throws<ArgumentException>(() => window.LoadFont(empty, magenta, new Rune('A')));

        var invalidAtlas = Path.Join(Path.GetTempPath(), $"invalid-{Guid.NewGuid():N}.png");
        try
        {
            Check(empty.Save(invalidAtlas));
            Throws<ArgumentException>(() => window.LoadFont(invalidAtlas));
        }
        finally { File.Delete(invalidAtlas); }

        var path = Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "arial.ttf");
        if (OperatingSystem.IsWindows() && File.Exists(path))
        {
            byte[] data = File.ReadAllBytes(path);
            int[] points = [32, 63, 65, 66, 67, 233];
            using var glyphs = new FontData(data, 26, points);
            using var atlas = glyphs.CreateAtlas(out var regions);
            Check(glyphs.Count == points.Length && regions.Length == points.Length && regions[2].Width > 0);
            Check(atlas.Width > 0 && atlas.Height > 0);
            using var disk = window.LoadFont(path, 26, points);
            using var memory = window.LoadFont(".ttf", data, 26, points);
            Check(disk.Measure("ABCé", 26) == memory.Measure("ABCé", 26));
            Check(disk.GetGlyph(new Rune('é')).Codepoint == 233);
            Console.WriteLine("Installed font, memory font and atlas checks passed.");
        }

        using var source = Image.Solid(8, 8, Red);
        using var texture = window.Upload(source);
        using var target = window.CreateRenderTarget(8, 8);
        using var font = window.GetDefaultFont();
        var bounds = font.Measure("A", 20);
        Check(bounds.X > 0 && bounds.Y >= 20 && font.GetGlyph(new Rune('A')).AtlasRegion.Width > 0);
        Check(font.MeasureCodepoints([65], 20).X == bounds.X);
        Throws<ArgumentException>(() => font.Measure("a\0b", 12));
        Check(font.Measure(new string('a', 600), 20).X > bounds.X);
        using var glyph = font.Render("A", 20, 1, Color.White);
        Check(glyph.AlphaBorder().Width > 0);

        texture.Update(new Rect(0, 0, 1, 1), [Blue]);
        Throws<ArgumentException>(() => texture.Update([Blue]));
        using (var frame = window.BeginFrame(Color.Black))
        {
            using (frame.BeginTarget(target))
            {
                frame.DrawTexture(texture, 0, 0, Color.White);
                Throws<InvalidOperationException>(() => target.Dispose());
            }
            frame.DrawTextUtf8("aé"u8, 0, 0, 12, Color.White);
            frame.DrawText(font, "A", Vector2.Zero, 20, 1, Color.White);
        }
        using (var pixels = target.Texture.Read())
        {
            Check(pixels[0, 7] == Blue);
            Check(pixels[0, 0] == Red);
        }

        const string fragment = """
            #version 330
            in vec2 fragTexCoord;
            uniform sampler2D texture0;
            uniform mat4 transform;
            uniform float intensity;
            out vec4 finalColor;
            void main() {
                vec4 color = texture(texture0, fragTexCoord);
                finalColor = transform * vec4(0.0, color.r * intensity, 0.0, 1.0);
            }
            """;
        using var shader = window.CompileShader(null, fragment);
        int intensity = shader.Uniform("intensity");
        Check(intensity >= 0);
        shader.Set(intensity, 1f);
        shader.Set(shader.Uniform("transform"), Matrix4x4.Identity);
        using (var frame = window.BeginFrame(Color.Black))
        {
            using (frame.BeginTarget(target))
            {
                using (frame.BeginShader(shader))
                {
                    shader.Set(shader.Uniform("texture0"), texture);
                    frame.DrawTexture(texture, Vector2.Zero, Color.White);
                }
            }
        }

        using var result = target.Texture.Read();
        Check(result[4, 4] == new Color(0, 255, 0));
        Throws<InvalidDataException>(() => window.CompileShader(null, "invalid fragment shader"));
        texture.Dispose();
        Throws<ObjectDisposedException>(() => texture.Read());
        var borrowed = target.Texture;
        target.Dispose();
        Throws<ObjectDisposedException>(() => borrowed.Read());
        Console.WriteLine("Graphics checks passed for texture orientation, fonts, shader pixels and ownership.");
    }

    private static void Check(bool ok, [CallerArgumentExpression(nameof(ok))] string? condition = null)
    {
        if (!ok)
        {
            throw new InvalidOperationException($"Graphics check failed: {condition}");
        }
    }

    private static void Throws<T>(Action operation) where T : Exception
    {
        try { operation(); }
        catch (T) { return; }
        throw new InvalidOperationException($"Expected {typeof(T).Name}");
    }
}
