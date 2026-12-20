#!/usr/bin/env dotnet
#:property PublishAot=false
#:property AllowUnsafeBlocks=true
#:ref ../../RayNetLib.cs
#:include ../../tools/Model.cs
#:include ../../tools/Metadata.cs

using System.Diagnostics;
using System.Numerics;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using RayNetLib;

if (args is not ([] or ["--wrong-offset"]))
{
    Console.Error.WriteLine("Usage: dotnet run --file tests/abi/Check.cs -- [--wrong-offset]");
    return 2;
}

try
{
    var testDirectory = TestDirectory();
    var inputs = Path.GetFullPath(Path.Join(testDirectory, "../../eng/raylib/6.0"));
    var api = Metadata.Load(inputs);
    CheckExports(api);
    var facts = CollectFacts(api, args.Length == 1);
    var work = Directory.CreateTempSubdirectory("RayNetLib-abi-");
    try
    {
        var source = new StringBuilder(File.ReadAllText(Path.Join(testDirectory, "Probe.c")));
        source.AppendLine("""

            ABI_EXPORT const int64_t *abi_facts(size_t *count)
            {
                static const int64_t facts[] = {
            """);
        foreach (var fact in facts)
        {
            source.Append("        ").Append(fact.Expression).AppendLine(",");
        }

        source.AppendLine("""
                };
                *count = sizeof(facts) / sizeof(facts[0]);
                return facts;
            }
            """);
        File.WriteAllText(Path.Join(work.FullName, "Probe.c"), source.ToString());
        Compile(work.FullName, inputs);
        if (!CheckNative(Path.Join(work.FullName, "probe.dll"), facts))
        {
            return 1;
        }
    }
    finally
    {
        for (int retry = 0; ; retry++)
        {
            try { work.Delete(recursive: true); break; }
            catch (IOException) when (retry < 4) { Thread.Sleep(50 << retry); }
        }
    }

    Console.WriteLine($"{RuntimeInformation.RuntimeIdentifier} ABI matched {facts.Count} layout and enum checks. Color and Vector3 passed by value.");
    return 0;
}
catch (Exception failure)
{
    Console.Error.WriteLine(failure.Message);
    return 1;
}

static string TestDirectory([CallerFilePath] string file = "") => Path.GetDirectoryName(file)!;

static void CheckExports(Api api)
{
    var library = typeof(Color).Assembly;
    var methods = library.GetType("RayNetLib.NativeMethods", throwOnError: true)!;
    var imports = methods.GetMethods(BindingFlags.Static | BindingFlags.NonPublic)
        .Where(m => m.IsDefined(typeof(LibraryImportAttribute)))
        .Select(m => m.Name).ToHashSet(StringComparer.Ordinal);
    var handle = NativeLibrary.Load("raylib", library, null);
    try
    {
        foreach (var function in api.Functions)
        {
            if (!NativeLibrary.TryGetExport(handle, function.Name, out _))
            {
                throw new EntryPointNotFoundException(function.Name);
            }

            if (function.Name is "TraceLog" or "TextFormat")
            {
                continue;
            }

            if (!imports.Remove(function.Name))
            {
                throw new InvalidDataException($"Missing generated import: {function.Name}");
            }
        }
        if (imports.Count != 0)
        {
            throw new InvalidDataException($"Unexpected imports: {string.Join(", ", imports)}");
        }

        Console.WriteLine($"Verified {api.Functions.Length} native exports and {api.Functions.Length - 2} fixed imports.");
    }
    finally
    {
        NativeLibrary.Free(handle);
    }
}

static List<Fact> CollectFacts(Api api, bool wrongOffset)
{
    var facts = new List<Fact>();
    var aliases = api.Aliases.ToDictionary(alias => alias.Name.TrimStart('*'),
        alias => alias.Name.StartsWith('*') ? alias.Type + "*" : alias.Type);
    Type ManagedType(string name) => name switch
    {
        "Color" => typeof(Color),
        "Vector2" => typeof(Vector2),
        "Vector3" => typeof(Vector3),
        "Vector4" => typeof(Vector4),
        _ when name.EndsWith('*') => typeof(nint),
        _ when aliases.TryGetValue(name, out var target) => ManagedType(target),
        _ => typeof(Color).Assembly.GetType($"RayNetLib.Interop.{name}", throwOnError: true)!,
    };

    void AddLayout(string name, Type type)
    {
        var layout = Measure(type);
        facts.Add(new($"{name} size", $"sizeof({name})", layout.Size));
        facts.Add(new($"{name} alignment", $"ABI_ALIGNOF({name})", layout.Alignment));
    }

    foreach (var structure in api.Structs)
    {
        var type = ManagedType(structure.Name);
        AddLayout(structure.Name, type);
        foreach (var field in structure.Fields)
        {
            var name = field.Name;
            var managedName = structure.Name switch
            {
                "Color" => $"<{name.ToUpperInvariant()}>k__BackingField",
                "Vector2" or "Vector3" or "Vector4" => name.ToUpperInvariant(),
                _ => name,
            };
            var member = type.GetField(managedName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                ?? throw new InvalidDataException($"Missing managed field {type.FullName}.{managedName}.");
            var offset = Offset(member);
            if (wrongOffset && structure.Name == "BoneInfo" && name == "name")
            {
                offset++;
            }

            facts.Add(new($"{structure.Name}.{name} offset", $"offsetof({structure.Name}, {name})", offset));
            facts.Add(new($"{structure.Name}.{name} size", $"sizeof((({structure.Name} *)0)->{name})",
                Measure(member.FieldType).Size));
        }
    }

    foreach (var alias in api.Aliases)
    {
        var name = alias.Name.TrimStart('*');
        AddLayout(name, ManagedType(name));
    }

    foreach (var enumeration in api.Enums)
    {
        var type = ManagedType(enumeration.Name);
        AddLayout(enumeration.Name, type.GetEnumUnderlyingType());
        foreach (var value in enumeration.Values)
        {
            facts.Add(new($"{enumeration.Name}.{value.Name} value", value.Name,
                Convert.ToInt64(Enum.Parse(type, value.Name))));
        }
    }

    return facts;
}

static (int Size, int Alignment) Measure(Type type)
{
    if (type.IsPointer || type.IsFunctionPointer)
    {
        return (IntPtr.Size, IntPtr.Size);
    }

    return ((int, int))typeof(AlignmentProbe<>).MakeGenericType(type)
        .GetMethod(nameof(AlignmentProbe<int>.Measure))!.Invoke(null, null)!;
}

static int Offset(FieldInfo field)
{
    var method = new DynamicMethod("OffsetOfField", typeof(int), Type.EmptyTypes,
        typeof(Fact).Module, skipVisibility: true);
    var il = method.GetILGenerator();
    var owner = il.DeclareLocal(field.DeclaringType!);
    il.Emit(OpCodes.Ldloca_S, owner);
    il.Emit(OpCodes.Ldflda, field);
    il.Emit(OpCodes.Conv_I);
    il.Emit(OpCodes.Ldloca_S, owner);
    il.Emit(OpCodes.Conv_I);
    il.Emit(OpCodes.Sub);
    il.Emit(OpCodes.Conv_I4);
    il.Emit(OpCodes.Ret);
    return method.CreateDelegate<Func<int>>()();
}

static void Compile(string work, string includePath)
{
    var compiler = Environment.GetEnvironmentVariable("CC") ?? "cc";
    var start = new ProcessStartInfo(compiler) { WorkingDirectory = work };
    var compilerName = Path.GetFileNameWithoutExtension(compiler);
    string[] options = compilerName.ToLowerInvariant() is "cl" or "clang-cl"
        ? ["/nologo", "/TC", "/LD", "/W4", "/WX", "/I", includePath, "Probe.c", "/Fe:probe.dll"]
        : ["-std=c11", "-shared", "-fPIC", "-Wall", "-Wextra", "-Werror", "-I", includePath, "Probe.c", "-o", "probe.dll"];

    foreach (var option in options)
    {
        start.ArgumentList.Add(option);
    }

    using var process = Process.Start(start) ?? throw new InvalidOperationException($"Could not start {compiler}.");
    process.WaitForExit();
    if (process.ExitCode != 0)
    {
        throw new InvalidOperationException($"{compiler} failed to compile the ABI probe (exit {process.ExitCode}).");
    }
}

static unsafe bool CheckNative(string path, List<Fact> facts)
{
    var library = NativeLibrary.Load(path);
    try
    {
        var getFacts = (delegate* unmanaged[Cdecl]<nuint*, long*>)NativeLibrary.GetExport(library, "abi_facts");
        nuint count;
        var native = getFacts(&count);
        if (count != (nuint)facts.Count)
        {
            throw new InvalidDataException($"ABI check count differs (C {count}, managed {facts.Count}).");
        }

        var matches = true;
        for (var i = 0; i < facts.Count; i++)
        {
            var fact = facts[i];
            if (native[i] == fact.Managed)
            {
                continue;
            }

            Console.Error.WriteLine($"{fact.Label}: C {native[i]}, managed {fact.Managed}");
            matches = false;
        }

        if (!matches)
        {
            return false;
        }

        var color = (delegate* unmanaged[Cdecl]<Color, Color>)NativeLibrary.GetExport(library, "abi_color");
        var vector = (delegate* unmanaged[Cdecl]<Vector3, Vector3>)NativeLibrary.GetExport(library, "abi_vector3");
        var actualColor = color(new(11, 29, 47, 83));
        var actualVector = vector(new(2, 3, 5));
        if (actualColor != new Color(83, 47, 29, 11) || actualVector != new Vector3(6, 4, 3))
        {
            throw new InvalidDataException($"By-value ABI mismatch (Color {actualColor}, Vector3 {actualVector}).");
        }

        return true;
    }
    finally
    {
        NativeLibrary.Free(library);
    }
}

internal sealed record Fact(string Label, string Expression, long Managed);

[StructLayout(LayoutKind.Sequential)]
internal struct AlignmentProbe<T> where T : struct
{
    private byte prefix;
    private T value;

    public static (int Size, int Alignment) Measure()
    {
        if (RuntimeHelpers.IsReferenceOrContainsReferences<T>())
        {
            throw new InvalidDataException($"{typeof(T)} contains managed references.");
        }

        var probe = default(AlignmentProbe<T>);
        return (Unsafe.SizeOf<T>(), (int)Unsafe.ByteOffset(ref probe.prefix, ref Unsafe.As<T, byte>(ref probe.value)));
    }
}
