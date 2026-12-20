#!/usr/bin/env dotnet
#:property PublishAot=false
#:include ../tools/Model.cs
#:include ../tools/Metadata.cs
#:include ../tools/Coverage.cs
#:include ../tools/TypeEmitter.cs
#:include ../tools/MethodEmitter.cs

const string directory = "eng/raylib/6.0";
var api = Metadata.Load(directory);
var header = File.ReadAllText(Path.Combine(directory, "raylib.h"));
var report = Coverage.Build(api, directory).ReplaceLineEndings("\n");
Require(report == File.ReadAllText("docs/raylib-6.0-coverage.csv"), "Coverage snapshot differs");
var entries = report.Split('\n', StringSplitOptions.RemoveEmptyEntries).Skip(1).ToArray();
Require(entries.Length == 600 && entries.Count(row => !row.EndsWith(',')) == 16, "Expected 600 functions and 16 baseline uses");

var duplicate = api.Functions.ToArray();
duplicate[1] = duplicate[0];
Reject("Duplicate function", () => Metadata.Validate(api with { Functions = duplicate }, header));

var missing = api.Functions.ToArray();
var index = Array.FindIndex(missing, f => f.Name == "DrawLineStrip");
missing[index] = missing[index] with { Params = missing[index].Params![..^1] };
Reject("Parameter count mismatch for 'DrawLineStrip'", () => Metadata.Validate(api with { Functions = missing }, header));

var unknown = api.Functions.ToArray();
unknown[0] = unknown[0] with { ReturnType = "UnknownType" };
Reject("Unknown native type", () => Metadata.Validate(api with { Functions = unknown }, header));

var cycle = api with { Aliases = [new("Beta", "Alpha"), new("Alpha", "Beta")] };
Reject("Cyclic native type alias", () => Emitter.Types(cycle));

var trace = api.Functions.Single(f => f.Name == "TraceLog");
Reject("Unexpected variadic function", () =>
    Emitter.Methods(api with { Functions = [trace with { Name = "Unexpected" }] }));
Reject("Expected variadic signature", () =>
    Emitter.Methods(api with { Functions = [trace with { Params = trace.Params![..^1] }] }));

var scratch = Directory.CreateTempSubdirectory("RayNetLib-inputs-");
try
{
    foreach (var file in Directory.GetFiles(directory))
    {
        File.Copy(file, Path.Join(scratch.FullName, Path.GetFileName(file)));
    }

    Metadata.Load(scratch.FullName);
    foreach (var file in new[] { "raylib.h", "raylib_api.json" })
    {
        var path = Path.Join(scratch.FullName, file);
        File.AppendAllText(path, " ");
        Reject($"SHA-256 mismatch for '{file}'", () => Metadata.Load(scratch.FullName));
        File.Copy(Path.Join(directory, file), path, overwrite: true);
    }
    var correction = Path.Join(scratch.FullName, "corrections.json");
    File.WriteAllText(correction, File.ReadAllText(correction).Replace("FILES*", "STALE*"));
    Reject("Expected exactly one LoadDirectoryFilesEx", () => Metadata.Load(scratch.FullName));
}
finally
{
    scratch.Delete(recursive: true);
}

Console.WriteLine("Generator checks passed.");

static void Reject(string diagnostic, Action action)
{
    try { action(); }
    catch (InvalidDataException error) when (error.Message.Contains(diagnostic, StringComparison.Ordinal))
    {
        Console.WriteLine($"Rejected: {error.Message}");
        return;
    }
    throw new InvalidOperationException($"Expected rejection: {diagnostic}");
}

static void Require(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}
