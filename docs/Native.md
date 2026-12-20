# Building RayNetLib.Native

RayNetLib depends on the native package through NuGet. Application code references only RayNetLib. The native package contains the upstream license, dependency notices and shared libraries. The [build tool](../tools/BuildNative.cs) fixes the source revision and archive SHA-256, then compares the header byte for byte with the one used to generate bindings.

## Build from a checkout

Use the .NET 11 SDK at the repository root. If you already have the matching native package from CI, put it in `native/feed` and skip compilation. The repository maps RayNetLib package IDs to this directory. Keep one native package there at a time. For a new local build, move the old package out of the feed before packing again.

| RID | Prerequisite | Output |
| --- | --- | --- |
| win-x64 | Visual Studio x64 Native Tools shell with the C++ desktop workload | raylib.dll |
| win-x86 | Visual Studio x86 Native Tools shell with the C++ desktop workload | raylib.dll |
| linux-x64 | CMake 3.25 or later, C compiler, OpenGL and X11 development headers | libraylib.so |
| osx-x64 | CMake 3.25 or later and Xcode command line tools | libraylib.dylib |
| osx-arm64 | CMake 3.25 or later and Xcode command line tools | libraylib.dylib |

For Debian or Ubuntu install `build-essential cmake libgl1-mesa-dev libx11-dev libxcursor-dev libxi-dev libxinerama-dev libxrandr-dev`. The Linux target uses X11. The Windows builds use MSVC with the static C runtime. Each build stages one file in `artifacts/native/runtimes/<rid>/native/`. Run the build command once per desired RID in its matching environment.

```sh
dotnet run --file tools/BuildNative.cs -- win-x64
dotnet run --file tools/PackNative.cs -- --local
dotnet build RayNetLib.cs -c Release
dotnet run --file Verify.cs
```

For an offline source build, append the path of the pinned [source tarball](https://codeload.github.com/raysan5/raylib/tar.gz/dbc56a87da87d973a9c5baa4e7438a9d20121d28) after the RID. The same integrity checks apply. Leave the archive compressed.

## Package and validate

Use `--local` for development. This packs the staged subset and identifies it with a hash of the binaries in the prerelease version. Pack the managed library with `dotnet pack RayNetLib.cs -c Release -o native/feed`. Supply both packages to a local consumer. Never publish local test packages. The managed version is shared with the CI candidate, so use a separate NuGet cache for each pair. A fresh verification uses an isolated feed and cache and compares the installed native asset against the packaged bytes.

The [CI workflow](../.github/workflows/native.yml) builds the five targets, downloads their outputs to one staging directory and runs the following commands.

```sh
dotnet run --file tools/PackNative.cs
dotnet pack RayNetLib.cs -c Release -o native/feed
dotnet run --file Verify.cs -- --packed
```

The default pack command rejects missing targets, unexpected files and mismatched architectures. It checks the package contents and hashes before any host tests. Each matrix job consumes the same package pair and runs the C ABI and export probe on its host. For x86 on 64-bit Windows, use `--packed --runtime path/to/x86/dotnet.exe --rid win-x86` with a .NET 11 x86 runtime. Build the ABI probe in the corresponding developer shell and run it with the same host. The workflow does not publish to NuGet.

A passing headless job establishes loading and the covered CPU operations on that runner. Window and audio verification still require OpenGL and an audio device. See [the release checks](../eng/raylib/README.md) for the negative ABI control.
