#!/usr/bin/env dotnet
#:property PublishAot=true
#:package RayNetLib@1.1.0

using RayNetLib;
using System.Numerics;

ReadOnlySpan<Vector2> square = [new(0, 0), new(8, 0), new(8, 8), new(0, 8)];
if (!Collision.ContainsPoint(square, new Vector2(3, 4)) ||
    Collision.ContainsPoint(square, new Vector2(12, 8)))
{
    throw new InvalidOperationException("Polygon interop failed.");
}

if (Color.FromRgba(0xF1325476u) != new Color(0xF1, 0x32, 0x54, 0x76) ||
    new Color(0x89, 0xAB, 0xCD, 0).ToRgba() != 0x89ABCD00u)
{
    throw new InvalidOperationException("Packed color conversion failed.");
}

using var image = Image.Solid(5, 3, Color.White);
if (image[2, 1] != Color.White)
{
    throw new InvalidOperationException("Image readback failed.");
}

image.Invert();
image.ReplaceColor(Color.Black, new Color(42, 9, 37, 10));
if (image[0, 0] != new Color(42, 9, 37, 10) || image[4, 2] != image[0, 0])
{
    throw new InvalidOperationException("RGBA edit failed.");
}

image.EditRgba(static pixels => pixels[0] = Color.White);
if (image[0, 0] != Color.White)
{
    throw new InvalidOperationException("Scoped pixel edit failed.");
}

Console.WriteLine("Native AOT polygon, image and RGBA edit smoke passed.");
