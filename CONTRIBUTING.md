# Contributing to RayNetLib

Use the stable .NET 11 SDK and C# 15. Run commands from the repository root. The library and tools are file-based projects.

```sh
dotnet run --file tools/PackNative.cs
dotnet build RayNetLib.cs -c Release
dotnet run --file tools/GenerateBindings.cs -- --check
dotnet run --file tools/AuditCoverage.cs -c Release -- --check
dotnet run --file tests/Generator.cs
dotnet run --file Verify.cs -- --also-scalar
```

Use `dotnet run --file Verify.cs -- --window --audio --also-scalar` for desktop changes. This opens test windows and needs a working audio device. [Native setup](docs/Native.md) covers alternate builds and platform dependencies.

* Keep the public API idiomatic C#. Document ownership, threading, supported formats, spans and callback lifetime. Preserve existing parameter names.
* Edit the [pinned inputs and generator](eng/raylib/README.md) for binding changes. Never hand edit generated files. Keep upstream notices intact and mark modified upstream sources.
* Add consumer tests in `tests/` and include the fixture in `tests/Checks.cs`. Verify the packed library. Include a failure case for lifetime and bounds checks.
* For performance changes, compare against equivalent work in Release builds. Report allocations, the input, actual outputs and the range over at least five alternating pairs. See [benchmarks](docs/Performance.md).
* Keep credentials, machine-specific paths, build output, local package feeds and traces out of commits. Describe behavior changes, tests and limitations in the pull request.

See [release checks](docs/Release.md) for packaging and [security reporting](SECURITY.md) for vulnerabilities.
