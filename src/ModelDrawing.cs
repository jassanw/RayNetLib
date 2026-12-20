using System.Buffers;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;
using N = RayNetLib.Interop;

namespace RayNetLib;

public readonly ref partial struct Frame
{
    public void DrawModel(Model model, Vector3 position, float scale, Color tint, bool wireframe = false)
    {
        EnsureScene();
        if (wireframe)
        {
            NativeMethods.DrawModelWires(model.Native, position, scale, tint);
        }
        else
        {
            NativeMethods.DrawModel(model.Native, position, scale, tint);
        }
    }

    public void DrawModel(Model model, Vector3 position, Vector3 axis, float angle, Vector3 scale,
        Color tint, bool wireframe = false)
    {
        EnsureScene();
        if (wireframe)
        {
            NativeMethods.DrawModelWiresEx(model.Native, position, axis, angle, scale, tint);
        }
        else
        {
            NativeMethods.DrawModelEx(model.Native, position, axis, angle, scale, tint);
        }
    }

    public void DrawBounds(BoundingBox bounds, Color color)
    {
        EnsureScene();
        NativeMethods.DrawBoundingBox(bounds.Native, color);
    }

    public void DrawBillboard(Camera3D camera, Texture texture, Vector3 position, float scale, Color tint)
    {
        EnsureScene();
        NativeMethods.DrawBillboard(camera.Native, texture.Surface, position, scale, tint);
    }

    public void DrawBillboard(Camera3D camera, Texture texture, Rect source, Vector3 position, Vector2 size, Color tint)
    {
        EnsureScene();
        NativeMethods.DrawBillboardRec(camera.Native, texture.Surface, source.Native, position, size, tint);
    }

    public void DrawBillboard(Camera3D camera, Texture texture, Rect source, Vector3 position, Vector3 up,
        Vector2 size, Vector2 origin, float rotation, Color tint)
    {
        EnsureScene();
        NativeMethods.DrawBillboardPro(camera.Native, texture.Surface, source.Native, position, up, size, origin, rotation, tint);
    }

    public void DrawMesh(Mesh mesh, Material material, Matrix4x4 transform)
    {
        EnsureScene();
        NativeMethods.DrawMesh(mesh.Native, material.Native, NativeConvert.Matrix(transform));
    }

    internal static void ConvertInstances(ReadOnlySpan<Matrix4x4> transforms, Span<N.Matrix> matrices)
    {
        for (int i = 0; i < transforms.Length; i++)
        {
            matrices[i] = Vector128.IsHardwareAccelerated
                ? Unsafe.BitCast<Matrix4x4, N.Matrix>(Matrix4x4.Transpose(transforms[i]))
                : NativeConvert.Matrix(transforms[i]);
        }
    }

    public unsafe void DrawInstances(Mesh mesh, Material material, ReadOnlySpan<Matrix4x4> transforms)
    {
        EnsureScene();
        var source = mesh.Native;
        var surface = material.Native;
        if (transforms.IsEmpty)
        {
            return;
        }

        if (surface.shader.locs[(int)N.ShaderLocationIndex.SHADER_LOC_VERTEX_INSTANCETRANSFORM] < 0)
        {
            throw new InvalidOperationException("The shader must declare an instanceTransform matrix attribute.");
        }

        ArgumentOutOfRangeException.ThrowIfGreaterThan(transforms.Length, int.MaxValue / sizeof(N.Matrix));
        N.Matrix[]? rented = null;
        Span<N.Matrix> matrices = transforms.Length <= 32 ? stackalloc N.Matrix[transforms.Length] :
            (rented = ArrayPool<N.Matrix>.Shared.Rent(transforms.Length));
        try
        {
            ConvertInstances(transforms, matrices);
            fixed (N.Matrix* data = matrices)
            {
                NativeMethods.DrawMeshInstanced(source, surface, data, transforms.Length);
            }
        }
        finally
        {
            if (rented != null)
            {
                ArrayPool<N.Matrix>.Shared.Return(rented);
            }
        }
    }
}
