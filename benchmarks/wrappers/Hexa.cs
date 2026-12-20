#!/usr/bin/env dotnet
#:property PublishAot=false
#:property AllowUnsafeBlocks=true
#:package Hexa.NET.Raylib@1.2.2
#:include Polygon.cs

using System.Numerics;
using Hexa.NET.Raylib;

internal static class Binding
{
    public static unsafe bool Contains(Vector2[] polygon, Vector2 point)
    {
        fixed (Vector2* points = polygon)
            return Raylib.CheckCollisionPointPoly(point, points, polygon.Length);
    }
}
