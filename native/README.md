# RayNetLib.Native

Native desktop binaries for [raylib 6.0](https://github.com/raysan5/raylib/tree/dbc56a87da87d973a9c5baa4e7438a9d20121d28).
RayNetLib calls the shared library directly. Applications normally reference RayNetLib, which brings in this package transitively.

The standard package uses the [official raylib 6.0 binaries](https://github.com/raysan5/raylib/releases/tag/6.0) for Windows x86, x64 and Arm64, Linux x64 and Arm64, and macOS x64 and Arm64. Local prerelease packages contain only the selected source builds. This package contains no managed bindings.

The official Linux binaries need glibc 2.38 or later and libX11.so.6, including for headless use. For older glibc versions, compile raylib on a compatible host.
