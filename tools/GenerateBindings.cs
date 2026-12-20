#!/usr/bin/env dotnet
#:property PublishAot=false
#:include Model.cs
#:include Metadata.cs
#:include Coverage.cs
#:include TypeEmitter.cs
#:include MethodEmitter.cs

if (args is not ([] or ["--check"]))
{
    Console.Error.WriteLine("Usage: dotnet run --file tools/GenerateBindings.cs [--check]");
    return 2;
}

const string directory = "eng/raylib/6.0";
try
{
    var api = Metadata.Load(directory);
    var outputs = new Dictionary<string, string>
    {
        ["docs/raylib-6.0-coverage.csv"] = Coverage.Build(api, directory),
        ["src/NativeTypes.g.cs"] = Emitter.Types(api),
        ["src/NativeMethods.g.cs"] = Emitter.Methods(api),
    };

    Console.WriteLine($"{api.Functions.Length} functions, {api.Structs.Length} structs, {api.Aliases.Length} aliases, " +
        $"{api.Enums.Length} enums, {api.Callbacks.Length} callbacks, {api.Defines.Length} defines");
    bool stale = false;
    foreach (var (path, content) in outputs)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(content.ReplaceLineEndings("\n"));
        if (File.Exists(path) && bytes.AsSpan().SequenceEqual(File.ReadAllBytes(path)))
        {
            continue;
        }

        if (args.Length != 0)
        {
            Console.Error.WriteLine($"Missing or stale: {path}");
            stale = true;
            continue;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllBytes(temp, bytes);
            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            File.Delete(temp);
        }
        Console.WriteLine($"Wrote {path}");
    }
    return stale ? 1 : 0;
}
catch (Exception error) when (error is IOException or InvalidDataException or System.Text.Json.JsonException)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}
