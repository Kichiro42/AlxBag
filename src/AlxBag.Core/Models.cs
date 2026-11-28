namespace AlxBag.Core;

public enum InventorySource { Bags, Armory, Equipped, Saddlebag, PremiumSaddlebag, Retainer }
public enum SortMode { Name, Quantity, ItemLevel, Rarity, Quality, Source, Newest }
public enum ViewMode { Grid, List, ListMini, GridFreeSlots }

/// <summary>An owned, managed copy of one game inventory slot.</summary>
public sealed record InventoryEntry
{
    public uint ItemId { get; init; }
    public string Name { get; init; } = string.Empty;
    public uint IconId { get; init; }
    public uint Quantity { get; init; }
    public int Container { get; init; }
    public int Slot { get; init; }
    public InventorySource Source { get; init; }
    public uint ItemLevel { get; init; }
    public byte EquipLevel { get; init; }
    public byte Rarity { get; init; }
    public uint UiCategoryId { get; init; }
    public string UiCategory { get; init; } = string.Empty;
    public uint SearchCategoryId { get; init; }
    public string SearchCategory { get; init; } = string.Empty;
    public bool IsHq { get; init; }
    public bool IsCollectable { get; init; }
    public bool IsNew { get; init; }
    public bool IsEquippable { get; init; }
}

public sealed class BagPreferences
{
    public const string PinnedCategoryId = "__pinned";
    public const string RecentCategoryId = "__recent";
    public bool MinimalistMode { get; set; }
    public bool AdaptiveCategories { get; set; }
    public bool AlphabeticalCategories { get; set; }
    public HashSet<InventorySource> IncludedSources { get; set; } = [InventorySource.Bags];
    public HashSet<uint> Favorites { get; set; } = [];
    public HashSet<uint> PinnedItems { get; set; } = [];
    public Dictionary<uint, string> CategoryOverrides { get; set; } = [];
    public List<CategoryRule> CustomCategories { get; set; } = [];
    public HashSet<string> CollapsedCategories { get; set; } = [];
    public Dictionary<string, string> CategoryNames { get; set; } = [];
    public HashSet<string> DisabledCategories { get; set; } = [];
    public bool MergeStacks { get; set; } = true;
    public SortMode SortMode { get; set; } = SortMode.Name;
    public bool Descending { get; set; }
    public int IconSize { get; set; } = 48;
    public ViewMode ViewMode { get; set; } = ViewMode.Grid;
    public bool AutoOpen { get; set; } = true;
    public bool HighlightNew { get; set; } = true;
    public bool SeparateRetainerCategories { get; set; }
    public BagPreferences? RetainerCategories { get; set; }
    public bool IsRetainerProfile { get; set; }
    public bool ShowPinnedItems { get; set; } = true;
    public bool ShowRecentItems { get; set; } = true;
}

public sealed class CategoryRule
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "New category";
    public string Query { get; set; } = string.Empty;
    public List<string> Rules { get; set; } = [];
    public bool Enabled { get; set; } = true;
}

public sealed record CategoryDefinition(string Id, string Name);
public sealed record ItemStack(InventoryEntry Entry, IReadOnlyList<InventoryEntry> Slots, ulong Quantity, bool IsNew);
public sealed record BagGroup(string CategoryId, string CategoryName, IReadOnlyList<ItemStack> Items);
