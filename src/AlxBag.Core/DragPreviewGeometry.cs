using System.Numerics;

namespace AlxBag.Core;

public static class DragPreviewGeometry
{
    /// <summary>All positions are desktop pixels; never add a viewport origin again.</summary>
    public static bool TryGetBounds(Vector2 mouse, Vector2 grabOffset, Vector2 size, out Vector4 bounds)
    {
        bounds = default;
        if (!float.IsFinite(mouse.X) || !float.IsFinite(mouse.Y) ||
            !float.IsFinite(grabOffset.X) || !float.IsFinite(grabOffset.Y) ||
            !float.IsFinite(size.X) || !float.IsFinite(size.Y) || size.X <= 0 || size.Y <= 0)
            return false;
        const float margin = 6;
        // Visual alignment calibrated against the game's drag preview. This moves
        // only the clipping hole; the native item/cursor placement is untouched.
        var origin = mouse - grabOffset + new Vector2(6, 6);
        bounds = new(origin.X - margin, origin.Y - margin, origin.X + size.X + margin, origin.Y + size.Y + margin);
        return true;
    }
}
