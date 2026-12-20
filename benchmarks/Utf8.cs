#!/usr/bin/env dotnet
#:property PublishAot=false
#:ref ../RayNetLib.cs

using System.Diagnostics;
using RayNetLib;

// One process per variant. Keep setup and result validation outside the timed loop.
using var window = new Window(64, 64, "UTF-8 probe", WindowFlags.Hidden);
using var shader = window.CompileShader(null, """
    #version 330
    uniform float intensity;
    out vec4 finalColor;
    void main() { finalColor = vec4(intensity); }
    """);
int uniform = shader.Uniform("intensity");
int attribute = shader.Attribute("vertexPosition");
if (uniform < 0 || attribute < 0)
{
    throw new InvalidDataException("Missing shader location.");
}

Measure("locations", 100_000, () => shader.Uniform("intensity") + shader.Attribute("vertexPosition") + 1,
    uniform + attribute + 1);
Lines("short", "Score • 42\nPress ▶");
Lines("long", new string('é', 256) + "\nPress ▶");

static void Lines(string name, string input)
{
    if (!Text.Lines(input).SequenceEqual(input.Split('\n')))
    {
        throw new InvalidDataException("Line mismatch.");
    }

    Measure(name, 20_000, () =>
    {
        var lines = Text.Lines(input);
        return lines[0].Length + lines[1].Length;
    }, input.Length - 1);
}

static void Measure(string name, int iterations, Func<int> operation, int expected)
{
    for (int i = 0; i < 10_000; i++)
    {
        if (operation() != expected)
        {
            throw new InvalidDataException(name);
        }
    }

    long sum = 0;
    long before = GC.GetAllocatedBytesForCurrentThread();
    long start = Stopwatch.GetTimestamp();
    for (int i = 0; i < iterations; i++)
    {
        sum += operation();
    }

    var elapsed = Stopwatch.GetElapsedTime(start);
    long bytes = GC.GetAllocatedBytesForCurrentThread() - before;
    if (sum != expected * (long)iterations)
    {
        throw new InvalidDataException(name);
    }

    Console.WriteLine(FormattableString.Invariant($"utf8,{name},{iterations},{sum},{bytes / (double)iterations:F2},{elapsed.TotalNanoseconds / iterations:F2}"));
}
