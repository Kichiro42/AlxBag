using System.Globalization;
using System.Text;

namespace SphereBag.Core;

/// <summary>Whitespace means AND; quote phrases and prefix any term with '-' to negate it.</summary>
public static class SearchQuery
{
    public static bool Matches(InventoryEntry item, BagPreferences preferences, string? query) =>
        Matches(item, preferences, Tokenize(query));

    internal static bool Matches(InventoryEntry item, BagPreferences preferences, IReadOnlyList<string> terms)
    {
        foreach (var raw in terms)
        {
            var negate = raw.Length > 1 && raw[0] == '-';
            var term = negate ? raw[1..] : raw;
            var match = MatchesTerm(item, preferences, term);
            if (negate ? match : !match) return false;
        }
        return true;
    }

    internal static IReadOnlyList<string> Tokenize(string? query)
    {
        if (string.IsNullOrWhiteSpace(query)) return Array.Empty<string>();
        var result = new List<string>();
        var current = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < query.Length; i++)
        {
            var c = query[i];
            if (c == '\\' && i + 1 < query.Length && query[i + 1] == '"')
            {
                current.Append('"');
                i++;
            }
            else if (c == '"') quoted = !quoted;
            else if (char.IsWhiteSpace(c) && !quoted)
            {
                if (current.Length > 0) { result.Add(current.ToString()); current.Clear(); }
            }
            else current.Append(c);
        }
        if (current.Length > 0) result.Add(current.ToString());
        return result;
    }

    private static bool MatchesTerm(InventoryEntry item, BagPreferences preferences, string term)
    {
        switch (term.ToLowerInvariant())
        {
            case "hq": return item.IsHq;
            case "nq": return !item.IsHq;
            case "favorite": case "favourite": return preferences.Favorites.Contains(item.ItemId);
            case "new": return item.IsNew;
            case "collectable": case "collectible": return item.IsCollectable;
        }

        var colon = term.IndexOf(':');
        if (colon > 0)
        {
            var key = term[..colon].ToLowerInvariant();
            var value = term[(colon + 1)..];
            if (value.Length == 0) return false;
            switch (key)
            {
                case "source": return value.Split('|', StringSplitOptions.RemoveEmptyEntries)
                    .Any(v => SourceMatches(item.Source, v));
                case "id": return NumericMatches(item.ItemId, value);
                case "ilvl": return NumericMatches(item.ItemLevel, value);
                case "category":
                    var category = BuiltInCategories.Resolve(item);
                    return Contains(item.UiCategory, value) || Contains(item.SearchCategory, value)
                        || Contains(category.Id, value) || Contains(category.Name, value);
                case "name": return Contains(item.Name, value);
            }
        }
        return Contains(item.Name, term) || Contains(item.UiCategory, term) || Contains(item.SearchCategory, term);
    }

    private static bool Contains(string? haystack, string needle) =>
        haystack?.Contains(needle, StringComparison.OrdinalIgnoreCase) == true;

    private static bool SourceMatches(InventorySource source, string name) => name.ToLowerInvariant() switch
    {
        "bags" or "bag" => source == InventorySource.Bags,
        "armory" or "armoury" => source == InventorySource.Armory,
        "equipped" => source == InventorySource.Equipped,
        "saddlebag" => source == InventorySource.Saddlebag,
        "premium" or "premiumsaddlebag" => source == InventorySource.PremiumSaddlebag,
        "retainer" => source == InventorySource.Retainer,
        _ => false,
    };

    private static bool NumericMatches(uint actual, string expression)
    {
        var op = "=";
        var length = 0;
        while (length < expression.Length && expression[length] is '<' or '>' or '=' or '!') length++;
        if (length > 0) op = expression[..length];
        if (!uint.TryParse(expression.AsSpan(length), NumberStyles.None, CultureInfo.InvariantCulture, out var target))
            return false;
        return op switch
        {
            "=" or "==" => actual == target,
            "!=" => actual != target,
            ">" => actual > target,
            ">=" => actual >= target,
            "<" => actual < target,
            "<=" => actual <= target,
            _ => false,
        };
    }
}
