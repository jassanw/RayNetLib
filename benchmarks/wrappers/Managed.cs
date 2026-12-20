#!/usr/bin/env dotnet
#:property PublishAot=false
#:property AllowUnsafeBlocks=true
#:ref ../../RayNetLib.cs
#:include Polygon.cs

using System.Numerics;
using RayNetLib;

internal static class Binding
{
    public static bool Contains(Vector2[] polygon, Vector2 point)
    {
        return Collision.ContainsPoint(polygon, point);
    }
}
