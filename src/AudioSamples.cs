using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace RayNetLib;

public static class AudioSamples
{
    public static void ApplyGain(Span<float> samples, float gain)
    {
        if (!float.IsFinite(gain))
        {
            throw new ArgumentOutOfRangeException(nameof(gain));
        }

        int i = 0;
        if (Vector.IsHardwareAccelerated)
        {
            var blocks = MemoryMarshal.Cast<float, Vector<float>>(samples);
            foreach (ref var block in blocks)
            {
                block *= gain;
            }

            i = blocks.Length * Vector<float>.Count;
        }
        for (; i < samples.Length; i++)
        {
            samples[i] *= gain;
        }
    }

    public static void ConvertPcm16(ReadOnlySpan<short> samples, Span<float> destination)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(destination.Length, samples.Length, nameof(destination));
        destination = destination[..samples.Length];
        if (MemoryMarshal.AsBytes(samples).Overlaps(MemoryMarshal.AsBytes(destination)))
        {
            throw new ArgumentException("The sample buffers overlap.", nameof(destination));
        }

        const float scale = 1f / 32768;
        int i = 0;
        if (Vector128.IsHardwareAccelerated)
        {
            var input = MemoryMarshal.Cast<short, Vector128<short>>(samples);
            var output = MemoryMarshal.Cast<float, Vector128<float>>(destination);
            for (int j = 0; j < input.Length; j++)
            {
                var (lo, hi) = Vector128.Widen(input[j]);
                output[2 * j] = Vector128.ConvertToSingle(lo) * scale;
                output[2 * j + 1] = Vector128.ConvertToSingle(hi) * scale;
            }
            i = input.Length * Vector128<short>.Count;
        }
        for (; i < samples.Length; i++)
        {
            destination[i] = samples[i] * scale;
        }
    }
}
