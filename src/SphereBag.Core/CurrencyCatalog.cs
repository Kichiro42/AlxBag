namespace SphereBag.Core;

public static class CurrencyIds
{
    public const uint Gil = 1;
    public const uint CurrentLimitedTomestone = 0xFFFF_FFFE;
    public const uint CurrentUnlimitedTomestone = 0xFFFF_FFFD;

    public static List<uint> CreateDefaultSelection() => [Gil, CurrentLimitedTomestone, CurrentUnlimitedTomestone];

    public static List<uint> NormalizeSelection(IEnumerable<uint>? selection)
    {
        if (selection is null) return CreateDefaultSelection();
        var seen = new HashSet<uint>();
        return selection.Where(id => id != 0 && seen.Add(id)).ToList();
    }
}

public enum CurrencyGroup { Common, Battle, Other, Societies }

public enum CurrencyAvailability
{
    Current,
    ExchangeOnly,
    ExistingBalanceOnly,
}

public sealed record CurrencyItem(uint ItemId, string Name, uint IconId, uint StackLimit,
    CurrencyGroup Group = CurrencyGroup.Other, CurrencyAvailability Availability = CurrencyAvailability.Current);

public sealed record SocietyCurrency(uint ItemId, uint ExpansionId, string? ExpansionName);

// Tomestones row IDs describe the role, while the referenced Item row changes each cycle.
public enum TomestoneRole : uint { Retired = 0, Permanent = 1, CurrentUnlimited = 2, CurrentLimited = 3, Exchange = 4 }

public sealed record TomestoneCurrency(uint ItemId, TomestoneRole Role, uint? WeeklyLimit);

public sealed record CurrencyDefinition(uint Id, uint ItemId, string Name, uint IconId, uint? HoldingLimit,
    CurrencyGroup Group, CurrencyAvailability Availability, bool IsTomestone = false, uint? WeeklyLimit = null,
    SocietyCurrency? Society = null);

public sealed record CurrencyBalance(uint Amount, uint? HoldingLimit = null, uint? WeeklyAcquired = null,
    uint? WeeklyLimit = null);

public sealed record CurrencyReading(CurrencyDefinition Definition, CurrencyBalance? Balance)
{
    public uint? HoldingLimit => Balance?.HoldingLimit ?? Definition.HoldingLimit;
    public uint? WeeklyLimit => Balance?.WeeklyLimit ?? Definition.WeeklyLimit;
}

public sealed class CurrencyCatalog
{
    public static CurrencyCatalog Empty { get; } = new([], [], []);

    private readonly Dictionary<uint, CurrencyDefinition> byId = [];

    public IReadOnlyList<CurrencyDefinition> Definitions { get; }

    public CurrencyCatalog(IEnumerable<CurrencyItem> items, IEnumerable<TomestoneCurrency> tomestones,
        IEnumerable<SocietyCurrency> societies)
    {
        var tomesByItem = tomestones.ToLookup(tome => tome.ItemId);
        var societiesByItem = societies.ToLookup(society => society.ItemId);
        var definitions = new List<CurrencyDefinition>();

        foreach (var item in items)
        {
            if (item.ItemId == 0 || string.IsNullOrWhiteSpace(item.Name) || byId.ContainsKey(item.ItemId))
                continue;

            var tome = tomesByItem[item.ItemId].OrderByDescending(row => row.Role != TomestoneRole.Retired).FirstOrDefault();
            var society = societiesByItem[item.ItemId].FirstOrDefault();
            var id = tome?.Role switch
            {
                TomestoneRole.CurrentLimited => CurrencyIds.CurrentLimitedTomestone,
                TomestoneRole.CurrentUnlimited => CurrencyIds.CurrentUnlimitedTomestone,
                _ => item.ItemId,
            };
            if (byId.ContainsKey(id)) id = item.ItemId;
            var group = society != null ? CurrencyGroup.Societies : tome != null ? CurrencyGroup.Battle : item.Group;
            var availability = tome?.Role switch
            {
                TomestoneRole.Permanent or TomestoneRole.CurrentUnlimited or TomestoneRole.CurrentLimited => CurrencyAvailability.Current,
                TomestoneRole.Exchange => CurrencyAvailability.ExchangeOnly,
                null => item.Availability,
                _ => CurrencyAvailability.ExistingBalanceOnly,
            };
            var definition = new CurrencyDefinition(id, item.ItemId, item.Name, item.IconId,
                item.StackLimit > 0 ? item.StackLimit : null, group, availability, tome != null,
                tome?.Role == TomestoneRole.CurrentLimited && tome.WeeklyLimit > 0 ? tome.WeeklyLimit : null, society);

            // Accept a saved concrete item ID as well as its current symbolic role.
            byId[item.ItemId] = definition;
            byId.TryAdd(id, definition);
            definitions.Add(definition);
        }

        Definitions = definitions.OrderBy(row => row.Group).ThenBy(row => row.Society?.ExpansionId)
            .ThenBy(row => row.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(row => row.ItemId)
            .ToList().AsReadOnly();
    }

    public CurrencyDefinition? Find(uint id) => byId.GetValueOrDefault(id);

    public IEnumerable<CurrencyDefinition> ResolveSelection(IEnumerable<uint> selection)
    {
        var seen = new HashSet<uint>();
        foreach (var id in selection)
            if (Find(id) is { } currency && seen.Add(currency.ItemId))
                yield return currency;
    }

    public bool TryAddSelection(List<uint> selection, uint id)
    {
        if (Find(id) is not { } currency || FindSelectionIndex(selection, currency.ItemId) >= 0)
            return false;
        selection.Add(currency.Id);
        return true;
    }

    public bool RemoveFromSelection(List<uint> selection, uint id) =>
        Find(id) is { } currency && selection.RemoveAll(key => Find(key)?.ItemId == currency.ItemId) > 0;

    public bool TrySwapSelection(List<uint> selection, uint firstId, uint secondId)
    {
        if (Find(firstId) is not { } first || Find(secondId) is not { } second || first.ItemId == second.ItemId)
            return false;
        var from = FindSelectionIndex(selection, first.ItemId);
        var to = FindSelectionIndex(selection, second.ItemId);
        if (from < 0 || to < 0) return false;
        (selection[from], selection[to]) = (selection[to], selection[from]);
        return true;
    }

    private int FindSelectionIndex(List<uint> selection, uint itemId) =>
        selection.FindIndex(id => Find(id)?.ItemId == itemId);

    public static bool IsSelectable(CurrencyReading reading) =>
        reading.Definition.Availability != CurrencyAvailability.ExistingBalanceOnly || reading.Balance is { Amount: > 0 };
}
