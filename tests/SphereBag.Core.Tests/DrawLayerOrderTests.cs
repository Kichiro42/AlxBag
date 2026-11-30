using SphereBag.Core;

internal static class DrawLayerOrderTests
{
    public static void RunAll()
    {
        // Commands carry absolute index offsets; moving a layer must preserve
        // those offsets and must not move the trailing command used by new widgets.
        var commands = new[] { ("title", 0), ("close", 12), ("skin", 24), ("frame", 48), ("next", 72) };
        DrawLayerOrder.MoveToFront(commands.AsSpan(), 2, 2);
        var expected = new[] { ("skin", 24), ("frame", 48), ("title", 0), ("close", 12), ("next", 72) };
        if (!commands.SequenceEqual(expected)) throw new Exception("Skin must precede the title without changing vertex/index offsets or the trailing command.");
        DrawLayerOrder.MoveToFront(commands.AsSpan(), 0, 2);
        DrawLayerOrder.MoveToFront(commands.AsSpan(), 2, 0);
        if (!commands.SequenceEqual(expected)) throw new Exception("Empty/already-first layers must leave commands unchanged.");
        try { DrawLayerOrder.MoveToFront(commands.AsSpan(), 4, 2); }
        catch (ArgumentOutOfRangeException) { return; }
        throw new Exception("Out-of-range command layers must be rejected.");
    }
}
