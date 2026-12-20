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

## Compare the native layouts

Run in an x64 Visual Studio developer shell on Windows with the C++ tools and Windows SDK installed.

```powershell
$env:CC = 'cl'
dotnet run --file tests/abi/Check.cs
dotnet run --file tests/abi/Check.cs -- --wrong-offset
```

The first command builds a temporary C library from the pinned header and compares it with the built managed assembly. It checks struct and field sizes, alignments, offsets, aliases, enum values and by-value calls. The second is a negative control. Require exit 1 with `BoneInfo.name offset: C 0, managed 1`. A compiler or loader error does not qualify. This probe covers Windows x64 only.

## Upgrade the pinned version

1. Download the three upstream files from one reviewed commit into a new version directory. Verify the bytes and record the revision and hashes. Update the tool and test paths together.
2. Review parser changes before updating the correction. Remove it when the upstream file parses without it. Compare declaration changes to the new header, including array sizes, aliases, enum values, callback signatures and ownership rules.
3. Update the ranges and account for every added and removed function. Regenerate twice, inspect the diff and run the checks. Keep the generated outputs in the same commit as their inputs.
4. Match the package's native binaries to the reviewed version. Run the [package and window checks](../../README.md#verify-the-package) and compare performance with the previous release before publishing.
