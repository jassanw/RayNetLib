using System.Runtime.InteropServices;

internal static class Targets
{
    public static readonly string[] All = ["win-x64", "win-x86", "linux-x64", "osx-x64", "osx-arm64", "win-arm64", "linux-arm64"];

    public static string Asset(string rid)
    {
        string name = rid switch
        {
            "win-x64" or "win-x86" or "win-arm64" => "raylib.dll",
            "linux-x64" or "linux-arm64" => "libraylib.so",
            "osx-x64" or "osx-arm64" => "libraylib.dylib",
            _ => throw new ArgumentException($"Unsupported runtime {rid}.")
        };
        return $"runtimes/{rid}/native/{name}";
    }

    public static int MacCpu(string rid) => rid == "osx-arm64" ? 0x0100000c : 0x01000007;

    public static string Host => RuntimeInformation.RuntimeIdentifier;
}
