using System.Numerics;
using N = RayNetLib.Interop;

namespace RayNetLib;

public sealed unsafe class Mesh : IDisposable
{
    private N.Mesh _mesh;
    internal Window Owner { get; }

    internal Mesh(Window window, N.Mesh mesh)
    {
        if (mesh.vertices == null || mesh.vertexCount <= 0 || mesh.vboId == null || mesh.vboId[0] == 0)
        {
            NativeMethods.UnloadMesh(mesh);
            throw new InvalidOperationException("Mesh generation or upload failed.");
        }
        Owner = window;
        _mesh = mesh;
        window.Track(this);
    }

    internal N.Mesh Native
    {
        get
        {
            Owner.EnsureOpen();
            ObjectDisposedException.ThrowIf(_mesh.vertices == null, this);
            return _mesh;
        }
    }

    public int VertexCount => Native.vertexCount;
    public int TriangleCount => Native.triangleCount;
    public BoundingBox Bounds => BoundingBox.FromNative(NativeMethods.GetMeshBoundingBox(Native));

    public void UpdatePositions(ReadOnlySpan<Vector3> vertices, int firstVertex = 0)
    {
        var mesh = Native;
        ArgumentOutOfRangeException.ThrowIfNegative(firstVertex);
        if (firstVertex > mesh.vertexCount - vertices.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(vertices));
        }

        if (vertices.IsEmpty)
        {
            return;
        }

        fixed (Vector3* data = vertices)
        {
            NativeMethods.UpdateMeshBuffer(mesh, 0, data, checked(vertices.Length * sizeof(Vector3)), checked(firstVertex * sizeof(Vector3)));
        }

        vertices.CopyTo(new Span<Vector3>(mesh.vertices, mesh.vertexCount).Slice(firstVertex));
    }

    public void GenerateTangents()
    {
        var mesh = Native;
        if (mesh.normals == null || mesh.texcoords == null)
        {
            throw new InvalidOperationException("Tangents require normals and texture coordinates.");
        }

        fixed (N.Mesh* current = &_mesh)
        {
            NativeMethods.GenMeshTangents(current);
        }
    }

    public RayHit Intersect(Ray ray, Matrix4x4 transform) =>
        RayHit.FromNative(NativeMethods.GetRayCollisionMesh(ray.Native, Native, NativeConvert.Matrix(transform)));

    public void Export(string path, bool asCode = false)
    {
        var mesh = Native;
        if (asCode)
        {
            // raylib writes decimal literals to a fixed 64 MiB C source buffer.
            if (mesh.vertexCount * 720L + mesh.triangleCount * 24L + 8192 > 64 * 1024 * 1024)
            {
                throw new InvalidOperationException("Mesh exceeds the safe native C source export size.");
            }
        }
        else
        {
            // The OBJ exporter always reads UVs and normals and estimates a fixed width per number.
            if (mesh.texcoords == null || mesh.normals == null ||
                (long)mesh.vertexCount * 110 + (long)mesh.triangleCount * 105 + 1000 > int.MaxValue)
            {
                throw new InvalidOperationException("OBJ export requires UVs, normals and a representable output size.");
            }

            CheckRange(mesh.vertices, mesh.vertexCount * 3, 999);
            CheckRange(mesh.texcoords, mesh.vertexCount * 2, 9);
            CheckRange(mesh.normals, mesh.vertexCount * 3, 9);
        }
        fixed (byte* name = Utf8.Encode(path))
        {
            if (!(asCode ? NativeMethods.ExportMeshAsCode(mesh, name) : NativeMethods.ExportMesh(mesh, name)))
            {
                throw new IOException("Mesh export failed.");
            }
        }

        static void CheckRange(float* values, int count, float limit)
        {
            for (int i = 0; i < count; i++)
            {
                if (!(MathF.Abs(values[i]) <= limit))
                {
                    throw new InvalidOperationException("Value exceeds the native OBJ exporter's field width.");
                }
            }
        }
    }

    public Model ToModel()
    {
        var model = NativeMethods.LoadModelFromMesh(Native);
        _mesh = default;
        Owner.Untrack(this);
        return new Model(Owner, model);
    }

    public void Dispose()
    {
        if (_mesh.vertices == null)
        {
            return;
        }

        Owner.EnsureGpuRelease(this);
        NativeMethods.UnloadMesh(_mesh);
        _mesh = default;
        Owner.Untrack(this);
    }
}

public sealed partial class Window
{
    private static float Positive(float value)
    {
        if (!float.IsFinite(value) || value <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(value));
        }

        return value;
    }

    private static int Segments(int value, int minimum = 3)
    {
        if (value < minimum || value > 4096)
        {
            throw new ArgumentOutOfRangeException(nameof(value));
        }

        return value;
    }

    private static void CheckGrid(int rows, int columns, int min)
    {
        Segments(rows, min);
        Segments(columns, min);
        if ((rows + 1) * (columns + 1) > 65536)
        {
            throw new ArgumentOutOfRangeException(nameof(rows), "Mesh exceeds the 16-bit index range.");
        }
    }

    public Mesh CreateCube(Vector3 size)
    {
        EnsureOpen();
        return new(this, NativeMethods.GenMeshCube(Positive(size.X), Positive(size.Y), Positive(size.Z)));
    }

    public Mesh CreatePlane(float width, float length, int columns = 1, int rows = 1)
    {
        EnsureOpen();
        CheckGrid(rows, columns, 1);
        return new(this, NativeMethods.GenMeshPlane(Positive(width), Positive(length), columns, rows));
    }

    public Mesh CreatePolygon(int sides, float radius)
    {
        EnsureOpen();
        return new(this, NativeMethods.GenMeshPoly(Segments(sides), Positive(radius)));
    }

    public Mesh CreateSphere(float radius, int rings, int slices, bool hemisphere = false)
    {
        EnsureOpen();
        CheckGrid(rings, slices, 3);
        return new(this, hemisphere ? NativeMethods.GenMeshHemiSphere(Positive(radius), rings, slices)
            : NativeMethods.GenMeshSphere(Positive(radius), rings, slices));
    }

    public Mesh CreateCylinder(float radius, float height, int slices)
    {
        EnsureOpen();
        return new(this, NativeMethods.GenMeshCylinder(Positive(radius), Positive(height), Segments(slices)));
    }

    public Mesh CreateCone(float radius, float height, int slices)
    {
        EnsureOpen();
        return new(this, NativeMethods.GenMeshCone(Positive(radius), Positive(height), Segments(slices)));
    }

    public Mesh CreateTorus(float radius, float size, int segments, int sides)
    {
        EnsureOpen();
        CheckGrid(segments, sides, 3);
        return new(this, NativeMethods.GenMeshTorus(Positive(radius), Positive(size), segments, sides));
    }

    public Mesh CreateKnot(float radius, float size, int segments, int sides)
    {
        EnsureOpen();
        CheckGrid(segments, sides, 3);
        return new(this, NativeMethods.GenMeshKnot(Positive(radius), Positive(size), segments, sides));
    }

    public Mesh CreateHeightmap(Image image, Vector3 size)
    {
        EnsureOpen();
        var source = image.Native;
        if (source.width < 2 || source.height < 2 || (long)source.width * source.height > int.MaxValue / 72)
        {
            throw new ArgumentOutOfRangeException(nameof(image));
        }

        return new(this, NativeMethods.GenMeshHeightmap(source, size));
    }

    public Mesh CreateCubicMap(Image image, Vector3 cubeSize)
    {
        EnsureOpen();
        var source = image.Native;
        if ((long)source.width * source.height > int.MaxValue / 432)
        {
            throw new ArgumentOutOfRangeException(nameof(image));
        }

        return new(this, NativeMethods.GenMeshCubicmap(source, cubeSize));
    }

    public unsafe Mesh UploadTriangles(ReadOnlySpan<Vector3> positions, ReadOnlySpan<Vector2> textureCoordinates = default,
        ReadOnlySpan<Vector3> normals = default, bool dynamic = false)
    {
        EnsureOpen();
        if (positions.IsEmpty || positions.Length % 3 != 0 ||
            (!textureCoordinates.IsEmpty && textureCoordinates.Length != positions.Length) ||
            (!normals.IsEmpty && normals.Length != positions.Length))
        {
            throw new ArgumentException("Supply complete triangles and one entry per vertex for each optional attribute.");
        }

        N.Mesh mesh = new() { vertexCount = positions.Length, triangleCount = positions.Length / 3 };
        try
        {
            mesh.vertices = (float*)Copy(positions);
            mesh.texcoords = (float*)Copy(textureCoordinates);
            mesh.normals = (float*)Copy(normals);
            NativeMethods.UploadMesh(&mesh, dynamic);
        }
        catch
        {
            NativeMethods.UnloadMesh(mesh);
            throw;
        }
        return new Mesh(this, mesh);

        static T* Copy<T>(ReadOnlySpan<T> data) where T : unmanaged
        {
            if (data.IsEmpty)
            {
                return null;
            }

            var buffer = (T*)NativeMethods.MemAlloc((uint)checked(data.Length * sizeof(T)));
            if (buffer == null)
            {
                throw new OutOfMemoryException();
            }

            data.CopyTo(new Span<T>(buffer, data.Length));
            return buffer;
        }
    }
}
