#!/usr/bin/env dotnet
#:property PublishAot=false
#:include ../native/Targets.cs
#:include ../native/Official.cs

using System.Buffers.Binary;
using System.Diagnostics;
using System.IO.Compression;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Xml.Linq;

if (args is not ([] or ["--local"]))
{
    Console.Error.WriteLine("Usage: dotnet run --file tools/PackNative.cs -- [--local]");
    return 2;
}

bool local = args.Length != 0;
var stage = Directory.CreateDirectory(Path.Join("artifacts", Path.GetRandomFileName()));
try
{
    if (!local)
    {
        await Official.StageAsync(stage.FullName);
    }

    string root = local ? "artifacts/native" : stage.FullName;
    const string feed = "native/feed";
    var files = Directory.Exists($"{root}/runtimes")
        ? Directory.GetFiles($"{root}/runtimes", "*", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(root, path).Replace('\\', '/')).ToHashSet(StringComparer.Ordinal)
        : [];
    var expected = Targets.All.Select(Targets.Asset).ToHashSet(StringComparer.Ordinal);
    if (files.Count == 0 || !files.IsSubsetOf(expected) || (!local && !files.SetEquals(expected)))
    {
        throw new InvalidDataException($"Missing: {string.Join(", ", expected.Except(files))}. Unexpected: {string.Join(", ", files.Except(expected))}. Use BuildNative.cs to stage custom builds for --local.");
    }

    using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    foreach (var rid in Targets.All)
    {
        string asset = Targets.Asset(rid);
        if (!files.Contains(asset))
        {
            continue;
        }

        var bytes = File.ReadAllBytes(Path.Join(root, asset));
        if (!Matches(rid, bytes))
        {
            throw new InvalidDataException($"Wrong binary format or architecture for {asset}.");
        }

        var digest = SHA256.HashData(bytes);
        hash.AppendData(digest);
        Console.WriteLine($"{asset}  {Convert.ToHexString(digest)}");
    }

    string version = local ? "6.0.0-local.h" + Convert.ToHexStringLower(hash.GetHashAndReset())[..16] : "6.0.0";
    string name = $"RayNetLib.Native.{version}.nupkg";
    Directory.CreateDirectory(feed);
    var other = Directory.EnumerateFiles(feed, "RayNetLib.Native.*.nupkg").FirstOrDefault(path => Path.GetFileName(path) != name);
    if (other != null)
    {
        throw new InvalidOperationException($"Move {other} out of {feed} before switching native builds.");
    }

    var spec = XDocument.Load("native/RayNetLib.Native.nuspec");
    spec.Root!.Element("metadata")!.Element("version")!.Value = version;
    var entries = new XElement("files");
    spec.Root.Add(entries);
    Add("eng/raylib/6.0/LICENSE", "LICENSE");
    Add("native/README.md", "README.md");
    Add("native/THIRD-PARTY-NOTICES.txt", "THIRD-PARTY-NOTICES.txt");
    foreach (var file in files.Order(StringComparer.Ordinal))
    {
        Add(Path.Join(root, file), file);
    }

    void Add(string path, string target) => entries.Add(new XElement("file",
        new XAttribute("src", Path.GetFullPath(path)), new XAttribute("target", target)));

    string manifest = Path.Join(stage.FullName, "RayNetLib.Native.nuspec");
    spec.Save(manifest);
    var result = Process.Run("dotnet", ["pack", manifest, "-o", stage.FullName]);
    if (result.ExitCode != 0)
    {
        return result.ExitCode;
    }

    string candidate = Path.Join(stage.FullName, name);
    Verify(candidate, root, files);
    File.Move(candidate, Path.Join(feed, name), overwrite: true);
    Console.WriteLine($"Verified {files.Count} runtime assets in {name}.");
    return 0;
}
catch (Exception error) when (error is InvalidDataException or InvalidOperationException or HttpRequestException or IOException)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}
finally
{
    stage.Delete(recursive: true);
}

static void Verify(string candidate, string root, HashSet<string> files)
{
    using var zip = ZipFile.OpenRead(candidate);
    var assets = zip.Entries.Where(e => e.FullName.StartsWith("runtimes/", StringComparison.Ordinal)).ToArray();
    if (assets.Length != files.Count || !files.SetEquals(assets.Select(e => e.FullName))
        || zip.GetEntry("LICENSE") == null || zip.GetEntry("THIRD-PARTY-NOTICES.txt") == null)
    {
        throw new InvalidDataException($"Unexpected package contents in {candidate}.");
    }

    foreach (var asset in assets)
    {
        using var original = File.OpenRead(Path.Join(root, asset.FullName));
        using var packed = asset.Open();
        if (!SHA256.HashData(original).AsSpan().SequenceEqual(SHA256.HashData(packed)))
        {
            throw new InvalidDataException($"Packaged bytes differ for {asset.FullName}.");
        }
    }
}

static bool Matches(string rid, byte[] bytes)
{
    if (bytes.Length < 64)
    {
        return false;
    }

    if (rid.StartsWith("win-", StringComparison.Ordinal))
    {
        using var pe = new PEReader(new MemoryStream(bytes));
        var header = pe.PEHeaders;
        return header.IsDll && header.CorHeader == null &&
            header.CoffHeader.Machine == (rid switch
            {
                "win-x86" => Machine.I386,
                "win-arm64" => Machine.Arm64,
                _ => Machine.Amd64
            });
    }

    if (rid is "linux-x64" or "linux-arm64")
    {
        return bytes.AsSpan(0, 6).SequenceEqual("\u007fELF\u0002\u0001"u8) &&
            BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(16)) == 3 &&
            BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(18)) == (rid == "linux-arm64" ? 183 : 62);
    }

    // Thin, little-endian 64-bit Mach-O dylib. The two slices ship under separate RIDs.
    return BinaryPrimitives.ReadUInt32LittleEndian(bytes) == 0xfeedfacf &&
        BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(4)) == Targets.MacCpu(rid) &&
        BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(12)) == 6;
}
