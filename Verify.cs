#!/usr/bin/env dotnet
#:property PublishAot=false
#:include native/Targets.cs

using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Xml.Linq;

var options = new Queue<string>(args);
string runtime = "dotnet", rid = Targets.Host;
bool packed = false, alsoScalar = false;
List<string> checks = [];
while (options.TryDequeue(out var option))
{
    switch (option)
    {
        case "--packed": packed = true; break;
        case "--also-scalar": alsoScalar = true; break;
        case "--runtime": runtime = options.Dequeue(); break;
        case "--rid": rid = options.Dequeue(); break;
        case "--window" or "--audio": checks.Add(option); break;
        default: throw new ArgumentException($"Unknown option {option}.");
    }
}

string asset = Targets.Asset(rid);
string native = Directory.GetFiles("native/feed", "RayNetLib.Native.*.nupkg").Single();
var work = Directory.CreateTempSubdirectory("RayNetLib-");
try
{
    var feed = Directory.CreateDirectory(Path.Join(work.FullName, "feed")).FullName;
    var output = Path.Join(work.FullName, "consumer");
    var cache = $"-p:RestorePackagesPath={Path.Join(work.FullName, "packages")}";
    var config = Path.Join(work.FullName, "NuGet.Config");
    new XDocument(new XElement("configuration", new XElement("packageSources", new XElement("clear"),
        new XElement("add", new XAttribute("key", "isolated"), new XAttribute("value", feed))))).Save(config);
    string sources = $"-p:RestoreConfigFile={config}";
    File.Copy(native, Path.Join(feed, Path.GetFileName(native)));
    if (packed)
    {
        string managed = ManagedPackage("native/feed");
        File.Copy(managed, Path.Join(feed, Path.GetFileName(managed)));
    }
    else
    {
        Run("dotnet", "pack", "RayNetLib.cs", "-c", "Release", "-o", feed, cache, sources);
    }

    var package = ManagedPackage(feed);
    using var zip = ZipFile.OpenRead(package);
    using var manifest = zip.GetEntry("RayNetLib.nuspec")!.Open();
    var dep = XDocument.Load(manifest).Descendants().Single(e => e.Name.LocalName == "dependency");
    if ((string?)dep.Attribute("id") != "RayNetLib.Native" ||
        !Path.GetFileName(native).Equals($"RayNetLib.Native.{dep.Attribute("version")?.Value}.nupkg", StringComparison.OrdinalIgnoreCase))
    {
        throw new InvalidDataException($"Unexpected dependency {dep}.");
    }

    Run("dotnet", "build", "tests/Checks.cs", "-c", "Release", "-o", output, cache, sources);
    if (File.Exists(Path.Join(output, "Raylib-cs.dll")))
    {
        throw new InvalidOperationException("The managed Raylib-cs assembly leaked into the consumer.");
    }

    VerifyAsset(native, output, asset, rid);
    string consumer = Path.Join(output, "Checks.dll");
    Run(runtime, [consumer, "--rid", rid, .. checks]);
    if (alsoScalar)
    {
        var scalar = new ProcessStartInfo(runtime, [consumer, "--rid", rid, "--scalar-pixels"]);
        scalar.Environment["DOTNET_EnableHWIntrinsic"] = "0";
        if (Process.Run(scalar).ExitCode != 0)
        {
            throw new InvalidOperationException($"Scalar pixel checks failed on {rid}.");
        }
    }
}
finally
{
    // Windows can retain a mapped DLL briefly even after the consumer has exited.
    var elapsed = Stopwatch.StartNew();
    while (true)
    {
        try { work.Delete(recursive: true); break; }
        catch (IOException ex) when (OperatingSystem.IsWindows() && (ex.HResult & 0xffff) == 32 &&
                                    elapsed.Elapsed < TimeSpan.FromSeconds(45))
        {
            Thread.Sleep(250);
        }
    }
}

static void VerifyAsset(string native, string output, string asset, string rid)
{
    using var binaries = ZipFile.OpenRead(native);
    using var expected = (binaries.GetEntry(asset) ?? throw new FileNotFoundException(asset)).Open();
    using var installed = File.OpenRead(Path.Join(output, asset));
    var hash = SHA256.HashData(installed);
    if (!SHA256.HashData(expected).AsSpan().SequenceEqual(hash))
    {
        throw new InvalidDataException($"Wrong native asset in consumer for {rid}.");
    }

    Console.WriteLine($"Verified {Path.GetFileName(native)} {asset} {Convert.ToHexString(hash)}");
}

static string ManagedPackage(string feed) => Directory.GetFiles(feed, "RayNetLib.*.nupkg")
    .Single(file => !Path.GetFileName(file).StartsWith("RayNetLib.Native.", StringComparison.Ordinal));

static void Run(string command, params string[] arguments)
{
    var result = Process.Run(command, arguments);
    if (result.ExitCode != 0)
    {
        throw new InvalidOperationException($"{command} {arguments[0]} failed with exit code {result.ExitCode}.");
    }
}
