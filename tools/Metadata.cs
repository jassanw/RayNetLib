using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

internal static class Metadata
{
    private const string HeaderHash = "047e7255f93f8c34039cab906ad76136706b5c7b4c5b5b065d84141963ee9b6b";
    private const string JsonHash = "d4e2dd0727a8edf4d4f828e23f86e3bb74e373861edd0eabef4a634ae74936d6";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        AllowDuplicateProperties = false
    };

    public static Api Load(string directory)
    {
        string header = ReadPinned(directory, "raylib.h", HeaderHash);
        string json = ReadPinned(directory, "raylib_api.json", JsonHash);
        try
        {
            var correction = JsonSerializer.Deserialize<Correction>(
                File.ReadAllText(Path.Combine(directory, "corrections.json")), JsonOptions);
            if (correction is null || correction.Function != "LoadDirectoryFilesEx" ||
                correction.Description.Count(character => character == '"') != 6)
            {
                throw new InvalidDataException("Invalid LoadDirectoryFilesEx description correction.");
            }

            string target = string.Join('\n',
                $"      \"name\": \"{correction.Function}\",",
                $"      \"description\": \"{correction.Description}\",");
            int offset = json.IndexOf(target, StringComparison.Ordinal);
            if (offset == -1 || json.IndexOf(target, offset + 1, StringComparison.Ordinal) != -1)
            {
                throw new InvalidDataException("Expected exactly one LoadDirectoryFilesEx description to correct.");
            }

            string repaired = target.Replace(correction.Description,
                correction.Description.Replace("\"", "\\\"", StringComparison.Ordinal), StringComparison.Ordinal);
            json = string.Concat(json.AsSpan(0, offset), repaired.AsSpan(), json.AsSpan(offset + target.Length));

            var api = JsonSerializer.Deserialize<Api>(json, JsonOptions)
                ?? throw new InvalidDataException("Missing raylib API metadata.");
            Validate(api, header);
            return api;
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException($"Invalid raylib metadata JSON. {exception.Message}", exception);
        }
    }

    public static void Validate(Api api, string header)
    {
        ValidateNames(api.Defines, define => define.Name, "define");
        ValidateNames(api.Structs, structure => structure.Name, "struct");
        ValidateNames(api.Aliases, alias => alias.Name?.TrimStart('*'), "alias");
        ValidateNames(api.Enums, enumeration => enumeration.Name, "enum");
        ValidateNames(api.Callbacks, callback => callback.Name, "callback");
        ValidateNames(api.Functions, function => function.Name, "function");

        var types = new HashSet<string>(StringComparer.Ordinal)
        {
            "void", "bool", "char", "unsigned char", "unsigned short", "int", "unsigned int",
            "long", "float", "double", "rAudioBuffer", "rAudioProcessor", "va_list"
        };
        foreach (string type in api.Structs.Select(structure => structure.Name)
                     .Concat(api.Aliases.Select(alias => alias.Name.TrimStart('*')))
                     .Concat(api.Enums.Select(enumeration => enumeration.Name))
                     .Concat(api.Callbacks.Select(callback => callback.Name)))
        {
            if (!types.Add(type))
            {
                throw new InvalidDataException($"Duplicate type '{type}'.");
            }
        }

        foreach (var define in api.Defines)
        {
            if (string.IsNullOrWhiteSpace(define.Type) ||
                define.Value.ValueKind is not (JsonValueKind.String or JsonValueKind.Number))
            {
                throw new InvalidDataException($"Invalid define '{define.Name}'.");
            }
        }

        foreach (var structure in api.Structs)
        {
            ValidateParameters(structure.Fields, $"field in '{structure.Name}'", types);
        }

        foreach (var alias in api.Aliases)
        {
            ValidateType(alias.Type, $"alias '{alias.Name}'", types);
        }

        foreach (var enumeration in api.Enums)
        {
            ValidateNames(enumeration.Values, value => value.Name, $"value in '{enumeration.Name}'");
        }

        foreach (var function in api.Callbacks.Concat(api.Functions))
        {
            ValidateType(function.ReturnType, $"return type of '{function.Name}'", types);
            ValidateParameters(function.Params ?? [], $"parameter in '{function.Name}'", types, allowVariadic: true);
        }

        ValidateDeclarations(api.Functions, header);
    }

    private static string ReadPinned(string directory, string filename, string expectedHash)
    {
        byte[] bytes = File.ReadAllBytes(Path.Combine(directory, filename));
        string hash = Convert.ToHexStringLower(SHA256.HashData(bytes));
        if (hash != expectedHash)
        {
            throw new InvalidDataException($"SHA-256 mismatch for '{filename}'. Expected {expectedHash}, found {hash}.");
        }

        return Encoding.UTF8.GetString(bytes);
    }

    private static void ValidateNames<T>(T[] items, Func<T, string?> nameOf, string kind) where T : class
    {
        if (items is null)
        {
            throw new InvalidDataException($"Missing {kind} list.");
        }

        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in items)
        {
            string? name = item is null ? null : nameOf(item);
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new InvalidDataException($"Missing {kind} name.");
            }

            if (!names.Add(name))
            {
                throw new InvalidDataException($"Duplicate {kind} '{name}'.");
            }
        }
    }

    private static void ValidateParameters(Parameter[] parameters, string kind, HashSet<string> types,
        bool allowVariadic = false)
    {
        ValidateNames(parameters, parameter => parameter.Name, kind);
        foreach (var parameter in parameters)
        {
            if (!allowVariadic || parameter.Type != "...")
            {
                ValidateType(parameter.Type, $"{kind} named '{parameter.Name}'", types);
            }
        }
    }

    private static void ValidateType(string type, string context, HashSet<string> types)
    {
        if (string.IsNullOrWhiteSpace(type))
        {
            throw new InvalidDataException($"Missing native type for {context}.");
        }

        string baseType = Regex.Replace(type.Trim(), @"^(?:const\s+)|\s*(?:\*[\s*]*|\[[1-9][0-9]*\])$", "");
        if (!types.Contains(baseType))
        {
            throw new InvalidDataException($"Unknown native type '{type}' for {context}.");
        }
    }

    private static void ValidateDeclarations(Function[] functions, string header)
    {
        string[] declarations = header.Split('\n')
            .Where(line => Regex.IsMatch(line, @"^\s*RLAPI\s+")).ToArray();
        if (declarations.Length == 0 || declarations.Length != functions.Length)
        {
            throw new InvalidDataException(
                $"Function count mismatch. Header has {declarations.Length}, metadata has {functions.Length}.");
        }

        for (int i = 0; i < declarations.Length; i++)
        {
            var match = Regex.Match(declarations[i],
                @"^\s*RLAPI\s+(?<return>.+?[\s*])(?<name>[A-Za-z_][A-Za-z0-9_]*)\s*\((?<params>[^()]*)\)\s*;");
            if (!match.Success)
            {
                throw new InvalidDataException($"Invalid RLAPI declaration: {declarations[i].Trim()}");
            }

            var function = functions[i];
            var name = match.Groups["name"].Value;
            if (name != function.Name)
            {
                throw new InvalidDataException($"Function order mismatch. Expected '{name}', found '{function.Name}'.");
            }

            string headerParameters = match.Groups["params"].Value;
            int headerCount = headerParameters.Trim() == "void" ? 0 : headerParameters.Split(',').Length;
            var parameters = function.Params ?? [];
            if (parameters.Length != headerCount)
            {
                throw new InvalidDataException(
                    $"Parameter count mismatch for '{name}'. Header has {headerCount}, metadata has {parameters.Length}.");
            }

            string renderedParameters = parameters.Length == 0 ? "void" : string.Join(", ",
                parameters.Select(parameter => parameter.Type == "..." ? "..." : $"{parameter.Type} {parameter.Name}"));
            string expected = $"{match.Groups["return"].Value.TrimEnd()} {name}({headerParameters})";
            string actual = $"{function.ReturnType} {function.Name}({renderedParameters})";
            if (NormalizeSignature(expected) != NormalizeSignature(actual))
            {
                throw new InvalidDataException($"Signature mismatch for '{name}'. Expected '{expected}', found '{actual}'.");
            }
        }
    }

    private static string NormalizeSignature(string signature) =>
        Regex.Replace(Regex.Replace(signature.Trim(), @"\s+", " "), @" ?([*(),]) ?", "$1");

    private sealed record Correction(string Function, string Description);
}
