namespace RayNetLib;

internal enum DrawMode { Camera2D, Camera3D, Blend, Scissor, Texture, Shader, Stereo }

public readonly ref struct FrameScope
{
    private readonly Window? _window;
    private readonly int _index;
    private readonly ulong _token;

    internal FrameScope(Window window, int index, ulong token) =>
        (_window, _index, _token) = (window, index, token);

    public void Dispose() => _window?.LeaveMode(_index, _token);
}

public readonly ref partial struct Frame
{
    internal Window Owner
    {
        get
        {
            EnsureActive();
            return _window!;
        }
    }

    internal FrameScope Enter(DrawMode mode, IDisposable? resource = null) => Owner.PushMode(mode, resource);

    internal void EnsureScene()
    {
        if (!Owner.HasMode(DrawMode.Camera3D))
            throw new InvalidOperationException("Start a 3D camera scope first.");
    }
}

public sealed partial class Window
{
    private readonly List<IDisposable> _resources = [];
    private readonly (DrawMode Mode, ulong Token, IDisposable? Resource)[] _modes =
        new (DrawMode, ulong, IDisposable?)[Enum.GetValues<DrawMode>().Length];
    private int _depth;
    private ulong _modeToken;

    internal void Track(IDisposable resource)
    {
        EnsureOpen();
        _resources.Add(resource);
    }

    internal void Untrack(IDisposable resource) => _resources.Remove(resource);

    internal void EnsureIdle(IDisposable resource)
    {
        EnsureOpen();
        for (int i = 0; i < _depth; i++)
            if (ReferenceEquals(resource, _modes[i].Resource))
                throw new InvalidOperationException("End the drawing scope before releasing its resource.");
    }

    private void DisposeResources()
    {
        while (_resources.Count != 0)
        {
            var resource = _resources[^1];
            _resources.RemoveAt(_resources.Count - 1);
            resource.Dispose();
        }
    }

    internal bool HasMode(DrawMode mode)
    {
        for (int i = 0; i < _depth; i++)
            if (_modes[i].Mode == mode)
                return true;
        return false;
    }

    internal FrameScope PushMode(DrawMode mode, IDisposable? resource)
    {
        if (HasMode(mode) ||
            (mode is DrawMode.Camera2D or DrawMode.Camera3D && (HasMode(DrawMode.Camera2D) || HasMode(DrawMode.Camera3D))) ||
            (mode == DrawMode.Texture && _depth != 0))
            throw new InvalidOperationException("Conflicting drawing scopes. Start the render target before other modes.");
        ulong token = unchecked(++_modeToken);
        _modes[_depth] = (mode, token, resource);
        return new FrameScope(this, _depth++, token);
    }

    internal void LeaveMode(int index, ulong token)
    {
        EnsureOwnerThread();
        if (index >= _depth || _modes[index].Token != token)
            return;
        if (index != _depth - 1)
            throw new InvalidOperationException("End drawing scopes in reverse order.");
        PopMode();
    }

    private void PopMode()
    {
        var mode = _modes[--_depth].Mode;
        _modes[_depth] = default;
        switch (mode)
        {
            case DrawMode.Camera2D: NativeMethods.EndMode2D(); break;
            case DrawMode.Camera3D: NativeMethods.EndMode3D(); break;
            case DrawMode.Blend: NativeMethods.EndBlendMode(); break;
            case DrawMode.Scissor: NativeMethods.EndScissorMode(); break;
            case DrawMode.Texture: NativeMethods.EndTextureMode(); break;
            case DrawMode.Shader: NativeMethods.EndShaderMode(); break;
            case DrawMode.Stereo: NativeMethods.EndVrStereoMode(); break;
        }
    }
}
