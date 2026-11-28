using System.Numerics;
using AlxBag.Core;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using Dalamud.Interface.Textures;
using Dalamud.Plugin.Services;
using Dalamud.Utility;

namespace AlxBag.Windows;

internal sealed class ConfigWindow : NativeAwareWindow
{
    private readonly Plugin plugin;
    private readonly ITextureProvider textures;
    private string profileName = string.Empty;
    private BagPreferences Settings => plugin.Configuration.Settings;

    public ConfigWindow(Plugin plugin) : base("AlxBag · Settings###AlxBagConfig", plugin)
    {
        this.plugin = plugin;
        this.textures = Plugin.Textures;
        Size = new(660, 540);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new() { MinimumSize = new(500, 360), MaximumSize = new(float.MaxValue) };
    }

    public override void Draw()
    {
        ApplyNativeInputInheritance();
        if (!ImGui.BeginChild("settings-content", Vector2.Zero, false)) { ImGui.EndChild(); return; }
        ImGui.SetCursorPosX(Math.Max(ImGui.GetCursorPosX(), ImGui.GetContentRegionAvail().X - 92));
        if (ImGui.SmallButton("☕ Ko-fi")) Util.OpenLink("https://ko-fi.com/kichiro42");
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Support AlxBag on Ko-fi");
        ImGui.Separator();
        if (!ImGui.BeginTabBar("settings")) { ImGui.EndChild(); return; }
        if (ImGui.BeginTabItem("Appearance"))
        {
            DrawAppearance();
            ImGui.EndTabItem();
        }
        if (ImGui.BeginTabItem("Profiles"))
        {
            DrawProfiles();
            ImGui.EndTabItem();
        }
        if (ImGui.BeginTabItem("Categories & Rules"))
        {
            DrawRules();
            ImGui.EndTabItem();
        }
        if (ImGui.BeginTabItem("Retainer Categories"))
        {
            DrawRetainerRules();
            ImGui.EndTabItem();
        }
        if (ImGui.BeginTabItem("Search Help"))
        {
            DrawSearchHelp();
            ImGui.EndTabItem();
        }
        if (ImGui.BeginTabItem("About"))
        {
            DrawAbout();
            ImGui.EndTabItem();
        }
        ImGui.EndTabBar();
        ImGui.EndChild();
    }

    private void DrawAbout()
    {
        ImGui.Spacing();
        var iconPath = Path.Combine(Plugin.PluginInterface.AssemblyLocation.DirectoryName ?? string.Empty, "alxbag-icon.png");
        var icon = textures.GetFromFile(iconPath);
        if (icon.TryGetWrap(out var wrap, out _))
        {
            const float iconSize = 160f;
            ImGui.SetCursorPosX(Math.Max(ImGui.GetCursorPosX(), (ImGui.GetContentRegionAvail().X - iconSize) / 2f));
            ImGui.Image(wrap.Handle, new Vector2(iconSize, iconSize));
        }
        ImGui.TextColored(new Vector4(0.47f, 0.83f, 0.73f, 1), ProjectInfo.Name);
        ImGui.TextWrapped("A categorized inventory and Retainer view for Final Fantasy XIV Dalamud.");
        ImGui.Spacing();
        ImGui.Text($"Version: {ProjectInfo.Version}");
        ImGui.Text($"Developed by: {ProjectInfo.Author}");
        ImGui.Text($"Published by: {ProjectInfo.Publisher}");
        ImGui.Spacing();
        ImGui.TextWrapped("The original FFXIV inventory and Retainer windows remain visible and AlxBag can be positioned over them. Retainer items support right-click context actions in AlxBag; direct drag-and-drop, left-click use and double-click actions must be performed in the original Retainer window.");
        ImGui.Spacing();
        if (ImGui.Button("GitHub repository")) Util.OpenLink(ProjectInfo.GitHubUrl);
        ImGui.SameLine();
        if (ImGui.Button("☕ Ko-fi")) Util.OpenLink(ProjectInfo.KoFiUrl);
        ImGui.Separator();
        ImGui.TextColored(new Vector4(0.47f, 0.83f, 0.73f, 1), "Changelog");
        foreach (var release in ProjectInfo.Changelog)
        {
            ImGui.Spacing();
            ImGui.Text($"{release.Version} · {release.Date}");
            foreach (var change in release.Changes) ImGui.BulletText(change);
        }
    }

    private void DrawAppearance()
    {
        ImGui.Spacing();
        ImGui.TextColored(new Vector4(0.47f, 0.83f, 0.73f, 1), "Appearance");
        var layout = Settings.MinimalistMode ? 1 : 0;
        if (ImGui.Combo("Main view", ref layout, "Normal view\0Compact view\0"))
        { Settings.MinimalistMode = layout == 1; plugin.Save(); }
        var view = Settings.ViewMode switch { ViewMode.GridFreeSlots => 0, ViewMode.Grid => 1, ViewMode.List => 2, _ => 3 };
        if (ImGui.Combo("Display", ref view, "Grid\0Grid mini\0List\0List mini\0"))
        {
            Settings.ViewMode = view switch { 0 => ViewMode.GridFreeSlots, 1 => ViewMode.Grid, 2 => ViewMode.List, _ => ViewMode.ListMini };
            plugin.Save();
        }
        
        
        ImGui.Separator();
        ImGui.TextDisabled("Grid, list and list mini use the shared item scroll area.");
        var adaptive = Settings.AdaptiveCategories;
        if (ImGui.Checkbox("Largest category as anchor (Grid and Grid mini)", ref adaptive))
        {
            Settings.AdaptiveCategories = adaptive;
            plugin.Save();
        }
        ImGui.Spacing();
        var auto = Settings.AutoOpen;
        if (ImGui.Checkbox("Open with game inventory", ref auto)) { Settings.AutoOpen = auto; plugin.Save(); }
        var merge = Settings.MergeStacks;
        if (ImGui.Checkbox("Merge identical stacks", ref merge)) { Settings.MergeStacks = merge; plugin.Save(); }
        ImGui.TextDisabled("HQ/NQ remain separate; equipment and collectables remain individual.");
        var highlight = Settings.HighlightNew;
        if (ImGui.Checkbox("Highlight new items", ref highlight)) { Settings.HighlightNew = highlight; plugin.Save(); }
        var showPinned = Settings.ShowPinnedItems;
        if (ImGui.Checkbox("Show Pinned Items category", ref showPinned)) { Settings.ShowPinnedItems = showPinned; plugin.Save(); }
        var showRecent = Settings.ShowRecentItems;
        if (ImGui.Checkbox("Show Recent Items category", ref showRecent)) { Settings.ShowRecentItems = showRecent; plugin.Save(); }
        var size = Settings.IconSize;
        ImGui.SetNextItemWidth(260);
        if (ImGui.SliderInt("Icon size", ref size, 32, 80)) { Settings.IconSize = size; plugin.Save(); }
        ImGui.Spacing();
        ImGui.Separator();
        ImGui.TextWrapped("Right-click opens the FFXIV context menu. The corresponding game inventory must be open. For merged stacks, select the original slot first. AlxBag remains visible while the game menu is used. Double-click uses an item from your bags.");
        ImGui.Spacing();
        ImGui.TextWrapped("Drag an icon onto a category while holding Ctrl to permanently assign that item type. Ctrl+right-click → Assign category → Automatic removes the assignment. Favorites are also available under Ctrl+right-click.");
        ImGui.Spacing();
        ImGui.TextWrapped("Normal dragging hands the item to the game, for example for a hotbar. The original inventory containing the item must be open. AlxBag remains visible while dragging; release or Escape cancels the operation. The game decides which items can be placed on hotbars.");
        ImGui.Spacing();
        if (ImGui.Button("Expand all categories")) { Settings.CollapsedCategories.Clear(); plugin.Save(); }
        if (ImGui.Button("Reset manual assignments")) ImGui.OpenPopup("resetassignments");
        if (ImGui.BeginPopup("resetassignments"))
        {
            ImGui.TextUnformatted($"Reset {Settings.CategoryOverrides.Count} assignments?");
            if (ImGui.Button("Reset")) { Settings.CategoryOverrides.Clear(); plugin.Save(); ImGui.CloseCurrentPopup(); }
            ImGui.SameLine();
            if (ImGui.Button("Cancel")) ImGui.CloseCurrentPopup();
            ImGui.EndPopup();
        }
    }

    private void DrawProfiles()
    {
        ImGui.TextColored(new Vector4(0.47f, 0.83f, 0.73f, 1), "Profiles");
        var names = plugin.Configuration.Profiles.Keys.OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase).ToArray();
        var active = Array.IndexOf(names, plugin.Configuration.ActiveProfile);
        if (active < 0) active = 0;
        ImGui.SetNextItemWidth(260);
        if (ImGui.Combo("Active profile", ref active, string.Join("\0", names) + "\0"))
        {
            plugin.Configuration.SwitchProfile(names[active]);
            plugin.Save();
        }
        ImGui.SameLine();
        if (ImGui.Button("Duplicate"))
        {
            profileName = $"{plugin.Configuration.ActiveProfile} Copy";
            ImGui.OpenPopup("create-profile");
        }
        ImGui.SameLine();
        ImGui.BeginDisabled(plugin.Configuration.ActiveProfile == "Default");
        if (ImGui.Button("Rename")) { profileName = plugin.Configuration.ActiveProfile; ImGui.OpenPopup("rename-profile"); }
        ImGui.SameLine();
        if (ImGui.Button("Delete")) ImGui.OpenPopup("delete-profile");
        ImGui.EndDisabled();

        if (ImGui.BeginPopup("create-profile"))
        {
            ImGui.TextUnformatted("Create profile from current settings");
            ImGui.InputText("Profile name", ref profileName, 80);
            if (ImGui.Button("Create") && !string.IsNullOrWhiteSpace(profileName) && !plugin.Configuration.Profiles.ContainsKey(profileName)) { plugin.Configuration.AddProfile(profileName.Trim(), true); plugin.Configuration.SwitchProfile(profileName.Trim()); plugin.Save(); ImGui.CloseCurrentPopup(); }
            ImGui.SameLine(); if (ImGui.Button("Cancel")) ImGui.CloseCurrentPopup();
            ImGui.EndPopup();
        }
        if (ImGui.BeginPopup("rename-profile"))
        {
            ImGui.TextUnformatted("Rename active profile");
            ImGui.InputText("New name", ref profileName, 80);
            if (ImGui.Button("Rename") && !string.IsNullOrWhiteSpace(profileName) && !plugin.Configuration.Profiles.ContainsKey(profileName.Trim())) { var old = plugin.Configuration.ActiveProfile; plugin.Configuration.RenameProfile(old, profileName.Trim()); plugin.Save(); ImGui.CloseCurrentPopup(); }
            ImGui.SameLine(); if (ImGui.Button("Cancel")) ImGui.CloseCurrentPopup();
            ImGui.EndPopup();
        }
        if (ImGui.BeginPopup("delete-profile"))
        {
            ImGui.TextWrapped($"Delete profile '{plugin.Configuration.ActiveProfile}'?");
            if (ImGui.Button("Delete")) { var old = plugin.Configuration.ActiveProfile; plugin.Configuration.SwitchProfile("Default"); plugin.Configuration.RemoveProfile(old); plugin.Save(); ImGui.CloseCurrentPopup(); }
            ImGui.SameLine(); if (ImGui.Button("Cancel")) ImGui.CloseCurrentPopup();
            ImGui.EndPopup();
        }
        ImGui.TextDisabled("Each profile has independent layout, categories, rules, favorites, pinned items and Retainer settings.");
    }

    private void DrawRules()
        => DrawCategoryRules(Settings, "Main inventory");

    private void DrawRetainerRules()
    {
        var profile = Settings.RetainerCategories!;
        var separate = Settings.SeparateRetainerCategories;
        if (ImGui.Checkbox("Use separate Retainer categories", ref separate))
        {
            Settings.SeparateRetainerCategories = separate;
            plugin.Save();
        }
        ImGui.BeginDisabled(!Settings.SeparateRetainerCategories);
        ImGui.TextDisabled("When disabled, Retainers use the main inventory categories and rules.");
        DrawCategoryRules(profile, "Retainer");
        ImGui.EndDisabled();
    }

    private void DrawCategoryRules(BagPreferences target, string profileName)
    {
        ImGui.TextUnformatted($"Built-in categories · {profileName}");
        ImGui.TextDisabled("Rename or disable automatic categories. Disabled items are placed in Other.");
        for (var index = 0; index < BuiltInCategories.All.Count; index++)
        {
            var category = BuiltInCategories.All[index];
            if (category.Id == BuiltInCategories.Other.Id) continue;
            ImGui.PushID($"builtin_{category.Id}");
            var enabled = !target.DisabledCategories.Contains(category.Id);
            if (ImGui.Checkbox("##enabled", ref enabled))
            {
                if (enabled) target.DisabledCategories.Remove(category.Id); else target.DisabledCategories.Add(category.Id);
                plugin.Save();
            }
            ImGui.SameLine();
            var name = target.CategoryNames.GetValueOrDefault(category.Id, category.Name);
            if (ImGui.InputText("##name", ref name, 80)) { target.CategoryNames[category.Id] = name; plugin.Save(); }
            ImGui.PopID();
        }
        ImGui.Separator();
        ImGui.TextWrapped("Priority: manual assignment → first matching custom rule → favorites → automatic category. An empty rule allows manual assignments only.");
        ImGui.Spacing();
        if (ImGui.Button("+ Custom category"))
        {
            target.CustomCategories.Add(new CategoryRule());
            plugin.Save();
        }
        ImGui.SameLine();
        ImGui.TextDisabled($"{target.CustomCategories.Count} custom categories");
        for (var index = 0; index < target.CustomCategories.Count; index++)
        {
            var rule = target.CustomCategories[index];
            ImGui.PushID(rule.Id);
            ImGui.Separator();
            var enabled = rule.Enabled;
            if (ImGui.Checkbox("Enabled", ref enabled)) { rule.Enabled = enabled; plugin.Save(); }
            ImGui.SameLine();
            if (ImGui.SmallButton("Delete"))
            {
                target.CustomCategories.RemoveAt(index);
                foreach (var key in target.CategoryOverrides.Where(p => p.Value == rule.Id).Select(p => p.Key).ToArray()) target.CategoryOverrides.Remove(key);
                target.CollapsedCategories.Remove(rule.Id);
                plugin.Save(); ImGui.PopID(); break;
            }
            var name = rule.Name;
            ImGui.SetNextItemWidth(-70);
            if (ImGui.InputText("Category name##category_name", ref name, 80))
            {
                rule.Name = name;
                plugin.Save();
            }
            rule.Rules ??= [];
            if (rule.Rules.Count == 0) rule.Rules.Add(rule.Query);
            for (var ruleIndex = 0; ruleIndex < rule.Rules.Count; ruleIndex++)
            {
                var query = rule.Rules[ruleIndex];
                ImGui.SetNextItemWidth(-120);
                if (ImGui.InputTextWithHint($"Rule {ruleIndex + 1}##rule_{ruleIndex}", "e.g. name:\"AAC Illustrated\"", ref query, 512))
                {
                    rule.Rules[ruleIndex] = query;
                    rule.Query = rule.Rules[0];
                    plugin.Save();
                }
                ImGui.SameLine();
                if (ImGui.SmallButton($"+##add_rule_{ruleIndex}"))
                {
                    rule.Rules.Insert(ruleIndex + 1, string.Empty);
                    plugin.Save();
                    break;
                }
                ImGui.SameLine();
                if (ImGui.SmallButton($"-##remove_rule_{ruleIndex}") && rule.Rules.Count > 1)
                {
                    rule.Rules.RemoveAt(ruleIndex);
                    rule.Query = rule.Rules[0];
                    plugin.Save();
                    break;
                }
            }
            ImGui.PopID();
            ImGui.Spacing();
        }
    }

    private static void DrawSearchHelp()
    {
        ImGui.TextWrapped("All search terms are combined with AND. Names and categories come from your game language. Search is case-insensitive.");
        ImGui.Spacing();
        string[] examples =
        [
            "Mythril                 Name or category contains Mythril",
            "\"Holy Rainbow\"        Exact phrase",
            "hq / nq                 High / normal quality",
            "favorite                Marked as favorite",
            "new                     Recently added",
            "collectable             Collectable items",
            "-collectable            Exclude collectable items",
            "source:bags             Normal bags",
            "source:armory           Armoury",
            "source:equipped         Equipped gear",
            "source:saddlebag         Chocobo saddlebag",
            "source:premium          Premium saddlebag",
            "id:10                   Specific item ID",
            "ilvl:>=600              Item level at least 600",
            "category:Materia        Game category contains Materia",
            "hq -favorite            HQ and not a favorite",
        ];
        foreach (var example in examples) ImGui.TextUnformatted(example);
        ImGui.Spacing();
        ImGui.TextWrapped("The same syntax applies to custom category rules. The first matching rule wins; you can change their order. Manual assignments remain independent.");
    }
}
