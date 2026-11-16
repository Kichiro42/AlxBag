using System.Numerics;
using AlxBag.Core;

internal static class DragPreviewGeometryTests
{
    public static void RunAll()
    {
        var grab = new Vector2(48, 48);
        var size = new Vector2(52, 52);
        Check(DragPreviewGeometry.TryGetBounds(new(3048, 319), grab, size, out var first) &&
              first == new Vector4(3000, 271, 3064, 335), "The mask must include the visual alignment correction without changing its size.");
        Check(DragPreviewGeometry.TryGetBounds(new(1148, 719), grab, size, out var moved) &&
              moved == first + new Vector4(-1900, 400, -1900, 400), "Moving across the inventory must move every mask edge with the cursor.");
        Check(DragPreviewGeometry.TryGetBounds(new(-1000, -200), grab, size, out var negative) &&
              negative == new Vector4(-1048, -248, -984, -184), "Desktop coordinates on a left or upper monitor must not get a second viewport offset.");
        Check(DragPreviewGeometry.TryGetBounds(new(100, 100), new(100, 100), new(104, 104), out var scaled) &&
              scaled == new Vector4(0, 0, 116, 116), "The mask must follow the scaled native icon size.");
        Check(!DragPreviewGeometry.TryGetBounds(new(float.NaN, 0), grab, size, out _) &&
              !DragPreviewGeometry.TryGetBounds(Vector2.Zero, grab, Vector2.Zero, out _), "Invalid cursor or icon data must not punch an arbitrary hole.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
