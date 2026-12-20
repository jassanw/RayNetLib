# Models and animation

For OBJ export, supply UV coordinates and normals for every vertex. Raylib's OBJ writer assumes both arrays exist and reserves fixed space per numeric field. The wrapper rejects positions outside ±999 and UV or normal components outside ±9. C source export has a separate size limit based on raylib's 64 MiB buffer.

Create meshes on the window thread. A successful `ToModel()` transfers GPU and CPU ownership to the model. Any subsequent use of that mesh throws. Disposing a transferred mesh is harmless. The window releases outstanding GPU resources in reverse order on close.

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

- Use `UploadTriangles` for a triangle list. Supply one UV and normal per vertex or omit the whole attribute. `UpdatePositions` updates CPU and GPU positions, so subsequent bounds and ray queries see the change.
- A material borrows its assigned shader and textures. Keep them alive through the last draw. `LoadMaterials` returns individually owned materials. Dispose all elements. Release GPU resources between frames.
- For instancing, compile a vertex shader with an active `in mat4 instanceTransform` attribute and set it on the material. `DrawInstances` converts a span of `Matrix4x4` values with bounded stack space and a pooled fallback. raylib itself allocates a native instance buffer per submission.
- Load trusted assets with `window.LoadModel(path)` and `window.LoadAnimations(path)`. Animation inputs are fractional frame indices. `model.Animate(clips, 0, 1.5f)` interpolates two frames. `model.Blend(clips, 0, 0, 1, 2, 0.5f)` blends two clips. An equal bone count alone does not prove skeleton compatibility. Use clips from the same rig.
- The pinned [raylib model implementation](https://github.com/raysan5/raylib/blob/dbc56a87da87d973a9c5baa4e7438a9d20121d28/src/rmodels.c#L1170-L1226) has version-specific handling for skinning and release. RayNetLib checks skinned mesh positions without reading GPU-only bone slots, releases textures created by model loading once per ID, and frees the model's separate pose and bone matrices. Revisit these decisions before changing the native version.
