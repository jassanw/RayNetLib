#!/usr/bin/env dotnet
#:property PublishAot=false

using System.Diagnostics;

var work = Directory.CreateTempSubdirectory("RayNetLib-");
try
{
    var feed = Path.Join(work.FullName, "feed");
    var output = Path.Join(work.FullName, "consumer");
    var cache = $"-p:RestorePackagesPath={Path.Join(work.FullName, "packages")}";

    Run("pack", "RayNetLib.cs", "-c", "Release", "-o", feed, cache);
    Run("build", "tests/Checks.cs", "-c", "Release", "-o", output, cache, $"-p:RestoreSources={feed}");
    if (File.Exists(Path.Join(output, "Raylib-cs.dll")))
        throw new InvalidOperationException("The managed Raylib-cs assembly leaked into the consumer.");

    Run([Path.Join(output, "Checks.dll"), .. args]);
}
finally
{
    work.Delete(recursive: true);
}

static void Run(params string[] arguments)
{
    var result = Process.Run("dotnet", arguments);
    if (result.ExitCode != 0)
        throw new InvalidOperationException($"dotnet {arguments[0]} failed with exit code {result.ExitCode}.");
}
