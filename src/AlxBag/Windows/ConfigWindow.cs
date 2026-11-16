using System.Numerics;
using AlxBag.Core;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace AlxBag.Windows;

internal sealed class ConfigWindow : NativeAwareWindow
{
    private readonly Plugin plugin;
    private BagPreferences Settings => plugin.Configuration.Settings;

    public ConfigWindow(Plugin plugin) : base("AlxBag · Settings###AlxBagConfig", plugin)
    {
        this.plugin = plugin;
        Size = new(660, 540);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new() { MinimumSize = new(500, 360), MaximumSize = new(float.MaxValue) };
    }

    public override void Draw()
    {
        ApplyNativeInputInheritance();
        if (!ImGui.BeginChild("settings-content", Vector2.Zero, false)) { ImGui.EndChild(); return; }
        if (!ImGui.BeginTabBar("settings")) { ImGui.EndChild(); return; }
        if (ImGui.BeginTabItem("Appearance"))
        {
            DrawAppearance();
            ImGui.EndTabItem();
        }
        if (ImGui.BeginTabItem("Categories & Rules"))
        {
            DrawRules();
            ImGui.EndTabItem();
        }
        if (ImGui.BeginTabItem("Search Help"))
        {
            DrawSearchHelp();
            ImGui.EndTabItem();
        }
        ImGui.EndTabBar();
        ImGui.EndChild();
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

    private void DrawRules()
    {
        ImGui.TextUnformatted("Built-in categories");
        ImGui.TextDisabled("Rename, disable or reorder automatic categories. Disabled items are placed in Other.");
        for (var index = 0; index < BuiltInCategories.All.Count; index++)
        {
            var category = BuiltInCategories.All[index];
            if (category.Id == BuiltInCategories.Other.Id) continue;
            ImGui.PushID($"builtin_{category.Id}");
            var enabled = !Settings.DisabledCategories.Contains(category.Id);
            if (ImGui.Checkbox("##enabled", ref enabled))
            {
                if (enabled) Settings.DisabledCategories.Remove(category.Id); else Settings.DisabledCategories.Add(category.Id);
                plugin.Save();
            }
            ImGui.SameLine();
            var name = Settings.CategoryNames.GetValueOrDefault(category.Id, category.Name);
            if (ImGui.InputText("##name", ref name, 80)) { Settings.CategoryNames[category.Id] = name; plugin.Save(); }
            ImGui.SameLine();
            if (ImGui.SmallButton("Up") && index > 0)
            {
                Settings.CategoryOrder = BuiltInCategories.All.Select(c => c.Id).ToList();
                (Settings.CategoryOrder[index], Settings.CategoryOrder[index - 1]) = (Settings.CategoryOrder[index - 1], Settings.CategoryOrder[index]);
                plugin.Save();
            }
            ImGui.SameLine();
            if (ImGui.SmallButton("Down") && index < BuiltInCategories.All.Count - 1)
            {
                Settings.CategoryOrder = BuiltInCategories.All.Select(c => c.Id).ToList();
                (Settings.CategoryOrder[index], Settings.CategoryOrder[index + 1]) = (Settings.CategoryOrder[index + 1], Settings.CategoryOrder[index]);
                plugin.Save();
            }
            ImGui.PopID();
        }
        ImGui.Separator();
        ImGui.TextWrapped("Priority: manual assignment → first matching custom rule → favorites → automatic category. An empty rule allows manual assignments only.");
        ImGui.Spacing();
        if (ImGui.Button("+ Custom category"))
        {
            Settings.CustomCategories.Add(new CategoryRule());
            plugin.Save();
        }
        ImGui.SameLine();
        ImGui.TextDisabled($"{Settings.CustomCategories.Count} custom categories");
        for (var index = 0; index < Settings.CustomCategories.Count; index++)
        {
            var rule = Settings.CustomCategories[index];
            ImGui.PushID(rule.Id);
            ImGui.Separator();
            var enabled = rule.Enabled;
            if (ImGui.Checkbox("Enabled", ref enabled)) { rule.Enabled = enabled; plugin.Save(); }
            ImGui.SameLine();
            if (ImGui.SmallButton("Move up") && index > 0)
            {
                (Settings.CustomCategories[index - 1], Settings.CustomCategories[index]) = (rule, Settings.CustomCategories[index - 1]);
                plugin.Save(); ImGui.PopID(); break;
            }
            ImGui.SameLine();
            if (ImGui.SmallButton("Move down") && index < Settings.CustomCategories.Count - 1)
            {
                (Settings.CustomCategories[index + 1], Settings.CustomCategories[index]) = (rule, Settings.CustomCategories[index + 1]);
                plugin.Save(); ImGui.PopID(); break;
            }
            ImGui.SameLine();
            if (ImGui.SmallButton("Delete"))
            {
                Settings.CustomCategories.RemoveAt(index);
                foreach (var key in Settings.CategoryOverrides.Where(p => p.Value == rule.Id).Select(p => p.Key).ToArray()) Settings.CategoryOverrides.Remove(key);
                Settings.CollapsedCategories.Remove(rule.Id);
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
