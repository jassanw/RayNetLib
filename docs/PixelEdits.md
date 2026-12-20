# Editing RGBA8 pixels

`Image.EditRgba` passes a writable span over the original image. Index a pixel with `y * width + x`. Use a static callback or cache your delegate to avoid per-call closure allocations.

```csharp
using var image = Image.Solid(320, 180, Color.Black);
image.EditRgba(static pixels =>
{
    for (int i = 0; i < pixels.Length; i += 2)
        pixels[i] = Color.White;
});
```

The callback runs synchronously. The span is valid only until it returns. Writes persist if it throws. Disposal, resizing, drawing and other edits on that image throw `InvalidOperationException` during the callback, including attempts from another thread. The guard releases on exceptional exits. This guard protects the borrowed storage. Continue to serialize reads, use as a source and disposal of shared images.

Use a single mip level and `PixelFormat.R8G8B8A8`. Call `ConvertTo` before editing other uncompressed formats. Generate mipmaps after the last edit.

## Updating a texture from a wider surface

```csharp
// The source contains rows of 320 colors. Copy 32 × 16 pixels starting at (10, 20).
texture.Update(new Rect(4, 6, 32, 16), source.AsSpan(20 * 320 + 10), sourceStride: 320);
```

The stride counts colors between row starts. Slice the source to choose its origin. The final row needs only the requested width. Region coordinates must be whole pixels inside the destination RGBA8 texture. The tight overload without stride still requires an exact length.

Tightly packed rows and single rows upload directly. For padded rows, RayNetLib packs only the rectangle into stack storage up to 256 colors or a rented array above that. It makes one native update. Pack once yourself when repeatedly uploading the same data.

## Bulk operations

On RGBA8 images, `Tint`, `AdjustBrightness` and `AlphaPremultiply` work in place. Each uses four pixels per vector when 128-bit hardware intrinsics are available, with scalar code for remaining pixels and other CPUs. Other uncompressed formats use raylib. The [raylib 6.0 implementation](https://github.com/raysan5/raylib/blob/6.0/src/rtextures.c) truncates tint products, preserves alpha while premultiplying, and sets strictly negative brightness results to 1 while retaining exact zero.

## Reproducing the comparison

```powershell
dotnet build benchmarks/PixelEdits.cs -c Release -o artifacts/edits
$env:DOTNET_TieredCompilation = '0'
dotnet artifacts/edits/PixelEdits.dll --window
$env:DOTNET_EnableHWIntrinsic = '0'
dotnet artifacts/edits/PixelEdits.dll
```

Run in a fresh shell. Omit `--window` for CPU workloads alone. The benchmark warms each variant, alternates order for six pairs, checks output outside the timer and rejects measured managed allocations. Each CSV row records the operation, pair, variant, iterations, allocated bytes and mean microseconds per iteration. The edit writes the average green channel of all preceding pixels to the final pixel. The baseline copies 389,772 bytes into a reusable buffer and writes the result via `DrawPixel`. The scoped path does no pixel copying. Bulk tests compare the official native image operations to the library on 401 × 243 seeded pixels. Upload timings include a frame with one textured draw and presentation. These measurements include CPU and display costs. They cannot isolate GPU execution time.

## Local trial

On Windows x64 with .NET 11.0.0 and official raylib 6.0, all six measured pairs per operation passed their output checks. The timed loops allocated zero managed bytes on the calling thread with hardware intrinsics enabled and disabled. The display workload ran only with intrinsics enabled. The benchmark compared every alpha and channel combination against native premultiplication. The packaged consumer also verified mixed rows, offsets, tiny and pooled uploads, scalar tails and failure paths.

Median microseconds per operation with intrinsics enabled follow. The machine was running other builds during this trial. Treat the absolute times as provisional.

| Work | Baseline | New | Pairs favoring new |
| --- | ---: | ---: | ---: |
| Green channel edit | 372.80 | 240.10 | 5 of 6 |
| Tint | 1,505.45 | 269.75 | 6 of 6 |
| Brightness | 4,481.35 | 89.81 | 6 of 6 |
| Premultiplication | 3,599.36 | 1,011.23 | 5 of 6 |
| Full upload vs strided region, per frame | 5,948.18 | 5,503.26 | 3 of 6 |
| Packed vs strided region, per frame | 4,293.13 | 4,085.22 | 4 of 6 |

Frame times overlapped. Updating the 75 × 41 region transfers 12,300 bytes in both packed and strided forms, compared with 389,772 bytes for the entire surface. Only the strided form needs an extra row-packing step. Recheck on an idle target before drawing conclusions about frame rates or scalar throughput.
