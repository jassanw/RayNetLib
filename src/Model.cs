using System.Numerics;
using N = RayNetLib.Interop;

namespace RayNetLib;

public sealed unsafe class Model : IDisposable
{
    private readonly Window _window;
    private N.Model _model;

    internal Model(Window window, N.Model model)
    {
        _window = window;
        _model = model;
        if (!IsValid(model))
        {
            Release();
            throw new InvalidDataException("raylib could not load the model.");
        }
        window.Track(this);
    }

    private static bool IsValid(N.Model model)
    {
        if (model.meshCount <= 0 || model.materialCount <= 0 || model.meshes == null ||
            model.materials == null || model.meshMaterial == null)
        {
            return false;
        }

        bool skinned = false;
        for (int i = 0; i < model.meshCount; i++)
        {
            var mesh = model.meshes[i];
            if (mesh.vertices == null || mesh.vertexCount <= 0 || mesh.vboId == null || mesh.vboId[0] == 0 ||
                (uint)model.meshMaterial[i] >= (uint)model.materialCount ||
                model.materials[model.meshMaterial[i]].maps == null)
            {
                return false;
            }

            skinned |= mesh.boneIndices != null || mesh.boneWeights != null;
        }
        // IsModelValid reads slots 7 and 8 on skinned meshes even in seven-slot CPU builds.
        return skinned || NativeMethods.IsModelValid(model);
    }

    internal N.Model Native
    {
        get
        {
            _window.EnsureOpen();
            ObjectDisposedException.ThrowIf(_model.meshes == null, this);
            return _model;
        }
    }

    public int MeshCount => Native.meshCount;
    public int MaterialCount => Native.materialCount;
    public BoundingBox Bounds => BoundingBox.FromNative(NativeMethods.GetModelBoundingBox(Native));
    public int BoneCount => Native.skeleton.boneCount;

    public Matrix4x4 GetBoneMatrix(int index)
    {
        var model = Native;
        if ((uint)index >= (uint)model.skeleton.boneCount)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        if (model.boneMatrices == null)
        {
            throw new InvalidOperationException("This model has no bone transforms.");
        }

        return NativeConvert.Matrix(model.boneMatrices[index]);
    }

    public Matrix4x4 Transform
    {
        get => NativeConvert.Matrix(Native.transform);
        set
        {
            _ = Native;
            _model.transform = NativeConvert.Matrix(value);
        }
    }

    public void SetMaterial(int mesh, int material)
    {
        if ((uint)mesh >= (uint)MeshCount)
        {
            throw new ArgumentOutOfRangeException(nameof(mesh));
        }

        if ((uint)material >= (uint)MaterialCount)
        {
            throw new ArgumentOutOfRangeException(nameof(material));
        }

        fixed (N.Model* model = &_model)
        {
            NativeMethods.SetModelMeshMaterial(model, mesh, material);
        }
    }

    public void Animate(AnimationSet animations, int clip, float frame)
    {
        var value = animations.Sample(this, clip, ref frame);
        NativeMethods.UpdateModelAnimation(Native, value, frame);
    }

    public void Blend(AnimationSet animations, int first, float firstFrame, int second, float secondFrame, float amount)
    {
        if (!(amount >= 0 && amount <= 1))
        {
            throw new ArgumentOutOfRangeException(nameof(amount));
        }

        var a = animations.Sample(this, first, ref firstFrame);
        var b = animations.Sample(this, second, ref secondFrame);
        NativeMethods.UpdateModelAnimationEx(Native, a, firstFrame, b, secondFrame, amount);
    }

    public void Dispose()
    {
        if (_model.meshes == null)
        {
            return;
        }

        _window.EnsureGpuRelease(this);
        Release();
        _window.Untrack(this);
    }

    private void Release()
    {
        // raylib 6.0 frees the maps in UnloadModel but leaves their texture IDs and pose allocations to the caller.
        if (_model.materialCount > 0 && _model.materials != null)
        {
            var fallback = NativeMethods.LoadMaterialDefault();
            uint white = fallback.maps[0].texture.id;
            NativeMethods.UnloadMaterial(fallback);
            HashSet<uint>? released = null;
            for (int i = 0; i < _model.materialCount; i++)
            {
                var maps = _model.materials[i].maps;
                if (maps == null)
                {
                    continue;
                }

                for (int j = 0; j <= (int)MaterialMap.Brdf; j++)
                {
                    var texture = maps[j].texture;
                    if (texture.id != 0 && texture.id != white && (released ??= []).Add(texture.id))
                    {
                        NativeMethods.UnloadTexture(texture);
                    }
                }
            }
        }
        NativeMethods.MemFree(_model.currentPose);
        NativeMethods.MemFree(_model.boneMatrices);
        NativeMethods.UnloadModel(_model);
        _model = default;
    }
}

public sealed unsafe class AnimationSet : IDisposable
{
    private readonly Window _window;
    private N.ModelAnimation* _clips;
    private readonly int _count;

    internal AnimationSet(Window window, string path)
    {
        _window = window;
        int count = 0;
        fixed (byte* name = Utf8.Encode(path))
        {
            _clips = NativeMethods.LoadModelAnimations(name, &count);
        }

        if (_clips == null || count <= 0)
        {
            if (_clips != null)
            {
                NativeMethods.UnloadModelAnimations(_clips, 0);
            }

            throw new InvalidDataException("No animation clips were loaded.");
        }
        _count = count;
        window.Track(this);
    }

    public int Count
    {
        get
        {
            _window.EnsureOpen();
            ObjectDisposedException.ThrowIf(_clips == null, this);
            return _count;
        }
    }

    private N.ModelAnimation Get(int index)
    {
        if ((uint)index >= (uint)Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        return _clips[index];
    }

    public int Frames(int index) => Get(index).keyframeCount;
    public string Name(int index)
    {
        var clip = Get(index);
        var bytes = new ReadOnlySpan<byte>(clip.name, 32);
        int end = bytes.IndexOf((byte)0);
        return System.Text.Encoding.UTF8.GetString(end < 0 ? bytes : bytes[..end]);
    }

    public bool Matches(Model model, int index) => NativeMethods.IsModelAnimationValid(model.Native, Get(index));

    internal N.ModelAnimation Sample(Model model, int index, ref float frame)
    {
        var clip = Get(index);
        var native = model.Native;
        if (!float.IsFinite(frame) || frame < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(frame));
        }

        if (clip.keyframeCount <= 0 || clip.keyframePoses == null || native.currentPose == null ||
                    native.boneMatrices == null || !NativeMethods.IsModelAnimationValid(native, clip))
        {
            throw new InvalidOperationException("The clip is incompatible with this model.");
        }

        frame %= clip.keyframeCount;
        return clip;
    }

    public void Dispose()
    {
        if (_clips == null)
        {
            return;
        }

        _window.EnsureIdle(this);
        NativeMethods.UnloadModelAnimations(_clips, _count);
        _clips = null;
        _window.Untrack(this);
    }
}

public sealed partial class Window
{
    public unsafe Model LoadModel(string path)
    {
        EnsureOpen();
        fixed (byte* file = Utf8.Encode(path))
        {
            return new Model(this, NativeMethods.LoadModel(file));
        }
    }

    public AnimationSet LoadAnimations(string path)
    {
        EnsureOpen();
        return new AnimationSet(this, path);
    }
}
