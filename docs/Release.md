# RayNetLib 1.0 release checklist

The release pair is `RayNetLib 1.0.0` and `RayNetLib.Native 6.0.0`. The native version follows raylib. Ship the official package only. A local source build has a prerelease suffix and is for development.

## Verify locally

Start from a clean checkout with the .NET 11 SDK. Only the pinned official archives may be reused in `artifacts/official-cache`. Keep other packages outside `native/feed`.

```sh
dotnet run --file tools/PackNative.cs
dotnet pack RayNetLib.cs -c Release -o native/feed -p:TreatWarningsAsErrors=true
dotnet run --file tools/CheckRelease.cs -c Release
dotnet run --file tools/GenerateBindings.cs -- --check
dotnet run --file tools/AuditCoverage.cs -c Release -- --check
dotnet run --file tests/Generator.cs
dotnet run --file Verify.cs -- --packed --also-scalar
dotnet run --file Verify.cs -- --packed --also-scalar --window --audio
```

The last command needs a desktop and audio device. Record OS, CPU architecture, SDK and package hashes. Run each target with its matching runtime. For x86 on Windows supply `--rid win-x86 --runtime path/to/x86/dotnet.exe`. The [performance notes](Performance.md) separate CPU measurements from rendering and audio deadlines.

For a compatibility check, add `-p:EnablePackageValidation=true -p:PackageValidationBaselinePath=/absolute/path/to/previous.nupkg -p:ApiCompatEnableRuleCannotChangeParameterName=true` to the pack command. Use the previous managed package as the baseline. Binary compatibility checks allow new members. Check new overloads against representative source consumers as well.

## Distribution and licensing

* The original wrapper and samples use the [MIT license](../LICENSE). Include its copyright and permission notice when redistributing copies or substantial portions.
* Preserve the [raylib 6.0 license](../eng/raylib/6.0/LICENSE). The upstream author is Ramon Santamaria. RayNetLib is an independent wrapper and packager. Keep the source origin clear, identify altered upstream source versions and retain the source notice. See [upstream licensing](https://www.raylib.com/license.html).
* Keep [third-party notices](../native/THIRD-PARTY-NOTICES.txt) with the redistribution. Recheck the included native components and their licenses whenever the pinned version or build configuration changes.
* The [generator inputs](../eng/raylib/README.md) are pinned upstream files. Corrections live separately. The generated C# declarations adapt upstream metadata. The optional debug heap instrumentation is a RayNetLib diagnostic modification and is excluded from published binaries.
* The packer compares each native asset with its staged bytes. [CheckRelease](../tools/CheckRelease.cs) verifies package IDs, versions, dependency, repository, readmes, notices, license metadata, allowed files and seven runtime paths. Retain its SHA-256 output for the exact pair under review.

## GitHub and NuGet

1. Review the Git history, author email addresses and intended repository visibility before the first push. Push `main` and `codex/release/1.0` to [jassanw/RayNetLib](https://github.com/jassanw/RayNetLib). The [workflow](../.github/workflows/native.yml) builds packages on pushes to these branches and on pull requests. Neither event publishes.
2. Require successful verification on Windows x86, x64 and Arm64, Linux x64 and Arm64, and macOS x64 and Arm64. Inspect the ABI, scalar and accelerated checks. Check Native AOT on Windows and Linux x64. Hosted headless tests do not establish window, GPU or audio behavior. Record the host-specific checks before making platform claims.
3. Set up a GitHub environment named `nuget`. Restrict deployments to the release tag and configure approval where supported. Add the NuGet profile name as the environment secret `NUGET_USER`. Never commit a password or API key.
4. Configure [NuGet trusted publishing](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing) for owner `jassanw`, repository `RayNetLib`, workflow filename `native.yml`, environment `nuget`. Allow creation of both package IDs for the first release. Check package ownership, namespace restrictions and account requirements before tagging.
5. Tag the verified commit `v1.0.0` and push the tag. Run the workflow manually **on that tag** with `publish` selected and `custom` cleared. The workflow builds a fresh pair, tests those same artifacts and requests the protected environment. Review the artifact hashes before approving. The publish job obtains a short-lived credential. It submits the native package first. No other workflow run should be publishing the same versions.
6. If the second upload fails, verify the published native entry and recover the managed package from that exact run. Do not blindly skip duplicates or replace a published version. After both are indexed, restore the README sample outside this checkout from nuget.org with an empty package cache. Verify the displayed licenses, dependencies and readmes. Publish the GitHub release with the [changelog](../CHANGELOG.md) and the verified hashes.

## Evidence limits

On Windows x64 and x86 the 1.0 consumer passed the window, replay, muted audio and scalar checks with official binaries. Native AOT passed on Windows x64. The SDK backward compatibility check against alpha.4 checked parameter names. Local checks do not substitute for the hosted matrix or publication. Use the workflow run at the tagged commit for the final platform record. The [alpha audit](ReleaseAudit.md) is historical. A mapped function may still lack a behavioral test. The [media guide](Media.md) describes the outstanding FLAC streaming limitation.
