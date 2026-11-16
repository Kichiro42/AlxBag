namespace AlxBag.Core;

public static class BuiltInCategories
{
    public static readonly CategoryDefinition Favorites = new("favorites", "Favoriten");
    public static readonly CategoryDefinition Equipment = new("equipment", "Ausrüstung");
    public static readonly CategoryDefinition Tools = new("tools", "Werkzeuge & Köder");
    public static readonly CategoryDefinition Consumables = new("consumables", "Verbrauchsgüter");
    public static readonly CategoryDefinition Materials = new("materials", "Materialien");
    public static readonly CategoryDefinition Materia = new("materia", "Materia");
    public static readonly CategoryDefinition Crystals = new("crystals", "Kristalle");
    public static readonly CategoryDefinition Dyes = new("dyes", "Farbstoffe");
    public static readonly CategoryDefinition Housing = new("housing", "Einrichtung & Garten");
    public static readonly CategoryDefinition Unlockables = new("unlockables", "Freischaltbares");
    public static readonly CategoryDefinition Collectables = new("collectables", "Sammelstücke");
    public static readonly CategoryDefinition Other = new("other", "Sonstiges");

    public static IReadOnlyList<CategoryDefinition> All { get; } = Array.AsReadOnly<CategoryDefinition>(
        [Favorites, Equipment, Tools, Consumables, Materials, Materia, Crystals, Dyes, Housing,
         Unlockables, Collectables, Other]);

    /// <summary>
    /// Uses stable ItemUICategory and ItemSearchCategory row IDs, never localized names.
    /// Source: xivapi/ffxiv-datamining csv/en/{ItemUICategory,ItemSearchCategory}.csv.
    /// Equipment status also catches newly introduced gear categories. Unknown categories fall back to Other.
    /// </summary>
    public static CategoryDefinition Resolve(InventoryEntry item)
    {
        if (item.IsCollectable) return Collectables;
        if (item.UiCategoryId is >= 12 and <= 33 or 99 || item.SearchCategoryId is >= 19 and <= 30)
            return Tools;
        if (item.IsEquippable || item.UiCategoryId is >= 1 and <= 11 or >= 34 and <= 38 or >= 40 and <= 43 or 62
            or 84 or >= 87 and <= 89 or >= 96 and <= 98 or >= 105 and <= 111 or 113)
            return Equipment;
        if (item.UiCategoryId is 44 or 46 || item.SearchCategoryId is 43 or 45) return Consumables;
        if (item.UiCategoryId is 58 or 83 || item.SearchCategoryId == 57) return Materia;
        if (item.UiCategoryId == 59 || item.SearchCategoryId == 58) return Crystals;
        if (item.UiCategoryId == 55 || item.SearchCategoryId == 54) return Dyes;
        if (item.UiCategoryId is 57 or >= 64 and <= 80 or 82 or 95
            || item.SearchCategoryId is 56 or >= 65 and <= 72 or 81 or 82) return Housing;
        if (item.UiCategoryId is 81 or 86 or 94 || item.SearchCategoryId is 75 or 80 or 90) return Unlockables;
        if (item.UiCategoryId is 45 or >= 47 and <= 54 or 56 or 60 or >= 90 and <= 93 or >= 101 and <= 104
            || item.SearchCategoryId is 44 or >= 46 and <= 53 or 55 or 59 or 79) return Materials;
        return Other;
    }
}
