#!/usr/bin/env dotnet
#:property PublishAot=false
#:ref ../RayNetLib.cs

using System.Numerics;
using RayNetLib;

using var window = new Window(800, 450, "RayNetLib");
window.SetTargetFps(60);
ReadOnlySpan<Vector2> triangle = [new(400, 80), new(610, 360), new(190, 360), new(400, 80)];

while (!window.ShouldClose)
{
    var mouse = window.MousePosition;
    var inside = Collision.ContainsPoint(triangle[..3], mouse);
    using var frame = window.BeginFrame(new Color(23, 29, 44));
    frame.DrawLineStrip(triangle, Color.White);
    frame.DrawCircle(mouse, 9, inside ? new Color(70, 226, 175) : new Color(251, 166, 78));
    frame.DrawText("Move the pointer into the triangle", 24, 24, 20, Color.White);
}
