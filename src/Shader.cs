using System.Numerics;
using N = RayNetLib.Interop;

namespace RayNetLib;

public sealed unsafe class Shader : IDisposable
{
    private readonly Window _window;
    private N.Shader _shader;

    internal Shader(Window window, N.Shader shader)
    {
        if (!NativeMethods.IsShaderValid(shader) || shader.id == NativeMethods.LoadShaderFromMemory(null, null).id)
        {
            NativeMethods.UnloadShader(shader);
            throw new InvalidDataException("Shader compilation or linking failed. Check the raylib shader log.");
        }
        _window = window;
        _shader = shader;
        window.Track(this);
    }

    internal Window Owner
    {
        get
        {
            _ = Native;
            return _window;
        }
    }

    internal N.Shader Native
    {
        get
        {
            ObjectDisposedException.ThrowIf(_shader.id == 0, this);
            _window.EnsureOpen();
            return _shader;
        }
    }

    public int Uniform(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        using var buffer = new TextBuffer(name, stackalloc byte[256]);
        fixed (byte* text = buffer.Bytes)
        {
            return NativeMethods.GetShaderLocation(Native, text);
        }
    }

    public int Attribute(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        using var buffer = new TextBuffer(name, stackalloc byte[256]);
        fixed (byte* text = buffer.Bytes)
        {
            return NativeMethods.GetShaderLocationAttrib(Native, text);
        }
    }

    public void Set(int location, Matrix4x4 value) =>
        NativeMethods.SetShaderValueMatrix(Native, location, NativeConvert.Matrix(value));

    public void Set(int location, Texture value) =>
        NativeMethods.SetShaderValueTexture(Native, location, value.Surface);

    public void Set<T>(int location, T value) where T : unmanaged =>
        NativeMethods.SetShaderValue(Native, location, &value, UniformType<T>());

    public void SetValues<T>(int location, ReadOnlySpan<T> values) where T : unmanaged
    {
        if (values.IsEmpty)
        {
            throw new ArgumentException("Supply at least one uniform.", nameof(values));
        }

        fixed (T* data = values)
        {
            NativeMethods.SetShaderValueV(Native, location, data, UniformType<T>(), values.Length);
        }
    }

    public void SetIntegers(int location, ReadOnlySpan<int> values, int components = 1)
    {
        ValidateComponents(values.Length, components);
        fixed (int* data = values)
        {
            NativeMethods.SetShaderValueV(Native, location, data, 3 + components, values.Length / components);
        }
    }

    public void SetUnsignedIntegers(int location, ReadOnlySpan<uint> values, int components = 1)
    {
        ValidateComponents(values.Length, components);
        fixed (uint* data = values)
        {
            NativeMethods.SetShaderValueV(Native, location, data, 7 + components, values.Length / components);
        }
    }

    private static void ValidateComponents(int length, int components)
    {
        if (components is < 1 or > 4 || length == 0 || length % components != 0)
        {
            throw new ArgumentException("Use complete vectors with one to four components.");
        }
    }

    private static int UniformType<T>() where T : unmanaged
    {
        if (typeof(T) == typeof(float))
        {
            return 0;
        }

        if (typeof(T) == typeof(Vector2))
        {
            return 1;
        }

        if (typeof(T) == typeof(Vector3))
        {
            return 2;
        }

        if (typeof(T) == typeof(Vector4))
        {
            return 3;
        }

        if (typeof(T) == typeof(int))
        {
            return 4;
        }

        if (typeof(T) == typeof(uint))
        {
            return 8;
        }

        throw new NotSupportedException("Expected float, Vector2, Vector3, Vector4, int or uint.");
    }

    public void Dispose()
    {
        if (_shader.id == 0)
        {
            return;
        }

        _window.EnsureGpuRelease(this);
        NativeMethods.UnloadShader(_shader);
        _shader = default;
        _window.Untrack(this);
    }
}

public sealed unsafe partial class Window
{
    public Shader LoadShader(string? vertexPath, string? fragmentPath)
    {
        EnsureOpen();
        if (vertexPath == null && fragmentPath == null)
        {
            throw new ArgumentException("Supply at least one shader stage.");
        }

        fixed (byte* vertex = vertexPath == null ? null : Utf8.Encode(vertexPath))
        {
            fixed (byte* fragment = fragmentPath == null ? null : Utf8.Encode(fragmentPath))
            {
                return new(this, NativeMethods.LoadShader(vertex, fragment));
            }
        }
    }

    public Shader CompileShader(string? vertexSource, string? fragmentSource)
    {
        EnsureOpen();
        if (vertexSource == null && fragmentSource == null)
        {
            throw new ArgumentException("Supply at least one shader stage.");
        }

        fixed (byte* vertex = vertexSource == null ? null : Utf8.Encode(vertexSource))
        {
            fixed (byte* fragment = fragmentSource == null ? null : Utf8.Encode(fragmentSource))
            {
                return new(this, NativeMethods.LoadShaderFromMemory(vertex, fragment));
            }
        }
    }
}

public readonly ref partial struct Frame
{
    public FrameScope BeginShader(Shader shader)
    {
        var native = shader.Native;
        var scope = Enter(DrawMode.Shader, shader);
        NativeMethods.BeginShaderMode(native);
        return scope;
    }
}
