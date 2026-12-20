using System.Buffers;
using System.Numerics;
using System.Runtime.InteropServices;
using N = RayNetLib.Interop;

namespace RayNetLib;

public enum TextureFilter { Point, Bilinear, Trilinear, Anisotropic4X, Anisotropic8X, Anisotropic16X }
public enum TextureWrap { Repeat, Clamp, MirrorRepeat, MirrorClamp }
public enum CubemapLayout { AutoDetect, Vertical, Horizontal, Cross3By4, Cross4By3 }
public enum PatchLayout { NinePatch, ThreePatchVertical, ThreePatchHorizontal }

public readonly record struct Patch(Rect Source, int Left, int Top, int Right, int Bottom,
    PatchLayout Layout = PatchLayout.NinePatch);

public sealed unsafe class Texture : IDisposable
{
    private readonly Window _window;
    private readonly RenderTarget? _target;
    private N.Texture _texture;

    internal Texture(Window window, N.Texture texture, RenderTarget? target = null, bool cubemap = false)
    {
        if (!NativeMethods.IsTextureValid(texture))
        {
            if (target is null && texture.id != 0)
            {
                NativeMethods.UnloadTexture(texture);
            }

            throw new InvalidDataException("raylib could not create the texture.");
        }

        _texture = texture;
        _window = window;
        _target = target;
        IsCubemap = cubemap;
        if (target is null)
        {
            window.Track(this);
        }
    }

    internal Window Owner
    {
        get
        {
            ObjectDisposedException.ThrowIf(_texture.id == 0, this);
            _window.EnsureOpen();
            if (_target != null)
            {
                _window.EnsureIdle(_target);
            }

            return _window;
        }
    }

    internal N.Texture Native
    {
        get
        {
            _ = Owner;
            return _texture;
        }
    }

    internal N.Texture Surface
    {
        get
        {
            Require2D();
            return Native;
        }
    }

    private void Require2D()
    {
        if (IsCubemap)
        {
            throw new InvalidOperationException("A 2D texture is required.");
        }
    }

    public int Width => Native.width;
    public int Height => Native.height;
    public PixelFormat Format => (PixelFormat)Native.format;
    public int Mipmaps => Native.mipmaps;
    public bool IsCubemap { get; }

    public Image Read()
    {
        Image.RequireFormat(Format);
        return new(NativeMethods.LoadImageFromTexture(Surface));
    }

    public void Update(ReadOnlySpan<Color> pixels)
    {
        var texture = Native;
        UpdateRgba(texture, new Rect(0, 0, texture.width, texture.height), pixels);
    }

    public void Update(Rect region, ReadOnlySpan<Color> pixels) => UpdateRgba(Native, region, pixels);

    private void UpdateRgba(N.Texture texture, Rect region, ReadOnlySpan<Color> pixels)
    {
        Require2D();
        int count = ValidateRgba(texture, region);
        if (pixels.Length != count)
        {
            throw new ArgumentException("The data must match the dimensions and format.", nameof(pixels));
        }

        Upload(texture, region, MemoryMarshal.AsBytes(pixels));
    }

    private static int ValidateRgba(N.Texture texture, Rect region)
    {
        if (texture.format != (int)PixelFormat.R8G8B8A8)
        {
            throw new InvalidOperationException("An RGBA8 texture is required.");
        }

        Image.ValidateRegion(region, texture.width, texture.height);
        int width = (int)region.Width;
        int height = (int)region.Height;
        Image.ValidateSize(width, height);
        return width * height;
    }

    /// <summary>Updates an RGBA8 rectangle. The source stride counts colors between consecutive row starts.</summary>
    public void Update(Rect region, ReadOnlySpan<Color> pixels, int sourceStride)
    {
        var texture = Surface;
        int count = ValidateRgba(texture, region);
        int width = (int)region.Width;
        int height = (int)region.Height;
        ArgumentOutOfRangeException.ThrowIfLessThan(sourceStride, width);
        if ((height - 1L) * sourceStride + width > pixels.Length)
        {
            throw new ArgumentException("Source does not include the last row.", nameof(pixels));
        }

        if (sourceStride == width || height == 1)
        {
            Upload(texture, region, MemoryMarshal.AsBytes(pixels[..count]));
            return;
        }

        Color[]? rented = null;
        Span<Color> packed = count <= 256 ? stackalloc Color[count] : (rented = ArrayPool<Color>.Shared.Rent(count));
        try
        {
            for (int y = 0; y < height; y++)
            {
                pixels.Slice(y * sourceStride, width).CopyTo(packed[(y * width)..]);
            }

            Upload(texture, region, MemoryMarshal.AsBytes(packed[..count]));
        }
        finally
        {
            if (rented != null)
            {
                ArrayPool<Color>.Shared.Return(rented);
            }
        }
    }

    public void UpdateBytes(Rect region, ReadOnlySpan<byte> pixels)
    {
        var texture = Surface;
        Image.ValidateRegion(region, texture.width, texture.height);
        Image.RequireFormat((PixelFormat)texture.format);
        int width = checked((int)region.Width);
        int height = checked((int)region.Height);
        Image.ValidateSize(width, height);
        int length = NativeMethods.GetPixelDataSize(width, height, texture.format);
        if (length <= 0 || pixels.Length != length)
        {
            throw new ArgumentException("The data must match the dimensions and format.", nameof(pixels));
        }

        Upload(texture, region, pixels);
    }

    private static void Upload(N.Texture texture, Rect region, ReadOnlySpan<byte> pixels)
    {
        fixed (byte* data = pixels)
        {
            if ((int)region.Width == texture.width && (int)region.Height == texture.height)
            {
                NativeMethods.UpdateTexture(texture, data);
            }
            else
            {
                NativeMethods.UpdateTextureRec(texture, region.Native, data);
            }
        }
    }

    public void SetFilter(TextureFilter filter) => NativeMethods.SetTextureFilter(Surface, (int)filter);
    public void SetWrap(TextureWrap wrap) => NativeMethods.SetTextureWrap(Surface, (int)wrap);

    public void GenerateMipmaps()
    {
        _ = Surface;
        fixed (N.Texture* texture = &_texture)
        {
            NativeMethods.GenTextureMipmaps(texture);
        }
    }

    public void Dispose()
    {
        if (_texture.id == 0 || _target != null)
        {
            return;
        }

        _window.ReleaseTexture(this);
        NativeMethods.UnloadTexture(_texture);
        _texture = default;
        _window.Untrack(this);
    }

    internal void Invalidate() => _texture = default;
}

public sealed class RenderTarget : IDisposable
{
    private readonly Window _window;
    private N.RenderTexture _target;

    internal RenderTarget(Window window, int width, int height)
    {
        _window = window;
        _target = NativeMethods.LoadRenderTexture(width, height);
        try
        {
            if (!NativeMethods.IsRenderTextureValid(_target))
            {
                throw new InvalidOperationException("Could not create the render target.");
            }

            Texture = new Texture(window, _target.texture, this);
            window.Track(this);
        }
        catch
        {
            if (_target.id != 0)
            {
                NativeMethods.UnloadRenderTexture(_target);
            }

            throw;
        }
    }

    public Texture Texture { get; }

    internal N.RenderTexture Native
    {
        get
        {
            ObjectDisposedException.ThrowIf(_target.id == 0, this);
            _window.EnsureOpen();
            return _target;
        }
    }

    public void Dispose()
    {
        if (_target.id == 0)
        {
            return;
        }

        _window.EnsureIdle(this);
        _window.ReleaseTexture(Texture);
        NativeMethods.UnloadRenderTexture(_target);
        _target = default;
        Texture.Invalidate();
        _window.Untrack(this);
    }
}

public sealed partial class Window
{
    private Texture? _shapes;
    private N.Texture _defaultShape;
    private N.Rectangle _defaultShapeArea;

    internal void EnsureGpuRelease(IDisposable resource)
    {
        EnsureIdle(resource);
        if (_frameActive)
        {
            throw new InvalidOperationException("End the frame before releasing GPU resources used by batched draws.");
        }
    }

    internal void ReleaseTexture(Texture texture)
    {
        EnsureGpuRelease(texture);
        if (_shapes == texture)
        {
            ResetShapesTexture();
        }
    }

    public unsafe Texture LoadTexture(string path)
    {
        EnsureOpen();
        fixed (byte* file = Utf8.Encode(path))
        {
            return new(this, NativeMethods.LoadTexture(file));
        }
    }

    public Texture Upload(Image image)
    {
        EnsureOpen();
        return new(this, NativeMethods.LoadTextureFromImage(image.Native));
    }

    public Texture UploadCubemap(Image image, CubemapLayout layout = CubemapLayout.AutoDetect)
    {
        EnsureOpen();
        Image.RequireFormat(image.Format);
        int w = image.Width, h = image.Height;
        bool valid = layout switch
        {
            CubemapLayout.Vertical => h == 6L * w,
            CubemapLayout.Horizontal => w == 6L * h,
            CubemapLayout.Cross3By4 => 4L * w == 3L * h,
            CubemapLayout.Cross4By3 => 3L * w == 4L * h,
            CubemapLayout.AutoDetect => h == 6L * w || w == 6L * h || 4L * w == 3L * h || 3L * w == 4L * h,
            _ => false
        };
        if (!valid)
        {
            throw new ArgumentException("The image must contain six square faces.", nameof(image));
        }

        return new(this, NativeMethods.LoadTextureCubemap(image.Native, (int)layout), cubemap: true);
    }

    public RenderTarget CreateRenderTarget(int width, int height)
    {
        EnsureOpen();
        Image.ValidateSize(width, height);
        return new(this, width, height);
    }

    public Rect ShapesRegion
    {
        get
        {
            EnsureOpen();
            return Rect.FromNative(NativeMethods.GetShapesTextureRectangle());
        }
    }

    public Texture? ShapesTexture
    {
        get
        {
            EnsureOpen();
            return _shapes;
        }
    }

    public void SetShapesTexture(Texture texture, Rect source)
    {
        EnsureOpen();
        var native = texture.Surface;
        Image.ValidateRegion(source, native.width, native.height);
        if (_shapes == null)
        {
            _defaultShape = NativeMethods.GetShapesTexture();
            _defaultShapeArea = NativeMethods.GetShapesTextureRectangle();
        }
        NativeMethods.SetShapesTexture(native, source.Native);
        _shapes = texture;
    }

    public void ResetShapesTexture()
    {
        EnsureOpen();
        if (_shapes == null)
        {
            return;
        }

        NativeMethods.SetShapesTexture(_defaultShape, _defaultShapeArea);
        _shapes = null;
    }
}

public readonly ref partial struct Frame
{
    public FrameScope BeginTarget(RenderTarget target)
    {
        var native = target.Native;
        if (Owner.ShapesTexture == target.Texture)
        {
            throw new InvalidOperationException("Cannot draw into the active shapes texture.");
        }

        var scope = Enter(DrawMode.Texture, target);
        NativeMethods.BeginTextureMode(native);
        return scope;
    }

    public void DrawTexture(Texture texture, int x, int y, Color tint)
    {
        EnsureActive();
        NativeMethods.DrawTexture(texture.Surface, x, y, tint);
    }

    public void DrawTexture(Texture texture, Vector2 position, Color tint)
    {
        EnsureActive();
        NativeMethods.DrawTextureV(texture.Surface, position, tint);
    }

    public void DrawTexture(Texture texture, Vector2 position, float rotation, float scale, Color tint)
    {
        EnsureActive();
        NativeMethods.DrawTextureEx(texture.Surface, position, rotation, scale, tint);
    }

    public void DrawTexture(Texture texture, Rect source, Vector2 position, Color tint)
    {
        EnsureActive();
        NativeMethods.DrawTextureRec(texture.Surface, source.Native, position, tint);
    }

    public void DrawTexture(Texture texture, Rect source, Rect destination, Vector2 origin, float rotation, Color tint)
    {
        EnsureActive();
        NativeMethods.DrawTexturePro(texture.Surface, source.Native, destination.Native, origin, rotation, tint);
    }

    public void DrawPatch(Texture texture, Patch patch, Rect destination, Vector2 origin, float rotation, Color tint)
    {
        EnsureActive();
        var info = new N.NPatchInfo
        {
            source = patch.Source.Native, left = patch.Left, top = patch.Top, right = patch.Right,
            bottom = patch.Bottom, layout = (int)patch.Layout
        };
        NativeMethods.DrawTextureNPatch(texture.Surface, info, destination.Native, origin, rotation, tint);
    }
}
