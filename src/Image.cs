using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using N = RayNetLib.Interop;

namespace RayNetLib;

public sealed unsafe partial class Image : IDisposable
{
    private N.Image _image;

    private int _mutating;

    private readonly ref struct Mutation
    {
        private readonly Image _owner;

        public Mutation(Image owner)
        {
            if (Interlocked.CompareExchange(ref owner._mutating, 1, 0) != 0)
            {
                throw new InvalidOperationException("An image edit is already in progress.");
            }

            _owner = owner;
        }

        public void Dispose() => Volatile.Write(ref _owner._mutating, 0);
    }

    /// <summary>Edits the original row-major RGBA8 pixels for the duration of the callback.</summary>
    /// <remarks>Edits persist even when the callback throws. Do not edit or dispose this image inside it.</remarks>
    public void EditRgba(Action<Span<Color>> edit)
    {
        ArgumentNullException.ThrowIfNull(edit);
        using var mutation = new Mutation(this);
        var image = Editable;
        if (image.format != (int)PixelFormat.R8G8B8A8)
        {
            throw new InvalidOperationException("An RGBA8 image is required.");
        }

        edit(new Span<Color>(image.data, checked(image.width * image.height)));
    }

    internal Image(N.Image image)
    {
        if (!NativeMethods.IsImageValid(image))
        {
            if (image.data != null)
            {
                NativeMethods.UnloadImage(image);
            }

            throw new InvalidDataException("raylib could not create the image.");
        }
        _image = image;
    }

    internal N.Image Native
    {
        get
        {
            ObjectDisposedException.ThrowIf(_image.data == null, this);
            return _image;
        }
    }

    private N.Image Pixels
    {
        get
        {
            var image = Native;
            RequireFormat((PixelFormat)image.format);
            return image;
        }
    }

    private ref N.Image Editable
    {
        get
        {
            if (Pixels.mipmaps != 1)
            {
                throw new InvalidOperationException("Edit the base image before generating mipmaps.");
            }

            return ref _image;
        }
    }

    public int Width => Native.width;
    public int Height => Native.height;
    public int Mipmaps => Native.mipmaps;
    public PixelFormat Format => (PixelFormat)Native.format;

    public void Dispose()
    {
        using var mutation = new Mutation(this);
        if (_image.data == null)
        {
            return;
        }

        NativeMethods.UnloadImage(_image);
        _image = default;
    }

    internal static void RequireFormat(PixelFormat format)
    {
        if (format is < PixelFormat.Grayscale or > PixelFormat.R16G16B16A16)
        {
            throw new ArgumentOutOfRangeException(nameof(format), "An uncompressed pixel format is required.");
        }
    }

    internal static void ValidateSize(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        _ = checked(width * height * 16);
    }

    internal static void ValidateRegion(Rect region, int width, int height)
    {
        if (!(region.X >= 0 && region.Y >= 0 && region.Width > 0 && region.Height > 0 &&
            region.X == MathF.Truncate(region.X) && region.Y == MathF.Truncate(region.Y) &&
            region.Width == MathF.Truncate(region.Width) && region.Height == MathF.Truncate(region.Height) &&
            (double)region.X + region.Width <= width && (double)region.Y + region.Height <= height))
        {
            throw new ArgumentOutOfRangeException(nameof(region), "Use a whole-pixel rectangle inside the image.");
        }
    }

    public static Image Load(string path)
    {
        fixed (byte* file = Utf8.Encode(path))
        {
            return new(NativeMethods.LoadImage(file));
        }
    }

    public static Image LoadRaw(string path, int width, int height, PixelFormat format, int headerSize = 0)
    {
        ValidateSize(width, height);
        RequireFormat(format);
        ArgumentOutOfRangeException.ThrowIfNegative(headerSize);
        int bytes = NativeMethods.GetPixelDataSize(width, height, (int)format);
        if (new FileInfo(path).Length < checked(headerSize + bytes))
        {
            throw new InvalidDataException("Truncated raw image.");
        }

        fixed (byte* file = Utf8.Encode(path))
        {
            return new(NativeMethods.LoadImageRaw(file, width, height, (int)format, headerSize));
        }
    }

    public static Image Decode(string extension, ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty)
        {
            throw new ArgumentException("Empty image.", nameof(data));
        }

        fixed (byte* type = Utf8.Encode(extension))
        {
            fixed (byte* bytes = data)
            {
                return new(NativeMethods.LoadImageFromMemory(type, bytes, data.Length));
            }
        }
    }

    public static Image[] LoadAnimation(string path)
    {
        int count;
        fixed (byte* file = Utf8.Encode(path))
        {
            var image = NativeMethods.LoadImageAnim(file, &count);
            return SplitFrames(image, count);
        }
    }

    public static Image[] DecodeAnimation(string extension, ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty)
        {
            throw new ArgumentException("Empty animation.", nameof(data));
        }

        int count;
        fixed (byte* type = Utf8.Encode(extension))
        {
            fixed (byte* bytes = data)
            {
                var image = NativeMethods.LoadImageAnimFromMemory(type, bytes, data.Length, &count);
                return SplitFrames(image, count);
            }
        }
    }

    private static Image[] SplitFrames(N.Image image, int count)
    {
        using var source = new Image(image);
        if (count < 1)
        {
            throw new InvalidDataException("No animation frames.");
        }

        ValidateSize(image.width, image.height);
        int stride = NativeMethods.GetPixelDataSize(image.width, image.height, image.format);
        var frames = new Image[count];
        try
        {
            for (int i = 0; i < count; i++)
            {
                image.data = (byte*)source.Native.data + checked(i * stride);
                frames[i] = new(NativeMethods.ImageCopy(image));
            }
            return frames;
        }
        catch
        {
            foreach (var frame in frames)
            {
                frame?.Dispose();
            }

            throw;
        }
    }

    public Image Copy() => new(NativeMethods.ImageCopy(Native));

    public Image Copy(Rect region)
    {
        ValidateRegion(region, Width, Height);
        return new(NativeMethods.ImageFromImage(Pixels, region.Native));
    }

    public Image Channel(int channel)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan((uint)channel, 3u);
        return new(NativeMethods.ImageFromChannel(Pixels, channel));
    }

    public bool Save(string path)
    {
        fixed (byte* file = Utf8.Encode(path))
        {
            return NativeMethods.ExportImage(Pixels, file);
        }
    }

    public bool ExportAsCode(string path)
    {
        fixed (byte* file = Utf8.Encode(path))
        {
            return NativeMethods.ExportImageAsCode(Native, file);
        }
    }

    public byte[] Encode(string extension = ".png")
    {
        int length;
        fixed (byte* type = Utf8.Encode(extension))
        {
            byte* data = NativeMethods.ExportImageToMemory(Pixels, type, &length);
            try
            {
                if (data == null || length <= 0)
                {
                    throw new InvalidOperationException("Image encoding failed.");
                }

                return new ReadOnlySpan<byte>(data, length).ToArray();
            }
            finally { NativeMethods.MemFree(data); }
        }
    }

    public Color this[int x, int y]
    {
        get
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)x, (uint)Width);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)y, (uint)Height);
            return NativeMethods.GetImageColor(Pixels, x, y);
        }
        set
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)x, (uint)Width);
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual((uint)y, (uint)Height);
            DrawPixel(x, y, value);
        }
    }

    public void CopyColorsTo(Span<Color> destination)
    {
        int count = checked(Width * Height);
        if (destination.Length < count)
        {
            throw new ArgumentException("Destination is too small.", nameof(destination));
        }

        if (Format == PixelFormat.R8G8B8A8)
        {
            new ReadOnlySpan<Color>(Native.data, count).CopyTo(destination);
            return;
        }
        var colors = NativeMethods.LoadImageColors(Pixels);
        if (colors == null)
        {
            throw new InvalidOperationException("Could not read pixel colors.");
        }

        try { new ReadOnlySpan<Color>(colors, count).CopyTo(destination); }
        finally { NativeMethods.UnloadImageColors(colors); }
    }

    public int CopyPaletteTo(Span<Color> destination)
    {
        if (destination.IsEmpty)
        {
            return 0;
        }

        int count;
        var palette = NativeMethods.LoadImagePalette(Pixels, destination.Length, &count);
        if (palette == null)
        {
            throw new InvalidOperationException("Could not read image palette.");
        }

        try { new ReadOnlySpan<Color>(palette, count).CopyTo(destination); }
        finally { NativeMethods.UnloadImagePalette(palette); }
        return count;
    }

    public Rect AlphaBorder(float threshold = 0) => Rect.FromNative(NativeMethods.GetImageAlphaBorder(Pixels, threshold));

    public void ConvertTo(PixelFormat format)
    {
        using var mutation = new Mutation(this);
        RequireFormat(format);
        fixed (N.Image* image = &Editable)
        {
            NativeMethods.ImageFormat(image, (int)format);
        }
    }

    public void Crop(Rect region)
    {
        using var mutation = new Mutation(this);
        ValidateRegion(region, Width, Height);
        fixed (N.Image* image = &Editable)
        {
            NativeMethods.ImageCrop(image, region.Native);
        }
    }

    public void Resize(int width, int height, bool nearest = false)
    {
        using var mutation = new Mutation(this);
        ValidateSize(width, height);
        if (nearest)
        {
            ValidateNearest(Width, width);
            ValidateNearest(Height, height);
        }
        fixed (N.Image* image = &Editable)
        {
            if (nearest)
            {
                NativeMethods.ImageResizeNN(image, width, height);
            }
            else
            {
                NativeMethods.ImageResize(image, width, height);
            }
        }
    }

    private static void ValidateNearest(int source, int destination)
    {
        // ImageResizeNN computes each source index with signed 16.16 arithmetic.
        long last = (destination - 1L) * (((long)source << 16) / destination + 1);
        if (source > short.MaxValue || last > int.MaxValue || (last >> 16) >= source)
        {
            throw new ArgumentOutOfRangeException(nameof(destination), "Dimensions exceed raylib's nearest-neighbor limits.");
        }
    }

    public void ResizeCanvas(int width, int height, int x, int y, Color fill)
    {
        using var mutation = new Mutation(this);
        ValidateSize(width, height);
        if (x <= -Width || x >= width || y <= -Height || y >= height)
        {
            throw new ArgumentOutOfRangeException(nameof(x), "The old and new canvases must overlap.");
        }

        fixed (N.Image* image = &Editable)
        {
            NativeMethods.ImageResizeCanvas(image, width, height, x, y, fill);
        }
    }

    public void ApplyMask(Image mask)
    {
        using var mutation = new Mutation(this);
        if (Width != mask.Width || Height != mask.Height || mask == this)
        {
            throw new ArgumentException("Use a distinct mask with matching dimensions.", nameof(mask));
        }

        fixed (N.Image* image = &Editable)
        {
            NativeMethods.ImageAlphaMask(image, mask.Pixels);
        }
    }

    public void Convolve(ReadOnlySpan<float> kernel)
    {
        using var mutation = new Mutation(this);
        int side = (int)Math.Sqrt(kernel.Length);
        if (side % 2 == 0 || side * side != kernel.Length)
        {
            throw new ArgumentException("Use a square kernel with odd side length.", nameof(kernel));
        }

        fixed (float* values = kernel)
        {
            fixed (N.Image* image = &Editable)
            {
                NativeMethods.ImageKernelConvolution(image, values, kernel.Length);
            }
        }
    }

    public void Dither(int red, int green, int blue, int alpha)
    {
        using var mutation = new Mutation(this);
        if ((red, green, blue, alpha) is not ((5, 6, 5, 0) or (5, 5, 5, 1) or (4, 4, 4, 4)))
        {
            throw new ArgumentException("Choose RGB565, RGBA5551 or RGBA4444.");
        }

        fixed (N.Image* image = &Editable)
        {
            NativeMethods.ImageDither(image, red, green, blue, alpha);
        }
    }

    public void Draw(Image source, Rect region, Rect destination, Color tint)
    {
        using var mutation = new Mutation(this);
        if (source == this)
        {
            throw new ArgumentException("Use a distinct source.", nameof(source));
        }

        ValidateRegion(region, source.Width, source.Height);
        ValidateRegion(destination, Width, Height);
        fixed (N.Image* image = &Editable)
        {
            NativeMethods.ImageDraw(image, source.Pixels, region.Native, destination.Native, tint);
        }
    }

    public static Image Solid(int width, int height, Color color)
    {
        ValidateSize(width, height);
        return new(NativeMethods.GenImageColor(width, height, color));
    }

    public static Image GradientLinear(int width, int height, int direction, Color start, Color end)
    {
        ValidateSize(width, height);
        return new(NativeMethods.GenImageGradientLinear(width, height, direction, start, end));
    }

    public static Image GradientRadial(int width, int height, float density, Color inner, Color outer)
    {
        ValidateSize(width, height);
        return new(NativeMethods.GenImageGradientRadial(width, height, density, inner, outer));
    }

    public static Image GradientSquare(int width, int height, float density, Color inner, Color outer)
    {
        ValidateSize(width, height);
        return new(NativeMethods.GenImageGradientSquare(width, height, density, inner, outer));
    }

    public static Image Checkerboard(int width, int height, int checksX, int checksY, Color col1, Color col2)
    {
        ValidateSize(width, height);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(checksX);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(checksY);
        return new(NativeMethods.GenImageChecked(width, height, checksX, checksY, col1, col2));
    }

    public static Image WhiteNoise(int width, int height, float factor)
    {
        ValidateSize(width, height);
        return new(NativeMethods.GenImageWhiteNoise(width, height, factor));
    }

    public static Image PerlinNoise(int width, int height, int offsetX, int offsetY, float scale)
    {
        ValidateSize(width, height);
        return new(NativeMethods.GenImagePerlinNoise(width, height, offsetX, offsetY, scale));
    }

    public static Image Cellular(int width, int height, int tileSize)
    {
        ValidateSize(width, height);
        if (tileSize <= 0 || tileSize > Math.Min(width, height))
        {
            throw new ArgumentOutOfRangeException(nameof(tileSize));
        }

        return new(NativeMethods.GenImageCellular(width, height, tileSize));
    }

    public static Image TextPattern(int width, int height, string text)
    {
        ValidateSize(width, height);
        ArgumentException.ThrowIfNullOrEmpty(text);
        fixed (byte* bytes = Utf8.Encode(text))
        {
            return new(NativeMethods.GenImageText(width, height, bytes));
        }
    }

    public void PadToPowerOfTwo(Color fill)
    {
        using var mutation = new Mutation(this);
        fixed (N.Image* image = &Editable)
        {
            NativeMethods.ImageToPOT(image, fill);
        }
    }

    public void AlphaCrop(float threshold)
    {
        using var mutation = new Mutation(this);
        fixed (N.Image* image = &Editable)
        {
            NativeMethods.ImageAlphaCrop(image, threshold);
        }
    }

    public void AlphaClear(Color color, float threshold)
    {
        using var mutation = new Mutation(this);
        ref var data = ref Editable;
        if (data.format != (int)PixelFormat.R8G8B8A8 || threshold is not (>= 0 and <= 1))
        {
            fixed (N.Image* image = &data)
            {
                NativeMethods.ImageAlphaClear(image, color, threshold);
            }

            return;
        }

        int cutoff = (int)(threshold * 255f);
        var pixels = new Span<Color>(data.data, checked(data.width * data.height));
        if (Vector128.IsHardwareAccelerated && BitConverter.IsLittleEndian &&
            pixels.Length >= Vector128<uint>.Count)
        {
            ClearAlphaVectorized(MemoryMarshal.Cast<Color, uint>(pixels), color, cutoff);
            return;
        }

        foreach (ref var pixel in pixels)
        {
            if (pixel.A <= cutoff)
            {
                pixel = color;
            }
        }
    }

    public void AlphaPremultiply()
    {
        using var mutation = new Mutation(this);
        ref var data = ref Editable;
        if (data.format != (int)PixelFormat.R8G8B8A8)
        {
            fixed (N.Image* image = &data)
            {
                NativeMethods.ImageAlphaPremultiply(image);
            }

            return;
        }
        var pixels = new Span<Color>(data.data, checked(data.width * data.height));
        MultiplyPixels(pixels, default, premultiply: true);
    }

    public void BlurGaussian(int blurSize)
    {
        using var mutation = new Mutation(this);
        if (blurSize < 1 || blurSize >= Math.Min(Width, Height))
        {
            throw new ArgumentOutOfRangeException(nameof(blurSize));
        }

        fixed (N.Image* image = &Editable)
        {
            NativeMethods.ImageBlurGaussian(image, blurSize);
        }
    }

    public void GenerateMipmaps()
    {
        using var mutation = new Mutation(this);
        fixed (N.Image* image = &Editable)
        {
            NativeMethods.ImageMipmaps(image);
        }
    }

    public void FlipVertical()
    {
        using var mutation = new Mutation(this);
        fixed (N.Image* image = &Editable)
        {
            NativeMethods.ImageFlipVertical(image);
        }
    }

    public void FlipHorizontal()
    {
        using var mutation = new Mutation(this);
        ref var data = ref Editable;
        if (data.format == (int)PixelFormat.R8G8B8A8)
        {
            var pixels = new Span<uint>(data.data, checked(data.width * data.height));
            for (int start = 0; start < pixels.Length; start += data.width)
            {
                pixels.Slice(start, data.width).Reverse();
            }

            return;
        }

        fixed (N.Image* image = &data)
        {
            NativeMethods.ImageFlipHorizontal(image);
        }
    }

    public void Rotate(int degrees)
    {
        using var mutation = new Mutation(this);
        if (degrees is < -359 or > 359)
        {
            throw new ArgumentOutOfRangeException(nameof(degrees));
        }

        var (sin, cos) = MathF.SinCos(degrees * MathF.PI / 180);
        double width = Math.Ceiling(MathF.Abs(Width * cos) + MathF.Abs(Height * sin));
        double height = Math.Ceiling(MathF.Abs(Height * cos) + MathF.Abs(Width * sin));
        if (width * height * 16 > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(degrees), "Rotated image exceeds raylib's pixel limits.");
        }

        fixed (N.Image* image = &Editable)
        {
            NativeMethods.ImageRotate(image, degrees);
        }
    }

    public void RotateClockwise()
    {
        using var mutation = new Mutation(this);
        fixed (N.Image* image = &Editable)
        {
            NativeMethods.ImageRotateCW(image);
        }
    }

    public void RotateCounterclockwise()
    {
        using var mutation = new Mutation(this);
        fixed (N.Image* image = &Editable)
        {
            NativeMethods.ImageRotateCCW(image);
        }
    }

    public void Tint(Color color)
    {
        using var mutation = new Mutation(this);
        ref var data = ref Editable;
        if (data.format != (int)PixelFormat.R8G8B8A8)
        {
            fixed (N.Image* image = &data)
            {
                NativeMethods.ImageColorTint(image, color);
            }

            return;
        }
        var pixels = new Span<Color>(data.data, checked(data.width * data.height));
        MultiplyPixels(pixels, color, premultiply: false);
    }

    public void Invert()
    {
        using var mutation = new Mutation(this);
        ref var image = ref Editable;
        if (image.format != (int)PixelFormat.R8G8B8A8)
        {
            fixed (N.Image* data = &image)
            {
                NativeMethods.ImageColorInvert(data);
            }

            return;
        }

        var pixels = new Span<uint>(image.data, checked(image.width * image.height));
        uint rgb = Unsafe.BitCast<Color, uint>(new Color(255, 255, 255, 0));
        int i = 0;
        if (Vector128.IsHardwareAccelerated)
        {
            var vectors = MemoryMarshal.Cast<uint, Vector128<uint>>(pixels);
            var mask = Vector128.Create(rgb);
            foreach (ref var vector in vectors)
            {
                vector ^= mask;
            }

            i = vectors.Length * Vector128<uint>.Count;
        }
        for (; i < pixels.Length; i++)
        {
            pixels[i] ^= rgb;
        }
    }

    public void Grayscale()
    {
        using var mutation = new Mutation(this);
        fixed (N.Image* image = &Editable)
        {
            NativeMethods.ImageColorGrayscale(image);
        }
    }

    public void AdjustContrast(float contrast)
    {
        using var mutation = new Mutation(this);
        fixed (N.Image* image = &Editable)
        {
            NativeMethods.ImageColorContrast(image, contrast);
        }
    }

    public void AdjustBrightness(int brightness)
    {
        using var mutation = new Mutation(this);
        ref var data = ref Editable;
        if (data.format != (int)PixelFormat.R8G8B8A8)
        {
            fixed (N.Image* image = &data)
            {
                NativeMethods.ImageColorBrightness(image, brightness);
            }

            return;
        }
        var pixels = new Span<Color>(data.data, checked(data.width * data.height));
        BrightenPixels(pixels, brightness);
    }

    public void ReplaceColor(Color color, Color replace)
    {
        using var mutation = new Mutation(this);
        ref var image = ref Editable;
        if (image.format != (int)PixelFormat.R8G8B8A8)
        {
            fixed (N.Image* data = &image)
            {
                NativeMethods.ImageColorReplace(data, color, replace);
            }

            return;
        }

        var pixels = new Span<uint>(image.data, checked(image.width * image.height));
        pixels.Replace(Unsafe.BitCast<Color, uint>(color), Unsafe.BitCast<Color, uint>(replace));
    }

    public void Clear(Color color)
    {
        using var mutation = new Mutation(this);
        fixed (N.Image* image = &Editable)
        {
            NativeMethods.ImageClearBackground(image, color);
        }
    }

    public void DrawPixel(int posX, int posY, Color color)
    {
        using var mutation = new Mutation(this);
        fixed (N.Image* image = &Editable)
        {
            NativeMethods.ImageDrawPixel(image, posX, posY, color);
        }
    }

    public void DrawPixel(Vector2 position, Color color)
    {
        using var mutation = new Mutation(this);
        fixed (N.Image* image = &Editable)
        {
            NativeMethods.ImageDrawPixelV(image, position, color);
        }
    }

    public void DrawLine(int startPosX, int startPosY, int endPosX, int endPosY, Color color)
    {
        using var mutation = new Mutation(this);
        fixed (N.Image* image = &Editable)
        {
            NativeMethods.ImageDrawLine(image, startPosX, startPosY, endPosX, endPosY, color);
        }
    }

    public void DrawLine(Vector2 start, Vector2 end, Color color)
    {
        using var mutation = new Mutation(this);
        fixed (N.Image* image = &Editable)
        {
            NativeMethods.ImageDrawLineV(image, start, end, color);
        }
    }

    public void DrawLine(Vector2 start, Vector2 end, int thick, Color color)
    {
        using var mutation = new Mutation(this);
        fixed (N.Image* image = &Editable)
        {
            NativeMethods.ImageDrawLineEx(image, start, end, thick, color);
        }
    }

    public void DrawCircle(int centerX, int centerY, int radius, Color color)
    {
        using var mutation = new Mutation(this);
        fixed (N.Image* image = &Editable)
        {
            NativeMethods.ImageDrawCircle(image, centerX, centerY, radius, color);
        }
    }

    public void DrawCircle(Vector2 center, int radius, Color color)
    {
        using var mutation = new Mutation(this);
        fixed (N.Image* image = &Editable)
        {
            NativeMethods.ImageDrawCircleV(image, center, radius, color);
        }
    }

    public void DrawCircleLines(int centerX, int centerY, int radius, Color color)
    {
        using var mutation = new Mutation(this);
        fixed (N.Image* image = &Editable)
        {
            NativeMethods.ImageDrawCircleLines(image, centerX, centerY, radius, color);
        }
    }

    public void DrawCircleLines(Vector2 center, int radius, Color color)
    {
        using var mutation = new Mutation(this);
        fixed (N.Image* image = &Editable)
        {
            NativeMethods.ImageDrawCircleLinesV(image, center, radius, color);
        }
    }

    public void DrawRectangle(int posX, int posY, int width, int height, Color color)
    {
        using var mutation = new Mutation(this);
        fixed (N.Image* image = &Editable)
        {
            NativeMethods.ImageDrawRectangle(image, posX, posY, width, height, color);
        }
    }

    public void DrawRectangle(Vector2 position, Vector2 size, Color color)
    {
        using var mutation = new Mutation(this);
        fixed (N.Image* image = &Editable)
        {
            NativeMethods.ImageDrawRectangleV(image, position, size, color);
        }
    }

    public void DrawRectangle(Rect rec, Color color)
    {
        using var mutation = new Mutation(this);
        fixed (N.Image* image = &Editable)
        {
            NativeMethods.ImageDrawRectangleRec(image, rec.Native, color);
        }
    }

    public void DrawRectangleLines(Rect rec, int thick, Color color)
    {
        using var mutation = new Mutation(this);
        fixed (N.Image* image = &Editable)
        {
            NativeMethods.ImageDrawRectangleLines(image, rec.Native, thick, color);
        }
    }

    public void DrawTriangle(Vector2 v1, Vector2 v2, Vector2 v3, Color color)
    {
        using var mutation = new Mutation(this);
        fixed (N.Image* image = &Editable)
        {
            NativeMethods.ImageDrawTriangle(image, v1, v2, v3, color);
        }
    }

    public void DrawTriangle(Vector2 v1, Vector2 v2, Vector2 v3, Color c1, Color c2, Color c3)
    {
        using var mutation = new Mutation(this);
        fixed (N.Image* image = &Editable)
        {
            NativeMethods.ImageDrawTriangleEx(image, v1, v2, v3, c1, c2, c3);
        }
    }

    public void DrawTriangleLines(Vector2 v1, Vector2 v2, Vector2 v3, Color color)
    {
        using var mutation = new Mutation(this);
        fixed (N.Image* image = &Editable)
        {
            NativeMethods.ImageDrawTriangleLines(image, v1, v2, v3, color);
        }
    }

    public void DrawTriangleFan(ReadOnlySpan<Vector2> points, Color color)
    {
        using var mutation = new Mutation(this);
        if (points.Length < 3)
        {
            return;
        }

        fixed (Vector2* data = points)
        {
            fixed (N.Image* image = &Editable)
            {
                NativeMethods.ImageDrawTriangleFan(image, data, points.Length, color);
            }
        }
    }

    public void DrawTriangleStrip(ReadOnlySpan<Vector2> points, Color color)
    {
        using var mutation = new Mutation(this);
        if (points.Length < 3)
        {
            return;
        }

        fixed (Vector2* data = points)
        {
            fixed (N.Image* image = &Editable)
            {
                NativeMethods.ImageDrawTriangleStrip(image, data, points.Length, color);
            }
        }
    }
}

public sealed unsafe partial class Window
{
    public Image Capture()
    {
        EnsureOpen();
        return new(NativeMethods.LoadImageFromScreen());
    }

    public Image GetClipboardImage()
    {
        EnsureOpen();
        return new(NativeMethods.GetClipboardImage());
    }

    public void TakeScreenshot(string path)
    {
        EnsureOpen();
        // Native TakeScreenshot always prefixes raylib's startup directory.
        if (Path.IsPathRooted(path))
        {
            using var screen = Capture();
            if (!screen.Save(path))
            {
                throw new IOException("Screenshot export failed.");
            }

            return;
        }
        fixed (byte* file = Utf8.Encode(path))
        {
            NativeMethods.TakeScreenshot(file);
        }
    }

    private static N.Image Icon(Image image)
    {
        if (image.Format != PixelFormat.R8G8B8A8)
        {
            throw new ArgumentException("Window icons must use RGBA8.", nameof(image));
        }

        return image.Native;
    }

    public void SetIcon(Image image)
    {
        EnsureOpen();
        NativeMethods.SetWindowIcon(Icon(image));
    }

    public void SetIcons(ReadOnlySpan<Image> images)
    {
        EnsureOpen();
        if (images.IsEmpty)
        {
            throw new ArgumentException("Supply at least one icon.", nameof(images));
        }

        Span<N.Image> icons = images.Length <= 16 ? stackalloc N.Image[images.Length] : new N.Image[images.Length];
        for (int i = 0; i < images.Length; i++)
        {
            icons[i] = Icon(images[i]);
        }

        fixed (N.Image* data = icons)
        {
            NativeMethods.SetWindowIcons(data, icons.Length);
        }
    }
}
