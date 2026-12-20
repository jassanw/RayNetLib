# Updating the raylib bindings

Keep `raylib.h`, `raylib_api.json` and `LICENSE` in [6.0](6.0/) byte-for-byte identical to [upstream](https://github.com/raysan5/raylib/tree/dbc56a87da87d973a9c5baa4e7438a9d20121d28). The generator checks the header and JSON hashes. It applies [one correction](6.0/corrections.json) in memory for the unescaped quotes in the `LoadDirectoryFilesEx` description.

## Regenerate from the repository root

```sh
dotnet run --file tools/GenerateBindings.cs
dotnet run --file tools/GenerateBindings.cs -- --check
dotnet run --file tests/Generator.cs
```

The first command writes [native types](../../src/NativeTypes.g.cs), [imports](../../src/NativeMethods.g.cs) and the [declaration inventory](../../docs/raylib-6.0-coverage.csv). `--check` fails on stale or missing files without writing them. The tests exercise invalid inputs on copies.

Review ownership and pointer lifetimes in the handwritten wrappers. The generator emits 598 fixed-signature `LibraryImport` declarations. Two variadic functions require special handling.

* `TextFormat` maps to `Text.Format` with invariant .NET composite formatting.
* `TraceLog` uses a fixed string adapter on Windows x64. Never pass user text as a C format string. `SetTraceLogCallback` takes an opaque pointer because the [logging bridge](../../docs/Callbacks.md) handles a platform-specific `va_list`.

## Compare native exports and layouts

[Stage the native package](../../docs/Native.md) and use matching compiler and .NET process architectures. On Unix, set `CC` to a C11 compiler or use the default `cc`. In a Visual Studio developer shell, set `$env:CC = 'cl'` in PowerShell.

```sh
dotnet run --file tests/abi/Check.cs
dotnet run --file tests/abi/Check.cs -- --wrong-offset
```

The first run checks all 600 exports, managed import names, type layouts, enum values and by-value calls against a C probe. The second deliberately changes a field offset. Expect exit 1 with `BoneInfo.name offset: C 0, managed 1`. A loader or compiler failure invalidates the test.

## Audit public operations

After changing a wrapper or test, run `dotnet run --file tools/AuditCoverage.cs -c Release`. Append `-- --check` for a read-only check.

The [operation mapping](../../docs/implementation.csv) combines compiled call paths grouped by member name with [reviewed adapters](../../docs/managed-adapters.csv). The audit checks fixture names without running them. Add [consumer scenarios](../../docs/consumer-scenarios.csv) only after a passing run on each listed target. Blank fixtures mark missing test evidence.

## Upgrade raylib

1. Copy `src/raylib.h`, `tools/rlparser/output/raylib_api.json` and `LICENSE` from one reviewed revision. Update paths and hashes in the tools and tests.
2. Recheck the JSON correction, declaration ranges, signatures, callbacks, aliases and ownership. Regenerate and inspect the diff.
3. Update the [native assets](../../native/Official.cs) and notices. Run the ABI probe, [package checks](../../docs/Release.md) and [benchmarks](../../docs/Performance.md).
