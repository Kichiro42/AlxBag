using SphereBag.Core;
using Lumina.Excel;
using Lumina.Excel.Sheets;

namespace SphereBag.Services;

internal static class CurrencySheets
{
    private const uint StandardCurrencyCategory = 63;
    private const uint TradeCurrencyCategory = 100;

    internal static CurrencyCatalog Build(ExcelSheet<Item> items, ExcelSheet<TomestonesItem>? tomestoneItems,
        ExcelSheet<Tomestones>? tomestoneRoles, ExcelSheet<BeastTribe>? tribes, ExcelSheet<ExVersion>? expansions)
    {
        var tomestones = new List<TomestoneCurrency>();
        if (tomestoneItems is not null)
        {
            foreach (var row in tomestoneItems)
            {
                if (row.Item.RowId == 0) continue;
                uint? weeklyLimit = tomestoneRoles is not null && tomestoneRoles.TryGetRow(row.Tomestones.RowId, out var role)
                    ? role.WeeklyLimit : null;
                tomestones.Add(new(row.Item.RowId, (TomestoneRole)row.Tomestones.RowId, weeklyLimit));
            }
        }

        var societies = new List<SocietyCurrency>();
        if (tribes is not null)
        {
            foreach (var tribe in tribes)
            {
                if (tribe.CurrencyItem.RowId == 0 || tribe.Name.IsEmpty) continue;
                var expansionId = tribe.Expansion.RowId;
                var expansion = expansions is not null && expansions.TryGetRow(expansionId, out var row)
                    ? row.Name.ExtractText() : null;
                societies.Add(new(tribe.CurrencyItem.RowId, expansionId, expansion));
            }
        }

        var explicitCurrencyItems = tomestones.Select(row => row.ItemId).Concat(societies.Select(row => row.ItemId)).ToHashSet();
        var currencies = items.Where(item => !item.Name.IsEmpty &&
                (item.ItemUICategory.RowId == TradeCurrencyCategory ||
                 item.RowId < 100 && item.ItemUICategory.RowId == StandardCurrencyCategory ||
                 explicitCurrencyItems.Contains(item.RowId)))
            .Select(item => new CurrencyItem(item.RowId, item.Name.ExtractText(), item.Icon, item.StackSize,
                GetGroup(item.RowId), IsRetiredScrip(item.RowId)
                    ? CurrencyAvailability.ExistingBalanceOnly : CurrencyAvailability.Current));
        return new CurrencyCatalog(currencies, tomestones, societies);
    }

    // These IDs only classify known items. Discovery is driven by the sheets above.
    private static CurrencyGroup GetGroup(uint itemId) => itemId switch
    {
        CurrencyIds.Gil or 20 or 21 or 22 or 29 or 21072 => CurrencyGroup.Common,
        25 or 27 or 10307 or 26533 or 26807 or 36656 => CurrencyGroup.Battle,
        _ => CurrencyGroup.Other,
    };

    private static bool IsRetiredScrip(uint itemId) =>
        itemId is 10308 or 10309 or 10310 or 10311 or 17833 or 17834 or 25199 or 25200;
}
