using System.Text;

internal static partial class Emitter
{
    private const string BoolMarshalling = "MarshalAs(UnmanagedType.U1)";

    public static string Methods(Api api)
    {
        var types = LayoutTypes(api, "Interop.");
        foreach (var callback in api.Callbacks)
        {
            if (callback.Name == "TraceLogCallback")
            {
                // va_list is platform-specific. Keep the registration ABI opaque.
                types.Add(callback.Name, "nint");
                continue;
            }

            var signature = (callback.Params ?? []).Select(parameter => ManagedType(parameter.Type, types))
                .Append(ManagedType(callback.ReturnType, types));
            types.Add(callback.Name, $"delegate* unmanaged[Cdecl]<{string.Join(", ", signature)}>");
        }

        var source = new StringBuilder();
        source.AppendLine(Banner);
        source.AppendLine("using System.Numerics;");
        source.AppendLine("using System.Runtime.CompilerServices;");
        source.AppendLine("using System.Runtime.InteropServices;");
        source.AppendLine();
        source.AppendLine("namespace RayNetLib;");
        source.AppendLine();
        source.AppendLine("internal static unsafe partial class NativeMethods");
        source.AppendLine("{");

        var first = true;
        foreach (var function in api.Functions)
        {
            var nativeParameters = function.Params ?? [];
            if (function.Name is "TraceLog" or "TextFormat")
            {
                if (nativeParameters.LastOrDefault()?.Type != "...")
                {
                    throw new InvalidDataException($"Expected variadic signature for '{function.Name}'.");
                }

                continue;
            }
            if (nativeParameters.Any(parameter => parameter.Type == "..."))
            {
                throw new InvalidDataException($"Unexpected variadic function '{function.Name}'.");
            }

            if (!first)
            {
                source.AppendLine();
            }

            first = false;

            source.AppendLine("    [LibraryImport(LibraryName)]");
            source.AppendLine("    [UnmanagedCallConv(CallConvs = [typeof(CallConvCdecl)])]");

            var returnType = ManagedType(function.ReturnType, types);
            if (IsNativeBool(function.ReturnType))
            {
                source.AppendLine($"    [return: {BoolMarshalling}]");
                returnType = "bool";
            }

            var parameters = nativeParameters.Select(parameter =>
            {
                var name = Identifier(parameter.Name);
                return IsNativeBool(parameter.Type)
                    ? $"[{BoolMarshalling}] bool {name}"
                    : $"{ManagedType(parameter.Type, types)} {name}";
            }).ToArray();

            var prefix = $"    internal static partial {returnType} {Identifier(function.Name)}(";
            var declaration = $"{prefix}{string.Join(", ", parameters)});";
            if (declaration.Length <= 120 || parameters.Length == 0)
            {
                source.AppendLine(declaration);
                continue;
            }

            source.AppendLine(prefix);
            source.Append("        ");
            source.Append(string.Join($",{Environment.NewLine}        ", parameters));
            source.AppendLine(");");
        }

        source.AppendLine("}");
        return source.ToString();
    }

    private static bool IsNativeBool(string type) => SplitType(type) is ("bool", 0);
}
