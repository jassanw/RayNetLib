# Edit RGBA8 pixels in place

`Image.EditRgba` requires `PixelFormat.R8G8B8A8` and a single mip level.
Use `ConvertTo` for other uncompressed formats. Generate mipmaps after the last edit.

The callback receives the image's pixels in row order. Use `y * width + x` to index a pixel.
This example draws white stripes on a black image.

```csharp
using System;
using RayNetLib;

using var image = Image.Solid(320, 180, Color.Black);
image.EditRgba(static pixels =>
{
	for (int i = 0; i < pixels.Length; i += 2)
	{
		pixels[i] = Color.White;
	}
});
```

Use the span only inside the callback. Writes persist even if the callback throws.
While it runs, attempts to resize, dispose of, or otherwise modify the image throw `InvalidOperationException`.
Synchronize access if you share the image across threads.

For whole-image edits, call `Tint`, `AdjustBrightness`, `AlphaPremultiply`, `AlphaClear` or `FlipHorizontal` directly. These operations edit RGBA8 pixels in place.

`AlphaClear` replaces the entire pixel when its alpha is at or below the threshold. For example, `image.AlphaClear(Color.Black, 0.5f)` replaces pixels with alpha values from 0 through 127 with opaque black.

## Upload part of a wider surface

Slice the source at the first pixel to copy. Set `sourceStride` to the number of colors between row starts.
This copies a 32 × 16 region at (10, 20) on a 320-pixel-wide surface to (4, 6) on the texture.

```csharp
static void UploadTile(Texture texture, ReadOnlySpan<Color> source)
{
	texture.Update(new Rect(4, 6, 32, 16), source[(20 * 320 + 10)..], sourceStride: 320);
}
```

Use whole pixels inside the destination RGBA8 texture. The stride must be at least the region width.
The last row needs no trailing padding. If you omit the stride, pass exactly `width * height` colors.

[Pixel editing and texture upload benchmarks](../benchmarks/PixelEdits.cs)
