using System.Numerics;
using RayNetLib;

public static class ModelChecks
{
    public static void Windowed(Window window)
    {
        using var mesh = window.CreateCube(new(2, 4, 6));
        if (mesh.Bounds.Min != new Vector3(-1, -2, -3) || mesh.Bounds.Max != new Vector3(1, 2, 3))
            throw new Exception("Wrong cube bounds.");
        using var model = mesh.ToModel();
        mesh.Dispose();
        try
        {
            _ = mesh.Bounds;
            throw new Exception("The transferred mesh was still usable.");
        }
        catch (ObjectDisposedException) { }
        model.SetMaterial(0, 0);
        if (model.MeshCount != 1 || model.MaterialCount != 1) throw new Exception("Wrong model data.");
        try
        {
            model.SetMaterial(1, 0);
            throw new Exception("Invalid material assignment accepted.");
        }
        catch (ArgumentOutOfRangeException) { }
        var transform = Matrix4x4.CreateScale(2, 3, 5) * Matrix4x4.CreateTranslation(1, 4, -2);
        model.Transform = transform;
        if (model.Transform != transform) throw new Exception("Matrix round-trip failed.");
        model.Transform = Matrix4x4.Identity;

        using var triangle = window.UploadTriangles([Vector3.Zero, Vector3.UnitX, Vector3.UnitY],
            [Vector2.Zero, Vector2.UnitX, Vector2.UnitY], [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ], dynamic: true);
        triangle.UpdatePositions([new(2, 0, 0)], 1);
        if (triangle.Bounds.Max.X != 2) throw new Exception("Mesh positions unchanged.");
        try
        {
            triangle.UpdatePositions([Vector3.One], 3);
            throw new Exception("Invalid mesh upload.");
        }
        catch (ArgumentOutOfRangeException) { }
        triangle.GenerateTangents();
        using var surface = window.CreateMaterial();
        using var image = Image.Solid(4, 4, Color.White);
        using var texture = window.Upload(image);
        surface.SetTexture(MaterialMap.Albedo, texture);
        var camera = new Camera3D(new(0, 0, 10), Vector3.Zero, Vector3.UnitY);
        using (var frame = window.BeginFrame(Color.Black))
        {
            using var scene = frame.Begin3D(camera);
            frame.DrawModel(model, Vector3.Zero, 1, Color.White);
            try
            {
                model.Dispose();
                throw new Exception("Released a model inside an active frame.");
            }
            catch (InvalidOperationException) { }
            frame.DrawBounds(model.Bounds, Color.White);
            frame.DrawMesh(triangle, surface, Matrix4x4.Identity);
            frame.DrawBillboard(camera, texture, Vector3.Zero, 1, Color.White);
        }
        const string vertex = """
            #version 330
            in vec3 vertexPosition;
            in mat4 instanceTransform;
            uniform mat4 mvp;
            void main() { gl_Position = mvp * instanceTransform * vec4(vertexPosition, 1.0); }
            """;
        const string fragment = """
            #version 330
            out vec4 finalColor;
            void main() { finalColor = vec4(1.0,0.0,0.0,1.0); }
            """;
        using var shader = window.CompileShader(vertex, fragment);
        surface.SetShader(shader);
        using (var frame = window.BeginFrame(Color.Black))
        {
            using var scene = frame.Begin3D(camera);
            frame.DrawInstances(triangle, surface, [Matrix4x4.Identity, Matrix4x4.CreateTranslation(-2, 0, 0)]);
        }
        texture.Dispose();
        try
        {
            using var frame = window.BeginFrame(Color.Black);
            using var scene = frame.Begin3D(camera);
            frame.DrawMesh(triangle, surface, Matrix4x4.Identity);
            throw new Exception("A disposed texture was used.");
        }
        catch (ObjectDisposedException) { }
        Console.WriteLine("Mesh upload, ownership transfer, materials and instancing passed.");
    }
}
