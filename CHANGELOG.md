# Changelog

## 1.1.0

RayNetLib 1.1.0 keeps the 1.0 public API and uses the existing RayNetLib.Native 6.0.0 package. It requires .NET 11.

* Project spans of points with `Camera2D.WorldToScreenBatch` and `ScreenToWorldBatch`. Both support in-place transforms. Single-point transforms avoid constructing a full matrix for ordinary inputs.
* Find the first crossing in input order with [`Collision.IndexOfIntersectingSegment`](docs/Bulk.md). Segment tests now run in C#.
* Clear alpha and flip RGBA8 images horizontally with hardware acceleration when available. Scalar paths handle other CPUs.
* Reduce [texture update](docs/Rendering.md) overhead by validating RGBA8 regions once, including updates from padded rows.

## 1.0.0

RayNetLib targets .NET 11 and C# 15. RayNetLib.Native 6.0.0 supplies the [official raylib desktop binaries](docs/Native.md).

* [Edit RGBA8 pixels](docs/PixelEdits.md) in place and upload texture regions from rows with padding.
* [Draw sprites and shapes](docs/Batches.md) from spans in submission order. Reuse encoded labels and format changing values into a caller-provided buffer.
* [Capture key states](docs/Desktop.md) for multiple readers in the same frame.
* [Process audio samples, transform points and find collisions](docs/Bulk.md) in batches.
* Reduce cleanup time when releasing window and audio resources in reverse order.

See [audio format limits](docs/Media.md) before streaming FLAC music.
