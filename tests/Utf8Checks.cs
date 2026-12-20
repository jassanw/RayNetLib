using RayNetLib;

public static class Utf8Checks
{
    public static void Headless()
    {
        if (Text.Lines("").Length != 0)
        {
            throw new InvalidDataException("Empty text produced lines.");
        }

        Throws<ArgumentException>(() => Text.Lines("a\0b"));
        foreach (string input in new[] { "𝄞\naé\n", new string('a', 255), new string('é', 128), new string('界', 1024) })
        {
            if (!Text.Lines(input).SequenceEqual(input.Split('\n')))
            {
                throw new InvalidDataException("Lost a UTF-8 line or trailing separator.");
            }
        }
    }

    public static void Windowed(Window window)
    {
        using var shader = window.CompileShader(null, """
            #version 330
            uniform float intensity;
            out vec4 finalColor;
            void main() { finalColor = vec4(intensity); }
            """);
        Throws<ArgumentNullException>(() => shader.Uniform(null!));
        Throws<ArgumentNullException>(() => shader.Attribute(null!));
        Throws<ArgumentException>(() => shader.Uniform("intensity\0x"));
        Throws<ArgumentException>(() => shader.Attribute("vertexPosition\0x"));
        var uniform = shader.Uniform("intensity");
        var attribute = shader.Attribute("vertexPosition");
        if (uniform < 0 || attribute < 0)
        {
            throw new InvalidDataException("Missing shader location.");
        }

        for (int i = 0; i < 2; i++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int n = 0; n < 1_000; n++)
            {
                if (shader.Uniform("intensity") != uniform || shader.Attribute("vertexPosition") != attribute)
                {
                    throw new InvalidDataException("Unstable shader locations.");
                }
            }

            long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
            if (i != 0 && bytes != 0)
            {
                throw new InvalidOperationException($"Shader lookups allocated {bytes} bytes.");
            }
        }
        Console.WriteLine("UTF-8 shader checks passed. 1,000 warmed lookup pairs allocated 0 managed bytes.");
    }

    private static void Throws<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidOperationException($"Expected {typeof(T).Name}.");
    }
}
