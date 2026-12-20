using System.Numerics;
using RayNetLib;

public static class ModelChecks
{
    private static void CheckGenerators(Window window)
    {
        using var map = Image.Solid(4, 4, Color.White);
        using var polygon = window.CreatePolygon(5, 2);
        using var plane = window.CreatePlane(2, 2, 3, 3);
        using var sphere = window.CreateSphere(1, 8, 12);
        using var half = window.CreateSphere(1, 8, 12, hemisphere: true);
        using var cylinder = window.CreateCylinder(1, 2, 12);
        using var cone = window.CreateCone(1, 2, 12);
        using var torus = window.CreateTorus(0.3f, 1, 12, 12);
        using var knot = window.CreateKnot(1, 1, 16, 8);
        using var terrain = window.CreateHeightmap(map, new(3, 1, 3));
        using var cubes = window.CreateCubicMap(map, Vector3.One);
        foreach (var mesh in new[] { polygon, plane, sphere, half, cylinder, cone, torus, knot, terrain, cubes })
        {
            if (mesh.TriangleCount <= 0 || !(mesh.Bounds.Max.X > mesh.Bounds.Min.X))
            {
                throw new Exception("Invalid generated geometry.");
            }
        }
        var hit = plane.Intersect(new Ray(Vector3.UnitY, -Vector3.UnitY), Matrix4x4.Identity);
        if (!hit.Hit || !(MathF.Abs(hit.Distance - 1) < 0.001f))
        {
            throw new Exception("Mesh picking failed.");
        }

        var dir = Directory.CreateTempSubdirectory("RayNetLib-mesh-");
        try
        {
            var obj = Path.Join(dir.FullName, "plane.obj");
            var code = Path.Join(dir.FullName, "plane.h");
            using var positionsOnly = window.UploadTriangles([Vector3.Zero, Vector3.UnitX, Vector3.UnitY]);
            try { positionsOnly.Export(obj); throw new Exception("Missing OBJ attributes accepted."); }
            catch (InvalidOperationException) { }
            plane.Export(obj);
            plane.Export(code, asCode: true);
            if (!File.ReadLines(obj).Any(line => line.StartsWith("v ", StringComparison.Ordinal)) ||
                new FileInfo(code).Length == 0)
            {
                throw new Exception("Empty mesh export.");
            }

            var mtl = Path.Join(dir.FullName, "surface.mtl");
            File.WriteAllText(mtl, "newmtl test\nKd 1 0 0\n");
            var materials = window.LoadMaterials(mtl);
            try
            {
                if (materials.Length != 1)
                {
                    throw new Exception("Material count mismatch.");
                }
            }
            finally
            {
                foreach (var material in materials)
                {
                    material.Dispose();
                }
            }
        }
        finally { dir.Delete(recursive: true); }
    }

    public static void Windowed(Window window)
    {
        CheckGenerators(window);
        using var mesh = window.CreateCube(new(2, 4, 6));
        if (mesh.Bounds.Min != new Vector3(-1, -2, -3) || mesh.Bounds.Max != new Vector3(1, 2, 3))
        {
            throw new Exception("Wrong cube bounds.");
        }

        using var model = mesh.ToModel();
        mesh.Dispose();
        try
        {
            _ = mesh.Bounds;
            throw new Exception("The transferred mesh was still usable.");
        }
        catch (ObjectDisposedException) { }
        model.SetMaterial(0, 0);
        if (model.MeshCount != 1 || model.MaterialCount != 1)
        {
            throw new Exception("Wrong model data.");
        }

        try
        {
            model.SetMaterial(1, 0);
            throw new Exception("Invalid material assignment accepted.");
        }
        catch (ArgumentOutOfRangeException) { }
        var transform = Matrix4x4.CreateScale(2, 3, 5) * Matrix4x4.CreateTranslation(1, 4, -2);
        model.Transform = transform;
        if (model.Transform != transform)
        {
            throw new Exception("Matrix round-trip failed.");
        }

        model.Transform = Matrix4x4.Identity;

        using var triangle = window.UploadTriangles([Vector3.Zero, Vector3.UnitX, Vector3.UnitY],
            [Vector2.Zero, Vector2.UnitX, Vector2.UnitY], [Vector3.UnitZ, Vector3.UnitZ, Vector3.UnitZ], dynamic: true);
        triangle.UpdatePositions([new(2, 0, 0)], 1);
        if (triangle.Bounds.Max.X != 2)
        {
            throw new Exception("Mesh positions unchanged.");
        }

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
            frame.DrawModel(model, Vector3.Zero, 1, Color.White, wireframe: true);
            frame.DrawModel(model, Vector3.Zero, Vector3.UnitY, 30, Vector3.One, Color.White);
            frame.DrawModel(model, Vector3.Zero, Vector3.UnitY, 30, Vector3.One, Color.White, wireframe: true);
            frame.DrawBillboard(camera, texture, new Rect(0, 0, 4, 4), Vector3.Zero, Vector2.One, Color.White);
            frame.DrawBillboard(camera, texture, new Rect(0, 0, 4, 4), Vector3.Zero, Vector3.UnitY,
                Vector2.One, Vector2.Zero, 0, Color.White);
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
