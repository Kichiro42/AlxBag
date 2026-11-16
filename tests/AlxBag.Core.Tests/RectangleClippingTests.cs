using System.Numerics;
using AlxBag.Core;

internal static class RectangleClippingTests
{
    public static void RunAll()
    {
        var original = new Vector4(10, 10, 110, 110);
        Verify(original, []);
        Verify(original, [new(40, 30, 90, 75)]);
        Verify(original, [new(-20, 30, 40, 150)]);
        Verify(original, [new(-20, -20, 150, 150)]);
        Verify(original, [new(110, 0, 150, 150)]);
        Verify(original, [new(40, 30, 90, 75), new(60, 20, 100, 95)]);
        Verify(original, [new(40, 30, 90, 75), new(50, 40, 60, 50)]);
        Verify(new(-40, -20, 20, 50), [new(-30, -10, 10, 10)]);
    }

    private static void Verify(Vector4 original, Vector4[] holes)
    {
        var pieces = new List<Vector4> { original };
        foreach (var hole in holes)
        {
            var next = new List<Vector4>();
            foreach (var piece in pieces) RectangleClipping.Subtract(piece, hole, next);
            pieces = next;
        }
        foreach (var piece in pieces)
            if (piece.X < original.X || piece.Y < original.Y || piece.Z > original.Z || piece.W > original.W ||
                piece.X >= piece.Z || piece.Y >= piece.W)
                throw new InvalidOperationException("A menu clip escaped the window or produced an empty rectangle.");

        // Every original pixel must be drawn once, except pixels covered by native
        // UI. Drawing a pixel twice darkens translucent backgrounds and is a bug.
        for (var x = -50; x < 160; x++)
        for (var y = -50; y < 160; y++)
        {
            var point = new Vector2(x + 0.5f, y + 0.5f);
            var expected = Contains(original, point) && !holes.Any(h => Contains(h, point)) ? 1 : 0;
            if (pieces.Count(p => Contains(p, point)) != expected)
                throw new InvalidOperationException("Clipping duplicated a pixel or hid an unrelated part of the inventory.");
        }
    }

    private static bool Contains(Vector4 rect, Vector2 point) =>
        point.X >= rect.X && point.Y >= rect.Y && point.X < rect.Z && point.Y < rect.W;
}
