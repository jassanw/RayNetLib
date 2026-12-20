#!/usr/bin/env dotnet
#:property PublishAot=false
#:property AllowUnsafeBlocks=true
#:package Raylib-cs@8.1.0
#:include Polygon.cs

using System.Numerics;
using Raylib_cs;

internal static class Binding
{
    public static unsafe bool Contains(Vector2[] polygon, Vector2 point)
    {
        fixed (Vector2* points = polygon)
            return Raylib.CheckCollisionPointPoly(point, points, polygon.Length);
    }
}
