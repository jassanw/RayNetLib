# Updating raylib

The source files in `6.0/` come from [raylib commit dbc56a87](https://github.com/raysan5/raylib/tree/dbc56a87da87d973a9c5baa4e7438a9d20121d28).
Keep `src/raylib.h`, `tools/rlparser/output/raylib_api.json` and `LICENSE` byte-for-byte intact. Git treats these files as binary for line-ending conversion. The generator verifies the header and JSON hashes before reading them.

The upstream JSON has unescaped quotes in the description of `LoadDirectoryFilesEx`. The loader matches the exact description in `corrections.json` once and escapes the quotes in memory. A changed hash, stale correction or signature mismatch stops generation.

## Rebuild from the repository root

Use the .NET 11 SDK. The maintainer commands need no native library, external packages or network after SDK installation.

```sh
dotnet run --file tools/GenerateBindings.cs
dotnet run --file tools/GenerateBindings.cs -- --check
dotnet run --file tests/Generator.cs
```

The first command writes changed files. The second exits with status 1 for any missing or stale output and leaves those files untouched. The third checks the inventory and exercises failure cases on copies.

The [coverage inventory](../../docs/raylib-6.0-coverage.csv) follows the order of declarations in the header. Edit the inclusive ranges in `coverage.json` to change assignments. Its `usage` object preserves the original 16 uses at `e4ce4cd`. Keep that historical column separate from current public support.

## Review generated declarations

[NativeTypes.g.cs](../../src/NativeTypes.g.cs) supplies the internal layouts and enums. The bindings reuse RayNetLib's `Color` and the three `System.Numerics` vector types. [NativeMethods.g.cs](../../src/NativeMethods.g.cs) contains 598 fixed-signature `LibraryImport` declarations with the C calling convention. Keep the public wrappers handwritten. Review ownership and pointer lifetimes before exposing any new operation.

| Symbol | Decision |
| --- | --- |
| `TraceLog` | The generator omits this variadic signature. Windows x64 uses a fixed string-only adapter in Callbacks.cs. |
| `TextFormat` | The generator omits this variadic signature. Text.Format uses invariant .NET composite formatting. |
| `SetTraceLogCallback` | Import the fixed registration function with an opaque `nint`. The callback takes a platform-specific `va_list`. The UCRT bridge in Callbacks.cs supports Windows x64 only. |

The [method emitter](../../tools/MethodEmitter.cs) rejects an unexpected variadic declaration. Review these decisions again on upgrades. Never pass arbitrary text as a C format string.

## Compare native exports and layouts

Run in an x64 Visual Studio developer shell on Windows with the C++ tools and Windows SDK installed.

```powershell
$env:CC = 'cl'
dotnet run --file tests/abi/Check.cs
dotnet run --file tests/abi/Check.cs -- --wrong-offset
```

The first command checks all 600 exports in the loaded raylib library and matches the 598 fixed import names in the built assembly. It also builds a temporary C library from the pinned header and compares struct and field sizes, alignments, offsets, aliases, enum values and by-value calls. The second is a negative control. Require exit 1 with `BoneInfo.name offset: C 0, managed 1`. A compiler or loader error does not qualify. Use matching compiler and .NET process architectures. Windows x86 also passed with an x86 compiler and x86 .NET 11 runtime. Unix hosts need a C11 compiler selected by `CC`. Unix execution remains unverified.

## Audit public operations

Run `dotnet run --file tools/AuditCoverage.cs` after changing wrappers or adding scenarios. Use `-- --check` for a read-only check. The tool walks compiled call instructions from each public operation through internal helpers until it reaches a native method or another public entry point. It groups overloads by name. The audit verifies adapter member names from [managed-adapters.csv](../../docs/managed-adapters.csv) and fixture names from [consumer-scenarios.csv](../../docs/consumer-scenarios.csv). Only add a scenario after inspecting a passing run on each listed target.

The [operation report](../../docs/implementation.csv) records a static path or reviewed adapter. An empty fixture means there is no recorded behavioral evidence for that row. The audit itself does not run the tests.

## Check the package boundary

Before a generator migration, pack the previous revision into a separate directory with `dotnet pack RayNetLib.cs -c Release -o artifacts/baseline`. Keep that package when switching to the candidate. In PowerShell, compare the public API including parameter names, then run both isolated consumers.

```powershell
$base = (Resolve-Path artifacts/baseline/RayNetLib.0.1.0-alpha.1.nupkg).Path
dotnet pack RayNetLib.cs -c Release -o artifacts/candidate -p:EnablePackageValidation=true "-p:PackageValidationBaselinePath=$base" -p:EnableStrictModeForBaselineValidation=true -p:ApiCompatEnableRuleCannotChangeParameterName=true
dotnet run --file Verify.cs
dotnet run --file Verify.cs -- --window
```

Compare the two packages' `.nuspec` dependency groups. The new package must have a single native-only dependency on [RayNetLib.Native](../../docs/Native.md). Raylib-cs 8.1.0 was the baseline asset provider. Follow the [performance criteria](../../ROADMAP.md#performance-and-release-criteria) with the same native binary for both runs.

## Upgrade the pinned version

1. Download the three upstream files from one reviewed commit into a new version directory. Verify the bytes and record the revision and hashes. Update the tool and test paths together.
2. Review parser changes before updating the correction. Remove it when the upstream file parses without it. Compare declaration changes to the new header, including array sizes, aliases, enum values, callback signatures and ownership rules.
3. Update the ranges and account for every added and removed function. Regenerate twice, inspect the diff and run the checks. Keep the generated outputs in the same commit as their inputs.
4. Match the package's native binaries to the reviewed version. Run the [package and window checks](../../README.md#verify-the-package) and compare performance with the previous release before publishing.
