# RayNetLib.Native

RayNetLib uses P/Invoke to call the shared library that NuGet selects for the current runtime. RayNetLib.Native packages the binaries and their licenses so applications need only a reference to RayNetLib.

## Official binaries

Run these commands from the repository root with the .NET 11 SDK.

```sh
dotnet run --file tools/PackNative.cs
dotnet pack RayNetLib.cs -c Release -o native/feed
dotnet run --file Verify.cs -- --packed
```

| Platform | NuGet runtime IDs | Library |
| --- | --- | --- |
| Windows | `win-x86`, `win-x64`, `win-arm64` | `raylib.dll` |
| Linux | `linux-x64`, `linux-arm64` | `libraylib.so` |
| macOS | `osx-x64`, `osx-arm64` | `libraylib.dylib` |

Both Linux binaries require glibc 2.38+ and `libX11.so.6`, even for headless use. For older systems, compile on a compatible host.

[PackNative](../tools/PackNative.cs) downloads six [raylib 6.0 archives](https://github.com/raysan5/raylib/releases/tag/6.0) to `artifacts/official-cache`. For offline builds, place the original archives there using the [pinned filenames](../native/Official.cs). The packer checks SHA-256 hashes, headers and binary architectures, extracts both macOS slices and verifies the packaged bytes. Replace any corrupt archive before retrying.

## Optional source builds

Keep one package pair in `native/feed`. Before switching builds, move previous packages elsewhere and use a fresh cache, for example `$env:NUGET_PACKAGES = Join-Path $PWD "artifacts/cache-$([guid]::NewGuid())"` in PowerShell.

Run [BuildNative](../tools/BuildNative.cs) for each desired runtime. To build offline, append the local path to the [pinned source archive](https://codeload.github.com/raysan5/raylib/tar.gz/dbc56a87da87d973a9c5baa4e7438a9d20121d28) after the runtime ID.

```sh
dotnet run --file tools/BuildNative.cs -- win-x64
dotnet run --file tools/PackNative.cs -- --local
dotnet pack RayNetLib.cs -c Release -o native/feed
dotnet run --file Verify.cs -- --packed
```

* Windows requires the Visual Studio C++ desktop workload and the developer shell for the target architecture.
* Linux requires a matching host, CMake 3.25+, a C compiler, OpenGL and X11 headers. On Debian or Ubuntu install `build-essential cmake libgl1-mesa-dev libx11-dev libxcursor-dev libxi-dev libxinerama-dev libxrandr-dev`.
* macOS requires CMake and the Xcode command line tools.

`--local` packages the staged targets under `artifacts/native/runtimes`. Both packages get a matching prerelease suffix. Keep them local. The manual [workflow](../.github/workflows/native.yml) option `custom` builds and tests all seven targets from source and disables publishing.

## Runtime verification

Each CI runner checks [native exports and layouts](../eng/raylib/README.md#compare-native-exports-and-layouts), runs the packed consumer and repeats the pixel and bulk checks with hardware intrinsics disabled. For x86 on 64-bit Windows, pass `--packed --rid win-x86 --runtime path/to/x86/dotnet.exe` to `Verify.cs` with a .NET 11 x86 runtime.

Linux x64 also checks drawing and keyboard replay on a virtual display. Run the [desktop checks](Release.md#check-the-packages) separately for GPU and audio behavior.
