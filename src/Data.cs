using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;

namespace RayNetLib;

public static class Data
{
    public static byte[] Compress(ReadOnlySpan<byte> data)
    {
        using var output = new MemoryStream();
        using (var compressor = new DeflateStream(output, CompressionLevel.Optimal, leaveOpen: true))
        {
            compressor.Write(data);
        }

        return output.ToArray();
    }

    public static unsafe byte[] Decompress(ReadOnlySpan<byte> compressed, int maxBytes = 64 * 1024 * 1024)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxBytes);
        if (compressed.IsEmpty)
        {
            throw new InvalidDataException("Expected a DEFLATE stream.");
        }

        fixed (byte* p = compressed)
        {
            using var input = new UnmanagedMemoryStream(p, compressed.Length);
            using var decoder = new DeflateStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream();
            Span<byte> chunk = stackalloc byte[4096];
            int count;
            while ((count = decoder.Read(chunk)) != 0)
            {
                if (count > maxBytes - output.Length)
                {
                    throw new InvalidDataException("The decompressed data exceeds the configured limit.");
                }

                output.Write(chunk[..count]);
            }
            return output.ToArray();
        }
    }

    public static string ToBase64(ReadOnlySpan<byte> data) => Convert.ToBase64String(data);
    public static byte[] FromBase64(string text) => Convert.FromBase64String(text);

    public static unsafe uint Crc32(ReadOnlySpan<byte> data)
    {
        fixed (byte* bytes = data)
        {
            return NativeMethods.ComputeCRC32(bytes, data.Length);
        }
    }

    public static int Md5(ReadOnlySpan<byte> data, Span<byte> digest) => MD5.HashData(data, digest);
    public static int Sha1(ReadOnlySpan<byte> data, Span<byte> digest) => SHA1.HashData(data, digest);
    public static int Sha256(ReadOnlySpan<byte> data, Span<byte> digest) => SHA256.HashData(data, digest);
}

/// <summary>The process-wide raylib random generator. Both bounds are inclusive.</summary>
public static class RayRandom
{
    public static void SetSeed(uint seed) => NativeMethods.SetRandomSeed(seed);

    public static int Next(int min, int max)
    {
        Validate(min, max);
        return min == max ? min : NativeMethods.GetRandomValue(min, max);
    }

    public static unsafe void FillDistinct(Span<int> destination, int min, int max)
    {
        Validate(min, max);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(destination.Length, max - min + 1);
        if (destination.IsEmpty)
        {
            return;
        }

        if (min == max)
        {
            destination[0] = min;
            return;
        }

        _ = checked(destination.Length * sizeof(int));
        var values = NativeMethods.LoadRandomSequence((uint)destination.Length, min, max);
        if (values == null)
        {
            throw new InvalidOperationException("Could not create the sequence.");
        }

        try { new ReadOnlySpan<int>(values, destination.Length).CopyTo(destination); }
        finally { NativeMethods.UnloadRandomSequence(values); }
    }

    private static void Validate(int min, int max)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(max, min);
        if ((long)max - min >= int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(max), "The range exceeds raylib's signed integer limit.");
        }
    }
}
