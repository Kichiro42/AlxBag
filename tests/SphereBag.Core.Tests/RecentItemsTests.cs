using SphereBag.Core;

internal static class RecentItemsTests
{
    public static void AcquisitionAndClearing()
    {
        var tracker = new RecentInventoryItems();
        HashSet<InventorySource> sources = [InventorySource.Bags, InventorySource.Retainer,
            InventorySource.Saddlebag, InventorySource.PremiumSaddlebag];
        var bags = Item(1, InventorySource.Bags, 2);
        var retainer = Item(1, InventorySource.Retainer, 3);
        var saddlebag = Item(1, InventorySource.Saddlebag, 5);
        var premium = Item(1, InventorySource.PremiumSaddlebag, 5);
        var hq = premium with { IsHq = true, Slot = 1 };
        tracker.Observe([bags, retainer, saddlebag, premium, hq], sources);
        Check(!tracker.IsMarked(saddlebag), "The first snapshot is a baseline.");

        saddlebag = saddlebag with { Quantity = 6 };
        premium = premium with { Quantity = 4 };
        tracker.Observe([bags, retainer, saddlebag, premium, hq], sources);
        Check(!tracker.IsMarked(saddlebag) && !tracker.IsMarked(premium), "Transfers preserve the aggregate quantity.");

        saddlebag = saddlebag with { Quantity = 8 };
        hq = hq with { Quantity = 6 };
        tracker.Observe([bags, retainer, saddlebag, premium, hq], sources);
        Check(tracker.IsMarked(bags) && tracker.IsMarked(retainer) && tracker.IsMarked(saddlebag) &&
            tracker.IsMarked(premium) && tracker.IsMarked(hq),
            "An acquisition marks the variant across loaded sources.");
        tracker.ClearBag(InventorySource.Bags);
        Check(!tracker.IsMarked(bags) && tracker.IsMarked(retainer) && tracker.IsMarked(saddlebag) &&
            tracker.IsMarked(premium) && tracker.IsMarked(hq),
            "An Inventory reset must leave the matching variant marked in other bags.");

        premium = premium with { Quantity = 5 };
        tracker.Observe([bags, retainer, saddlebag, premium, hq], sources);
        Check(!tracker.IsMarked(bags), "An acquisition in another bag must not undo a bag reset.");
        bags = bags with { Quantity = 3 };
        tracker.Observe([bags, retainer, saddlebag, premium, hq], sources);
        Check(tracker.IsMarked(bags), "A new acquisition in the reset bag can rearm the mark.");

        tracker.Clear(premium);
        Check(tracker.IsMarked(saddlebag) && !tracker.IsMarked(premium) && tracker.IsMarked(hq),
            "Clear one must affect only the selected source and variant.");
        tracker.ClearBag(InventorySource.Saddlebag);
        Check(!tracker.IsMarked(saddlebag) && !tracker.IsMarked(hq) &&
            tracker.IsMarked(bags) && tracker.IsMarked(retainer),
            "The Saddlebag window reset covers its normal and premium storage only.");
        tracker.ClearBag(InventorySource.Retainer);
        Check(!tracker.IsMarked(retainer) && tracker.IsMarked(bags), "Retainer reset must preserve Inventory.");
        hq = hq with { Quantity = 7 };
        tracker.Observe([bags, retainer, saddlebag, premium, hq], sources);
        Check(tracker.IsMarked(hq), "A later acquisition can mark an item again.");
    }

    public static void BaselineAndExpiry()
    {
        var tracker = new RecentInventoryItems();
        var bag = Item(1, InventorySource.Bags, 1);
        var retainer = Item(1, InventorySource.Retainer, 5);
        HashSet<InventorySource> bagsOnly = [InventorySource.Bags];
        HashSet<InventorySource> withRetainer = [InventorySource.Bags, InventorySource.Retainer];
        tracker.Observe([bag], bagsOnly);
        tracker.Observe([bag, retainer], withRetainer);
        Check(!tracker.IsMarked(retainer), "Loading storage establishes a new baseline.");
        tracker.Observe([bag, retainer with { Quantity = 6 }], withRetainer);
        Check(tracker.IsMarked(retainer), "Increasing the total after the baseline marks the variant.");
        tracker.Observe([], bagsOnly);
        tracker.Observe([retainer], withRetainer);
        Check(!tracker.IsMarked(retainer), "A variant absent from all loaded sources loses its mark.");
        tracker.Reset();
        tracker.Observe([bag], bagsOnly);
        Check(!tracker.IsMarked(bag), "A session reset starts with no recent items.");
    }

    public static void CategoryMembership()
    {
        var recent = Item(1, InventorySource.Bags, 5) with { IsNew = true };
        var old = Item(2, InventorySource.Bags, 2) with { Slot = 1 };
        var nontarget = recent with { Source = InventorySource.Saddlebag, Quantity = 3 };
        var preferences = new BagPreferences { Favorites = [1, 2], MergeStacks = false };
        var groups = Organizer.Build([recent, old, nontarget], preferences);
        Check(groups.Count == 2 && groups[0].CategoryId == BagPreferences.RecentCategoryId &&
            groups[0].Items.Single().Quantity == 5 && groups[1].Items.Single().Entry == old,
            "Recent items appear once, first, while preserving physical quantities and source filters.");

        var filtered = Organizer.Build([recent, old, nontarget], preferences, "id:2");
        Check(filtered.Count == 1 && filtered[0].Items.Single().Entry == old,
            "A search with no recent matches must omit the section.");
        preferences.ShowRecentItems = false;
        groups = Organizer.Build([recent, old, nontarget], preferences, "new");
        Check(groups.Count == 1 && groups[0].CategoryId == BuiltInCategories.Favorites.Id &&
            groups[0].Items.Single().Entry == recent,
            "Hiding the section restores normal placement while preserving the recent search.");
        preferences.ShowRecentItems = true;
        groups = Organizer.Build([recent with { IsNew = false }], preferences);
        Check(groups.Single().CategoryId == BuiltInCategories.Favorites.Id,
            "Clearing the mark returns the item to its existing category.");
    }

    private static InventoryEntry Item(uint id, InventorySource source, uint quantity) =>
        new() { ItemId = id, Source = source, Quantity = quantity, Name = $"Item {id}" };

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
