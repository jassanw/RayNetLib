using System.Numerics;
using N = RayNetLib.Interop;

namespace RayNetLib;

public readonly record struct Camera2D(Vector2 Offset, Vector2 Target, float Rotation = 0, float Zoom = 1)
{
    public Camera2D() : this(default, default) { }

    internal N.Camera2D Native
    {
        get
        {
            if (!float.IsFinite(Zoom) || Zoom == 0)
            {
                throw new ArgumentOutOfRangeException(nameof(Zoom));
            }

            return new() { offset = Offset, target = Target, rotation = Rotation, zoom = Zoom };
        }
    }

    public Matrix4x4 Matrix => NativeConvert.Matrix(NativeMethods.GetCameraMatrix2D(Native));

    public Vector2 WorldToScreen(Vector2 point)
    {
        if (!TryGetTransform(out var x, out var y, out var translation, out _))
        {
            return NativeMethods.GetWorldToScreen2D(point, Native);
        }

        return x * point.X + y * point.Y + translation;
    }

    public void WorldToScreenBatch(ReadOnlySpan<Vector2> source, Span<Vector2> destination)
    {
        Transform2D.ValidateDestination(source, destination);
        if (TryGetTransform(out var x, out var y, out var translation, out _))
        {
            TransformPoints(source, destination, x, y, translation);
            return;
        }

        var camera = Native;
        for (int i = 0; i < source.Length; i++)
        {
            destination[i] = NativeMethods.GetWorldToScreen2D(source[i], camera);
        }
    }

    public Vector2 ScreenToWorld(Vector2 point)
    {
        if (!TryGetInverse(out var x, out var y, out var translation))
        {
            return NativeMethods.GetScreenToWorld2D(point, Native);
        }

        return x * point.X + y * point.Y + translation;
    }

    public void ScreenToWorldBatch(ReadOnlySpan<Vector2> source, Span<Vector2> destination)
    {
        Transform2D.ValidateDestination(source, destination);
        if (TryGetInverse(out var x, out var y, out var translation))
        {
            TransformPoints(source, destination, x, y, translation);
            return;
        }

        var camera = Native;
        for (int i = 0; i < source.Length; i++)
        {
            destination[i] = NativeMethods.GetScreenToWorld2D(source[i], camera);
        }
    }

    private static void TransformPoints(ReadOnlySpan<Vector2> source, Span<Vector2> destination,
        Vector2 x, Vector2 y, Vector2 translation)
    {
        for (int i = 0; i < source.Length; i++)
        {
            var point = source[i];
            destination[i] = x * point.X + y * point.Y + translation;
        }
    }

    private bool TryGetInverse(out Vector2 x, out Vector2 y, out Vector2 translation)
    {
        if (!TryGetTransform(out x, out y, out translation, out float cos))
        {
            return false;
        }

        // Keep raymath's Z scale and operation order for single-precision rounding.
        float z = (1f - cos) + cos;
        float invDet = 1f / ((x.X * y.Y - x.Y * y.X) * z);
        if (!float.IsFinite(invDet) || invDet == 0)
        {
            return false;
        }

        var t = translation * z;
        translation = new Vector2(y.X * t.Y - y.Y * t.X, x.Y * t.X - x.X * t.Y) * invDet;
        x = new Vector2(y.Y, -x.Y) * z * invDet;
        y = new Vector2(-x.Y, x.X);
        return true;
    }

    private bool TryGetTransform(out Vector2 x, out Vector2 y, out Vector2 translation, out float cos)
    {
        var camera = Native;
        float sin;
        (sin, cos) = MathF.SinCos(camera.rotation * (MathF.PI / 180f));
        x = new Vector2(cos, sin) * camera.zoom;
        y = new Vector2(-x.Y, x.X);
        translation = camera.offset - (x * camera.target.X + y * camera.target.Y);
        return float.IsFinite(translation.X) && float.IsFinite(translation.Y);
    }

}

public readonly record struct Camera3D(Vector3 Position, Vector3 Target, Vector3 Up,
    float FieldOfView = 45f, CameraProjection Projection = CameraProjection.Perspective)
{
    internal N.Camera3D Native
    {
        get
        {
            if (Projection is not (CameraProjection.Perspective or CameraProjection.Orthographic))
            {
                throw new ArgumentOutOfRangeException(nameof(Projection));
            }

            if (!(FieldOfView > 0) || !float.IsFinite(FieldOfView) ||
                            (Projection == CameraProjection.Perspective && FieldOfView >= 180))
            {
                throw new ArgumentOutOfRangeException(nameof(FieldOfView));
            }

            if (Vector3.Cross(Target - Position, Up) == Vector3.Zero)
            {
                throw new ArgumentException("A camera needs nonparallel view and up vectors.");
            }

            return new() { position = Position, target = Target, up = Up, fovy = FieldOfView, projection = (int)Projection };
        }
    }

    internal static Camera3D FromNative(N.Camera3D camera) =>
        new(camera.position, camera.target, camera.up, camera.fovy, (CameraProjection)camera.projection);

    public Matrix4x4 ViewMatrix => NativeConvert.Matrix(NativeMethods.GetCameraMatrix(Native));

    public Vector2 WorldToScreen(Vector3 point, int width, int height)
    {
        CheckViewport(width, height);
        return NativeMethods.GetWorldToScreenEx(point, Native, width, height);
    }

    public Ray ScreenToRay(Vector2 point, int width, int height)
    {
        CheckViewport(width, height);
        return Ray.FromNative(NativeMethods.GetScreenToWorldRayEx(point, Native, width, height));
    }

    public unsafe Camera3D Move(Vector3 movement, Vector3 rotation, float zoom)
    {
        var camera = Native;
        NativeMethods.UpdateCameraPro(&camera, movement, rotation, zoom);
        return FromNative(camera);
    }

    private static void CheckViewport(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
    }
}

public sealed partial class Window
{
    public Vector2 WorldToScreen(Vector3 point, Camera3D camera)
    {
        EnsureOpen();
        return NativeMethods.GetWorldToScreen(point, camera.Native);
    }

    public Ray ScreenToRay(Vector2 point, Camera3D camera)
    {
        EnsureOpen();
        return Ray.FromNative(NativeMethods.GetScreenToWorldRay(point, camera.Native));
    }

    public unsafe Camera3D UpdateCamera(Camera3D camera, CameraMode mode)
    {
        EnsureOpen();
        if ((uint)mode > (uint)CameraMode.ThirdPerson)
        {
            throw new ArgumentOutOfRangeException(nameof(mode));
        }

        var native = camera.Native;
        NativeMethods.UpdateCamera(&native, (int)mode);
        return Camera3D.FromNative(native);
    }
}

public readonly ref partial struct Frame
{
    public FrameScope Begin2D(Camera2D camera)
    {
        EnsureActive();
        var native = camera.Native;
        var scope = Enter(DrawMode.Camera2D);
        NativeMethods.BeginMode2D(native);
        return scope;
    }

    public FrameScope Begin3D(Camera3D camera)
    {
        EnsureActive();
        var native = camera.Native;
        var scope = Enter(DrawMode.Camera3D);
        NativeMethods.BeginMode3D(native);
        return scope;
    }

    public FrameScope BeginScissor(int x, int y, int width, int height)
    {
        EnsureActive();
        ArgumentOutOfRangeException.ThrowIfNegative(width);
        ArgumentOutOfRangeException.ThrowIfNegative(height);
        var scope = Enter(DrawMode.Scissor);
        NativeMethods.BeginScissorMode(x, y, width, height);
        return scope;
    }

    public FrameScope BeginBlend(BlendMode mode)
    {
        EnsureActive();
        if ((uint)mode > (uint)BlendMode.CustomSeparate)
        {
            throw new ArgumentOutOfRangeException(nameof(mode));
        }

        var scope = Enter(DrawMode.Blend);
        NativeMethods.BeginBlendMode((int)mode);
        return scope;
    }
}
