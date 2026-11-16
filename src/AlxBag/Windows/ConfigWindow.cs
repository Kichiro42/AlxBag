using System.Numerics;
using AlxBag.Core;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace AlxBag.Windows;

internal sealed class ConfigWindow : NativeAwareWindow
{
    private readonly Plugin plugin;
    private BagPreferences Settings => plugin.Configuration.Settings;

    public ConfigWindow(Plugin plugin) : base("AlxBag · Einstellungen###AlxBagConfig", plugin)
    {
        this.plugin = plugin;
        Size = new(660, 540);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new() { MinimumSize = new(500, 360), MaximumSize = new(float.MaxValue) };
    }

    public override void Draw()
    {
        ApplyNativeInputInheritance();
        if (!ImGui.BeginTabBar("settings")) return;
        if (ImGui.BeginTabItem("Ansicht"))
        {
            DrawAppearance();
            ImGui.EndTabItem();
        }
        if (ImGui.BeginTabItem("Kategorien & Regeln"))
        {
            DrawRules();
            ImGui.EndTabItem();
        }
        if (ImGui.BeginTabItem("Suchhilfe"))
        {
            DrawSearchHelp();
            ImGui.EndTabItem();
        }
        ImGui.EndTabBar();
    }

    private void DrawAppearance()
    {
        ImGui.Spacing();
        ImGui.TextColored(new Vector4(0.47f, 0.83f, 0.73f, 1), "Ansicht");
        var layout = Settings.MinimalistMode ? 1 : 0;
        if (ImGui.Combo("Hauptansicht", ref layout, "Normale Ansicht\0Kompaktansicht\0"))
        { Settings.MinimalistMode = layout == 1; plugin.Save(); }
        var view = (int)Settings.ViewMode;
        if (ImGui.Combo("Darstellung", ref view, "Raster\0Liste\0")) { Settings.ViewMode = (ViewMode)view; plugin.Save(); }
        var adaptive = Settings.AdaptiveCategories ? 1 : 0;
        if (ImGui.Combo("Kategorienlayout", ref adaptive, "Feste Spalten\0Größte Kategorie als Anker\0")) { Settings.AdaptiveCategories = adaptive == 1; plugin.Save(); }
        var alphabetical = Settings.AlphabeticalCategories;
        if (ImGui.Checkbox("Kategorien alphabetisch anordnen", ref alphabetical)) { Settings.AlphabeticalCategories = alphabetical; plugin.Save(); }
        ImGui.Separator();
        ImGui.TextDisabled("Die kompakte Ansicht bündelt Kategorien wie ein modernes Taschen-Addon. Das Kategorienlayout nutzt den freien Platz dynamisch.");
        ImGui.TextDisabled("Ordnet Kategorien je nach Platz in mehreren Spalten an (funktioniert in beiden Ansichten).");
        ImGui.Spacing();
        var auto = Settings.AutoOpen;
        if (ImGui.Checkbox("Mit dem Spielinventar öffnen", ref auto)) { Settings.AutoOpen = auto; plugin.Save(); }
        var merge = Settings.MergeStacks;
        if (ImGui.Checkbox("Gleiche Stapel in der Ansicht zusammenfassen", ref merge)) { Settings.MergeStacks = merge; plugin.Save(); }
        ImGui.TextDisabled("HQ/NQ bleiben getrennt; Ausrüstung und Sammlerstücke bleiben einzeln.");
        var highlight = Settings.HighlightNew;
        if (ImGui.Checkbox("Neue Gegenstände hervorheben", ref highlight)) { Settings.HighlightNew = highlight; plugin.Save(); }
        var size = Settings.IconSize;
        ImGui.SetNextItemWidth(260);
        if (ImGui.SliderInt("Symbolgröße", ref size, 32, 80)) { Settings.IconSize = size; plugin.Save(); }
        ImGui.Spacing();
        ImGui.Separator();
        ImGui.TextWrapped("Rechtsklick öffnet das FFXIV-Kontextmenü. Dafür muss das zugehörige Spielinventar geöffnet sein. Bei zusammengefassten Stapeln wählst du zuerst den ursprünglichen Platz. AlxBag bleibt dabei sichtbar und lässt die Bedienung des Spielmenüs durch. Doppelklick benutzt einen verwendbaren Gegenstand aus deinen Taschen.");
        ImGui.Spacing();
        ImGui.TextWrapped("Ziehe ein Symbol mit gedrückter Strg-Taste auf eine Kategorie, um diesen Itemtyp dauerhaft zuzuordnen. Strg+Rechtsklick → Kategorie zuweisen → Automatisch hebt die Zuordnung auf. Favoriten findest du ebenfalls unter Strg+Rechtsklick.");
        ImGui.Spacing();
        ImGui.TextWrapped("Normales Ziehen übergibt den Gegenstand an das Spiel, beispielsweise für eine Hotbar. Das Originalinventar mit dem Gegenstand muss geöffnet sein. AlxBag bleibt während des Ziehens sichtbar; loslassen oder Escape beendet den Vorgang. Welche Gegenstände auf Hotbars passen, entscheidet das Spiel.");
        ImGui.Spacing();
        if (ImGui.Button("Alle Kategorien aufklappen")) { Settings.CollapsedCategories.Clear(); plugin.Save(); }
        if (ImGui.Button("Manuelle Zuordnungen zurücksetzen")) ImGui.OpenPopup("resetassignments");
        if (ImGui.BeginPopup("resetassignments"))
        {
            ImGui.TextUnformatted($"{Settings.CategoryOverrides.Count} Zuordnungen zurücksetzen?");
            if (ImGui.Button("Zurücksetzen")) { Settings.CategoryOverrides.Clear(); plugin.Save(); ImGui.CloseCurrentPopup(); }
            ImGui.SameLine();
            if (ImGui.Button("Abbrechen")) ImGui.CloseCurrentPopup();
            ImGui.EndPopup();
        }
    }

    private void DrawRules()
    {
        ImGui.TextWrapped("Priorität: manuelle Zuordnung → erste passende eigene Regel → Favoriten → automatische Kategorie. Eine leere Regel erlaubt ausschließlich manuelle Zuordnungen.");
        ImGui.Spacing();
        if (ImGui.Button("+ Eigene Kategorie"))
        {
            Settings.CustomCategories.Add(new CategoryRule());
            plugin.Save();
        }
        ImGui.SameLine();
        ImGui.TextDisabled($"{Settings.CustomCategories.Count} eigene Kategorien");
        if (!ImGui.BeginChild("rules", Vector2.Zero, false)) { ImGui.EndChild(); return; }
        for (var index = 0; index < Settings.CustomCategories.Count; index++)
        {
            var rule = Settings.CustomCategories[index];
            ImGui.PushID(rule.Id);
            ImGui.Separator();
            var enabled = rule.Enabled;
            if (ImGui.Checkbox("Aktiv", ref enabled)) { rule.Enabled = enabled; plugin.Save(); }
            ImGui.SameLine();
            if (ImGui.SmallButton("Nach oben") && index > 0)
            {
                (Settings.CustomCategories[index - 1], Settings.CustomCategories[index]) = (rule, Settings.CustomCategories[index - 1]);
                plugin.Save(); ImGui.PopID(); break;
            }
            ImGui.SameLine();
            if (ImGui.SmallButton("Nach unten") && index < Settings.CustomCategories.Count - 1)
            {
                (Settings.CustomCategories[index + 1], Settings.CustomCategories[index]) = (rule, Settings.CustomCategories[index + 1]);
                plugin.Save(); ImGui.PopID(); break;
            }
            ImGui.SameLine();
            if (ImGui.SmallButton("Löschen"))
            {
                Settings.CustomCategories.RemoveAt(index);
                foreach (var key in Settings.CategoryOverrides.Where(p => p.Value == rule.Id).Select(p => p.Key).ToArray()) Settings.CategoryOverrides.Remove(key);
                Settings.CollapsedCategories.Remove(rule.Id);
                plugin.Save(); ImGui.PopID(); break;
            }
            var name = rule.Name;
            ImGui.SetNextItemWidth(-70);
            if (ImGui.InputText("Name", ref name, 80)) { rule.Name = name; plugin.Save(); }
            var query = rule.Query;
            ImGui.SetNextItemWidth(-70);
            if (ImGui.InputTextWithHint("Regel", "z. B. hq ilvl:>=600 oder category:Materia", ref query, 512)) { rule.Query = query; plugin.Save(); }
            ImGui.PopID();
            ImGui.Spacing();
        }
        ImGui.EndChild();
    }

    private static void DrawSearchHelp()
    {
        ImGui.TextWrapped("Alle Suchbegriffe werden mit UND verknüpft. Namen und Kategorien stammen aus deiner Spielsprache. Groß- und Kleinschreibung spielt keine Rolle.");
        ImGui.Spacing();
        string[] examples =
        [
            "Mythril                 Name oder Kategorie enthält Mythril",
            "\"Heiliger Regenbogen\"   Zusammenhängender Ausdruck",
            "hq / nq                 Hohe / normale Qualität",
            "favorite                Als Favorit markiert",
            "new                     Neu hinzugekommen",
            "collectable             Sammlerstücke",
            "-collectable            Sammlerstücke ausschließen",
            "source:bags             Normales Inventar",
            "source:armory           Arsenal",
            "source:equipped         Angelegte Ausrüstung",
            "source:saddlebag         Chocobo-Satteltasche",
            "source:premium          Premium-Satteltasche",
            "id:10                   Bestimmte Item-ID",
            "ilvl:>=600              Itemlevel mindestens 600",
            "category:Materia        Spielkategorie enthält Materia",
            "hq -favorite            HQ und kein Favorit",
        ];
        foreach (var example in examples) ImGui.TextUnformatted(example);
        ImGui.Spacing();
        ImGui.TextWrapped("Die gleiche Syntax gilt für eigene Kategorieregeln. Die erste passende Regel gewinnt; ihre Reihenfolge kannst du ändern. Manuelle Zuordnungen bleiben davon unabhängig.");
    }
}
