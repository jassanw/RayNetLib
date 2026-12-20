# Contributing to RayNetLib

Run these commands from the repository root with the .NET 11 SDK. The library, samples and tools are file-based C# projects.

```sh
dotnet run --file tools/CheckBraces.cs -c Release
dotnet run --file tools/PackNative.cs
dotnet build RayNetLib.cs -c Release
dotnet run --file tools/GenerateBindings.cs -- --check
dotnet run --file tools/AuditCoverage.cs -c Release -- --check
dotnet run --file tests/Generator.cs
dotnet run --file Verify.cs -- --also-scalar
```

`Verify.cs` packs the library and tests a consumer in an isolated NuGet cache. `--also-scalar` repeats the pixel and bulk checks with hardware intrinsics disabled. Add `--window` for desktop OpenGL or `--audio` for a muted audio device test. Use `--packed` to test an existing [package pair](docs/Native.md).

* Always use braces for control statements, including single-line bodies and nested `using` and `fixed` statements. Keep `else if` chains. The build enforces IDE0011 and CI checks all C# files.
* Preserve public signatures and parameter names. Document ownership, threading and span lifetimes.
* Change the [binding generator](eng/raylib/README.md) or its inputs. Regenerate the output and commit both together.
* Include new consumer fixtures in [Checks.cs](tests/Checks.cs). Exercise invalid inputs and resource lifetimes alongside successful calls.
* For optimizations, include [benchmark results](docs/Performance.md) with the pull request. Describe behavior changes, checks run and known limitations.

[Release checklist](docs/Release.md) · [Report a security issue](SECURITY.md)
