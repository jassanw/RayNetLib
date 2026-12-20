using System.Buffers.Binary;
using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;

internal static class Official
{
    private const string Cache = "artifacts/official-cache";
    private const string Release = "https://github.com/raysan5/raylib/releases/download/6.0";

    private sealed record Archive(string Platform, string Library, string Digest, params string[] Rids);

    private static readonly Archive[] Archives =
    [
        new("win32_msvc16", "raylib.dll", "0AD13447D0A00AA5D442196F345531B9DF56CE333BFBC6D0AC22924B7D7C7CF0", "win-x86"),
        new("win64_msvc16", "raylib.dll", "C93C7DC74576E00E3EE57FA2BD5FD109FBFC5ACA87E12046DD7EC2C2268B3F78", "win-x64"),
        new("winarm64_msvc16", "raylib.dll", "ECD21693C5FD760CE1EFC52745882E98FA61E0D3ECAC36EC2271C60E245849B1", "win-arm64"),
        new("linux_amd64", "libraylib.so.6.0.0", "B64BA618A19E7DA9E9C0E09BB398ECFD477A77D2D7231901BAFC8739D27C08D2", "linux-x64"),
        new("linux_arm64", "libraylib.so.6.0.0", "D39CA0B36FE865B41B058A5646576E6B98B4875352502B41ED303F2C38A39EC9", "linux-arm64"),
        new("macos", "libraylib.6.0.0.dylib", "6AE5947FBD36AEE4C280E3A2B3E1893316C433E292BDA6E94E0F2B037498AD70", "osx-x64", "osx-arm64")
    ];

    public static async Task StageAsync(string stage)
    {
        Directory.CreateDirectory(Cache);
        using var client = new HttpClient { MaxResponseContentBufferSize = 16 * 1024 * 1024 };
        var header = File.ReadAllText("eng/raylib/6.0/raylib.h").ReplaceLineEndings("\n");
        foreach (var archive in Archives)
        {
            string prefix = $"raylib-6.0_{archive.Platform}";
            bool zip = archive.Library.EndsWith(".dll", StringComparison.Ordinal);
            string name = prefix + (zip ? ".zip" : ".tar.gz");
            string path = Path.Join(Cache, name);
            bool cached = File.Exists(path);
            var bytes = cached ? File.ReadAllBytes(path) : await client.GetByteArrayAsync($"{Release}/{name}");
            if (Convert.ToHexString(SHA256.HashData(bytes)) != archive.Digest)
            {
                throw new InvalidDataException($"Unexpected SHA-256 for {path}. Expected {archive.Digest}.");
            }

            if (!cached)
            {
                var temporary = Path.Join(stage, name);
                File.WriteAllBytes(temporary, bytes);
                File.Move(temporary, path, overwrite: true);
            }

            var library = ReadLibrary(bytes, zip, prefix, archive.Library, header);
            foreach (var rid in archive.Rids)
            {
                string destination = Path.Join(stage, Targets.Asset(rid));
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                File.WriteAllBytes(destination, archive.Platform == "macos" ? MacSlice(library, rid) : library);
            }
        }
    }

    private static byte[] ReadLibrary(byte[] bytes, bool zip, string prefix, string library, string header)
    {
        string member = $"{prefix}/lib/{library}";
        string include = $"{prefix}/include/raylib.h";
        using var input = new MemoryStream(bytes);
        using var output = new MemoryStream();
        string? found = null;
        if (zip)
        {
            using var archive = new ZipArchive(input);
            foreach (var entry in archive.Entries)
            {
                if (entry.FullName != member && entry.FullName != include)
                {
                    continue;
                }

                if ((entry.ExternalAttributes >> 16 & 0xf000) is not (0 or 0x8000))
                {
                    continue;
                }

                using var stream = entry.Open();
                Read(entry.FullName, stream);
            }
        }
        else
        {
            using var gzip = new GZipStream(input, CompressionMode.Decompress);
            using var tar = new TarReader(gzip);
            while (tar.GetNextEntry() is { } entry)
            {
                if (entry.EntryType == TarEntryType.RegularFile && entry.DataStream != null)
                {
                    Read(entry.Name, entry.DataStream);
                }
            }
        }
        if (found != header)
        {
            throw new InvalidDataException($"{include} differs from the binding generator input.");
        }

        if (output.Length == 0)
        {
            throw new InvalidDataException($"Missing {member}.");
        }

        return output.ToArray();

        void Read(string name, Stream data)
        {
            if (name == member)
            {
                data.CopyTo(output);
            }

            if (name == include)
            {
                using var reader = new StreamReader(data, leaveOpen: true);
                found = reader.ReadToEnd().ReplaceLineEndings("\n");
            }
        }
    }

    private static ReadOnlySpan<byte> MacSlice(ReadOnlySpan<byte> library, string rid)
    {
        if (BinaryPrimitives.ReadUInt32BigEndian(library) != 0xcafebabe)
        {
            throw new InvalidDataException("Expected a universal Mach-O library.");
        }

        int count = BinaryPrimitives.ReadInt32BigEndian(library[4..]);
        for (int i = 0; i < count; i++)
        {
            var entry = library.Slice(8 + 20 * i, 20);
            if (BinaryPrimitives.ReadInt32BigEndian(entry) != Targets.MacCpu(rid))
            {
                continue;
            }

            int offset = BinaryPrimitives.ReadInt32BigEndian(entry[8..]);
            int length = BinaryPrimitives.ReadInt32BigEndian(entry[12..]);
            return library.Slice(offset, length);
        }
        throw new InvalidDataException($"Missing {rid} in universal library.");
    }
}
