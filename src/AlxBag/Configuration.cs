using AlxBag.Core;
using Dalamud.Configuration;

namespace AlxBag;

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;
    public BagPreferences Settings { get; set; } = new();

    public void Normalize()
    {
        Settings ??= new();
        Settings.IncludedSources ??= [InventorySource.Bags];
        Settings.Favorites ??= [];
        Settings.CategoryOverrides ??= [];
        Settings.CustomCategories ??= [];
        Settings.CollapsedCategories ??= [];
        Settings.CustomCategories = Settings.CustomCategories.Where(c => c is not null).ToList();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var category in Settings.CustomCategories)
        {
            if (string.IsNullOrWhiteSpace(category.Id) || !ids.Add(category.Id) ||
                BuiltInCategories.All.Any(c => c.Id == category.Id))
            {
                category.Id = Guid.NewGuid().ToString("N");
                ids.Add(category.Id);
            }
            category.Name = string.IsNullOrWhiteSpace(category.Name) ? "Eigene Kategorie" : category.Name;
            category.Query ??= string.Empty;
        }
        Settings.IconSize = Math.Clamp(Settings.IconSize, 32, 80);
        if (!Enum.IsDefined(Settings.SortMode)) Settings.SortMode = SortMode.Name;
        if (!Enum.IsDefined(Settings.ViewMode)) Settings.ViewMode = ViewMode.Grid;
    }
}
