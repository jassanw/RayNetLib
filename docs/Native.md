# Building RayNetLib.Native

Applications reference RayNetLib. NuGet installs RayNetLib.Native as its only package dependency. From the repository root with the .NET 11 SDK, run the following commands to prepare and test both packages.

```sh
dotnet run --file tools/PackNative.cs
dotnet pack RayNetLib.cs -c Release -o native/feed
dotnet run --file Verify.cs -- --packed
```

## Official binaries

The default [pack tool](../tools/PackNative.cs) uses the [raylib 6.0 release](https://github.com/raysan5/raylib/releases/tag/6.0). It downloads six archives into `artifacts/official-cache` and verifies their SHA‑256 hashes against the [pinned list](../native/Official.cs) on every run. For an offline build, place the six original archives there under their release filenames. If a checksum fails, replace the affected file with a verified copy. Review the [published checksums](https://github.com/raysan5/raylib/releases/expanded_assets/6.0) and generator header together when upgrading.

| NuGet runtime | Archive suffix after `raylib-6.0_` | Installed library |
| --- | --- | --- |
| win-x64 | win64_msvc16.zip | raylib.dll |
| win-x86 | win32_msvc16.zip | raylib.dll |
| win-arm64 | winarm64_msvc16.zip | raylib.dll |
| linux-x64 | linux_amd64.tar.gz | libraylib.so |
| linux-arm64 | linux_arm64.tar.gz | libraylib.so |
| osx-x64 | macos.tar.gz | libraylib.dylib |
| osx-arm64 | macos.tar.gz | libraylib.dylib |

Both official Linux libraries import glibc 2.38 symbols and link to `libX11.so.6`, even for headless operations. For older glibc systems, use a [source build](#optional-source-builds) on a compatible host.

Each archive must contain the binding generator's header, allowing for line endings. The packer takes the actual shared library from each archive and copies the exact matching slice from the universal macOS library. It checks each binary's architecture, the seven package paths, the license and notices, and the packaged bytes before placing `RayNetLib.Native.6.0.0.nupkg` in `native/feed`. The official build ignores custom staging files.

## Switching packages

The repository maps both package IDs to `native/feed`. Keep one pair in that directory. Move the old packages elsewhere before switching providers, then use a fresh NuGet cache and repack the managed package. The local managed package takes the same prerelease suffix as its native dependency. The repository’s consumer references follow that version automatically. Never publish either local package. In PowerShell set `$env:NUGET_PACKAGES = Join-Path $PWD "artifacts/cache-$([guid]::NewGuid())"` for the session. The verifier always restores a consumer from the selected pair in isolation and compares the installed library to the packaged bytes.

## Optional source builds

The [source build tool](../tools/BuildNative.cs) verifies the pinned source archive and header and stages each result under `artifacts/native/runtimes/<rid>/native/`. Run once per desired target. For example, use a Visual Studio x64 Native Tools shell with the C++ desktop workload for the following build.

```sh
dotnet run --file tools/BuildNative.cs -- win-x64
dotnet run --file tools/PackNative.cs -- --local
dotnet pack RayNetLib.cs -c Release -o native/feed
dotnet run --file Verify.cs -- --packed
```

Use the corresponding developer shell for Windows x86 or Arm64. Linux requires a matching host, CMake 3.25 or later, a C compiler and OpenGL and X11 headers. On Debian or Ubuntu install `build-essential cmake libgl1-mesa-dev libx11-dev libxcursor-dev libxi-dev libxinerama-dev libxrandr-dev`. macOS requires CMake and Xcode command line tools. For offline builds append the path of the pinned [source tarball](https://codeload.github.com/raysan5/raylib/tar.gz/dbc56a87da87d973a9c5baa4e7438a9d20121d28) after the RID.

`--local` packages the staged subset under a prerelease version derived from the binaries. Keep these packages local. The [workflow](../.github/workflows/native.yml) also offers a manual `custom` option to build all seven targets from source. Neither workflow publishes packages.

## Runtime verification

Each CI matrix job consumes the same package pair and runs the C ABI and export probe on its host. For x86 on 64-bit Windows use `--packed --runtime path/to/x86/dotnet.exe --rid win-x86` with a .NET 11 x86 runtime. Build the ABI probe in the corresponding developer shell and run it with the same host. See [the release checks](../eng/raylib/README.md) for the negative ABI control.

Use `--also-scalar` to repeat the pixel, audio sample, transform and collision checks in a second consumer process with hardware intrinsics disabled. The CI matrix runs this check on every target.

A headless job establishes loading and the covered CPU operations on that runner. Add `--window --audio` on a machine with a working OpenGL display and an audio device to exercise rendering and the muted mixer.
