# Drawing from spans and reusing labels

Create an atlas with `Window.Upload(image)` and keep it alive until the frame ends. Each `Sprite` uses pixel rectangles and a tint. The optional origin and clockwise rotation in degrees match `Frame.DrawTexture`.

```csharp
using RayNetLib;
using System.Numerics;

static void DrawBoard(Frame frame, Texture atlas, ReadOnlySpan<Sprite> tiles,
    ReadOnlySpan<Rect> highlights, ReadOnlySpan<Vector2> glints)
{
    using var clip = frame.BeginScissor(0, 0, 320, 180);
    frame.DrawSprites(atlas, tiles);
    frame.DrawRectangles(highlights, new Color(255, 230, 0, 80));
    frame.DrawPixels(glints, Color.White);
}
```

Pass a slice to submit only the live entries. The methods consume the spans immediately and preserve order. Overlapping translucent items blend in that order. Each method checks the active frame once. `DrawSprites` also requires a live 2D atlas, even for an empty span. Reading the current render target as the atlas is invalid.

These methods submit one native draw per element with the standard raylib library. They reduce managed checks and leave GPU batching to raylib. They never sort entries or merge layers.

## Labels and counters

Construct a `PreparedText` once for each label that changes infrequently. For changing values, `TryDrawText` formats an interpolated string as UTF-8 into your scratch space. Reuse the same buffer across calls. Size it for encoded bytes, including multibyte glyphs. A short buffer returns `false` without drawing. Embedded NUL characters throw `ArgumentException`.

```csharp
static void DrawScore(Frame frame, PreparedText heading, int score)
{
    frame.DrawPreparedText(heading, 8, 8, 20, Color.White);
    Span<byte> scratch = stackalloc byte[64];
    if (!frame.TryDrawText(8, 30, 20, Color.White, scratch, $"Score {score:D6}"))
        throw new InvalidOperationException("Score exceeds the HUD buffer.");
}
```

Both APIs use the default font. The standard UTF-8 interpolation handler supports numeric formats. Custom formatters can allocate. `TryDrawText` passes the result through `DrawTextUtf8` for validation and null termination.

## Reproduce the comparison

Run from the repository root with the native package installed and a display available. The benchmark opens a hidden window.

```powershell
$old = $env:DOTNET_TieredCompilation
try {
    $env:DOTNET_TieredCompilation = '0'
    dotnet run --file benchmarks/Batches.cs -c Release
} finally {
    $env:DOTNET_TieredCompilation = $old
}
```

Pass `-- --check` to run only the readback checks. The full workload also checks every pixel against the individual submissions after every sample. Four warmup pairs precede six measured pairs for each workload. The first variant alternates with each round. Timing covers draw submission on the calling thread, including native calls and any driver stalls during submission. A second interval starts before frame setup and ends after the texture readback, including synchronization with the driver. Neither interval includes comparing pixel values. Managed byte counts apply only to submission on the calling thread. The draw count is the number of raylib drawing calls implied by the loop. It cannot measure GPU draw calls or device execution time.

### Windows x64 observations

The comparison used .NET 11, Intel Iris Xe Graphics and the official Windows x64 raylib 6.0 binary with SHA-256 `C62606798C3F736B479DB7721AED884102060541B743FD81BE3E687AC6DE3E67`. Each row gives the median CPU submission time in milliseconds with the observed minimum and maximum in parentheses. The last column includes frame setup, submission, presentation and readback. Its two medians follow the same individual then batch order.

| Workload | Native draw calls per variant | Individual ms | Batch ms | Through readback ms |
| --- | ---: | ---: | ---: | ---: |
| Atlas | 10,000 | 3.54 (3.20 to 17.10) | 3.13 (2.49 to 4.20) | 5.56 / 5.13 |
| Rectangles | 10,000 | 3.99 (3.00 to 7.53) | 3.41 (2.81 to 4.35) | 10.43 / 8.96 |
| Pixels | 10,000 | 3.55 (2.54 to 5.77) | 3.13 (2.58 to 5.24) | 6.37 / 6.51 |
| Prepared labels | 256 | 1.80 (1.51 to 6.38) | 2.94 (1.26 to 12.54) | 7.79 / 8.91 |
| Formatted labels | 256 | 1.70 (1.38 to 4.38) | 4.92 (1.66 to 27.42) | 8.12 / 16.74 |

All 100 target captures, including warmups, matched their reference pixels. The interpolated string baseline allocated 10,240 managed bytes for 256 labels in each timed round. The UTF-8 handler allocated zero. The other four workloads allocated zero on both paths.

**Timing was inconclusive.** The host ran other builds during testing. All ranges overlapped and both label medians increased. A diagnostic repeat restricted to one logical processor still had overlapping ranges and much longer readback times. A separate JIT inspection showed one frame check before the sprite and pixel loops and a native call inside each loop. Use these APIs for span submission and predictable managed allocations. Repeat the timing comparison on an idle host before assuming a frame time improvement.
