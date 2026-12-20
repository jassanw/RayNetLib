using System.Numerics;

namespace RayNetLib;

public static class Spline
{
    public static Vector2 Linear(Vector2 startPos, Vector2 endPos, float t) =>
        NativeMethods.GetSplinePointLinear(startPos, endPos, t);

    public static Vector2 Basis(Vector2 p1, Vector2 p2, Vector2 p3, Vector2 p4, float t) =>
        NativeMethods.GetSplinePointBasis(p1, p2, p3, p4, t);

    public static Vector2 CatmullRom(Vector2 p1, Vector2 p2, Vector2 p3, Vector2 p4, float t) =>
        NativeMethods.GetSplinePointCatmullRom(p1, p2, p3, p4, t);

    public static Vector2 BezierQuadratic(Vector2 p1, Vector2 c2, Vector2 p3, float t) =>
        NativeMethods.GetSplinePointBezierQuad(p1, c2, p3, t);

    public static Vector2 BezierCubic(Vector2 p1, Vector2 c2, Vector2 c3, Vector2 p4, float t) =>
        NativeMethods.GetSplinePointBezierCubic(p1, c2, c3, p4, t);
}

public readonly ref partial struct Frame
{
    public void DrawPixel(int posX, int posY, Color color)
    {
        EnsureActive();
        NativeMethods.DrawPixel(posX, posY, color);
    }

    public void DrawPixel(Vector2 position, Color color)
    {
        EnsureActive();
        NativeMethods.DrawPixelV(position, color);
    }

    public void DrawLine(int startPosX, int startPosY, int endPosX, int endPosY, Color color)
    {
        EnsureActive();
        NativeMethods.DrawLine(startPosX, startPosY, endPosX, endPosY, color);
    }

    public void DrawLine(Vector2 start, Vector2 end, Color color)
    {
        EnsureActive();
        NativeMethods.DrawLineV(start, end, color);
    }

    public void DrawLine(Vector2 start, Vector2 end, float thickness, Color color)
    {
        EnsureActive();
        NativeMethods.DrawLineEx(start, end, thickness, color);
    }

    public void DrawLineBezier(Vector2 start, Vector2 end, float thickness, Color color)
    {
        EnsureActive();
        NativeMethods.DrawLineBezier(start, end, thickness, color);
    }

    public void DrawLineDashed(Vector2 start, Vector2 end, int dashSize, int spaceSize, Color color)
    {
        EnsureActive();
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(dashSize);
        ArgumentOutOfRangeException.ThrowIfNegative(spaceSize);
        if ((long)dashSize + spaceSize > int.MaxValue)
        {
            throw new ArgumentOutOfRangeException(nameof(spaceSize));
        }
        // Raylib advances the dash and space with separate float additions. Both can round to zero progress.
        float length = Vector2.Distance(start, end);
        if (!float.IsFinite(length) || float.BitIncrement(length) - length >= 2f * Math.Max(dashSize, spaceSize))
        {
            throw new ArgumentOutOfRangeException(nameof(end), "Line too long for the dash spacing.");
        }

        NativeMethods.DrawLineDashed(start, end, dashSize, spaceSize, color);
    }

    public void DrawCircle(int centerX, int centerY, float radius, Color color)
    {
        EnsureActive();
        NativeMethods.DrawCircle(centerX, centerY, radius, color);
    }

    public void DrawCircleGradient(Vector2 center, float radius, Color inner, Color outer)
    {
        EnsureActive();
        NativeMethods.DrawCircleGradient(center, radius, inner, outer);
    }

    public void DrawCircleSector(Vector2 center, float radius, float startAngle,
        float endAngle, int segments, Color color)
    {
        EnsureActive();
        NativeMethods.DrawCircleSector(center, radius, startAngle, endAngle, segments, color);
    }

    public void DrawCircleSectorLines(Vector2 center, float radius, float startAngle,
        float endAngle, int segments, Color color)
    {
        EnsureActive();
        NativeMethods.DrawCircleSectorLines(center, radius, startAngle, endAngle, segments, color);
    }

    public void DrawCircleLines(int centerX, int centerY, float radius, Color color)
    {
        EnsureActive();
        NativeMethods.DrawCircleLines(centerX, centerY, radius, color);
    }

    public void DrawCircleLines(Vector2 center, float radius, Color color)
    {
        EnsureActive();
        NativeMethods.DrawCircleLinesV(center, radius, color);
    }

    public void DrawEllipse(int centerX, int centerY, float radiusX, float radiusY, Color color)
    {
        EnsureActive();
        NativeMethods.DrawEllipse(centerX, centerY, radiusX, radiusY, color);
    }

    public void DrawEllipse(Vector2 center, float radiusX, float radiusY, Color color)
    {
        EnsureActive();
        NativeMethods.DrawEllipseV(center, radiusX, radiusY, color);
    }

    public void DrawEllipseLines(int centerX, int centerY, float radiusX, float radiusY, Color color)
    {
        EnsureActive();
        NativeMethods.DrawEllipseLines(centerX, centerY, radiusX, radiusY, color);
    }

    public void DrawEllipseLines(Vector2 center, float radiusX, float radiusY, Color color)
    {
        EnsureActive();
        NativeMethods.DrawEllipseLinesV(center, radiusX, radiusY, color);
    }

    public void DrawRing(Vector2 center, float innerRadius, float outerRadius,
        float startAngle, float endAngle, int segments, Color color)
    {
        EnsureActive();
        NativeMethods.DrawRing(center, innerRadius, outerRadius, startAngle, endAngle, segments, color);
    }

    public void DrawRingLines(Vector2 center, float innerRadius, float outerRadius,
        float startAngle, float endAngle, int segments, Color color)
    {
        EnsureActive();
        NativeMethods.DrawRingLines(center, innerRadius, outerRadius, startAngle, endAngle, segments, color);
    }

    public void DrawRectangle(int posX, int posY, int width, int height, Color color)
    {
        EnsureActive();
        NativeMethods.DrawRectangle(posX, posY, width, height, color);
    }

    public void DrawRectangle(Vector2 position, Vector2 size, Color color)
    {
        EnsureActive();
        NativeMethods.DrawRectangleV(position, size, color);
    }

    public void DrawRectangle(Rect rectangle, Color color)
    {
        EnsureActive();
        NativeMethods.DrawRectangleRec(rectangle.Native, color);
    }

    public void DrawRectangle(Rect rectangle, Vector2 origin, float rotation, Color color)
    {
        EnsureActive();
        NativeMethods.DrawRectanglePro(rectangle.Native, origin, rotation, color);
    }

    public void DrawVerticalGradient(int posX, int posY, int width, int height, Color top, Color bottom)
    {
        EnsureActive();
        NativeMethods.DrawRectangleGradientV(posX, posY, width, height, top, bottom);
    }

    public void DrawHorizontalGradient(int posX, int posY, int width, int height, Color left, Color right)
    {
        EnsureActive();
        NativeMethods.DrawRectangleGradientH(posX, posY, width, height, left, right);
    }

    public void DrawGradient(Rect rectangle, Color topLeft, Color bottomLeft, Color bottomRight, Color topRight)
    {
        EnsureActive();
        NativeMethods.DrawRectangleGradientEx(rectangle.Native, topLeft, bottomLeft, bottomRight, topRight);
    }

    public void DrawRectangleLines(int posX, int posY, int width, int height, Color color)
    {
        EnsureActive();
        NativeMethods.DrawRectangleLines(posX, posY, width, height, color);
    }

    public void DrawRectangleLines(Rect rectangle, float thickness, Color color)
    {
        EnsureActive();
        NativeMethods.DrawRectangleLinesEx(rectangle.Native, thickness, color);
    }

    public void DrawRoundedRectangle(Rect rectangle, float roundness, int segments, Color color)
    {
        EnsureActive();
        NativeMethods.DrawRectangleRounded(rectangle.Native, roundness, segments, color);
    }

    public void DrawRoundedRectangleLines(Rect rectangle, float roundness, int segments, Color color)
    {
        EnsureActive();
        NativeMethods.DrawRectangleRoundedLines(rectangle.Native, roundness, segments, color);
    }

    public void DrawRoundedRectangleLines(Rect rectangle, float roundness, int segments, float thickness, Color color)
    {
        EnsureActive();
        NativeMethods.DrawRectangleRoundedLinesEx(rectangle.Native, roundness, segments, thickness, color);
    }

    public void DrawTriangle(Vector2 v1, Vector2 v2, Vector2 v3, Color color)
    {
        EnsureActive();
        NativeMethods.DrawTriangle(v1, v2, v3, color);
    }

    public void DrawTriangleLines(Vector2 v1, Vector2 v2, Vector2 v3, Color color)
    {
        EnsureActive();
        NativeMethods.DrawTriangleLines(v1, v2, v3, color);
    }

    public unsafe void DrawTriangleFan(ReadOnlySpan<Vector2> points, Color color)
    {
        EnsureActive();
        if (points.Length < 3)
        {
            return;
        }

        fixed (Vector2* buffer = points)
        {
            NativeMethods.DrawTriangleFan(buffer, points.Length, color);
        }
    }

    public unsafe void DrawTriangleStrip(ReadOnlySpan<Vector2> points, Color color)
    {
        EnsureActive();
        if (points.Length < 3)
        {
            return;
        }

        fixed (Vector2* buffer = points)
        {
            NativeMethods.DrawTriangleStrip(buffer, points.Length, color);
        }
    }

    public void DrawPolygon(Vector2 center, int sides, float radius, float rotation, Color color)
    {
        EnsureActive();
        NativeMethods.DrawPoly(center, sides, radius, rotation, color);
    }

    public void DrawPolygonLines(Vector2 center, int sides, float radius, float rotation, Color color)
    {
        EnsureActive();
        NativeMethods.DrawPolyLines(center, sides, radius, rotation, color);
    }

    public void DrawPolygonLines(Vector2 center, int sides, float radius, float rotation, float thickness, Color color)
    {
        EnsureActive();
        NativeMethods.DrawPolyLinesEx(center, sides, radius, rotation, thickness, color);
    }

    public unsafe void DrawSplineLinear(ReadOnlySpan<Vector2> points, float thickness, Color color)
    {
        EnsureActive();
        if (points.Length < 2)
        {
            return;
        }

        fixed (Vector2* buffer = points)
        {
            NativeMethods.DrawSplineLinear(buffer, points.Length, thickness, color);
        }
    }

    public unsafe void DrawSplineBasis(ReadOnlySpan<Vector2> points, float thickness, Color color)
    {
        EnsureActive();
        if (points.Length < 4)
        {
            return;
        }

        fixed (Vector2* buffer = points)
        {
            NativeMethods.DrawSplineBasis(buffer, points.Length, thickness, color);
        }
    }

    public unsafe void DrawSplineCatmullRom(ReadOnlySpan<Vector2> points, float thickness, Color color)
    {
        EnsureActive();
        if (points.Length < 4)
        {
            return;
        }

        fixed (Vector2* buffer = points)
        {
            NativeMethods.DrawSplineCatmullRom(buffer, points.Length, thickness, color);
        }
    }

    public unsafe void DrawSplineBezierQuadratic(ReadOnlySpan<Vector2> points, float thickness, Color color)
    {
        EnsureActive();
        if (points.Length < 3)
        {
            return;
        }

        if ((points.Length - 1) % 2 != 0)
        {
            throw new ArgumentException("Incomplete Bezier segment.", nameof(points));
        }

        fixed (Vector2* buffer = points)
        {
            NativeMethods.DrawSplineBezierQuadratic(buffer, points.Length, thickness, color);
        }
    }

    public unsafe void DrawSplineBezierCubic(ReadOnlySpan<Vector2> points, float thickness, Color color)
    {
        EnsureActive();
        if (points.Length < 4)
        {
            return;
        }

        if ((points.Length - 1) % 3 != 0)
        {
            throw new ArgumentException("Incomplete Bezier segment.", nameof(points));
        }

        fixed (Vector2* buffer = points)
        {
            NativeMethods.DrawSplineBezierCubic(buffer, points.Length, thickness, color);
        }
    }

    public void DrawSegmentLinear(Vector2 p1, Vector2 p2, float thickness, Color color)
    {
        EnsureActive();
        NativeMethods.DrawSplineSegmentLinear(p1, p2, thickness, color);
    }

    public void DrawSegmentBasis(Vector2 p1, Vector2 p2, Vector2 p3, Vector2 p4, float thickness, Color color)
    {
        EnsureActive();
        NativeMethods.DrawSplineSegmentBasis(p1, p2, p3, p4, thickness, color);
    }

    public void DrawSegmentCatmullRom(Vector2 p1, Vector2 p2, Vector2 p3, Vector2 p4, float thickness, Color color)
    {
        EnsureActive();
        NativeMethods.DrawSplineSegmentCatmullRom(p1, p2, p3, p4, thickness, color);
    }

    public void DrawSegmentBezierQuadratic(Vector2 p1, Vector2 c2, Vector2 p3, float thickness, Color color)
    {
        EnsureActive();
        NativeMethods.DrawSplineSegmentBezierQuadratic(p1, c2, p3, thickness, color);
    }

    public void DrawSegmentBezierCubic(Vector2 p1, Vector2 c2, Vector2 c3, Vector2 p4, float thickness, Color color)
    {
        EnsureActive();
        NativeMethods.DrawSplineSegmentBezierCubic(p1, c2, c3, p4, thickness, color);
    }
}
