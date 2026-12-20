using System.Text.Json;

internal sealed record Api(Define[] Defines, Structure[] Structs, Parameter[] Aliases,
    Enumeration[] Enums, Function[] Callbacks, Function[] Functions);

internal sealed record Define(string Name, string Type, JsonElement Value);
internal sealed record Structure(string Name, Parameter[] Fields);
internal sealed record Enumeration(string Name, EnumValue[] Values);
internal sealed record EnumValue(string Name, int Value);
internal sealed record Function(string Name, string ReturnType, Parameter[]? Params = null);
internal sealed record Parameter(string Type, string Name);
