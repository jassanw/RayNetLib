#!/usr/bin/env dotnet
#:property PublishAot=false
#:property AllowUnsafeBlocks=true
#:ref ../../RayNetLib.cs

using System.Runtime.InteropServices;
using RayNetLib;

if (args is not ([] or ["--retain"]))
{
    Console.Error.WriteLine("Usage: dotnet run --file tests/diagnostics/Memory.cs -- [--retain]");
    return 2;
}

if (RuntimeInformation.RuntimeIdentifier != "win-x64")
{
    throw new PlatformNotSupportedException("The diagnostic DLL requires a Windows x64 process.");
}

string path = Path.GetFullPath("artifacts/diagnostics/win-x64/raylib.dll");
nint library = NativeLibrary.Load(path);
nint snapshot = NativeLibrary.GetExport(library, "RayNetHeapSnapshot");
NativeLibrary.SetDllImportResolver(typeof(Image).Assembly,
    (name, _, _) => name == "raylib" ? library : IntPtr.Zero);
Console.WriteLine($"Checking live debug CRT allocations in {path}");

var samples = new float[256];
Cycle();
var baseline = Read();
var live = Cycle();
Console.WriteLine($"Baseline {baseline}. Live image, wave and buffer {live}.");
if (live != (baseline.Blocks + 3, baseline.Bytes + 64 * 64 * 4 + 256 * sizeof(float) + 4096))
{
    throw new InvalidOperationException("The live allocation count or byte size does not match the fixture.");
}

const int cycles = 10_000;
for (int i = 0; i < cycles; i++)
{
    Cycle();
}

var retained = args.Length == 1 ? new NativeBuffer(4096) : null;
var after = Read();
retained?.Dispose();
var released = Read();
Console.WriteLine($"After {cycles} cycles {after}. After control cleanup {released}.");
if (retained != null && (after != (baseline.Blocks + 1, baseline.Bytes + 4096) || released != baseline))
{
    throw new InvalidOperationException("Expected exactly one retained buffer and full recovery after disposal.");
}

if (released != baseline || after != baseline)
{
    Console.Error.WriteLine($"Live heap mismatch. Expected {baseline}, measured {after}, after cleanup {released}.");
    return 1;
}
return 0;

(nuint Blocks, nuint Bytes) Cycle()
{
    using var image = Image.Solid(64, 64, Color.White);
    using var wave = Wave.FromSamples(samples, 48000);
    using var buffer = new NativeBuffer(4096);
    return Read();
}

unsafe (nuint Blocks, nuint Bytes) Read()
{
    nuint bytes;
    nuint count = ((delegate* unmanaged[Cdecl]<nuint*, nuint>)snapshot)(&bytes);
    return (count, bytes);
}
