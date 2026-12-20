using N = RayNetLib.Interop;

namespace RayNetLib;

public enum MaterialMap
{
    Albedo, Metalness, Normal, Roughness, Occlusion, Emission, Height,
    Cubemap, Irradiance, Prefilter, Brdf
}

public sealed unsafe class Material : IDisposable
{
    private readonly Window _window;
    private N.Material _value;
    private readonly N.Shader _originalShader;
    private Shader? _shader;
    private Dictionary<MaterialMap, (Texture Owner, N.Texture Original)>? _bindings;

    internal Material(Window owner, N.Material value)
    {
        _window = owner;
        _value = value;
        _originalShader = value.shader;
        owner.Track(this);
    }

    private void Check()
    {
        _window.EnsureOpen();
        ObjectDisposedException.ThrowIf(_value.maps == null, this);
    }

    internal N.Material Native
    {
        get
        {
            Check();
            if (_shader != null)
            {
                _value.shader = _shader.Native;
            }

            if (_bindings != null)
            {
                foreach (var entry in _bindings)
                {
                    _value.maps[(int)entry.Key].texture = entry.Value.Owner.Native;
                }
            }

            return _value;
        }
    }

    public void SetTexture(MaterialMap slot, Texture texture)
    {
        Check();
        if (!Enum.IsDefined(slot))
        {
            throw new ArgumentOutOfRangeException(nameof(slot));
        }

        if (texture.Owner != _window)
        {
            throw new ArgumentException("Incompatible texture.", nameof(texture));
        }

        bool cube = slot is MaterialMap.Cubemap or MaterialMap.Irradiance or MaterialMap.Prefilter;
        if (texture.IsCubemap != cube)
        {
            throw new ArgumentException("The texture kind must match the material slot.", nameof(texture));
        }

        var native = texture.Native;
        _bindings ??= [];
        var original = _bindings.TryGetValue(slot, out var old) ? old.Original : _value.maps[(int)slot].texture;
        _bindings[slot] = (texture, original);
        fixed (N.Material* material = &_value)
        {
            NativeMethods.SetMaterialTexture(material, (int)slot, native);
        }
    }

    public void SetShader(Shader shader)
    {
        Check();
        if (shader.Owner != _window)
        {
            throw new ArgumentException("Incompatible shader.", nameof(shader));
        }

        _value.shader = shader.Native;
        _shader = shader;
    }

    public void Dispose()
    {
        if (_value.maps == null)
        {
            return;
        }

        _window.EnsureGpuRelease(this);
        _value.shader = _originalShader;
        _shader = null;
        if (_bindings != null)
        {
            foreach (var entry in _bindings)
            {
                _value.maps[(int)entry.Key].texture = entry.Value.Original;
            }

            _bindings = null;
        }
        NativeMethods.UnloadMaterial(_value);
        _value = default;
        _window.Untrack(this);
    }
}

public sealed partial class Window
{
    public Material CreateMaterial()
    {
        EnsureOpen();
        var value = NativeMethods.LoadMaterialDefault();
        if (!NativeMethods.IsMaterialValid(value))
        {
            NativeMethods.UnloadMaterial(value);
            throw new InvalidOperationException("Unable to create a default material.");
        }
        return new(this, value);
    }

    public unsafe Material[] LoadMaterials(string path)
    {
        EnsureOpen();
        int count = 0;
        N.Material* materials;
        fixed (byte* name = Utf8.Encode(path))
        {
            materials = NativeMethods.LoadMaterials(name, &count);
        }

        try
        {
            if (materials == null || count <= 0)
            {
                throw new InvalidDataException("No materials found.");
            }

            var result = new Material[count];
            for (int i = 0; i < count; i++)
            {
                if (!NativeMethods.IsMaterialValid(materials[i]))
                {
                    for (int j = 0; j < i; j++)
                    {
                        result[j].Dispose();
                    }

                    for (int j = i; j < count; j++)
                    {
                        NativeMethods.UnloadMaterial(materials[j]);
                    }

                    throw new InvalidDataException("Invalid material.");
                }
                result[i] = new(this, materials[i]);
            }
            return result;
        }
        finally { NativeMethods.MemFree(materials); }
    }
}
