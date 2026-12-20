using System.Runtime.InteropServices;

internal static class Targets
{
    public static readonly string[] All = ["win-x64", "win-x86", "linux-x64", "osx-x64", "osx-arm64"];

    public static string Asset(string rid)
    {
        string name = rid switch
        {
            "win-x64" or "win-x86" => "raylib.dll",
            "linux-x64" => "libraylib.so",
            "osx-x64" or "osx-arm64" => "libraylib.dylib",
            _ => throw new ArgumentException($"Unsupported runtime {rid}.")
        };
        return $"runtimes/{rid}/native/{name}";
    }

    public static string Host => RuntimeInformation.RuntimeIdentifier;
}
