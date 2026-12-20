using System.Numerics;
using N = RayNetLib.Interop;

namespace RayNetLib;

public readonly record struct StereoDevice(int Width, int Height, float ScreenWidth, float ScreenHeight,
    float EyeToScreenDistance, float LensSeparation, float InterpupillaryDistance,
    Vector4 LensDistortion, Vector4 ChromaCorrection)
{
    internal unsafe N.VrDeviceInfo Native
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(Width);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(Height);
            if (!(ScreenWidth > 0 && ScreenHeight > 0 && EyeToScreenDistance > 0 &&
                LensSeparation > 0 && InterpupillaryDistance > 0))
            {
                throw new ArgumentException("Stereo distances must be positive.");
            }

            var device = new N.VrDeviceInfo
            {
                hResolution = Width, vResolution = Height,
                hScreenSize = ScreenWidth, vScreenSize = ScreenHeight,
                eyeToScreenDistance = EyeToScreenDistance, lensSeparationDistance = LensSeparation,
                interpupillaryDistance = InterpupillaryDistance
            };
            for (int i = 0; i < 4; i++)
            {
                device.lensDistortionValues[i] = LensDistortion[i];
                device.chromaAbCorrection[i] = ChromaCorrection[i];
            }
            return device;
        }
    }
}

public sealed class StereoConfig : IDisposable
{
    private readonly Window _window;
    private N.VrStereoConfig _config;
    private bool _disposed;

    public StereoConfig(Window window, StereoDevice device)
    {
        ArgumentNullException.ThrowIfNull(window);
        window.EnsureOpen();
        _window = window;
        _config = NativeMethods.LoadVrStereoConfig(device.Native);
        window.Track(this);
    }

    public Matrix4x4 LeftProjection { get { Check(); return NativeConvert.Matrix(_config.projection[0]); } }
    public Matrix4x4 RightProjection { get { Check(); return NativeConvert.Matrix(_config.projection[1]); } }
    public Matrix4x4 LeftViewOffset { get { Check(); return NativeConvert.Matrix(_config.viewOffset[0]); } }
    public Matrix4x4 RightViewOffset { get { Check(); return NativeConvert.Matrix(_config.viewOffset[1]); } }
    public unsafe Vector2 LeftLensCenter { get { Check(); return new(_config.leftLensCenter[0], _config.leftLensCenter[1]); } }
    public unsafe Vector2 RightLensCenter { get { Check(); return new(_config.rightLensCenter[0], _config.rightLensCenter[1]); } }
    public unsafe Vector2 LeftScreenCenter { get { Check(); return new(_config.leftScreenCenter[0], _config.leftScreenCenter[1]); } }
    public unsafe Vector2 RightScreenCenter { get { Check(); return new(_config.rightScreenCenter[0], _config.rightScreenCenter[1]); } }
    public unsafe Vector2 Scale { get { Check(); return new(_config.scale[0], _config.scale[1]); } }
    public unsafe Vector2 ScaleIn { get { Check(); return new(_config.scaleIn[0], _config.scaleIn[1]); } }

    internal N.VrStereoConfig Native
    {
        get { Check(); return _config; }
    }

    private void Check()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        _window.EnsureOpen();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _window.EnsureIdle(this);
        NativeMethods.UnloadVrStereoConfig(_config);
        _disposed = true;
        _window.Untrack(this);
    }
}

public readonly ref partial struct Frame
{
    public FrameScope BeginStereo(StereoConfig config)
    {
        EnsureActive();
        ArgumentNullException.ThrowIfNull(config);
        if (Owner.HasMode(DrawMode.Camera3D) || Owner.HasMode(DrawMode.Camera2D))
        {
            throw new InvalidOperationException("Begin stereo before the camera scope.");
        }

        var native = config.Native;
        var scope = Enter(DrawMode.Stereo, config);
        NativeMethods.BeginVrStereoMode(native);
        return scope;
    }
}
