# Images, textures, text, and shaders

Use trusted assets. raylib decodes files in native code. Keep an `Image` in CPU memory for edits, then upload it once and reuse the texture.

## Render to a texture

Clear the target before drawing. A later clear can leave queued geometry visible. Use a negative source height to display the target upright. Flip the pixels vertically before saving.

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
if (!pixels.Save("checker.png"))
{
	throw new IOException("Could not save the render pass.");
}
```

The target owns its texture. End the target scope before reading or sampling it. Dispose GPU resources on the [window thread](Desktop.md) between frames. Closing the window releases remaining resources.

## Edit pixels

Use each image on one thread at a time. Dispose every image, including copies, captures, and individual animation frames. Edit uncompressed images before generating mipmaps.

- [Edit RGBA8 pixels in place](PixelEdits.md) with `Image.EditRgba`. Use `CopyColorsTo` for a separate copy.
- `Image.Draw` requires distinct images and whole-pixel rectangles inside their bounds.
- `Texture.Update` accepts RGBA8 colors. `UpdateBytes` takes tightly packed bytes in the texture's uncompressed format.
- `Color.ReadPixel` accepts uncompressed formats. `WritePixel` accepts integer formats through `PixelFormat.R8G8B8A8`.

`window.TakeScreenshot` resolves relative paths against raylib's startup directory. Use an absolute path to control the destination. Clipboard images and window icons depend on the desktop backend.

## Text and fonts

Pass valid UTF-8 without NUL bytes to `DrawTextUtf8`. See [drawing labels and scores](Batches.md#reuse-labels-and-format-scores) for reusable and interpolated text.

`Text.Format` uses invariant .NET composite formatting, such as `Text.Format("{0}%", 50)`. String indices count UTF-16 code units. `ByteCount`, `ReadFirst`, `ReadLast`, and `Encode` report UTF-8 byte counts.

Bitmap fonts require an RGBA8 image with a key-color border along the top and left. Limit the image to 256 glyphs. For bitmap files, `LoadFont(path)` uses magenta and starts at U+0020. Dispose `FontData` and its atlas image separately.

## Shaders

Pass `null` for one stage to use raylib's default. This desktop OpenGL example uses the window and tile above.

```csharp
using var shader = window.CompileShader(null, """
	#version 330
	uniform float red;
	out vec4 finalColor;
	void main() { finalColor = vec4(red, 0.0, 0.0, 1.0); }
	""");
int red = shader.Uniform("red");
using (var frame = window.BeginFrame(Color.Black))
{
	using (frame.BeginShader(shader))
	{
		shader.Set(red, 0.8f);
		frame.DrawTexture(tile, Vector2.Zero, Color.White);
	}
}
```

Cache uniform and attribute locations. A missing location returns -1. Bind sampler textures inside the shader scope before drawing. Rebind after each batch flush and keep textures alive through the frame.
