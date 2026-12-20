#!/usr/bin/env dotnet
#:property PublishAot=false
#:include ../native/Targets.cs

using System.IO.Compression;
using System.Security.Cryptography;
using System.Xml.Linq;

const string repository = "https://github.com/jassanw/RayNetLib";
const string upstream = "eng/raylib/6.0/LICENSE";
const string notices = "native/THIRD-PARTY-NOTICES.txt";
string feed = args.Length == 0 ? "native/feed" : args.Single();
string[] packages = ["RayNetLib.1.0.0.nupkg", "RayNetLib.Native.6.0.0.nupkg"];
if (!Directory.GetFiles(feed, "*.nupkg").Select(Path.GetFileName).Order().SequenceEqual(packages.Order()))
{
    throw new InvalidDataException("Expected only the managed 1.0.0 and official native 6.0.0 packages.");
}

foreach (string package in packages)
{
    bool managed = package == packages[0];
    string name = managed ? "RayNetLib" : "RayNetLib.Native";
    string path = Path.Join(feed, package);
    using var zip = ZipFile.OpenRead(path);
    using var manifest = Entry(name + ".nuspec").Open();
    var metadata = XDocument.Load(manifest).Descendants().Single(x => x.Name.LocalName == "metadata");
    XElement Field(string key) => metadata.Elements().Single(e => e.Name.LocalName == key);
    var license = Field("license");
    if (Field("id").Value != name || Field("version").Value != (managed ? "1.0.0" : "6.0.0") ||
        (string?)Field("repository").Attribute("url") != repository || Field("projectUrl").Value != repository ||
        (string?)license.Attribute("type") != (managed ? "expression" : "file") ||
        license.Value != (managed ? "MIT" : "LICENSE") || Field("readme").Value != "README.md")
    {
        throw new InvalidDataException($"Wrong identity, repository, license or readme in {name}.");
    }

    Match("README.md", managed ? "docs/NuGet.md" : "native/README.md");
    Match("LICENSE", managed ? "LICENSE" : upstream);
    Match("THIRD-PARTY-NOTICES.txt", notices);
    var dependencies = metadata.Descendants().Where(e => e.Name.LocalName == "dependency").ToArray();
    if (managed)
    {
        Match("raylib/LICENSE", upstream);
        var dependency = dependencies.Single();
        if ((string?)dependency.Attribute("id") != "RayNetLib.Native" || (string?)dependency.Attribute("version") != "6.0.0")
        {
            throw new InvalidDataException("Unexpected native dependency.");
        }
    }
    else if (dependencies.Length != 0)
    {
        throw new InvalidDataException("Unexpected native package dependencies.");
    }

    string[] binaries = managed ? ["lib/net11.0/RayNetLib.dll"] : Targets.All.Select(Targets.Asset).ToArray();
    foreach (string file in binaries)
    {
        if (Entry(file).Length == 0)
        {
            throw new InvalidDataException($"Empty {file}.");
        }
    }

    foreach (var item in zip.Entries)
    {
        string file = item.FullName;
        if (file is "README.md" or "LICENSE" or "THIRD-PARTY-NOTICES.txt" or "[Content_Types].xml" or "_rels/.rels"
            || file == name + ".nuspec" || (managed && file == "raylib/LICENSE") || binaries.Contains(file)
            || (file.StartsWith("package/services/metadata/core-properties/", StringComparison.Ordinal) && file.EndsWith(".psmdcp", StringComparison.Ordinal)))
        {
            continue;
        }

        throw new InvalidDataException($"Unexpected package file {file}.");
    }
    using var input = File.OpenRead(path);
    Console.WriteLine($"{Convert.ToHexString(SHA256.HashData(input))}  {package}");

    ZipArchiveEntry Entry(string file) => zip.Entries.Single(e => e.FullName == file);
    void Match(string file, string source)
    {
        using var stream = Entry(file).Open();
        if (!SHA256.HashData(stream).SequenceEqual(SHA256.HashData(File.ReadAllBytes(source))))
        {
            throw new InvalidDataException($"Incorrect {file} in {name}.");
        }
    }
}
