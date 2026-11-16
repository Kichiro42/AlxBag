namespace AlxBag.Core;

public static class Organizer
{
    public static IReadOnlyList<BagGroup> Build(IEnumerable<InventoryEntry> entries, BagPreferences preferences,
        string? query = "")
    {
        var searchTerms = SearchQuery.Tokenize(query);
        var categories = BuiltInCategories.All.ToDictionary(c => c.Id, StringComparer.Ordinal);
        var customRules = new List<(CategoryRule Rule, IReadOnlyList<string> Terms)>();
        var order = new Dictionary<string, int>(StringComparer.Ordinal) { [BuiltInCategories.Favorites.Id] = 0 };
        var rank = 1;
        foreach (var category in preferences.CustomCategories)
        {
            if (string.IsNullOrWhiteSpace(category.Id) || categories.ContainsKey(category.Id)) continue;
            categories.Add(category.Id, new CategoryDefinition(category.Id, category.Name));
            order[category.Id] = rank++;
            if (category.Enabled && !string.IsNullOrWhiteSpace(category.Query))
            {
                var terms = SearchQuery.Tokenize(category.Query);
                if (terms.Count > 0) customRules.Add((category, terms));
            }
        }
        foreach (var category in BuiltInCategories.All)
            if (!order.ContainsKey(category.Id)) order[category.Id] = rank++;

        var byCategory = new Dictionary<string, List<InventoryEntry>>(StringComparer.Ordinal);
        foreach (var item in entries)
        {
            if (item.ItemId == 0 || item.Quantity == 0 || !preferences.IncludedSources.Contains(item.Source)
                || !SearchQuery.Matches(item, preferences, searchTerms)) continue;

            string? categoryId = null;
            if (preferences.CategoryOverrides.TryGetValue(item.ItemId, out var assigned) && categories.ContainsKey(assigned))
                categoryId = assigned;
            if (categoryId is null)
                foreach (var (rule, terms) in customRules)
                    if (SearchQuery.Matches(item, preferences, terms)) { categoryId = rule.Id; break; }
            categoryId ??= preferences.Favorites.Contains(item.ItemId)
                ? BuiltInCategories.Favorites.Id : BuiltInCategories.Resolve(item).Id;
            if (!byCategory.TryGetValue(categoryId, out var list))
                byCategory.Add(categoryId, list = []);
            list.Add(item);
        }

        var result = new List<BagGroup>();
        foreach (var (categoryId, items) in byCategory.OrderBy(p => order[p.Key]))
        {
            var stacks = items.Select((entry, index) => (Entry: entry, Index: index))
                .GroupBy(pair => (pair.Entry.ItemId, pair.Entry.IsHq, pair.Entry.IsCollectable,
                    Instance: preferences.MergeStacks && !pair.Entry.IsCollectable && !pair.Entry.IsEquippable
                        ? -1 : pair.Index))
                .Select(group =>
                {
                    var slots = group.Select(pair => pair.Entry)
                        .OrderBy(entry => entry.Source).ThenBy(entry => entry.Container).ThenBy(entry => entry.Slot)
                        .ToArray();
                    return new ItemStack(slots[0], Array.AsReadOnly(slots),
                        slots.Aggregate(0UL, (sum, slot) => sum + slot.Quantity), slots.Any(slot => slot.IsNew));
                });
            IOrderedEnumerable<ItemStack> sorted = preferences.SortMode switch
            {
                SortMode.Quantity => preferences.Descending
                    ? stacks.OrderByDescending(s => s.Quantity) : stacks.OrderBy(s => s.Quantity),
                SortMode.ItemLevel => preferences.Descending
                    ? stacks.OrderByDescending(s => s.Entry.ItemLevel) : stacks.OrderBy(s => s.Entry.ItemLevel),
                _ => preferences.Descending
                    ? stacks.OrderByDescending(s => s.Entry.Name, StringComparer.OrdinalIgnoreCase)
                    : stacks.OrderBy(s => s.Entry.Name, StringComparer.OrdinalIgnoreCase),
            };
            var orderedItems = sorted.ThenBy(s => s.Entry.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(s => s.Entry.ItemId).ThenBy(s => s.Entry.IsHq).ThenBy(s => s.Entry.Source)
                .ThenBy(s => s.Entry.Container).ThenBy(s => s.Entry.Slot).ToArray();
            result.Add(new BagGroup(categoryId, categories[categoryId].Name, Array.AsReadOnly(orderedItems)));
        }
        return result.AsReadOnly();
    }
}
