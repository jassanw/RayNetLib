#!/usr/bin/env dotnet
#:property PublishAot=false

using System.Diagnostics;
using System.Formats.Tar;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

const string commit = "dbc56a87da87d973a9c5baa4e7438a9d20121d28";
const string digest = "81B06CE7C19CF3B634B0271C23C361BA6AD8BF45FB8B036ABBFEB4260EC1E126";

bool diagnostics = args is ["--diagnostics", ..];
if (diagnostics)
{
    args = args[1..];
}

if (args.Length is < 1 or > 2 || (diagnostics && args[0] != "win-x64"))
{
    Console.Error.WriteLine("Usage: dotnet run --file tools/BuildNative.cs -- <rid> [raylib.tar.gz] or --diagnostics win-x64 [raylib.tar.gz]");
    return 2;
}

string rid = args[0];
Target target = rid switch
{
    "win-x64" when OperatingSystem.IsWindows() => new("raylib.dll", ["/MACHINE:X64"]),
    "win-x86" when OperatingSystem.IsWindows() => new("raylib.dll", ["/MACHINE:X86"]),
    "win-arm64" when OperatingSystem.IsWindows() => new("raylib.dll", ["/MACHINE:ARM64"]),
    "linux-x64" or "linux-arm64" when OperatingSystem.IsLinux() && rid == RuntimeInformation.RuntimeIdentifier
        => new("libraylib.so", ["-DGLFW_BUILD_X11=ON", "-DGLFW_BUILD_WAYLAND=OFF"]),
    "osx-x64" when OperatingSystem.IsMacOS() => new("libraylib.dylib", ["-DCMAKE_OSX_ARCHITECTURES=x86_64"]),
    "osx-arm64" when OperatingSystem.IsMacOS() => new("libraylib.dylib", ["-DCMAKE_OSX_ARCHITECTURES=arm64"]),
    _ => throw new PlatformNotSupportedException($"Cannot build {rid} on {RuntimeInformation.RuntimeIdentifier}.")
};

var work = Directory.CreateDirectory(Path.Join("artifacts", Path.GetRandomFileName()));
try
{
    string archive = args.Length == 2 ? args[1] : Path.Join(work.FullName, "raylib.tar.gz");
    if (args.Length == 1)
    {
        using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        using var input = await client.GetStreamAsync($"https://codeload.github.com/raysan5/raylib/tar.gz/{commit}");
        using var output = File.Create(archive);
        await input.CopyToAsync(output);
    }

    string source = Path.Join(work.FullName, "source");
    using (var file = File.OpenRead(archive))
    {
        if (Convert.ToHexString(SHA256.HashData(file)) != digest)
        {
            throw new InvalidDataException($"Unexpected SHA-256 for {archive}. Expected {digest}.");
        }

        file.Position = 0;
        using var gzip = new GZipStream(file, CompressionMode.Decompress);
        using var tar = new TarReader(gzip);
        while (tar.GetNextEntry() is { } entry)
        {
            if (entry.EntryType != TarEntryType.RegularFile)
            {
                continue;
            }

            string name = entry.Name[$"raylib-{commit}/".Length..];
            if (name.Contains('/') && !name.StartsWith("src/") && !name.StartsWith("cmake/"))
            {
                continue;
            }

            string path = Path.Join(source, name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            entry.ExtractToFile(path, overwrite: false);
        }
    }

    if (!File.ReadAllBytes(Path.Join(source, "src", "raylib.h")).AsSpan()
            .SequenceEqual(File.ReadAllBytes("eng/raylib/6.0/raylib.h")))
    {
        throw new InvalidDataException("Native raylib.h differs from the binding generator input.");
    }

    string outputPath = Directory.CreateDirectory(Path.Join(work.FullName, "lib")).FullName.Replace('\\', '/');
    if (OperatingSystem.IsWindows())
    {
        // Run from the developer shell for this architecture. /MACHINE rejects a mismatched compiler.
        string[] runtime = diagnostics
            ? ["/MTd", Path.GetFullPath("tests/diagnostics/Heap.c")]
            : ["/MT"];
        var compiler = new ProcessStartInfo("cl", [
            "/nologo", "/std:c11", "/O2", .. runtime, "/LD", "/DNDEBUG", "/D_CRT_SECURE_NO_WARNINGS",
            "/DPLATFORM_DESKTOP", "/DGRAPHICS_API_OPENGL_33", "/DBUILD_LIBTYPE_SHARED", "/Iexternal/glfw/include",
            "rcore.c", "rglfw.c", "rmodels.c", "rshapes.c", "rtext.c", "rtextures.c", "raudio.c",
            "/link", .. target.Options, $"/OUT:{outputPath}/{target.Library}",
            "user32.lib", "gdi32.lib", "opengl32.lib", "shell32.lib", "winmm.lib"
        ]) { WorkingDirectory = Path.Join(source, "src") };
        if (Process.Run(compiler).ExitCode != 0)
        {
            throw new InvalidOperationException($"MSVC build failed for {rid}.");
        }
    }
    else
    {
        string build = Path.Join(work.FullName, "build");
        CMake(["-S", source, "-B", build, "-DCMAKE_BUILD_TYPE=Release", "-DBUILD_SHARED_LIBS=ON",
            "-DBUILD_EXAMPLES=OFF", "-DPLATFORM=Desktop", "-DOPENGL_VERSION=3.3", "-DUSE_EXTERNAL_GLFW=OFF",
            $"-DCMAKE_LIBRARY_OUTPUT_DIRECTORY_RELEASE={outputPath}", .. target.Options]);
        CMake("--build", build, "--config", "Release", "--target", "raylib", "--parallel");
    }

    string destination = diagnostics
        ? Path.Join("artifacts", "diagnostics", rid)
        : Path.Join("artifacts", "native", "runtimes", rid, "native");
    Directory.CreateDirectory(destination);
    string library = Path.Join(destination, target.Library);
    File.Copy(Path.Join(outputPath, target.Library), library, overwrite: true);
    Console.WriteLine($"Built {library} from raylib {commit}.");
    return 0;
}
finally
{
    work.Delete(recursive: true);
}

static void CMake(params string[] arguments)
{
    if (Process.Run("cmake", arguments).ExitCode != 0)
    {
        throw new InvalidOperationException($"CMake {arguments[0]} failed.");
    }
}

sealed record Target(string Library, string[] Options);
