# Draw sprites, rectangles, and pixels in order

Upload the atlas once with `window.Upload(image)` and keep it alive through the frame.
Use a 2D texture other than the active render target, even for an empty sprite span.

```csharp
using System;
using System.Numerics;
using RayNetLib;

static void DrawBoard(Frame frame, Texture atlas, ReadOnlySpan<Sprite> tiles,
	ReadOnlySpan<Rect> highlights, ReadOnlySpan<Vector2> glints)
{
	using var clip = frame.BeginScissor(0, 0, 320, 180);
	frame.DrawSprites(atlas, tiles);
	frame.DrawRectangles(highlights, new Color(255, 230, 0, 80));
	frame.DrawPixels(glints, Color.White);
}
```

Each `Sprite` takes source and destination rectangles in pixels, a tint, and an optional origin and clockwise rotation in degrees.
Pass only the populated slice of each span. RayNetLib reads it immediately and issues one native draw per item in input order.
raylib handles GPU batching.

## Reuse labels and format scores

Create a `PreparedText` once for each fixed label. For changing text, size the scratch buffer in UTF-8 bytes.
If the text exceeds the buffer, `TryDrawText` returns `false` without drawing. Embedded NUL characters throw `ArgumentException`.

```csharp
static bool DrawScore(Frame frame, PreparedText heading, int score)
{
	frame.DrawPreparedText(heading, 8, 8, 20, Color.White);
	Span<byte> scratch = stackalloc byte[64];
	return frame.TryDrawText(8, 30, 20, Color.White, scratch, $"Score {score:D6}");
}
```

[Drawing and text benchmarks](../benchmarks/Batches.cs)
