# RayNetLib 1.1 release checklist

Publish `RayNetLib 1.1.0`. It depends on the published `RayNetLib.Native 6.0.0`. Stage the [official raylib builds](Native.md) for verification only.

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
* On a Windows desktop, run `dotnet run --file tests/WindowsDesktop.cs -c Release` with the packed feed and a fresh NuGet cache. This temporarily switches window modes and moves the pointer. Connect two monitors to exercise monitor changes.
* Compare against the published 1.0.0 package by adding `-p:EnablePackageValidation=true -p:PackageValidationBaselinePath=/absolute/path/to/RayNetLib.1.0.0.nupkg -p:ApiCompatEnableRuleCannotChangeParameterName=true` to the pack command. Compile representative callers to catch overload ambiguity. Keep the 1.x assembly version at `1.0.0.0` so the same benchmark executable can load either library. Update the package and file versions together.
* Retain the [MIT notice](../LICENSE), [raylib license](../eng/raylib/6.0/LICENSE) and [third-party notices](../native/THIRD-PARTY-NOTICES.txt). Identify modified upstream sources and review bundled components when versions or build options change.

## Publish from GitHub Actions

1. Check the [workflow](../.github/workflows/native.yml) on the release commit. Require all seven [runtime checks](Native.md#runtime-verification) and Native AOT on Windows x64 and Linux x64. Pushes and pull requests only build and test.
2. Check the `nuget` environment permits the release tag and retains its required approvals. Check `NUGET_USER` and the [trusted publishing](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing) policy for `jassanw/RayNetLib`, workflow `native.yml` and environment `nuget`.
3. Tag the verified commit `v1.1.0` and push the tag. Run the workflow manually on that tag with `publish` enabled and `custom` disabled. Review the hashes of the newly tested artifacts before approving. Only the managed package is uploaded.
4. If the upload fails, check NuGet before retrying. Recover the verified package from the same run. Never replace a published version.
5. Once 1.1.0 is indexed, run the [README sample](../README.md#draw-a-frame) outside the checkout with an empty cache and nuget.org as the source. Check the dependencies, licenses and READMEs. Include the [changelog](../CHANGELOG.md) and verified hashes in the GitHub release.
