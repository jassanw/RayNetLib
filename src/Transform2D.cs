using System.Numerics;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;

namespace RayNetLib;

public static class Transform2D
{
    public static void Points(ReadOnlySpan<Vector2> source, Matrix3x2 matrix, Span<Vector2> destination) =>
        Transform(source, matrix, destination, translate: true);

    public static void Directions(ReadOnlySpan<Vector2> source, Matrix3x2 matrix, Span<Vector2> destination) =>
        Transform(source, matrix, destination, translate: false);

    internal static void ValidateDestination(ReadOnlySpan<Vector2> source, Span<Vector2> destination)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(destination.Length, source.Length, nameof(destination));
        destination = destination[..source.Length];
        if (source.Overlaps(destination, out int offset) && offset != 0)
        {
            throw new ArgumentException("Overlapping spans must start at the same element.", nameof(destination));
        }
    }

    private static void Transform(ReadOnlySpan<Vector2> source, Matrix3x2 matrix, Span<Vector2> destination, bool translate)
    {
        ValidateDestination(source, destination);
        destination = destination[..source.Length];
        int i = 0;
        if (Vector128.IsHardwareAccelerated && source.Length >= 2)
        {
            var x = Vector128.Create(matrix.M11, matrix.M12, matrix.M11, matrix.M12);
            var y = Vector128.Create(matrix.M21, matrix.M22, matrix.M21, matrix.M22);
            var translation = Vector128.Create(matrix.M31, matrix.M32, matrix.M31, matrix.M32);
            var pairs = MemoryMarshal.Cast<Vector2, Vector128<float>>(source);
            var output = MemoryMarshal.Cast<Vector2, Vector128<float>>(destination);
            for (int j = 0; j < pairs.Length; j++)
            {
                var pair = pairs[j];
                var xx = Vector128.Shuffle(pair, Vector128.Create(0, 0, 2, 2));
                var yy = Vector128.Shuffle(pair, Vector128.Create(1, 1, 3, 3));
                var result = Vector128.MultiplyAddEstimate(y, yy, x * xx);
                output[j] = translate ? result + translation : result;
            }
            i = pairs.Length * 2;
        }
        for (; i < source.Length; i++)
        {
            destination[i] = translate ? Vector2.Transform(source[i], matrix) : Vector2.TransformNormal(source[i], matrix);
        }
    }
}
