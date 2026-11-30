namespace SphereBag.Core;

public static class BuiltInCategories
{
    public static readonly CategoryDefinition Favorites = new("favorites", "Favorites");
    public static readonly CategoryDefinition Weapons = new("weapons", "Weapons");
    public static readonly CategoryDefinition Armor = new("armor", "Armor");
    public static readonly CategoryDefinition Accessories = new("accessories", "Accessoires");
    public static readonly CategoryDefinition GatheringTools = new("gathering-tools", "Gathering Tools");
    public static readonly CategoryDefinition CraftingTools = new("crafting-tools", "Crafting Tools");
    public static readonly CategoryDefinition Food = new("food", "Food");
    public static readonly CategoryDefinition Potions = new("potions", "Potions");
    public static readonly CategoryDefinition CraftingMaterials = new("crafting-materials", "Crafting Materials");
    public static readonly CategoryDefinition FishingMaterials = new("fishing-materials", "Fishing Materials");
    public static readonly CategoryDefinition Equipment = new("equipment", "Equipment");
    public static readonly CategoryDefinition Tools = new("tools", "Tools & Bait");
    public static readonly CategoryDefinition Consumables = new("consumables", "Consumables");
    public static readonly CategoryDefinition Materials = new("materials", "Materials");
    public static readonly CategoryDefinition Materia = new("materia", "Materia");
    public static readonly CategoryDefinition Crystals = new("crystals", "Crystals");
    public static readonly CategoryDefinition Dyes = new("dyes", "Dyes");
    public static readonly CategoryDefinition Housing = new("housing", "Housing & Gardening");
    public static readonly CategoryDefinition Unlockables = new("unlockables", "Unlockables");
    public static readonly CategoryDefinition Collectables = new("collectables", "Collectables");
    public static readonly CategoryDefinition Other = new("other", "Other");

    public static IReadOnlyList<CategoryDefinition> All { get; } = Array.AsReadOnly<CategoryDefinition>(
        [Favorites, Weapons, Armor, Accessories, GatheringTools, CraftingTools, Food, Potions,
         CraftingMaterials, FishingMaterials, Equipment, Tools, Consumables, Materials, Materia,
         Crystals, Dyes, Housing, Unlockables, Collectables, Other]);

    public static CategoryDefinition WithName(CategoryDefinition category, BagPreferences preferences) =>
        preferences.CategoryNames.TryGetValue(category.Id, out var name) && !string.IsNullOrWhiteSpace(name)
            ? category with { Name = name } : category;

    public static CategoryDefinition Resolve(InventoryEntry item)
    {
        if (item.IsCollectable) return Collectables;
        if (item.UiCategoryId == 99) return Tools;
        if (item.UiCategoryId is >= 12 and <= 20 || item.SearchCategoryId is >= 19 and <= 30) return GatheringTools;
        if (item.UiCategoryId is >= 21 and <= 33) return CraftingTools;
        if (item.IsEquippable || item.UiCategoryId is >= 1 and <= 11 or >= 34 and <= 38 or 62 or 84 or >= 87 and <= 89 or >= 96 and <= 98 or >= 105 and <= 111 or 113)
        {
            if (item.UiCategoryId is >= 1 and <= 5) return Weapons;
            if (item.UiCategoryId is >= 6 and <= 11) return Armor;
            if (item.UiCategoryId is >= 34 and <= 38 or 62 or 84 or >= 87 and <= 89) return Accessories;
            return Equipment;
        }
        if (item.UiCategoryId is 44 or 46 || item.SearchCategoryId is 43 or 45) return item.SearchCategoryId == 45 ? Food : Potions;
        if (item.UiCategoryId is 58 or 83 || item.SearchCategoryId == 57) return Materia;
        if (item.UiCategoryId == 59 || item.SearchCategoryId == 58) return Crystals;
        if (item.UiCategoryId == 55 || item.SearchCategoryId == 54) return Dyes;
        if (item.UiCategoryId is 57 or >= 64 and <= 80 or 82 or 95 || item.SearchCategoryId is 56 or >= 65 and <= 72 or 81 or 82) return Housing;
        if (item.UiCategoryId is 81 or 86 or 94 || item.SearchCategoryId is 75 or 80 or 90) return Unlockables;
        if (item.UiCategoryId == 45 || item.SearchCategoryId == 44) return FishingMaterials;
        if (item.UiCategoryId is 47 or 48 || item.SearchCategoryId is 46 or 47) return CraftingMaterials;
        if (item.UiCategoryId is 49 or >= 50 and <= 54 or 56 or 60 or >= 90 and <= 93 or >= 101 and <= 104 || item.SearchCategoryId is 48 or >= 49 and <= 53 or 55 or 59 or 79) return Materials;
        return Other;
    }
}
