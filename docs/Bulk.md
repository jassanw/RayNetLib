# Process audio samples and points in spans

## Convert PCM and adjust gain

Allow one float per sample across all channels. Keep the PCM and float buffers separate.
`ConvertPcm16` divides each signed sample by 32,768 and preserves channel order.

```csharp
using System;
using System.Numerics;
using RayNetLib;

Span<float> samples = stackalloc float[4];
AudioSamples.ConvertPcm16([32767, 0, -32768, 42], samples);
AudioSamples.ApplyGain(samples, 0.5f);
```

`ApplyGain` multiplies samples in place by a finite factor. Use a negative factor to invert polarity.
Clamp the result yourself if your output requires it.

## Transform points and find the first hit

Use `Transform2D.Points` to include translation or `Transform2D.Directions` to skip it.
Write in place or use a separate destination with room for every point. Shifted overlaps throw `ArgumentException`.

```csharp
Span<Vector2> points = [new(1, 1), new(4, 3)];
Transform2D.Points(points, Matrix3x2.CreateTranslation(2, 3), points);
int first = Collision.IndexOfContainedPoint(new Rect(0, 0, 4, 5), points);
```

The first point moves to `(3, 4)`, so the search returns `0`. The rectangle includes the left and top edges and excludes the right and bottom edges.
If no point lies inside, the search returns `-1`.

## Project a batch of points

The batch methods on `Camera2D` calculate the camera transform once per call. They use the same rounding and zoom checks as the single-point methods. The destination can start at the same element as the source or use separate storage. It must have room for all points. Extra elements stay unchanged.

```csharp
var camera = new Camera2D(new(320, 180), Vector2.Zero, Rotation: 15, Zoom: 2);
Span<Vector2> points = [new(1, 2), new(3, 4)];
camera.WorldToScreenBatch(points, points);
camera.ScreenToWorldBatch(points, points);
```

## Find the first intersecting segment

`Collision.IndexOfIntersectingSegment` returns the first match in input order, even if another intersection is closer to the start. A miss returns `-1` and sets the output to `Vector2.Zero`. Endpoint contact counts. Parallel and collinear segments miss.

```csharp
ReadOnlySpan<(Vector2 Start, Vector2 End)> walls =
[
    (new(8, -1), new(8, 1)),
    (new(2, -1), new(2, 1))
];
int index = Collision.IndexOfIntersectingSegment(Vector2.Zero, new(10, 0), walls, out var hit);
```

Here `index` is 0 and `hit` is (8, 0). For short searches or a likely hit near the start, a loop over `TryIntersectSegments` can be faster.

## Draw instances

For 3D instancing, pass the `Matrix4x4` span directly to `Frame.DrawInstances`. RayNetLib converts the matrices to raylib's field order.

[Audio, geometry, and matrix benchmarks](../benchmarks/Bulk.cs)
