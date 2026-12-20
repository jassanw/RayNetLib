#!/usr/bin/env dotnet
#:property PublishAot=false
#:ref ../RayNetLib.cs
#:include Model.cs
#:include Metadata.cs

using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.InteropServices;

if (args is not ([] or ["--check"]))
{
    return 2;
}

var api = Metadata.Load("eng/raylib/6.0");
var library = typeof(RayNetLib.Window).Assembly;
var native = library.GetType("RayNetLib.NativeMethods", throwOnError: true)!;
var imported = native.GetMethods(BindingFlags.NonPublic | BindingFlags.Static)
    .Where(m => m.IsDefined(typeof(LibraryImportAttribute))).Select(m => m.Name).ToHashSet(StringComparer.Ordinal);
if (imported.Count != 598)
{
    throw new InvalidDataException("Expected 598 fixed raylib imports.");
}

var adapters = File.ReadLines("docs/managed-adapters.csv").Skip(1)
    .ToDictionary(line => line.Split(',')[0], line => line.Split(',')[1], StringComparer.Ordinal);
var operands = typeof(OpCodes).GetFields(BindingFlags.Static | BindingFlags.Public)
    .Select(f => (OpCode)f.GetValue(null)!).ToDictionary(op => unchecked((ushort)op.Value), op => op.OperandType);
var sites = new Dictionary<string, SortedSet<string>>(StringComparer.Ordinal);
var publicNames = new HashSet<string>(StringComparer.Ordinal);
const BindingFlags exposed = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.DeclaredOnly;
foreach (var type in library.GetExportedTypes())
{
    if (type.Namespace != "RayNetLib")
    {
        throw new InvalidDataException($"Unexpected exported type {type}.");
    }

    foreach (var method in type.GetMethods(exposed).Cast<MethodBase>().Concat(type.GetConstructors(exposed)))
    {
        string name = method.Name;
        if (method.IsSpecialName && (name.StartsWith("get_") || name.StartsWith("set_")))
        {
            name = name[4..];
        }

        var operation = method.IsConstructor ? type.Name : $"{type.Name}.{name}";
        publicNames.Add(operation);
        var seen = new HashSet<int>();
        var pending = new Stack<MethodBase>();
        pending.Push(method);
        while (pending.TryPop(out var current))
        {
            if (!seen.Add(current.MetadataToken))
            {
                continue;
            }

            foreach (var call in Calls(current))
            {
                if (call.DeclaringType == native)
                {
                    if (!sites.TryGetValue(call.Name, out var methods))
                    {
                        sites[call.Name] = methods = new(StringComparer.Ordinal);
                    }

                    methods.Add(operation);
                }
                else if (call.Module == method.Module && !(call.IsPublic && call.DeclaringType!.IsVisible))
                {
                    pending.Push(call);
                }
            }
        }
    }
}

var evidence = new Dictionary<string, string>(StringComparer.Ordinal);
foreach (string row in File.ReadLines("docs/consumer-scenarios.csv").Skip(1))
{
    var parts = row.Split(',');
    if (parts.Length != 3 || !File.Exists(Path.Join("tests", parts[0])))
    {
        throw new InvalidDataException($"Invalid consumer fixture: {row}");
    }

    foreach (var symbol in parts[2].Split(' ', StringSplitOptions.RemoveEmptyEntries))
    {
        if (!evidence.TryAdd(symbol, $"{parts[0]},{parts[1]}"))
        {
            throw new InvalidDataException($"Duplicate scenario for {symbol}.");
        }
    }
}
Console.WriteLine($"{evidence.Count} symbols have a recorded consumer scenario.");
var report = new List<string> { "function,import,implementation,public_operations,fixture,targets" };
int missing = 0;
foreach (var f in api.Functions)
{
    string name = f.Name;
    if (!evidence.Remove(name, out var fixture))
    {
        fixture = ",";
    }

    string binding = imported.Contains(name) ? "generated" : "variadic";
    if (sites.TryGetValue(name, out var operations))
    {
        report.Add($"{name},{binding},native,{string.Join('|', operations)},{fixture}");
    }
    else if (adapters.Remove(name, out string? operation))
    {
        if (!publicNames.Contains(operation.Split(' ')[0]))
        {
            throw new InvalidDataException($"Missing public adapter for {name}: {operation}.");
        }

        report.Add($"{name},{binding},adapter,{operation},{fixture}");
    }
    else
    {
        report.Add($"{name},{binding},unassigned,,,");
        Console.Error.WriteLine($"Missing public operation for {name}");
        missing++;
    }
}
if (evidence.Count > 0)
{
    throw new InvalidDataException($"Unknown scenario symbols: {string.Join(", ", evidence.Keys)}");
}

if (adapters.Count > 0)
{
    throw new InvalidDataException($"Stale adapter entries: {string.Join(", ", adapters.Keys)}");
}

Console.WriteLine($"{sites.Count} native functions, {api.Functions.Length - sites.Count - missing} adapters, {missing} unassigned.");
const string path = "docs/implementation.csv";
string result = string.Join('\n', report) + "\n";
if (args.Length == 0)
{
    File.WriteAllText(path, result);
}
else if (!File.Exists(path) || File.ReadAllText(path) != result)
{
    Console.Error.WriteLine($"Missing or stale: {path}");
    return 1;
}
return missing == 0 ? 0 : 1;

// Stop at the next public operation. Each overload is audited from its own entry point.
IEnumerable<MethodBase> Calls(MethodBase method)
{
    if (method.GetMethodBody()?.GetILAsByteArray() is not { } il)
    {
        yield break;
    }

    for (int i = 0; i < il.Length;)
    {
        ushort code = il[i++];
        if (code == 0xfe)
        {
            code = (ushort)(0xfe00 | il[i++]);
        }

        var operand = operands[code];
        if (operand == OperandType.InlineMethod)
        {
            yield return method.Module.ResolveMethod(BitConverter.ToInt32(il, i),
                method.DeclaringType!.GetGenericArguments(), method.IsGenericMethod ? method.GetGenericArguments() : null)!;
        }

        i += operand switch
        {
            OperandType.InlineNone => 0,
            OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
            OperandType.InlineVar => 2,
            OperandType.InlineI8 or OperandType.InlineR => 8,
            OperandType.InlineSwitch => 4 + BitConverter.ToInt32(il, i) * 4,
            _ => 4
        };
    }
}
