using System.Numerics;

namespace AlxBag.Core;

public static class RectangleClipping
{
    /// <summary>Subtracts a hole from a clip rectangle without overlapping pieces.</summary>
    public static void Subtract(Vector4 rect, Vector4 hole, List<Vector4> result)
    {
        if (rect.Z <= rect.X || rect.W <= rect.Y) return;
        var left = Math.Max(rect.X, hole.X);
        var top = Math.Max(rect.Y, hole.Y);
        var right = Math.Min(rect.Z, hole.Z);
        var bottom = Math.Min(rect.W, hole.W);
        if (left >= right || top >= bottom) { result.Add(rect); return; }
        if (rect.Y < top) result.Add(new(rect.X, rect.Y, rect.Z, top));
        if (bottom < rect.W) result.Add(new(rect.X, bottom, rect.Z, rect.W));
        if (rect.X < left) result.Add(new(rect.X, top, left, bottom));
        if (right < rect.Z) result.Add(new(right, top, rect.Z, bottom));
    }
}
