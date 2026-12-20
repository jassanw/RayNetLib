# Models and animation

Create meshes on the [window thread](Desktop.md). Once `mesh.ToModel()` succeeds, the model owns the mesh's CPU and GPU data. You can still dispose the original mesh, but you cannot use it again.

```csharp
using System.Numerics;
using RayNetLib;

using var window = new Window(800, 450, "Mesh");
using var mesh = window.CreateCube(new(2, 1, 1));
using var model = mesh.ToModel();
var camera = new Camera3D(new(4, 3, 6), Vector3.Zero, Vector3.UnitY);

while (!window.ShouldClose)
{
	using var frame = window.BeginFrame(Color.Black);
	using var scene = frame.Begin3D(camera);
	frame.DrawModel(model, Vector3.Zero, 1, Color.White);
	frame.DrawBounds(model.Bounds, new Color(35, 200, 190));
}
```

## Meshes and materials

`UploadTriangles` takes complete triangles. For each optional attribute, supply one value per vertex or omit the attribute. `UpdatePositions` changes both CPU and GPU positions, so bounds and ray queries reflect the update.

Materials borrow assigned shaders and textures. Keep them alive through the last frame that uses them. Release GPU resources between frames. Dispose each material returned by `LoadMaterials`.

For `frame.DrawInstances`, assign a vertex shader that uses `in mat4 instanceTransform`. Pass a span of `Matrix4x4` transforms. raylib allocates a native instance buffer per call. See the [instancing example](../tests/ModelChecks.cs).

## Animation

Load trusted assets with `window.LoadModel(path)` and `window.LoadAnimations(path)`. Dispose both results. Use clips from the same rig. Matching bone counts alone cannot establish compatibility.

Pass nonnegative frame indices. Fractional values interpolate between frames and indices wrap at the clip length. For example, `model.Animate(clips, 0, 1.5f)` samples halfway between frames 1 and 2. To blend two clips, use `model.Blend(clips, 0, 0, 1, 2, 0.5f)`. The blend amount ranges from 0 to 1.

## Mesh export

OBJ export requires UVs and normals for every vertex. raylib reserves fixed space per number. Keep position components within ±999 and UV and normal components within ±9. C source export must fit raylib's 64 MiB buffer.
