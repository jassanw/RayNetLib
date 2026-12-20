using System.Numerics;

namespace RayNetLib;

public readonly ref partial struct Frame
{
    public void DrawLine3D(Vector3 start, Vector3 end, Color color)
    {
        EnsureScene();
        NativeMethods.DrawLine3D(start, end, color);
    }

    public void DrawPoint3D(Vector3 position, Color color)
    {
        EnsureScene();
        NativeMethods.DrawPoint3D(position, color);
    }

    public void DrawCircle3D(Vector3 center, float radius, Vector3 rotationAxis, float rotationAngle, Color color)
    {
        EnsureScene();
        NativeMethods.DrawCircle3D(center, radius, rotationAxis, rotationAngle, color);
    }

    public void DrawTriangle3D(Vector3 v1, Vector3 v2, Vector3 v3, Color color)
    {
        EnsureScene();
        NativeMethods.DrawTriangle3D(v1, v2, v3, color);
    }

    public unsafe void DrawTriangleStrip3D(ReadOnlySpan<Vector3> points, Color color)
    {
        EnsureScene();
        if (points.Length < 3)
        {
            return;
        }

        fixed (Vector3* buffer = points)
        {
            NativeMethods.DrawTriangleStrip3D(buffer, points.Length, color);
        }
    }

    public void DrawCube(Vector3 position, float width, float height, float length, Color color)
    {
        EnsureScene();
        NativeMethods.DrawCube(position, width, height, length, color);
    }

    public void DrawCube(Vector3 position, Vector3 size, Color color)
    {
        EnsureScene();
        NativeMethods.DrawCubeV(position, size, color);
    }

    public void DrawCubeWires(Vector3 position, float width, float height, float length, Color color)
    {
        EnsureScene();
        NativeMethods.DrawCubeWires(position, width, height, length, color);
    }

    public void DrawCubeWires(Vector3 position, Vector3 size, Color color)
    {
        EnsureScene();
        NativeMethods.DrawCubeWiresV(position, size, color);
    }

    public void DrawSphere(Vector3 center, float radius, Color color)
    {
        EnsureScene();
        NativeMethods.DrawSphere(center, radius, color);
    }

    public void DrawSphere(Vector3 center, float radius, int rings, int slices, Color color)
    {
        EnsureScene();
        ArgumentOutOfRangeException.ThrowIfLessThan(slices, 3);
        if (rings < 1 || rings > int.MaxValue - 2)
        {
            throw new ArgumentOutOfRangeException(nameof(rings));
        }

        NativeMethods.DrawSphereEx(center, radius, rings, slices, color);
    }

    public void DrawSphereWires(Vector3 center, float radius, int rings, int slices, Color color)
    {
        EnsureScene();
        ArgumentOutOfRangeException.ThrowIfLessThan(slices, 3);
        if (rings < 1 || rings > int.MaxValue - 2)
        {
            throw new ArgumentOutOfRangeException(nameof(rings));
        }

        NativeMethods.DrawSphereWires(center, radius, rings, slices, color);
    }

    public void DrawCylinder(Vector3 position, float radiusTop, float radiusBottom,
        float height, int slices, Color color)
    {
        EnsureScene();
        ArgumentOutOfRangeException.ThrowIfLessThan(slices, 3);
        NativeMethods.DrawCylinder(position, radiusTop, radiusBottom, height, slices, color);
    }

    public void DrawCylinder(Vector3 start, Vector3 end, float startRadius, float endRadius, int sides, Color color)
    {
        EnsureScene();
        ArgumentOutOfRangeException.ThrowIfLessThan(sides, 3);
        NativeMethods.DrawCylinderEx(start, end, startRadius, endRadius, sides, color);
    }

    public void DrawCylinderWires(Vector3 position, float radiusTop, float radiusBottom,
        float height, int slices, Color color)
    {
        EnsureScene();
        ArgumentOutOfRangeException.ThrowIfLessThan(slices, 3);
        NativeMethods.DrawCylinderWires(position, radiusTop, radiusBottom, height, slices, color);
    }

    public void DrawCylinderWires(Vector3 start, Vector3 end, float startRadius,
        float endRadius, int sides, Color color)
    {
        EnsureScene();
        ArgumentOutOfRangeException.ThrowIfLessThan(sides, 3);
        NativeMethods.DrawCylinderWiresEx(start, end, startRadius, endRadius, sides, color);
    }

    public void DrawCapsule(Vector3 start, Vector3 end, float radius, int slices, int rings, Color color)
    {
        EnsureScene();
        ArgumentOutOfRangeException.ThrowIfLessThan(slices, 3);
        if (rings < 1 || rings > int.MaxValue - 2)
        {
            throw new ArgumentOutOfRangeException(nameof(rings));
        }

        NativeMethods.DrawCapsule(start, end, radius, slices, rings, color);
    }

    public void DrawCapsuleWires(Vector3 start, Vector3 end, float radius, int slices, int rings, Color color)
    {
        EnsureScene();
        ArgumentOutOfRangeException.ThrowIfLessThan(slices, 3);
        if (rings < 1 || rings > int.MaxValue - 2)
        {
            throw new ArgumentOutOfRangeException(nameof(rings));
        }

        NativeMethods.DrawCapsuleWires(start, end, radius, slices, rings, color);
    }

    public void DrawPlane(Vector3 center, Vector2 size, Color color)
    {
        EnsureScene();
        NativeMethods.DrawPlane(center, size, color);
    }

    public void DrawRay(Ray ray, Color color)
    {
        EnsureScene();
        NativeMethods.DrawRay(ray.Native, color);
    }

    public void DrawGrid(int slices, float spacing)
    {
        EnsureScene();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(slices);
        NativeMethods.DrawGrid(slices, spacing);
    }
}
