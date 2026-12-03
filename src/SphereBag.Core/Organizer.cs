namespace SphereBag.Core;

public static class Organizer
{
    public static IReadOnlyList<BagGroup> Build(IEnumerable<InventoryEntry> entries, BagPreferences preferences,
        string? query = "")
    {
        var searchTerms = SearchQuery.Tokenize(query);
        var categories = BuiltInCategories.All
            .Select(c => BuiltInCategories.WithName(c, preferences))
            .Where(c => !preferences.DisabledCategories.Contains(c.Id) || c.Id == BuiltInCategories.Other.Id)
            .ToDictionary(c => c.Id, StringComparer.Ordinal);
        var customRules = new Dictionary<string, IReadOnlyList<IReadOnlyList<string>>>(StringComparer.Ordinal);
        var order = new Dictionary<string, int>(StringComparer.Ordinal) { [BuiltInCategories.Favorites.Id] = 0 };
        var rank = 1;
        foreach (var category in preferences.CustomCategories)
        {
            if (string.IsNullOrWhiteSpace(category.Id) || category.Id == BagPreferences.RecentCategoryId ||
                categories.ContainsKey(category.Id)) continue;
            categories.Add(category.Id, new CategoryDefinition(category.Id, category.Name));
            order[category.Id] = rank++;
            if (category.Enabled)
                AddRules(category.Id, category.Rules.Count > 0 ? category.Rules : [category.Query]);
        }
        foreach (var category in BuiltInCategories.All)
        {
            if (!order.ContainsKey(category.Id)) order[category.Id] = rank++;
            if ((category.Id == BuiltInCategories.Other.Id || !preferences.DisabledCategories.Contains(category.Id)) &&
                preferences.BuiltInCategoryRules.TryGetValue(category.Id, out var queries) && queries is not null)
                AddRules(category.Id, queries);
        }
        var prioritizedRules = preferences.GetCategoryPriorityOrder()
            .Where(customRules.ContainsKey).Select(id => (Id: id, Rules: customRules[id])).ToArray();
        if (preferences.ShowRecentItems)
        {
            categories[BagPreferences.RecentCategoryId] = new(BagPreferences.RecentCategoryId, "Recent Items");
            order[BagPreferences.RecentCategoryId] = -1;
        }

        var byCategory = new Dictionary<string, List<InventoryEntry>>(StringComparer.Ordinal);
        foreach (var item in entries)
        {
            if (item.ItemId == 0 || item.Quantity == 0 ||
                !preferences.IncludedSources.Contains(item.Source)
                || !SearchQuery.Matches(item, preferences, searchTerms)) continue;

            string? categoryId = null;
            if (preferences.ShowRecentItems && item.IsNew)
                categoryId = BagPreferences.RecentCategoryId;
            else if (preferences.CategoryOverrides.TryGetValue(item.ItemId, out var assigned) &&
                assigned != BagPreferences.RecentCategoryId && categories.ContainsKey(assigned))
                categoryId = assigned;
            if (categoryId is null)
                foreach (var (target, rules) in prioritizedRules)
                    if (rules.Any(terms => SearchQuery.Matches(item, preferences, terms))) { categoryId = target; break; }
            categoryId ??= preferences.Favorites.Contains(item.ItemId)
                ? BuiltInCategories.Favorites.Id : BuiltInCategories.Resolve(item).Id;
            if (!categories.ContainsKey(categoryId)) categoryId = BuiltInCategories.Other.Id;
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
                SortMode.Rarity => preferences.Descending
                    ? stacks.OrderByDescending(s => s.Entry.Rarity) : stacks.OrderBy(s => s.Entry.Rarity),
                SortMode.Quality => preferences.Descending
                    ? stacks.OrderByDescending(s => s.Entry.IsHq) : stacks.OrderBy(s => s.Entry.IsHq),
                SortMode.Source => preferences.Descending
                    ? stacks.OrderByDescending(s => s.Entry.Source).ThenByDescending(s => s.Entry.Container).ThenByDescending(s => s.Entry.Slot)
                    : stacks.OrderBy(s => s.Entry.Source).ThenBy(s => s.Entry.Container).ThenBy(s => s.Entry.Slot),
                SortMode.Newest => preferences.Descending
                    ? stacks.OrderByDescending(s => s.IsNew) : stacks.OrderBy(s => s.IsNew),
                _ => preferences.Descending
                    ? stacks.OrderByDescending(s => s.Entry.Name, StringComparer.OrdinalIgnoreCase)
                    : stacks.OrderBy(s => s.Entry.Name, StringComparer.OrdinalIgnoreCase),
            };
            var byName = preferences.Descending
                ? sorted.ThenByDescending(s => s.Entry.Name, StringComparer.OrdinalIgnoreCase)
                : sorted.ThenBy(s => s.Entry.Name, StringComparer.OrdinalIgnoreCase);
            var orderedItems = byName
                .ThenBy(s => s.Entry.ItemId).ThenBy(s => s.Entry.IsHq).ThenBy(s => s.Entry.Source)
                .ThenBy(s => s.Entry.Container).ThenBy(s => s.Entry.Slot).ToArray();
            result.Add(new BagGroup(categoryId, categories[categoryId].Name, Array.AsReadOnly(orderedItems)));
        }

        return result.AsReadOnly();

        void AddRules(string categoryId, IEnumerable<string> queries)
        {
            var rules = queries.Select(SearchQuery.Tokenize).Where(terms => terms.Count > 0).ToArray();
            if (rules.Length > 0) customRules[categoryId] = rules;
        }
    }
}
