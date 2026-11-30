namespace SphereBag.Core;

/// <summary>Tracks session-only acquisition marks, with per-source acknowledgments.</summary>
public sealed class RecentInventoryItems
{
    private readonly HashSet<ItemKey> marked = [];
    private readonly HashSet<(ItemKey Item, InventorySource Source)> clearedSources = [];
    private Dictionary<ItemKey, ulong> previousTotals = [];
    private Dictionary<(ItemKey Item, InventorySource Source), ulong> previousSourceTotals = [];
    private HashSet<InventorySource>? previousSources;

    public void Observe(IReadOnlyList<InventoryEntry> entries, HashSet<InventorySource> availableSources)
    {
        var totals = new Dictionary<ItemKey, ulong>();
        var sourceTotals = new Dictionary<(ItemKey Item, InventorySource Source), ulong>();
        foreach (var entry in entries)
        {
            var key = ItemKey.From(entry);
            var scopedKey = (key, entry.Source);
            totals[key] = totals.GetValueOrDefault(key) + entry.Quantity;
            sourceTotals[scopedKey] = sourceTotals.GetValueOrDefault(scopedKey) + entry.Quantity;
        }

        // Use the aggregate increase to distinguish an acquisition from a transfer.
        // Changing the set of loaded sources establishes a fresh baseline.
        if (previousSources?.SetEquals(availableSources) == true)
        {
            foreach (var (key, quantity) in totals)
                if (quantity > previousTotals.GetValueOrDefault(key))
                    marked.Add(key);

            // Acknowledgments survive moving a stack away and back. A genuine gain
            // in this source can surface the item again without rearming other bags.
            clearedSources.RemoveWhere(key =>
                totals.GetValueOrDefault(key.Item) > previousTotals.GetValueOrDefault(key.Item) &&
                sourceTotals.GetValueOrDefault(key) > previousSourceTotals.GetValueOrDefault(key));
        }

        marked.IntersectWith(totals.Keys);
        clearedSources.RemoveWhere(key => !marked.Contains(key.Item));
        previousTotals = totals;
        previousSourceTotals = sourceTotals;
        previousSources = availableSources;
    }

    public bool IsMarked(InventoryEntry entry)
    {
        var key = ItemKey.From(entry);
        return marked.Contains(key) && !clearedSources.Contains((key, entry.Source));
    }

    public void Clear(InventoryEntry entry)
    {
        var key = ItemKey.From(entry);
        if (marked.Contains(key))
            clearedSources.Add((key, entry.Source));
    }

    public void ClearBag(InventorySource bag)
    {
        foreach (var key in previousSourceTotals.Keys)
            if (IsInBag(key.Source, bag) && marked.Contains(key.Item))
                clearedSources.Add(key);
    }

    public static bool IsInBag(InventorySource source, InventorySource bag) =>
        source == bag || bag == InventorySource.Saddlebag && source == InventorySource.PremiumSaddlebag;

    public void ForgetBaseline() => previousSources = null;

    public void Reset()
    {
        marked.Clear();
        clearedSources.Clear();
        ForgetBaseline();
        previousTotals.Clear();
        previousSourceTotals.Clear();
    }

    private readonly record struct ItemKey(uint ItemId, bool IsHq, bool IsCollectable)
    {
        public static ItemKey From(InventoryEntry entry) => new(entry.ItemId, entry.IsHq, entry.IsCollectable);
    }
}
