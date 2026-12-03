using SphereBag.Core;

var tests = new (string Name, Action Run)[]
{
    ("Quantities and qualities stay correct when merging across containers", MergeStacks),
    ("Equipment and collectables preserve individual instances", PreserveInstances),
    ("Manual assignments, custom rules and favorites have explicit precedence", RulePrecedence),
    ("A blank first rule does not block later custom rules", LaterCustomRule),
    ("Added rules for built-in categories override automatic matches", BuiltInRulePrecedence),
    ("Category priority changes matching without changing display order", IndependentCategoryPriority),
    ("Quoted terms, negation and numeric filters compose", SearchFilters),
    ("Malformed search input stays safe and deterministic", MalformedSearch),
    ("Source filters exclude hidden storage before merging", SourceFilters),
    ("Built-in categories use numeric sheet IDs regardless of language", CategoryIds),
    ("Sorting uses combined quantities and a deterministic tie-breaker", Sorting),
    ("Retainer and Saddlebag sort direction applies when primary keys tie", StorageSortDirection),
    ("Empty and disabled rules do not swallow the inventory", EmptyRules),
    ("Native menu handoffs keep dialogs usable and restore the overlay", NativeInteractionSessionTests.RunAll),
    ("Game window skins stay behind titles and preserve draw offsets", DrawLayerOrderTests.RunAll),
    ("Native Bag, Retainer, and Saddlebag sizes migrate and save independently", NativeWindowSizes),
    ("Native Bag, Retainer, and Saddlebag views migrate and save independently", NativeWindowViews),
    ("Closing Retainer after dismissing Bag blocks late inventory opens", StorageBagClose),
    ("Saddlebag teardown preserves Bag while a Retainer session starts", SaddlebagToRetainer),
    ("Currency profiles keep order and remain compatible with older saves", CurrencyCatalogTests.ProfileSelections),
    ("Currency catalog resolves rotating tomestones and skips missing entries", CurrencyCatalogTests.TomestoneRotation),
    ("Currency catalog groups societies and filters obsolete balances", CurrencyCatalogTests.CurrencyAvailability),
    ("Currency picker edits preserve unknown IDs and prevent duplicate aliases", CurrencyCatalogTests.EditSelections),
    ("Recent acquisition and scoped clearing preserve other bags and variants", RecentItemsTests.AcquisitionAndClearing),
    ("Recent tracking handles source baselines and resets", RecentItemsTests.BaselineAndExpiry),
    ("Recent categories are exclusive and respect source and search filters", RecentItemsTests.CategoryMembership),
};
var failures = 0;
foreach (var (name, run) in tests)
{
    try { run(); Console.WriteLine($"PASS {name}"); }
    catch (Exception exception) { failures++; Console.Error.WriteLine($"FAIL {name}: {exception.Message}"); }
}
Console.WriteLine($"{tests.Length - failures}/{tests.Length} checks passed.");
return failures == 0 ? 0 : 1;

static InventoryEntry Item(uint id = 100, uint quantity = 1, int slot = 0) => new()
{
    ItemId = id, Name = "Copper Ore", Quantity = quantity, Container = 0, Slot = slot,
    Source = InventorySource.Bags, UiCategoryId = 49, SearchCategoryId = 48,
    UiCategory = "Metal", SearchCategory = "Metal", ItemLevel = 10,
};
static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void NativeWindowSizes()
{
    var profile = System.Text.Json.JsonSerializer.Deserialize<BagPreferences>("""
        {
          "NativeWindowWidth": 950,
          "NativeWindowHeight": 720,
          "SeparateRetainerCategories": true,
          "RetainerCategories": { "NativeWindowWidth": 810, "NativeWindowHeight": 510 }
        }
        """)!;
    profile.InitializeNativeStorageWindowSizes();
    Check(profile.GetNativeWindowSize(InventorySource.Retainer) == new InventoryWindowSize(810, 510),
        "Migration must retain the effective size from separate Retainer preferences.");
    Check(profile.GetNativeWindowSize(InventorySource.Saddlebag) == new InventoryWindowSize(950, 720),
        "Migration must retain the previous Bag dimensions for Saddlebag.");

    profile.SetNativeWindowSize(InventorySource.Bags, new(1100, 800));
    profile.SetNativeWindowSize(InventorySource.Retainer, new(700, 640));
    Check(profile.GetNativeWindowSize(InventorySource.Saddlebag) == new InventoryWindowSize(950, 720),
        "Resizing Bag and Retainer must leave the Saddlebag at its stored size.");
    profile.SetNativeWindowSize(InventorySource.PremiumSaddlebag, new(780, 590));
    profile.SeparateRetainerCategories = false;

    var reloaded = System.Text.Json.JsonSerializer.Deserialize<BagPreferences>(
        System.Text.Json.JsonSerializer.Serialize(profile))!;
    reloaded.InitializeNativeStorageWindowSizes();
    Check(reloaded.GetNativeWindowSize(InventorySource.Bags) == new InventoryWindowSize(1100, 800) &&
        reloaded.GetNativeWindowSize(InventorySource.Retainer) == new InventoryWindowSize(700, 640) &&
        reloaded.GetNativeWindowSize(InventorySource.Saddlebag) == new InventoryWindowSize(780, 590),
        "Profile reload and category sharing must preserve all three saved dimensions.");
}

static void NativeWindowViews()
{
    var profile = System.Text.Json.JsonSerializer.Deserialize<BagPreferences>("""
        {
          "SortMode": 1,
          "Descending": true,
          "ViewMode": 3,
          "SeparateRetainerCategories": true,
          "RetainerCategories": { "SortMode": 2, "ViewMode": 1, "MinimalistMode": true }
        }
        """)!;
    var oldBag = new InventoryWindowView(SortMode.Quantity, true, ViewMode.GridFreeSlots, false);
    var oldRetainer = new InventoryWindowView(SortMode.ItemLevel, false, ViewMode.List, true);
    profile.InitializeNativeStorageWindowViews();
    Check(profile.GetNativeWindowView(InventorySource.Retainer) == oldRetainer,
        "Retainer migration must retain the effective view from separate Retainer preferences.");
    Check(profile.GetNativeWindowView(InventorySource.Saddlebag) == oldBag,
        "Saddlebag migration must retain the formerly shared main Bag view.");

    var bag = new InventoryWindowView(SortMode.Name, false, ViewMode.Grid, true);
    var retainer = new InventoryWindowView(SortMode.Rarity, true, ViewMode.ListMini, false);
    var saddlebag = new InventoryWindowView(SortMode.Quality, false, ViewMode.GridFreeSlots, false);
    profile.SetNativeWindowView(null, bag);
    profile.SetNativeWindowView(InventorySource.Retainer, retainer);
    Check(profile.GetNativeWindowView(InventorySource.Saddlebag) == oldBag,
        "Bag and Retainer toolbar edits must leave the Saddlebag view alone.");
    profile.SetNativeWindowView(InventorySource.Saddlebag, saddlebag);
    profile.SeparateRetainerCategories = false;

    var reloaded = System.Text.Json.JsonSerializer.Deserialize<BagPreferences>(
        System.Text.Json.JsonSerializer.Serialize(profile))!;
    reloaded.InitializeNativeStorageWindowViews();
    Check(reloaded.GetNativeWindowView(null) == bag &&
        reloaded.GetNativeWindowView(InventorySource.Retainer) == retainer &&
        reloaded.GetNativeWindowView(InventorySource.PremiumSaddlebag) == saddlebag,
        "All four choices per window must survive saving and changing the Retainer category mode.");

    var shared = new BagPreferences { SortMode = SortMode.Newest, Descending = true, MinimalistMode = true };
    shared.InitializeNativeStorageWindowViews();
    var originallyShared = shared.GetNativeWindowView(InventorySource.Bags);
    shared.ViewMode = ViewMode.List;
    shared.MinimalistMode = false;
    Check(shared.GetNativeWindowView(InventorySource.Retainer) == originallyShared &&
        shared.GetNativeWindowView(InventorySource.Saddlebag) == originallyShared,
        "Changing the main layout in General must preserve the migrated Retainer and Saddlebag views.");
}

static void SaddlebagToRetainer()
{
    var handoff = new SaddlebagInventoryHandoff();
    handoff.RequestToggle(1_000);
    Check(handoff.Resolve(1_020, retainerOpen: false, openingRetainer: false) == SaddlebagInventoryClose.None,
        "Allow the following retainer transfer to arrive before closing the inventory.");
    handoff.RequestOwnedClose(1_040);
    Check(handoff.Resolve(1_350, retainerOpen: false, openingRetainer: true) == SaddlebagInventoryClose.None,
        "Keep the bag open while the player chooses a retainer at the bell.");
    Check(handoff.Resolve(1_500, retainerOpen: true, openingRetainer: true) == SaddlebagInventoryClose.OwnedWindow,
        "The automatic close must be handed to the live Retainer session.");

    handoff.RequestToggle(2_000);
    Check(handoff.Resolve(2_250, retainerOpen: false, openingRetainer: false) == SaddlebagInventoryClose.Toggle,
        "A normal bag toggle inside Saddlebag must still close.");
    handoff.RequestOwnedClose(3_000);
    Check(handoff.Resolve(3_250, retainerOpen: false, openingRetainer: false) == SaddlebagInventoryClose.OwnedWindow,
        "Closing Saddlebag normally still closes its automatically opened inventory.");
    handoff.RequestToggle(4_000);
    handoff.CancelToggle();
    Check(handoff.Resolve(4_300, retainerOpen: false, openingRetainer: false) == SaddlebagInventoryClose.None,
        "A retainer transfer refresh cancels the earlier inventory toggle.");
    handoff.RequestOwnedClose(5_000);
    handoff.Cancel();
    Check(handoff.Resolve(5_300, retainerOpen: false, openingRetainer: false) == SaddlebagInventoryClose.None,
        "Manual bag actions cancel a pending automatic close.");
}

static void StorageBagClose()
{
    var dismissal = new StorageBagDismissal();
    dismissal.StorageClosing(InventorySource.Retainer, 1_000);
    Check(!dismissal.SuppressesRefresh(null, bagOpen: false, 1_050),
        "An ordinary storage close must allow Bag toggles when the Bag was not dismissed.");

    dismissal.Dismiss(retainerOpen: true, saddlebagOpen: false);
    Check(dismissal.SuppressesRefresh(InventorySource.Retainer, bagOpen: false, 1_100) &&
        !dismissal.SuppressesRefresh(null, bagOpen: false, 1_100),
        "A dismissed Retainer transfer stays closed while the regular Bag toggle still works before teardown.");
    dismissal.StorageClosing(InventorySource.Retainer, 1_500);
    dismissal.StorageClosing(InventorySource.Retainer, 1_620);
    dismissal.UpdateGameInventoryFollow(retainerOpen: false, saddlebagOpen: false, gameInventoryOpen: false, 1_680);
    Check(dismissal.GameInventoryFollowSuspended && dismissal.SuppressesRefresh(null, bagOpen: false, 1_680),
        "Teardown must block both visible-inventory follow and an ordinary Bag refresh across quiet frames.");
    Check(!dismissal.SuppressesRefresh(InventorySource.Saddlebag, bagOpen: false, 1_680),
        "A new Saddlebag transfer should remain available during Retainer teardown.");

    dismissal.UpdateGameInventoryFollow(retainerOpen: false, saddlebagOpen: false, gameInventoryOpen: true, 2_500);
    Check(dismissal.GameInventoryFollowSuspended, "A late visible game Bag must not trigger a native Bag open.");
    dismissal.UpdateGameInventoryFollow(retainerOpen: false, saddlebagOpen: false, gameInventoryOpen: false, 2_550);
    Check(!dismissal.GameInventoryFollowSuspended && !dismissal.SuppressesRefresh(null, bagOpen: false, 2_550),
        "A fresh regular Bag open must work after the game windows have settled.");
    Check(dismissal.SuppressesRefresh(InventorySource.Retainer, bagOpen: false, 2_550),
        "Late transfer requests from the dismissed session remain blocked.");
    dismissal.StorageOpened(InventorySource.Retainer);
    Check(!dismissal.SuppressesRefresh(InventorySource.Retainer, bagOpen: false, 2_600),
        "A fresh Retainer session must be able to open its Bag again.");
}

static ItemStack[] Stacks(IEnumerable<InventoryEntry> entries, BagPreferences? preferences = null, string query = "") =>
    Organizer.Build(entries, preferences ?? new(), query)
        .Where(g => !g.CategoryId.StartsWith("__", StringComparison.Ordinal))
        .SelectMany(g => g.Items).ToArray();

static void MergeStacks()
{
    var entries = new[]
    {
        Item(quantity: uint.MaxValue), Item(quantity: 30, slot: 1) with { Container = 1, IsNew = true },
        Item(quantity: 3, slot: 2) with { IsHq = true },
    };
    var merged = Stacks(entries, new() { ShowRecentItems = false });
    Check(merged.Length == 2, "NQ and HQ must be separate.");
    var normal = merged.Single(s => !s.Entry.IsHq);
    Check(normal.Quantity == (ulong)uint.MaxValue + 30 && normal.Slots.Count == 2 && normal.IsNew,
        "All slot quantities and the new marker must survive merging without uint overflow.");
    Check(Stacks(entries, new() { MergeStacks = false, ShowRecentItems = false }).Length == 3,
        "Disabled merging must retain slots.");
}
static void PreserveInstances()
{
    var entries = new[] { Item(slot: 0) with { IsEquippable = true }, Item(slot: 1) with { IsEquippable = true },
        Item(id: 200, slot: 2) with { IsCollectable = true }, Item(id: 200, slot: 3) with { IsCollectable = true } };
    Check(Stacks(entries).Length == 4, "Different gear/materia/collectability instances must not be hidden by merging.");
}
static void RulePrecedence()
{
    var settings = new BagPreferences();
    settings.CustomCategories.Add(new() { Id = "raid", Name = "Raid", Query = "Copper" });
    settings.CustomCategories.Add(new() { Id = "craft", Name = "Craft", Query = "Copper" });
    settings.Favorites.Add(100);
    Check(Organizer.Build([Item()], settings).Single(g => g.CategoryId == "raid").CategoryId == "raid", "First custom rule must beat favorites.");
    settings.CategoryOverrides[100] = "craft";
    Check(Organizer.Build([Item()], settings).Single(g => g.CategoryId == "craft").CategoryId == "craft", "Explicit assignment must win.");
    settings.CategoryOverrides[100] = "deleted-category";
    Check(Organizer.Build([Item()], settings).Single(g => g.CategoryId == "raid").CategoryId == "raid", "Stale category references must fall back.");
    settings.CustomCategories.Clear();
    Check(Organizer.Build([Item()], settings).Single(g => g.CategoryId == "favorites").CategoryId == "favorites", "Favorites must beat built-in categories.");
}
static void LaterCustomRule()
{
    var settings = new BagPreferences();
    var item = Item() with { Name = "Black Star", UiCategoryId = 47, SearchCategoryId = 46 };
    var sell = new CategoryRule { Id = "sell", Name = "Sell", Query = "", Rules = ["", "Black Star"] };
    settings.CustomCategories.Add(sell);
    Check(Organizer.Build([item], settings).Single().CategoryId == sell.Id,
        "A matching second rule must beat the built-in Crafting Materials category.");

    settings.CategoryOverrides[item.ItemId] = BuiltInCategories.CraftingMaterials.Id;
    Check(Organizer.Build([item], settings).Single().CategoryId == BuiltInCategories.CraftingMaterials.Id,
        "A manual assignment to Crafting Materials must still beat the custom rule.");
}

static void BuiltInRulePrecedence()
{
    var settings = new BagPreferences();
    var item = Item() with { Name = "Black Star", UiCategoryId = 47, SearchCategoryId = 46 };
    var crafting = BuiltInCategories.CraftingMaterials.Id;
    var armor = BuiltInCategories.Armor.Id;
    var weapons = BuiltInCategories.Weapons.Id;
    string CategoryId() => Organizer.Build([item], settings).Single().CategoryId;

    Check(CategoryId() == crafting, "Automatic classification should apply without an added rule.");
    settings.BuiltInCategoryRules[armor] = ["", "Black Star"];
    Check(CategoryId() == armor, "A matching added rule must override automatic classification.");
    settings.BuiltInCategoryRules[weapons] = ["Black Star"];
    Check(CategoryId() == weapons, "Overlapping built-in rules must follow the displayed built-in order.");
    settings.DisabledCategories.Add(weapons);
    Check(CategoryId() == armor, "Disabled built-in categories must skip their added rules.");
    settings.CustomCategories.Add(new() { Id = "sell", Name = "Sell", Query = "Black Star" });
    Check(CategoryId() == "sell", "Rules for custom categories must retain priority.");
    settings.CategoryOverrides[item.ItemId] = crafting;
    Check(CategoryId() == crafting, "A manual assignment must still win.");
    settings.CategoryOverrides.Clear();
    settings.CustomCategories.Clear();
    settings.BuiltInCategoryRules.Remove(armor);
    Check(CategoryId() == crafting, "Removing the last applicable added rule must restore automatic classification.");
}

static void IndependentCategoryPriority()
{
    var settings = new BagPreferences();
    var armor = BuiltInCategories.Armor.Id;
    var sell = new CategoryRule { Id = "sell", Name = "Sell", Query = "Black Star" };
    settings.CustomCategories.Add(sell);
    settings.BuiltInCategoryRules[armor] = ["Black Star"];
    var contested = Item() with { Name = "Black Star" };
    var displayedItems = new[] { contested, Item(id: 101, slot: 1), Item(id: 102, slot: 2) };
    settings.CategoryOverrides[101] = sell.Id;
    settings.CategoryOverrides[102] = armor;

    Check(Organizer.Build(displayedItems, settings).Single(group => group.CategoryId == sell.Id).Items.Count == 2,
        "Existing profiles should still evaluate custom categories first.");
    settings.CategoryPriorityOrder = [armor, sell.Id];
    settings = System.Text.Json.JsonSerializer.Deserialize<BagPreferences>(
        System.Text.Json.JsonSerializer.Serialize(settings))!;
    var groups = Organizer.Build(displayedItems, settings);
    Check(groups.Select(group => group.CategoryId).SequenceEqual(new[] { sell.Id, armor }),
        "Moving Armor above Sell in rule priority must preserve their inventory display order.");
    Check(groups[1].Items.Count == 2, "The higher ranked built-in rule must take the contested item.");
    settings.CategoryOverrides[contested.ItemId] = sell.Id;
    Check(Organizer.Build(displayedItems, settings)[0].Items.Count == 2,
        "A direct assignment must keep priority over a rule in a higher ranked category.");
}

static void SearchFilters()
{
    var settings = new BagPreferences { Favorites = [100] };
    var item = Item() with { IsHq = true, IsNew = true, ItemLevel = 710, Name = "Rare Copper Ore" };
    Check(SearchQuery.Matches(item, settings, "\"Copper Ore\" hq favorite new ilvl:>=700 -collectable"), "Composed query should match.");
    Check(!SearchQuery.Matches(item, settings, "\"Copper Ore\" nq"), "NQ must exclude HQ.");
    Check(!SearchQuery.Matches(item, settings, "-\"Copper Ore\""), "Quoted negation should work.");
    Check(SearchQuery.Matches(item, settings, "source:bags|armory id:100 category:metal"), "Source alternatives, IDs and categories should match.");
    Check(!SearchQuery.Matches(item, settings, "id:101"), "IDs must match exactly.");
    Check(SearchQuery.Matches(item, settings, "ilvl:710 -ilvl:>710"), "Exact and negated numeric comparisons should work.");
}
static void MalformedSearch()
{
    var settings = new BagPreferences();
    foreach (var query in new[] { "ilvl:", "ilvl:>=no", "ilvl:>>>>10", "id:999999999999999999999999", "source:wat", "category:" })
        Check(!SearchQuery.Matches(Item(), settings, query), $"Malformed filter '{query}' must safely return false.");
    Check(SearchQuery.Matches(Item(), settings, "\"Copper Ore"), "An unfinished quote should search its contents.");
    Check(SearchQuery.Matches(Item(), settings, " \t \"\""), "Empty terms should not filter inventory.");
    Check(!SearchQuery.Matches(Item(), settings, "unknown:value"), "Unknown qualifiers should be literal text.");
}
static void SourceFilters()
{
    var entries = new[] { Item(quantity: 4), Item(quantity: 50) with { Source = InventorySource.Saddlebag } };
    Check(Stacks(entries).Single().Quantity == 4, "Default view must include only bags.");
    var settings = new BagPreferences { IncludedSources = [InventorySource.Bags, InventorySource.Saddlebag] };
    Check(Stacks(entries, settings).Single().Quantity == 54, "Selected sources should combine.");
    Check(Stacks(entries, settings, "source:saddlebag").Single().Quantity == 50, "Search applies before merging.");
    settings.IncludedSources.Clear();
    Check(Stacks(entries, settings).Length == 0, "No selected source should produce no items.");
    Check(Stacks([Item(id: 0), Item(quantity: 0)]).Length == 0, "Empty slots must be ignored.");
}
static void CategoryIds()
{
    Check(BuiltInCategories.Resolve(Item() with { UiCategory = "Metall", SearchCategory = "金属材" }).Id == "materials", "Classification must ignore language.");
    Check(BuiltInCategories.Resolve(Item() with { UiCategoryId = 0, SearchCategoryId = 0 }).Id == "other", "Unknown categories should be safe.");
    Check(BuiltInCategories.Resolve(Item() with { UiCategoryId = 99, IsEquippable = true }).Id == "tools", "Fisher secondary tools belong with tools.");
    Check(BuiltInCategories.Resolve(Item() with { UiCategoryId = 111, IsEquippable = true }).Id == "equipment", "New combat jobs must classify as equipment.");
    Check(BuiltInCategories.Resolve(Item() with { IsCollectable = true }).Id == "collectables", "Collectable flag takes precedence.");
}
static void Sorting()
{
    var settings = new BagPreferences { SortMode = SortMode.Quantity, Descending = true };
    var result = Stacks([Item(id: 1, quantity: 3), Item(id: 2, quantity: 5), Item(id: 1, quantity: 4, slot: 1)], settings);
    Check(result[0].Entry.ItemId == 1 && result[0].Quantity == 7, "Sort should use summed quantities.");
    settings.SortMode = SortMode.ItemLevel;
    result = Stacks([Item(id: 1) with { ItemLevel = 100 }, Item(id: 2) with { ItemLevel = 200 }], settings);
    Check(result[0].Entry.ItemId == 2, "Descending item level should show highest first.");
    settings.SortMode = SortMode.Name;
    settings.Descending = false;
    result = Stacks([Item(id: 2), Item(id: 1)], settings);
    Check(result[0].Entry.ItemId == 1, "Identical names need a deterministic ID tie-breaker.");
}
static void StorageSortDirection()
{
    var profile = new BagPreferences();
    profile.InitializeNativeStorageWindowViews();
    foreach (var (source, mode) in new[]
    {
        (InventorySource.Retainer, SortMode.Rarity),
        (InventorySource.Saddlebag, SortMode.ItemLevel),
    })
    {
        var entries = new[]
        {
            Item(id: 1) with { Name = "Zinc Ore", Source = source },
            Item(id: 2, slot: 1) with { Name = "Alumen", Source = source },
        };
        profile.SetNativeWindowView(source, new(mode, false, ViewMode.Grid, false));
        var view = profile.GetNativeWindowView(source);
        var settings = new BagPreferences { IncludedSources = [source], SortMode = view.SortMode };
        Check(Stacks(entries, settings)[0].Entry.ItemId == 2, $"{source} must sort equal keys by name A–Z in Asc.");

        profile.SetNativeWindowView(source, view with { Descending = true });
        settings.Descending = profile.GetNativeWindowView(source).Descending;
        Check(Stacks(entries, settings)[0].Entry.ItemId == 1, $"{source} must sort equal keys by name Z–A in Desc.");
        Check(!profile.GetNativeWindowView(InventorySource.Bags).Descending, "Storage sorting must preserve the main Bag direction.");
    }
}

static void EmptyRules()
{
    var settings = new BagPreferences();
    settings.CustomCategories.Add(new() { Id = "empty", Query = "  " });
    settings.CustomCategories.Add(new() { Id = "empty-quotes", Query = "\"\"" });
    settings.CustomCategories.Add(new() { Id = "disabled", Query = "Copper", Enabled = false });
    settings.CustomCategories.Add(new() { Id = "materials", Query = "Copper" });
    Check(Organizer.Build([Item()], settings).Single(g => g.CategoryId == "materials").CategoryId == "materials", "Empty, disabled and conflicting custom rules should be ignored.");
    settings.CategoryOverrides[100] = "empty";
    Check(Organizer.Build([Item()], settings).Single(g => g.CategoryId == "empty").CategoryId == "empty", "Empty rules may still be used for manual assignment.");
}
