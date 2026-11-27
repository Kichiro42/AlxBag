using AlxBag.Core;

var tests = new (string Name, Action Run)[]
{
    ("Quantities and qualities stay correct when merging across containers", MergeStacks),
    ("Equipment and collectables preserve individual instances", PreserveInstances),
    ("Manual assignments, custom rules and favorites have explicit precedence", RulePrecedence),
    ("Quoted terms, negation and numeric filters compose", SearchFilters),
    ("Malformed search input stays safe and deterministic", MalformedSearch),
    ("Source filters exclude hidden storage before merging", SourceFilters),
    ("Built-in categories use numeric sheet IDs regardless of language", CategoryIds),
    ("Sorting uses combined quantities and a deterministic tie-breaker", Sorting),
    ("Empty and disabled rules do not swallow the inventory", EmptyRules),
    ("Native menu handoffs keep dialogs usable and restore the overlay", NativeInteractionSessionTests.RunAll),
    ("Native menus only occlude their own pixels in the inventory", RectangleClippingTests.RunAll),
    ("Drag preview masks follow the cursor across desktop coordinates", DragPreviewGeometryTests.RunAll),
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
    var merged = Stacks(entries);
    Check(merged.Length == 2, "NQ and HQ must be separate.");
    var normal = merged.Single(s => !s.Entry.IsHq);
    Check(normal.Quantity == (ulong)uint.MaxValue + 30 && normal.Slots.Count == 2 && normal.IsNew,
        "All slot quantities and the new marker must survive merging without uint overflow.");
    Check(Stacks(entries, new() { MergeStacks = false }).Length == 3, "Disabled merging must retain slots.");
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
