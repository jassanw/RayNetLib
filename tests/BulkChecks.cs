using System.Numerics;
using System.Runtime.InteropServices;
using RayNetLib;

internal static class BulkChecks
{
    public static void Run()
    {
        var random = new Random(713);
        for (int length = 0; length <= 65; length++)
        {
            var pcm = new short[length];
            random.NextBytes(MemoryMarshal.AsBytes(pcm.AsSpan()));
            var points = new Vector2[length];
            for (int i = 0; i < length; i++)
            {
                points[i] = new(random.NextSingle() * 12 - 6, random.NextSingle() * 12 - 6);
            }

            CheckAudio(pcm);
            CheckGeometry(points);
            CheckCameraBatch(new(new(30, 12), new(-1, 18), 35, -2.25f), points);
        }
        CheckAudio([short.MinValue, short.MaxValue, 0, 1, -1, 127, -128, short.MaxValue, short.MinValue]);
        CheckGeometry([new(-0f, +0f), new(float.NaN, 1), new(float.PositiveInfinity, float.NegativeInfinity)]);
        Vector2[] overlap = new Vector2[4];
        Reject(() => Transform2D.Points(overlap.AsSpan(0, 3), default, overlap.AsSpan(1)));
        Reject(() => Transform2D.Directions(overlap.AsSpan(1), default, overlap));
        Reject(() => Transform2D.Points(overlap, default, overlap.AsSpan(0, 2)));
        var camera = new Camera2D(new(45, 21), new(17, -40), 31.5f, 0.75f);
        // Single-point method groups must still infer a delegate without an explicit type.
        var project = camera.WorldToScreen;
        var unproject = camera.ScreenToWorld;
        Equal(project(Vector2.One), camera.WorldToScreen(Vector2.One));
        Equal(unproject(Vector2.One), camera.ScreenToWorld(Vector2.One));
        Reject(() => camera.WorldToScreenBatch(overlap.AsSpan(0, 3), overlap.AsSpan(1)));
        Reject(() => camera.ScreenToWorldBatch(overlap.AsSpan(1), overlap));
        Reject(() => camera.WorldToScreenBatch(overlap, overlap.AsSpan(0, 3)));
        Reject(() => camera.ScreenToWorldBatch(overlap, overlap.AsSpan(0, 3)));
        Reject(() => default(Camera2D).WorldToScreenBatch(overlap, overlap));
        Reject(() => default(Camera2D).ScreenToWorldBatch(overlap, overlap));
        CheckCameraBatch(camera, [Vector2.One, new(float.NaN, 1), new(2, float.PositiveInfinity)]);
        CheckCameraBatch(camera with { Zoom = float.Epsilon }, [Vector2.Zero, Vector2.One]);
        CheckCameraBatch(camera with { Zoom = float.MaxValue }, [Vector2.Zero, Vector2.One]);
        CheckSegmentSearch();
        Console.WriteLine("Batch camera transforms and segment search matched single calls.");
        float[] audio = [1, 2];
        Reject(() => AudioSamples.ConvertPcm16(MemoryMarshal.Cast<float, short>(audio)[..2], audio));
        Reject(() => AudioSamples.ConvertPcm16([1, 2, 3], audio));
        foreach (float gain in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
        {
            Reject(() => AudioSamples.ApplyGain(audio, gain));
        }

        if (audio[0] != 1 || audio[1] != 2)
        {
            throw new InvalidDataException("Invalid audio input wrote output.");
        }

        Rect bounds = new(1, 2, 4, 6);
        Vector2[] edges = [new(5, 2), new(1, 8), new(float.NaN, 2), new(1, float.NaN), new(1, 2), new(3, 3)];
        foreach (var rectangle in new[] { bounds, new Rect(1, 2, 0, 2), new Rect(5, 5, -3, -3), default })
        {
            for (int start = 0; start <= edges.Length; start++)
            {
                CheckCollision(rectangle, edges.AsSpan(start));
            }
        }

        Console.WriteLine("Bulk audio, transforms and rectangle searches passed.");
    }

    private static void CheckCameraBatch(Camera2D camera, Vector2[] points)
    {
        var output = new Vector2[points.Length + 2];
        foreach (bool inverse in new[] { false, true })
        {
            output.AsSpan().Fill(Vector2.One);
            var inPlace = points.ToArray();
            if (inverse)
            {
                camera.ScreenToWorldBatch(points, output.AsSpan(1));
                camera.ScreenToWorldBatch(inPlace, inPlace);
            }
            else
            {
                camera.WorldToScreenBatch(points, output.AsSpan(1));
                camera.WorldToScreenBatch(inPlace, inPlace);
            }

            for (int i = 0; i < points.Length; i++)
            {
                var expected = inverse ? camera.ScreenToWorld(points[i]) : camera.WorldToScreen(points[i]);
                Equal(output[i + 1], expected);
                Equal(inPlace[i], expected);
            }

            if (output[0] != Vector2.One || output[^1] != Vector2.One)
            {
                throw new InvalidDataException("Camera transform overrun.");
            }
        }
    }

    private static void CheckSegmentSearch()
    {
        var misses = (new Vector2(2, -1), new Vector2(2, 1));
        var segments = new (Vector2 Start, Vector2 End)[65];
        Array.Fill(segments, misses);
        segments[1] = (new(0.5f, -1), new(0.5f, 1));
        int aliased = Collision.IndexOfIntersectingSegment(Vector2.Zero, Vector2.UnitX,
            segments.AsSpan(0, 2), out segments[1].Start);
        if (aliased != 1 || segments[1].Start != new Vector2(0.5f, 0))
        {
            throw new InvalidDataException($"Aliased intersection was {segments[1].Start} at index {aliased}.");
        }

        segments[1] = misses;
        for (int length = 0; length <= segments.Length; length++)
        {
            var slice = segments.AsSpan(0, length);
            Compare(Vector2.Zero, Vector2.UnitX, slice);
            for (int index = 0; index < length; index++)
            {
                slice[index] = (Vector2.UnitX, Vector2.One);
                if (index + 1 < length)
                {
                    slice[index + 1] = (new(0.25f, -1), new(0.25f, 1));
                }

                Compare(Vector2.Zero, Vector2.UnitX, slice);
                slice.Fill(misses);
            }
        }

        const float epsilon = 1f / (1 << 23);
        Compare(Vector2.Zero, Vector2.UnitX,
        [
            (Vector2.Zero, Vector2.Zero),
            (Vector2.Zero, Vector2.UnitX),
            (Vector2.Zero, new(0, float.NaN)),
            (Vector2.UnitX, new(1, MathF.BitDecrement(epsilon))),
            (Vector2.UnitX, new(1, -epsilon)),
            (Vector2.Zero, Vector2.One),
            (Vector2.Zero, Vector2.One),
            (Vector2.Zero, Vector2.One)
        ]);

        var random = new Random(89);
        Vector2 Point() => new(random.NextSingle() * 200 - 100, random.NextSingle() * 200 - 100);
        for (int trial = 0; trial < 512; trial++)
        {
            foreach (ref var segment in segments.AsSpan())
            {
                segment = (Point(), Point());
            }

            Compare(Point(), Point(), segments.AsSpan(trial % segments.Length));
        }

        static void Compare(Vector2 start, Vector2 end, ReadOnlySpan<(Vector2 Start, Vector2 End)> candidates)
        {
            int expected = -1;
            Vector2 point = default;
            for (int i = 0; i < candidates.Length; i++)
            {
                var segment = candidates[i];
                if (Collision.TryIntersectSegments(start, end, segment.Start, segment.End, out point))
                {
                    expected = i;
                    break;
                }
            }

            int index = Collision.IndexOfIntersectingSegment(start, end, candidates, out var actual);
            if (index != expected)
            {
                throw new InvalidDataException($"Expected segment {expected}, got {index}.");
            }

            Equal(actual, point);
        }
    }


    private static void CheckAudio(short[] pcm)
    {
        var output = new float[pcm.Length + 2];
        output.AsSpan().Fill(42);
        var samples = output.AsSpan(1, pcm.Length);
        AudioSamples.ConvertPcm16(pcm, output.AsSpan(1));
        for (int i = 0; i < pcm.Length; i++)
        {
            Equal(samples[i], pcm[i] / 32768f);
        }

        if (samples.Length >= 4)
        {
            samples[0] = float.PositiveInfinity;
            samples[1] = float.NaN;
            samples[2] = -0f;
            samples[3] = 0f;
        }
        var input = samples.ToArray();
        AudioSamples.ApplyGain(samples, -1.75f);
        for (int i = 0; i < input.Length; i++)
        {
            Equal(samples[i], input[i] * -1.75f);
        }

        if (output[0] != 42 || output[^1] != 42)
        {
            throw new InvalidDataException("Audio overrun.");
        }
    }

    private static void CheckGeometry(Vector2[] points)
    {
        Matrix3x2 matrix = new(2.3f, -3, 4.1f, 7, 11, -13);
        var output = new Vector2[points.Length + 2];
        output.AsSpan().Fill(Vector2.One);
        Transform2D.Points(points, matrix, output.AsSpan(1));
        for (int i = 0; i < points.Length; i++)
        {
            Equal(output[i + 1], Vector2.Transform(points[i], matrix));
        }

        points.CopyTo(output.AsSpan(1));
        Transform2D.Directions(output.AsSpan(1, points.Length), matrix, output.AsSpan(1));
        for (int i = 0; i < points.Length; i++)
        {
            Equal(output[i + 1], Vector2.TransformNormal(points[i], matrix));
        }

        if (output[0] != Vector2.One || output[^1] != Vector2.One)
        {
            throw new InvalidDataException("Transform overrun.");
        }

        CheckCollision(new Rect(-1, -2, 3, 4), points);
        CheckCollision(new Rect(10, 10, 1, 1), points);
    }

    private static void CheckCollision(Rect bounds, ReadOnlySpan<Vector2> points)
    {
        int first = -1;
        for (int i = 0; i < points.Length; i++)
        {
            if (Collision.ContainsPoint(bounds, points[i])) { first = i; break; }
        }

        if (Collision.IndexOfContainedPoint(bounds, points) != first)
        {
            throw new InvalidDataException($"First collision differed in {points.Length} points.");
        }
    }

    private static void Equal(Vector2 actual, Vector2 expected)
    {
        Equal(actual.X, expected.X);
        Equal(actual.Y, expected.Y);
    }

    private static void Equal(float actual, float expected)
    {
        if (float.IsNaN(actual) && float.IsNaN(expected))
        {
            return;
        }

        if (BitConverter.SingleToInt32Bits(actual) != BitConverter.SingleToInt32Bits(expected))
        {
            throw new InvalidDataException($"Expected {expected}, got {actual}.");
        }
    }

    private static void Reject(Action action)
    {
        try { action(); }
        catch (ArgumentException) { return; }
        throw new InvalidDataException("Accepted invalid input.");
    }
}
