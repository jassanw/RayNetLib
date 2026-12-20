# Changelog

## 1.0.0

The first stable release targets .NET 11, C# 15 and raylib 6.0. The native dependency is RayNetLib.Native 6.0.0. The public API retains the alpha.4 entry points.

* Edit RGBA8 images in place and upload a texture rectangle from a larger source with an explicit row stride.
* Draw atlas sprites and primitive collections from spans. Reuse prepared text and format a HUD without allocating a new string for every value.
* Capture key states into caller-owned storage. A snapshot stays unchanged as the next event arrives.
* Process audio samples and point transforms in batches. Find the first colliding point in a span.
* Reduce overhead when a window or audio device disposes its resources in reverse creation order.

### Compatibility and limits

Use the [platform guide](docs/Native.md) to check native requirements. The Windows, Linux and macOS packages contain the official binaries. Optional custom builds have a separate local version. A platform listed in the package still needs its own [release checks](docs/Release.md).

FLAC music streaming remains restricted because of a native ownership issue. See [media limitations](docs/Media.md). Input and drawing use the owning thread. Do not dispose, resize or edit an image again from inside a scoped edit. Batched drawing preserves order and still submits individual raylib operations.
