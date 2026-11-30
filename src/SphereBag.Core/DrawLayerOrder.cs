namespace SphereBag.Core;

public static class DrawLayerOrder
{
    /// <summary>Moves a complete command layer ahead of earlier commands, preserving order and the trailing command.</summary>
    public static void MoveToFront<T>(Span<T> commands, int start, int count)
    {
        if (start < 0 || count < 0 || start > commands.Length - count)
            throw new ArgumentOutOfRangeException(nameof(start));
        if (start == 0 || count == 0) return;
        commands[..start].Reverse();
        commands.Slice(start, count).Reverse();
        commands[..(start + count)].Reverse();
    }
}
