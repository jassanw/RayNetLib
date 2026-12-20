#!/usr/bin/env dotnet
#:property PublishAot=false
#:ref ../RayNetLib.cs

using System.Numerics;
using RayNetLib;

using var window = new Window(800, 450, "RayNetLib | Studio");
using var checker = Image.Checkerboard(128, 128, 16, 16, new Color(25, 69, 87), new Color(55, 207, 184));
using var texture = window.Upload(checker);
using var cube = window.CreateCube(new(2, 2, 2));
using var surface = window.CreateMaterial();
surface.SetTexture(MaterialMap.Albedo, texture);
var camera = new Camera3D(new(4, 3, 5), Vector3.Zero, Vector3.UnitY);
var background = new Color(15, 24, 38);
bool paused = false;
float angle = 0;
int frames = 0;
bool smoke = args.Contains("--smoke");
window.SetTargetFps(60);

while (!window.ShouldClose)
{
    if (window.IsKeyPressed(Key.Space))
    {
        paused = !paused;
    }

    if (!paused)
    {
        angle += window.FrameTime;
    }

    using (var frame = window.BeginFrame(background))
    {
        using (frame.Begin3D(camera))
        {
            frame.DrawGrid(12, 1);
            frame.DrawMesh(cube, surface, Matrix4x4.CreateRotationY(angle));
        }
        frame.DrawTextUtf8("SPACE  Pause or resume"u8, 24, 24, 18, Color.White);
        frame.DrawCircle(window.MousePosition, 6, new Color(255, 182, 96));
    }
    if (smoke && ++frames == 5)
    {
        break;
    }
}
