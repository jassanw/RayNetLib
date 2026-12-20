#!/usr/bin/env dotnet
#:property PublishAot=true
#:package RayNetLib@0.1.0-alpha.2

using RayNetLib;
using System.Numerics;

ReadOnlySpan<Vector2> square = [new(0, 0), new(8, 0), new(8, 8), new(0, 8)];
if (!Collision.ContainsPoint(square, new Vector2(3, 4)) ||
    Collision.ContainsPoint(square, new Vector2(12, 8)))
    throw new InvalidOperationException("Polygon interop failed.");

using var image = Image.Solid(4, 4, Color.White);
if (image[2, 1] != Color.White) throw new InvalidOperationException("Image readback failed.");
Console.WriteLine("Native AOT polygon and image smoke passed.");
