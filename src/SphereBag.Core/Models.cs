namespace SphereBag.Core;

public enum InventorySource { Bags, Armory, Equipped, Saddlebag, PremiumSaddlebag, Retainer }
public enum SortMode { Name, Quantity, ItemLevel, Rarity, Quality, Source, Newest }
public enum ViewMode { Grid, List, ListMini, GridFreeSlots }

public readonly record struct InventoryWindowView(SortMode SortMode, bool Descending, ViewMode ViewMode, bool MinimalistMode)
{
    public InventoryWindowView Normalize() => this with
    {
        SortMode = Enum.IsDefined(SortMode) ? SortMode : SortMode.Name,
        ViewMode = Enum.IsDefined(ViewMode) ? ViewMode : ViewMode.Grid,
    };
}

public readonly record struct InventoryWindowSize(float Width, float Height)
{
    public InventoryWindowSize Clamp() => new(Math.Clamp(Width, 650, 1600), Math.Clamp(Height, 420, 1100));
}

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
    public const string RecentCategoryId = "__recent";
    public bool MinimalistMode { get; set; }
    public bool AdaptiveCategories { get; set; }
    public bool AlphabeticalCategories { get; set; }
    public HashSet<InventorySource> IncludedSources { get; set; } = [InventorySource.Bags];
    public HashSet<uint> Favorites { get; set; } = [];
    public Dictionary<uint, string> CategoryOverrides { get; set; } = [];
    public List<CategoryRule> CustomCategories { get; set; } = [];
    public Dictionary<string, List<string>> BuiltInCategoryRules { get; set; } = [];
    public List<string> CategoryPriorityOrder { get; set; } = [];

    public List<string> GetCategoryPriorityOrder()
    {
        var defaults = CustomCategories.Select(category => category.Id)
            .Concat(BuiltInCategories.All.Select(category => category.Id)).ToList();
        var knownIds = defaults.ToHashSet(StringComparer.Ordinal);
        return CategoryPriorityOrder.Concat(defaults).Where(knownIds.Contains)
            .Distinct(StringComparer.Ordinal).ToList();
    }
    public HashSet<string> CollapsedCategories { get; set; } = [];
    public Dictionary<string, string> CategoryNames { get; set; } = [];
    public HashSet<string> DisabledCategories { get; set; } = [];
    public bool MergeStacks { get; set; } = true;
    public SortMode SortMode { get; set; } = SortMode.Name;
    public bool Descending { get; set; }
    public float NativeWindowWidth { get; set; } = 780;
    public float NativeWindowHeight { get; set; } = 650;
    public InventoryWindowSize? NativeRetainerWindowSize { get; set; }
    public InventoryWindowSize? NativeSaddlebagWindowSize { get; set; }
    public InventoryWindowView? NativeRetainerWindowView { get; set; }
    public InventoryWindowView? NativeSaddlebagWindowView { get; set; }
    public float NativeSidebarWidth { get; set; } = 164;
    public ViewMode ViewMode { get; set; } = ViewMode.Grid;
    public bool AutoOpen { get; set; } = true;
    public bool AutoOpenSaddlebag { get; set; } = true;
    public bool AutoOpenRetainer { get; set; } = true;
    public bool HideDefaultInventory { get; set; }
    public bool HideDefaultSaddlebag { get; set; }
    public bool HideDefaultRetainer { get; set; }
    public bool SeparateRetainerCategories { get; set; }
    public BagPreferences? RetainerCategories { get; set; }
    public bool IsRetainerProfile { get; set; }
    public bool ShowRecentItems { get; set; } = true;
    public List<uint> FooterCurrencies { get; set; } = CurrencyIds.CreateDefaultSelection();

    public void InitializeNativeStorageWindowViews()
    {
        var oldRetainer = (SeparateRetainerCategories ? RetainerCategories : null) ?? this;
        var retainerView = NativeRetainerWindowView ?? oldRetainer.GetNativeWindowView(InventorySource.Bags);
        var saddlebagView = NativeSaddlebagWindowView ?? GetNativeWindowView(InventorySource.Bags);
        NativeRetainerWindowView = retainerView.Normalize();
        NativeSaddlebagWindowView = saddlebagView.Normalize();
    }

    public InventoryWindowView GetNativeWindowView(InventorySource? source) => source switch
    {
        InventorySource.Retainer when NativeRetainerWindowView is { } retainer => retainer,
        InventorySource.Saddlebag or InventorySource.PremiumSaddlebag when NativeSaddlebagWindowView is { } saddlebag => saddlebag,
        _ => new(SortMode, Descending, ViewMode, MinimalistMode),
    };

    public void SetNativeWindowView(InventorySource? source, InventoryWindowView view)
    {
        view = view.Normalize();
        switch (source)
        {
            case InventorySource.Retainer:
                NativeRetainerWindowView = view;
                break;
            case InventorySource.Saddlebag or InventorySource.PremiumSaddlebag:
                NativeSaddlebagWindowView = view;
                break;
            default:
                SortMode = view.SortMode;
                Descending = view.Descending;
                ViewMode = view.ViewMode;
                MinimalistMode = view.MinimalistMode;
                break;
        }
    }

    public void InitializeNativeStorageWindowSizes()
    {
        var oldRetainer = (SeparateRetainerCategories ? RetainerCategories : null) ?? this;
        NativeRetainerWindowSize = (NativeRetainerWindowSize ??
            new InventoryWindowSize(oldRetainer.NativeWindowWidth, oldRetainer.NativeWindowHeight)).Clamp();
        NativeSaddlebagWindowSize = (NativeSaddlebagWindowSize ??
            new InventoryWindowSize(NativeWindowWidth, NativeWindowHeight)).Clamp();
    }

    public InventoryWindowSize GetNativeWindowSize(InventorySource? source)
    {
        var size = source switch
        {
            InventorySource.Retainer => NativeRetainerWindowSize,
            InventorySource.Saddlebag or InventorySource.PremiumSaddlebag => NativeSaddlebagWindowSize,
            _ => null,
        };
        return (size ?? new InventoryWindowSize(NativeWindowWidth, NativeWindowHeight)).Clamp();
    }

    public void SetNativeWindowSize(InventorySource? source, InventoryWindowSize size)
    {
        size = size.Clamp();
        switch (source)
        {
            case InventorySource.Retainer:
                NativeRetainerWindowSize = size;
                break;
            case InventorySource.Saddlebag or InventorySource.PremiumSaddlebag:
                NativeSaddlebagWindowSize = size;
                break;
            default:
                NativeWindowWidth = size.Width;
                NativeWindowHeight = size.Height;
                break;
        }
    }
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
