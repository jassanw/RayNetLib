# Images, textures, text and shaders

Use `Image` for pixels in CPU memory. Upload an image once, reuse the texture between frames, and release the texture before closing its window. The following example renders through a target and saves a top-down PNG.

```csharp
using System.Numerics;
using RayNetLib;

using var window = new Window(640, 360, "Render pass");
using var checker = Image.Checkerboard(128, 128, 16, 16, Color.Black, Color.White);
using var tile = window.Upload(checker);
using var target = window.CreateRenderTarget(128, 128);
using var font = window.GetDefaultFont();

using (var frame = window.BeginFrame(Color.Black))
{
    using (frame.BeginTarget(target))
    {
        frame.Clear(Color.Black);
        frame.DrawTexture(tile, Vector2.Zero, Color.White);
        frame.DrawText(font, "RayNetLib", new Vector2(4, 8), 20, 1, new Color(220, 60, 90));
    }
    frame.DrawTexture(target.Texture, new Rect(0, 0, 128, -128), Vector2.Zero, Color.White);
}

using var pixels = target.Texture.Read();
pixels.FlipVertical();
if (!pixels.Save("checker.png")) throw new IOException("Could not save the render pass.");
```

Call `frame.Clear` immediately after entering a render target, before submitting geometry. It clears the active color and depth buffers. Geometry queued in the current batch can still render after a clear. `window.TakeScreenshot` resolves relative names against raylib's startup directory. For an absolute path the wrapper captures the screen and saves the image directly.

For bitmap fonts provide an RGBA8 image with a top and left border in the key color. The wrapper checks glyph bounds, Unicode values and raylib's 256-glyph limit before native parsing. The filename overload uses magenta as the key and starts at U+0020 for image files.

## Ownership and pixel storage

- An image owns its native allocation. Dispose every image, including copies, captured frames, glyph images and each element of an animation array. Use one thread at a time per CPU resource. The library does not expose native pixel views that could survive a resize. `CopyColorsTo` and `CopyPaletteTo` write into caller-owned spans.
- Use trusted assets. File decoders run native code. Edit an uncompressed base image before generating mipmaps. Image.Draw requires whole-pixel rectangles fully inside both images. `Texture.Update` takes RGBA8 colors. `UpdateBytes` accepts tightly packed pixels in the texture's own uncompressed format. A region must have integral dimensions and coordinates.
- Windows own GPU resources. Use the window thread and release them between frames, after raylib flushes buffered draws. Closing a window also releases its remaining resources. A render target owns its texture. Disposing the borrowed texture has no effect. Reading or sampling it while drawing into the target throws. Cubemaps are for material maps.
- `SetShapesTexture` keeps a reference until reset or disposal. `ShapesTexture` is null when using the built-in atlas. Capture with `window.Capture()`. The desktop backend determines clipboard image and window icon support.

## Text

Use `DrawTextUtf8` for pre-encoded bytes. Supply valid UTF-8 without a trailing NUL. Drawing, measuring and conversion reject embedded NULs. Short conversions use stack storage and longer text rents a buffer. `Font.Measure` and `Font.GetGlyph` use raylib font metrics. Disposing a default font wrapper leaves the native built-in font available. `FontData` owns CPU glyphs. Its atlas image has an independent lifetime.

`Text` uses managed string operations to avoid shared native scratch buffers and unmanaged varargs. `Format` accepts invariant .NET composite formatting, such as `Text.Format("{0}%", 50)`. String positions and spans use UTF-16 indices. `ByteCount`, `ReadFirst`, `ReadLast` and `Encode` use UTF-8 byte lengths. Case conversion uses invariant casing. `ReplaceBetween` replaces the first delimited value and keeps the delimiters. String results have no raylib temporary-buffer limit. These are C# semantics and do not guarantee parity with C format strings or byte-based string slicing.

## Shaders

Pass a null stage to use the default vertex or fragment shader. Cache locations from `shader.Uniform(name)` or `shader.Attribute(name)`. A missing location returns -1. Set a scalar, vector or matrix using `shader.Set(location, value)`. For a sampler, bind the texture inside the shader scope before drawing. Rebind after a batch flush. Keep textures alive until the frame ends.

```csharp
using var shader = window.CompileShader(null, """
    #version 330
    uniform float red;
    out vec4 finalColor;
    void main() { finalColor = vec4(red, 0.0, 0.0, 1.0); }
    """);
int red = shader.Uniform("red");
using (var frame = window.BeginFrame(Color.Black))
using (frame.BeginShader(shader))
{
    shader.Set(red, 0.8f);
    frame.DrawTexture(tile, Vector2.Zero, Color.White);
}
```

The examples assume desktop OpenGL. The package checks exercise PNG round trips, copied pixels, Unicode, render target orientation, the built-in font, shader output and invalid shader source. They do not exhaustively exercise platform clipboard integration, every codec, custom font packing or GPU driver differences.
