using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace RayNetLib;

public static unsafe class Files
{
    // raylib uses narrow CRT filenames on Windows. Use the wide .NET path for non-ASCII names.
    private static bool UseWidePath(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        if (path.Contains('\0'))
        {
            throw new ArgumentException("A path cannot contain NUL.", nameof(path));
        }

        return OperatingSystem.IsWindows() && !Ascii.IsValid(path);
    }

    public static NativeBuffer Load(string path)
    {
        if (UseWidePath(path))
        {
            return new NativeBuffer(File.ReadAllBytes(path));
        }

        int length = 0;
        fixed (byte* name = Utf8.Encode(path))
        {
            byte* data = NativeMethods.LoadFileData(name, &length);
            if (data == null)
            {
                if (File.Exists(path) && new FileInfo(path).Length == 0)
                {
                    return new NativeBuffer(null, 0);
                }

                throw new IOException($"Could not read '{path}'.");
            }
            if (length < 0)
            {
                NativeMethods.UnloadFileData(data);
                throw new InvalidDataException("Negative file length.");
            }
            return new NativeBuffer(data, length);
        }
    }

    public static byte[] ReadAllBytes(string path)
    {
        using var buffer = Load(path);
        return buffer.ToArray();
    }

    public static void WriteAllBytes(string path, ReadOnlySpan<byte> data)
    {
        if (UseWidePath(path))
        {
            File.WriteAllBytes(path, data);
            return;
        }
        byte empty = 0;
        fixed (byte* name = Utf8.Encode(path))
        {
            fixed (byte* buffer = data)
            {
                if (!NativeMethods.SaveFileData(name, data.IsEmpty ? &empty : buffer, data.Length))
                {
                    throw new IOException($"Could not write '{path}'.");
                }
            }
        }
    }

    public static string ReadAllText(string path)
    {
        if (UseWidePath(path))
        {
            return File.ReadAllText(path);
        }

        fixed (byte* name = Utf8.Encode(path))
        {
            var text = NativeMethods.LoadFileText(name);
            if (text == null)
            {
                if (File.Exists(path) && new FileInfo(path).Length == 0)
                {
                    return string.Empty;
                }

                throw new IOException($"Could not read '{path}'.");
            }
            try { return Utf8.Decode(text); }
            finally { NativeMethods.UnloadFileText(text); }
        }
    }

    public static void WriteAllText(string path, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Contains('\0'))
        {
            throw new ArgumentException("Text cannot contain NUL.", nameof(text));
        }

        if (UseWidePath(path))
        {
            File.WriteAllText(path, text);
            return;
        }
        fixed (byte* name = Utf8.Encode(path))
        {
            fixed (byte* value = Utf8.Encode(text))
            {
                if (!NativeMethods.SaveFileText(name, value))
                {
                    throw new IOException($"Could not write '{path}'.");
                }
            }
        }
    }

    public static void ExportAsCode(string path, ReadOnlySpan<byte> data)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        if (data.IsEmpty)
        {
            throw new ArgumentException("Expected at least one byte.", nameof(data));
        }

        if (Encoding.UTF8.GetByteCount(path) >= 256)
        {
            throw new ArgumentOutOfRangeException(nameof(path));
        }

        if (data.Length > (int.MaxValue - 2000) / 6)
        {
            throw new ArgumentOutOfRangeException(nameof(data), "Export exceeds raylib's code generation limits.");
        }

        fixed (byte* name = Utf8.Encode(path))
        {
            fixed (byte* bytes = data)
            {
                if (!NativeMethods.ExportDataAsCode(bytes, data.Length, name))
                {
                    throw new IOException($"Could not export '{path}'.");
                }
            }
        }
    }

    public static void Rename(string path, string newPath) => File.Move(path, newPath);
    public static void Delete(string path) => File.Delete(path);

    public static void Copy(string source, string destination, bool overwrite = false)
    {
        EnsureParent(destination);
        File.Copy(source, destination, overwrite);
    }

    public static void Move(string source, string destination, bool overwrite = false)
    {
        EnsureParent(destination);
        File.Move(source, destination, overwrite);
    }

    private static void EnsureParent(string destination)
    {
        if (Path.GetDirectoryName(destination) is { Length: > 0 } parent)
        {
            Directory.CreateDirectory(parent);
        }
    }

    public static void ReplaceText(string path, string search, string replacement)
    {
        ArgumentException.ThrowIfNullOrEmpty(search);
        ArgumentNullException.ThrowIfNull(replacement);
        string text = ReadAllText(path);
        WriteAllText(path, text.Replace(search, replacement, StringComparison.Ordinal));
    }

    public static int FindText(string path, string search) =>
        ReadAllText(path).IndexOf(search, StringComparison.Ordinal);

    public static bool Exists(string path) => File.Exists(path);
    public static bool DirectoryExists(string path) => Directory.Exists(path);
    public static bool IsFile(string path) => File.Exists(path);
    public static long GetLength(string path) => new FileInfo(path).Length;
    public static DateTime GetLastWriteTimeUtc(string path) => File.GetLastWriteTimeUtc(path);
    public static string GetExtension(string path) => Path.GetExtension(path);
    public static string GetName(string path) => Path.GetFileName(path);
    public static string GetNameWithoutExtension(string path) => Path.GetFileNameWithoutExtension(path);
    public static string? GetDirectory(string path) => Path.GetDirectoryName(path);
    public static string? GetParent(string path) => Directory.GetParent(path)?.FullName;
    public static string WorkingDirectory
    {
        get => Directory.GetCurrentDirectory();
        set => Directory.SetCurrentDirectory(value);
    }
    public static string ApplicationDirectory => AppContext.BaseDirectory;
    public static void CreateDirectory(string path) => Directory.CreateDirectory(path);

    public static bool IsNameValid(string name) =>
        !string.IsNullOrEmpty(name) && name is not ("." or "..") && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;

    public static bool HasExtension(ReadOnlySpan<char> path, ReadOnlySpan<char> extensions)
    {
        var extension = Path.GetExtension(path);
        if (extension.IsEmpty)
        {
            return false;
        }

        foreach (var range in extensions.Split(';'))
        {
            if (extension.Equals(extensions[range], StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public static string[] List(string directory, string filter = "*.*", bool recursive = false) =>
        Enumerate(directory, filter, recursive).ToArray();

    public static int Count(string directory, string filter = "*.*", bool recursive = false) =>
        Enumerate(directory, filter, recursive).Count();

    private static IEnumerable<string> Enumerate(string directory, string filter, bool recursive)
    {
        ArgumentException.ThrowIfNullOrEmpty(filter);
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = recursive,
            AttributesToSkip = FileAttributes.ReparsePoint,
            IgnoreInaccessible = false
        };
        foreach (var entry in new DirectoryInfo(directory).EnumerateFileSystemInfos("*", options))
        {
            if (filter == "*.*" || (entry is DirectoryInfo
                ? filter == "DIRS*"
                : filter == "FILES*" || HasExtension(entry.Name, filter)))
            {
                yield return entry.FullName;
            }
        }
    }
}

public sealed partial class Window
{
    public bool HasDroppedFiles
    {
        get { EnsureOpen(); return NativeMethods.IsFileDropped(); }
    }

    public unsafe string[] TakeDroppedFiles()
    {
        EnsureOpen();
        var files = NativeMethods.LoadDroppedFiles();
        try
        {
            string[] paths = new string[files.count];
            for (int i = 0; i < paths.Length; i++)
            {
                paths[i] = Utf8.Decode(files.paths[i]);
            }

            return paths;
        }
        finally { NativeMethods.UnloadDroppedFiles(files); }
    }
}
