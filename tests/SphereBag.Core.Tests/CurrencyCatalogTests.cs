using System.Text.Json;
using SphereBag.Core;

internal static class CurrencyCatalogTests
{
    public static void ProfileSelections()
    {
        var oldProfile = JsonSerializer.Deserialize<BagPreferences>("{}")!;
        Check(oldProfile.FooterCurrencies.SequenceEqual(CurrencyIds.CreateDefaultSelection()),
            "An older profile must get the three default currencies.");

        uint[] selection = [21072, CurrencyIds.CurrentLimitedTomestone, 888888, 21072, 0, CurrencyIds.Gil];
        var profile = new BagPreferences { FooterCurrencies = CurrencyIds.NormalizeSelection(selection) };
        var copy = JsonSerializer.Deserialize<BagPreferences>(JsonSerializer.Serialize(profile))!;
        Check(copy.FooterCurrencies.SequenceEqual(new[] { 21072u, CurrencyIds.CurrentLimitedTomestone, 888888u, CurrencyIds.Gil }),
            "Persistence must preserve order and unknown positive IDs while removing duplicates.");
        Check(CurrencyIds.NormalizeSelection([]).Count == 0, "An intentionally empty selection must stay empty.");
        Check(CurrencyIds.NormalizeSelection(null).SequenceEqual(oldProfile.FooterCurrencies),
            "Missing or null selections must use the defaults.");
        copy.FooterCurrencies.Clear();
        Check(profile.FooterCurrencies.Count == 4, "Profile copies must own separate selections.");
    }

    public static void TomestoneRotation()
    {
        var items = new[] { new CurrencyItem(1, "Gil", 1, 100, CurrencyGroup.Common),
            new CurrencyItem(46, "Previous", 2, 2000), new CurrencyItem(47, "Current", 3, 2000),
            new CurrencyItem(48, "New", 4, 2000) };
        var before = new CurrencyCatalog(items,
            [new(46, TomestoneRole.CurrentUnlimited, null), new(47, TomestoneRole.CurrentLimited, 450),
             new(48, TomestoneRole.Retired, null)], []);
        var after = new CurrencyCatalog(items,
            [new(46, TomestoneRole.Exchange, null), new(47, TomestoneRole.CurrentUnlimited, null),
             new(48, TomestoneRole.CurrentLimited, 900)], []);
        Check(before.Find(CurrencyIds.CurrentLimitedTomestone)?.ItemId == 47 &&
            after.Find(CurrencyIds.CurrentLimitedTomestone)?.ItemId == 48,
            "A symbolic choice must follow the limited role to its new item.");
        Check(after.Find(CurrencyIds.CurrentUnlimitedTomestone)?.ItemId == 47 &&
            after.Find(46)?.Availability == SphereBag.Core.CurrencyAvailability.ExchangeOnly,
            "The exchange row must never displace the current unlimited role.");
        Check(after.Find(48)?.WeeklyLimit == 900, "The current limit and the concrete alias must agree.");
        Check(after.ResolveSelection([48, 99999, CurrencyIds.Gil, CurrencyIds.CurrentLimitedTomestone, 46])
            .Select(row => row.ItemId).SequenceEqual(new[] { 48u, 1u, 46u }),
            "Resolve in saved order, skipping missing items and duplicate aliases.");
        Check(!CurrencyCatalog.Empty.ResolveSelection(CurrencyIds.CreateDefaultSelection()).Any(),
            "Unavailable sheets must resolve to an empty catalog.");
    }

    public static void CurrencyAvailability()
    {
        var catalog = new CurrencyCatalog(
            [new(21072, "Venture", 1, 65000, CurrencyGroup.Common),
             new(21073, "Oaknot", 2, 65000), new(44472, "Pelplume", 3, 65000),
             new(30, "Retired Tomestone", 4, 2000)], [new(30, TomestoneRole.Retired, null)],
            [new(44472, 5, "Dawntrail"), new(21073, 0, "A Realm Reborn")]);
        Check(catalog.Definitions.Where(row => row.Group == CurrencyGroup.Societies)
            .Select(row => row.Society?.ExpansionId).SequenceEqual(new uint?[] { 0, 5 }),
            "Society currencies should carry their expansion and sort by expansion.");

        var retired = catalog.Find(30)!;
        Check(!CurrencyCatalog.IsSelectable(new(retired, null)) &&
            !CurrencyCatalog.IsSelectable(new(retired, new(0))) &&
            CurrencyCatalog.IsSelectable(new(retired, new(17))),
            "A retired currency needs a meaningful live balance.");
        var venture = catalog.Find(21072)!;
        Check(CurrencyCatalog.IsSelectable(new(venture, null)),
            "Known current currencies must remain available while logged out.");
        Check(new CurrencyReading(venture, new(1, 500)).HoldingLimit == 500,
            "A live cap must override the static stack limit.");
    }

    public static void EditSelections()
    {
        var catalog = new CurrencyCatalog([new(1, "Gil", 1, 0), new(48, "Limited", 2, 0), new(29, "MGP", 3, 0)],
            [new(48, TomestoneRole.CurrentLimited, 900)], []);
        List<uint> selection = [1, 99999, 48];
        Check(!catalog.TryAddSelection(selection, CurrencyIds.CurrentLimitedTomestone),
            "Current and concrete IDs must not be added twice.");
        Check(catalog.TryAddSelection(selection, 29) && selection[^1] == 29,
            "A new selection belongs at the end.");
        Check(catalog.TrySwapSelection(selection, 1, CurrencyIds.CurrentLimitedTomestone) &&
            selection.SequenceEqual(new uint[] { 48, 99999, 1, 29 }),
            "Moving two visible currencies must preserve the unknown entry.");
        selection.Add(CurrencyIds.CurrentLimitedTomestone);
        Check(catalog.RemoveFromSelection(selection, 48) && selection.SequenceEqual(new uint[] { 99999, 1, 29 }),
            "Removing a displayed currency must remove all its aliases only.");
        Check(!catalog.TrySwapSelection(selection, 1, 99999) && !catalog.TryAddSelection(selection, 99999),
            "Unknown entries are retained but can't be selected or moved as currency rows.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
