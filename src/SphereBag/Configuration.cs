using SphereBag.Core;
using Dalamud.Configuration;
using System.Text.Json;

namespace SphereBag;

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;
    public BagPreferences Settings { get; set; } = new();
    public Dictionary<string, BagPreferences> Profiles { get; set; } = [];
    public string ActiveProfile { get; set; } = "Default";
    public float NativeConfigWindowWidth { get; set; } = 760;
    public float NativeConfigWindowHeight { get; set; } = 580;

    public void Normalize()
    {
        Settings ??= new();
        Profiles ??= [];
        ActiveProfile = string.IsNullOrWhiteSpace(ActiveProfile) ? "Default" : ActiveProfile.Trim();
        if (Profiles.Count == 0) Profiles["Default"] = Clone(Settings);
        if (!Profiles.ContainsKey(ActiveProfile)) ActiveProfile = Profiles.ContainsKey("Default") ? "Default" : Profiles.Keys.First();
        Settings = Profiles[ActiveProfile];
        NativeConfigWindowWidth = Math.Clamp(NativeConfigWindowWidth, 740, 1400);
        NativeConfigWindowHeight = Math.Clamp(NativeConfigWindowHeight, 480, 1000);
        NormalizePreferences(Settings);
        foreach (var profile in Profiles.Values) NormalizePreferences(profile);
    }

    public void SwitchProfile(string name)
    {
        if (!Profiles.ContainsKey(name)) throw new ArgumentException("Unknown profile.", nameof(name));
        Profiles[ActiveProfile] = Settings;
        ActiveProfile = name;
        Settings = Profiles[name];
        NormalizePreferences(Settings);
    }

    public void AddProfile(string name, bool copyCurrent)
    {
        if (string.IsNullOrWhiteSpace(name) || Profiles.ContainsKey(name)) throw new ArgumentException("Profile name is empty or already exists.", nameof(name));
        Profiles[name] = copyCurrent ? Clone(Settings) : new BagPreferences();
        NormalizePreferences(Profiles[name]);
    }

    public void RemoveProfile(string name)
    {
        if (name == "Default" || name == ActiveProfile || !Profiles.Remove(name)) throw new InvalidOperationException("The default or active profile cannot be removed.");
    }

    public void RenameProfile(string oldName, string newName)
    {
        if (oldName == "Default" || string.IsNullOrWhiteSpace(newName) || Profiles.ContainsKey(newName) || !Profiles.Remove(oldName, out var profile)) throw new InvalidOperationException("This profile cannot be renamed.");
        Profiles[newName] = profile;
        if (ActiveProfile == oldName) ActiveProfile = newName;
    }

    private static BagPreferences Clone(BagPreferences source) => JsonSerializer.Deserialize<BagPreferences>(JsonSerializer.Serialize(source)) ?? new();

    private static void NormalizePreferences(BagPreferences settings)
    {
        settings.IncludedSources ??= [InventorySource.Bags];
        settings.Favorites ??= [];
        settings.CategoryOverrides ??= [];
        settings.CustomCategories ??= [];
        settings.BuiltInCategoryRules ??= [];
        settings.CategoryPriorityOrder ??= [];
        settings.CollapsedCategories ??= [];
        settings.CategoryNames ??= [];
        settings.DisabledCategories ??= [];
        settings.FooterCurrencies = CurrencyIds.NormalizeSelection(settings.FooterCurrencies);
        settings.RetainerCategories ??= new() { IsRetainerProfile = true };
        settings.RetainerCategories.IsRetainerProfile = true;
        settings.RetainerCategories.BuiltInCategoryRules ??= [];
        settings.RetainerCategories.CategoryPriorityOrder ??= [];
        settings.CustomCategories = settings.CustomCategories.Where(c => c is not null).ToList();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var category in settings.CustomCategories)
        {
            if (string.IsNullOrWhiteSpace(category.Id) || !ids.Add(category.Id) || BuiltInCategories.All.Any(c => c.Id == category.Id))
            { category.Id = Guid.NewGuid().ToString("N"); ids.Add(category.Id); }
            category.Name = string.IsNullOrWhiteSpace(category.Name) ? "New category" : category.Name;
            category.Query ??= string.Empty;
            category.Rules ??= [];
            if (category.Rules.Count == 0 && !string.IsNullOrWhiteSpace(category.Query)) category.Rules.Add(category.Query);
        }
        settings.SetNativeWindowSize(InventorySource.Bags, new(settings.NativeWindowWidth, settings.NativeWindowHeight));
        settings.InitializeNativeStorageWindowSizes();
        settings.NativeSidebarWidth = Math.Clamp(settings.NativeSidebarWidth, 140, 320);
        settings.SetNativeWindowView(InventorySource.Bags, settings.GetNativeWindowView(InventorySource.Bags));
        settings.InitializeNativeStorageWindowViews();
    }
}
