# RayNetLib 1.0 release checklist

Publish `RayNetLib 1.0.0` with `RayNetLib.Native 6.0.0`. Use only [official raylib builds](Native.md) for these versions.

## Check the packages

Start from a clean checkout with the .NET 11 SDK and an empty `native/feed`.

```sh
dotnet run --file tools/PackNative.cs
dotnet pack RayNetLib.cs -c Release -o native/feed -p:TreatWarningsAsErrors=true
dotnet run --file tools/CheckRelease.cs -c Release
dotnet run --file tools/GenerateBindings.cs -- --check
dotnet run --file tools/AuditCoverage.cs -c Release -- --check
dotnet run --file tests/Generator.cs
dotnet run --file Verify.cs -- --packed --also-scalar
```

* [CheckRelease](../tools/CheckRelease.cs) checks package metadata, dependencies, files, licenses, notices, READMEs and seven runtime paths. Save the SHA-256 hashes with the commit, SDK and host details.
* On a desktop with OpenGL and an audio device, run `dotnet run --file Verify.cs -- --packed --window --audio` for rendering, input replay and muted playback.
* Compare against the previous managed package by adding `-p:EnablePackageValidation=true -p:PackageValidationBaselinePath=/absolute/path/to/previous.nupkg -p:ApiCompatEnableRuleCannotChangeParameterName=true` to the pack command. Compile representative callers to catch overload ambiguity.
* Retain the [MIT notice](../LICENSE), [raylib license](../eng/raylib/6.0/LICENSE) and [third-party notices](../native/THIRD-PARTY-NOTICES.txt). Identify modified upstream sources and review bundled components when versions or build options change.

## Publish from GitHub Actions

1. Check the [workflow](../.github/workflows/native.yml) on the release commit. Require all seven [runtime checks](Native.md#runtime-verification) and Native AOT on Windows x64 and Linux x64. Pushes and pull requests only build and test.
2. Restrict the `nuget` environment to the release tag. Configure approvals where available and set `NUGET_USER` to the NuGet profile name. Configure [trusted publishing](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing) for `jassanw/RayNetLib`, workflow `native.yml` and environment `nuget`. Check permission to create both package IDs.
3. Tag the verified commit `v1.0.0` and push the tag. Run the workflow manually on that tag with `publish` enabled and `custom` disabled. Review the hashes of the newly tested artifacts before approving. The job publishes the native package first.
4. If the managed upload fails, confirm the native version on NuGet and recover the managed package from the same run. Never replace a published version.
5. Once both packages are indexed, run the [README sample](../README.md#draw-a-frame) outside the checkout with an empty cache and nuget.org as the source. Check the displayed dependencies, licenses and READMEs. Include the [changelog](../CHANGELOG.md) and verified hashes in the GitHub release.
