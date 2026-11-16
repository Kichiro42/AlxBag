using System.Numerics;
using AlxBag.Core;
using AlxBag.Services;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;

namespace AlxBag.Windows;

internal sealed class MainWindow : NativeAwareWindow, IDisposable
{
    private const string FreeSlotsCategory = "__free_slots";
    private readonly Plugin plugin;
    private readonly InventoryService inventory;
    private readonly ItemActions actions;
    private readonly NativeItemDrag nativeDrag;
    private readonly ITextureProvider textures;
    private readonly Action openConfig;
    private IReadOnlyList<BagGroup> groups = [];
    private int dirty = 1;
    private string search = string.Empty;
    private string? selectedCategory;
    private bool categoryDragGesture;
    private bool nativeDragAttempted;
    private bool lastInteractionWasDrag;
    private float adaptiveColumnWidth;
    private static readonly Vector4 Accent = new(0.47f, 0.83f, 0.73f, 1);
    private static readonly Vector4 Muted = new(0.63f, 0.67f, 0.73f, 1);
    private BagPreferences Settings => plugin.Configuration.Settings;

    public MainWindow(Plugin plugin, InventoryService inventory, ItemActions actions, NativeItemDrag nativeDrag,
        ITextureProvider textures, Action openConfig) : base("AlxBag###AlxBagMain", plugin)
    {
        this.plugin = plugin;
        this.inventory = inventory;
        this.actions = actions;
        this.nativeDrag = nativeDrag;
        this.textures = textures;
        this.openConfig = openConfig;
        Size = new(850, 640);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new() { MinimumSize = new(560, 360), MaximumSize = new(float.MaxValue) };
        inventory.Changed += Invalidate;
    }

    public void Invalidate() => Interlocked.Exchange(ref dirty, 1);
    public void SetSearch(string value) { search = value; Invalidate(); }
    public void Dispose() => inventory.Changed -= Invalidate;

    public override void Draw()
    {
        ApplyNativeInputInheritance();
        if (!Settings.MinimalistMode)
        {
            ImGui.TextColored(Accent, "ALXBAG");
            ImGui.SameLine();
            ImGui.TextDisabled("Deine Taschen. Dein System.");
            ImGui.SameLine(Math.Max(ImGui.GetCursorPosX(), ImGui.GetWindowWidth() - 135));
            if (ImGui.SmallButton("Einstellungen")) openConfig();
            ImGui.Spacing();
            DrawToolbar();
            DrawSources();
            DrawCapacitySummary();
        }
        else DrawMinimalToolbar();
        ImGui.Separator();

        if (!inventory.IsLoggedIn)
        {
            ImGui.TextWrapped("Melde dich mit einem Charakter an, um dein Inventar anzuzeigen.");
            return;
        }
        if (!inventory.IsReady)
        {
            ImGui.TextDisabled("Inventar wird eingelesen ...");
            if (inventory.Error is { } initialError) ImGui.TextWrapped(initialError);
            return;
        }
        if (Interlocked.Exchange(ref dirty, 0) != 0)
        {
            groups = Organizer.Build(inventory.Entries, Settings, search);
            if (Settings.AlphabeticalCategories)
                groups = groups.OrderBy(g => g.CategoryName, StringComparer.CurrentCultureIgnoreCase).ToArray();
            if (selectedCategory is not null && selectedCategory != FreeSlotsCategory && groups.All(g => g.CategoryId != selectedCategory) &&
                Settings.CustomCategories.All(c => c.Id != selectedCategory))
                selectedCategory = null;
        }

        var footerHeight = ImGui.GetTextLineHeightWithSpacing() * 3 + 12;
        if (!Settings.MinimalistMode && ImGui.BeginChild("categories", new Vector2(166, -footerHeight), true)) DrawSidebar();
        if (!Settings.MinimalistMode) { ImGui.EndChild(); ImGui.SameLine(); }
        if (ImGui.BeginChild(Settings.MinimalistMode ? "minimal-items" : "items", new Vector2(0, -footerHeight), false))
        {
            var shown = 0;
            var visible = groups.Where(g => selectedCategory is null || selectedCategory == g.CategoryId).ToArray();
            shown = visible.Sum(g => g.Items.Count);
            if (Settings.AdaptiveCategories && visible.Length > 0) DrawAdaptiveGroups(visible);
            else foreach (var group in visible) DrawGroup(group);
            if (shown == 0 && selectedCategory != FreeSlotsCategory)
            {
                ImGui.Spacing();
                ImGui.TextColored(Muted, "Keine passenden Gegenstände.");
                ImGui.TextWrapped("Prüfe die Suche und die ausgewählten Taschen. Satteltaschen werden verfügbar, sobald das Spiel sie geladen hat.");
                if (ImGui.Button("Suche zurücksetzen")) SetSearch(string.Empty);
            }
            DrawEmptySlots();
        }
        ImGui.EndChild();

        ImGui.Separator();
        var visibleGroups = groups.Where(g => selectedCategory is null || selectedCategory == g.CategoryId).ToArray();
        var stackCount = visibleGroups.Sum(g => g.Items.Count);
        var slotCount = visibleGroups.Sum(g => g.Items.Sum(i => i.Slots.Count));
        if (selectedCategory == FreeSlotsCategory) ImGui.TextDisabled($"{CountFreeSlots()} freie Plätze in den ausgewählten, geladenen Quellen");
        else ImGui.TextDisabled($"{stackCount} Einträge · {slotCount} belegte Plätze in der Auswahl");
        var error = inventory.Error ?? (lastInteractionWasDrag ? nativeDrag.Error : actions.Error);
        if (error is not null) ImGui.TextWrapped(error);
        else ImGui.TextWrapped("Rechtsklick: Spielmenü · Doppelklick: Benutzen · Ziehen: Hotbar · Strg+Rechtsklick / Strg+Ziehen: Ordnen");
    }

    // Masonry layout: each category starts below the currently shortest column,
    // so small categories do not reserve a full row of empty space.
    private void DrawAdaptiveGroups(IReadOnlyList<BagGroup> visible)
    {
        var columns = Math.Clamp((int)(ImGui.GetContentRegionAvail().X / 250f), 1, 5);
        var width = ImGui.GetContentRegionAvail().X;
        var columnWidth = (width - (columns - 1) * 8f) / columns;
        var ordered = visible.OrderByDescending(g => g.Items.Count).ThenBy(g => g.CategoryName, StringComparer.CurrentCulture).ToArray();
        var buckets = Enumerable.Range(0, columns).Select(_ => new List<BagGroup>()).ToArray();
        var heights = new float[columns];
        foreach (var group in ordered)
        {
            var target = Array.IndexOf(heights, heights.Min());
            buckets[target].Add(group);
            var rows = Math.Max(1, (int)Math.Ceiling(group.Items.Count / Math.Max(1f, columnWidth / (Settings.IconSize + 4f))));
            heights[target] += 30f + rows * (Settings.IconSize + 4f) + 12f;
        }
        for (var column = 0; column < columns; column++)
        {
            if (column > 0) ImGui.SameLine(0, 8);
            // One fixed buffer per column prevents the last row from being clipped
            // when ImGui rounds the available width differently than our estimate.
            var estimatedHeight = heights[column] + 36f;
            if (!ImGui.BeginChild($"adaptive-column-{column}", new Vector2(columnWidth, estimatedHeight), false)) { ImGui.EndChild(); continue; }
            adaptiveColumnWidth = columnWidth;
            foreach (var group in buckets[column]) DrawGroup(group);
            ImGui.EndChild();
        }
        adaptiveColumnWidth = 0;
    }

    private void DrawMinimalToolbar()
    {
        ImGui.SetNextItemWidth(Math.Max(180, ImGui.GetContentRegionAvail().X - 150));
        if (ImGui.InputTextWithHint("##minimal-search", "Suchen ...", ref search, 512)) Invalidate();
        ImGui.SameLine();
        if (ImGui.SmallButton("...") ) ImGui.OpenPopup("minimal-options");
        if (ImGui.BeginPopup("minimal-options"))
        {
            var mode = Settings.MinimalistMode;
            if (ImGui.MenuItem("Minimalistische Ansicht", "", ref mode)) { Settings.MinimalistMode = mode; plugin.Save(); }
            ImGui.Separator();
            foreach (var source in Enum.GetValues<InventorySource>())
            {
                var enabled = Settings.IncludedSources.Contains(source);
                if (ImGui.MenuItem(SourceName(source), "", enabled)) { if (enabled) Settings.IncludedSources.Remove(source); else Settings.IncludedSources.Add(source); plugin.Save(); inventory.RequestRefresh(); }
            }
            ImGui.Separator();
            if (ImGui.MenuItem("Einstellungen")) openConfig();
            if (ImGui.MenuItem("Neue Markierungen löschen")) inventory.ClearNew();
            ImGui.EndPopup();
        }
        ImGui.SameLine();
        ImGui.TextDisabled($"{groups.Sum(g => g.Items.Count)} Stapel · {CountFreeSlots()} freie Plätze");
    }

    private void DrawToolbar()
    {
        ImGui.SetNextItemWidth(Math.Max(160, ImGui.GetContentRegionAvail().X - 340));
        if (ImGui.InputTextWithHint("##search", "Suchen ... z. B. hq ilvl:>=600", ref search, 512)) Invalidate();
        ImGui.SameLine();
        var sort = (int)Settings.SortMode;
        ImGui.SetNextItemWidth(115);
        if (ImGui.Combo("##sort", ref sort, "Name\0Menge\0Itemlevel\0"))
        { Settings.SortMode = (SortMode)sort; plugin.Save(); }
        ImGui.SameLine();
        if (ImGui.Button(Settings.Descending ? "Ab##sortdir" : "Auf##sortdir"))
        { Settings.Descending = !Settings.Descending; plugin.Save(); }
        ImGui.SameLine();
        if (ImGui.Button(Settings.ViewMode == ViewMode.Grid ? "Liste" : "Raster"))
        { Settings.ViewMode = Settings.ViewMode == ViewMode.Grid ? ViewMode.List : ViewMode.Grid; plugin.Save(); }
        ImGui.SameLine();
        if (ImGui.Button("NEU löschen")) inventory.ClearNew();
    }

    private void DrawSources()
    {
        var first = true;
        foreach (var source in Enum.GetValues<InventorySource>())
        {
            if (!first) ImGui.SameLine();
            first = false;
            var enabled = Settings.IncludedSources.Contains(source);
            if (ImGui.Checkbox(SourceName(source), ref enabled))
            {
                if (enabled) Settings.IncludedSources.Add(source);
                else Settings.IncludedSources.Remove(source);
                plugin.Save();
                inventory.RequestRefresh();
            }
            if (ImGui.IsItemHovered())
            {
                ImGui.BeginTooltip();
                if (inventory.Capacity.TryGetValue(source, out var capacity))
                    ImGui.Text($"{Math.Max(0, capacity.Capacity - capacity.Used)} frei · {capacity.Used} / {capacity.Capacity} Plätze belegt");
                else ImGui.TextUnformatted("Noch nicht geladen oder nicht verfügbar. Zugehöriges Spielinventar öffnen.");
                ImGui.EndTooltip();
            }
        }
    }

    private void DrawCapacitySummary()
    {
        if (!inventory.IsLoggedIn || !inventory.IsReady) return;
        var availableWidth = ImGui.GetContentRegionAvail().X;
        var rowWidth = 0f;
        foreach (var source in Enum.GetValues<InventorySource>())
        {
            // Normal bag capacity stays visible even when another source/filter
            // is selected. Storage capacities are deliberately shown separately.
            if (source != InventorySource.Bags && !Settings.IncludedSources.Contains(source)) continue;
            string label;
            var color = Muted;
            if (inventory.Capacity.TryGetValue(source, out var capacity))
            {
                var free = Math.Max(0, capacity.Capacity - capacity.Used);
                label = $"{SourceName(source)}: {free} frei · {capacity.Used}/{capacity.Capacity} belegt";
                color = free == 0 ? new(1f, 0.40f, 0.35f, 1) :
                    free <= 10 ? new(1f, 0.78f, 0.35f, 1) : Accent;
            }
            else label = $"{SourceName(source)}: nicht geladen";
            var width = ImGui.CalcTextSize(label).X;
            if (rowWidth > 0 && rowWidth + 14 + width <= availableWidth)
            {
                ImGui.SameLine(0, 14);
                rowWidth += 14;
            }
            else rowWidth = 0;
            ImGui.TextColored(color, label);
            rowWidth += width;
            if (ImGui.IsItemHovered())
            {
                ImGui.BeginTooltip();
                ImGui.TextUnformatted("Tatsächliche Inventarplätze, unabhängig von Suche, Kategorien und zusammengefassten Stapeln.");
                ImGui.EndTooltip();
            }
        }
    }

    private void DrawSidebar()
    {
        ImGui.TextColored(Muted, "KATEGORIEN");
        if (ImGui.Selectable($"Alle ({groups.Sum(g => g.Items.Count)})", selectedCategory is null)) selectedCategory = null;
        foreach (var group in groups)
        {
            if (ImGui.Selectable($"{group.CategoryName} ({group.Items.Count})##{group.CategoryId}", selectedCategory == group.CategoryId))
                selectedCategory = group.CategoryId;
            AcceptCategoryDrop(group.CategoryId);
        }
        foreach (var custom in Settings.CustomCategories.Where(c => groups.All(g => g.CategoryId != c.Id)))
        {
            if (ImGui.Selectable($"{custom.Name} (0)##{custom.Id}", selectedCategory == custom.Id))
                selectedCategory = custom.Id;
            AcceptCategoryDrop(custom.Id);
        }
        ImGui.Separator();
        if (ImGui.Selectable($"Freie Plätze ({CountFreeSlots()})", selectedCategory == FreeSlotsCategory))
            selectedCategory = FreeSlotsCategory;
        ImGui.Spacing();
        if (ImGui.SmallButton("+ Kategorie")) openConfig();
        ImGui.Spacing();
        ImGui.TextWrapped("Eigene Regeln und die Reihenfolge der Kategorien findest du in den Einstellungen.");
    }

    private int CountFreeSlots() => inventory.Capacity
        .Where(p => Settings.IncludedSources.Contains(p.Key))
        .Sum(p => Math.Max(0, p.Value.Capacity - p.Value.Used));

    private void DrawEmptySlots()
    {
        foreach (var (source, capacity) in inventory.Capacity.OrderBy(p => p.Key))
        {
            if (!Settings.IncludedSources.Contains(source)) continue;
            var free = Math.Max(0, capacity.Capacity - capacity.Used);
            var id = $"{FreeSlotsCategory}:{source}";
            var collapsed = Settings.CollapsedCategories.Contains(id);
            ImGui.SetNextItemOpen(!collapsed, ImGuiCond.Always);
            var open = ImGui.CollapsingHeader($"Freie Plätze · {SourceName(source)} · {free}##{id}");
            if (open == collapsed)
            {
                if (open) Settings.CollapsedCategories.Remove(id);
                else Settings.CollapsedCategories.Add(id);
                plugin.Save();
            }
            if (!open) continue;
            if (free == 0)
            {
                ImGui.TextDisabled("Keine freien Plätze");
                continue;
            }
            ImGui.Spacing();
            var size = (float)Settings.IconSize;
            var columns = Math.Max(1, (int)((ImGui.GetContentRegionAvail().X + 8) / (size + 8)));
            for (var index = 0; index < free; index++)
            {
                if (index % columns != 0) ImGui.SameLine(0, 8);
                var start = ImGui.GetCursorScreenPos();
                ImGui.Dummy(new Vector2(size));
                var hovered = ImGui.IsItemHovered() && !plugin.IsNativeInteractionActive;
                var draw = ImGui.GetWindowDrawList();
                draw.AddRectFilled(start, start + new Vector2(size),
                    ImGui.GetColorU32(hovered ? new Vector4(0.16f, 0.25f, 0.36f, 0.9f) : new Vector4(0.10f, 0.17f, 0.26f, 0.8f)), 4);
                draw.AddRect(start, start + new Vector2(size), ImGui.GetColorU32(new Vector4(0.30f, 0.42f, 0.57f, 0.8f)), 4);
                draw.AddRect(start + new Vector2(3), start + new Vector2(size - 3),
                    ImGui.GetColorU32(new Vector4(0.17f, 0.27f, 0.40f, 0.55f)), 3);
                if (hovered)
                {
                    ImGui.BeginTooltip();
                    ImGui.TextUnformatted($"Freier Inventarplatz · {SourceName(source)}");
                    ImGui.EndTooltip();
                }
            }
            ImGui.Spacing();
        }
        if (selectedCategory == FreeSlotsCategory && inventory.Capacity.All(p => !Settings.IncludedSources.Contains(p.Key)))
            ImGui.TextDisabled("Keine geladene Inventarquelle ausgewählt.");
    }

    private void DrawGroup(BagGroup group)
    {
        var wasCollapsed = Settings.CollapsedCategories.Contains(group.CategoryId);
        if (Settings.MinimalistMode)
        {
            ImGui.PushStyleColor(ImGuiCol.Header, new Vector4(0.12f, 0.18f, 0.22f, 1));
            if (adaptiveColumnWidth > 0) ImGui.SetNextItemWidth(adaptiveColumnWidth);
            var compactCollapsed = Settings.CollapsedCategories.Contains(group.CategoryId);
            ImGui.SetNextItemOpen(!compactCollapsed, ImGuiCond.Always);
            var compactOpen = ImGui.CollapsingHeader($"{group.CategoryName}  ·  {group.Items.Count}##group_{group.CategoryId}");
            ImGui.PopStyleColor();
            AcceptCategoryDrop(group.CategoryId);
            if (compactOpen == compactCollapsed)
            {
                if (compactOpen) Settings.CollapsedCategories.Remove(group.CategoryId);
                else Settings.CollapsedCategories.Add(group.CategoryId);
                plugin.Save();
            }
            if (!compactOpen) return;
            DrawCompactItems(group);
            return;
        }
        ImGui.SetNextItemOpen(!wasCollapsed, ImGuiCond.Always);
        var open = ImGui.CollapsingHeader($"{group.CategoryName} · {group.Items.Count}##group_{group.CategoryId}");
        AcceptCategoryDrop(group.CategoryId);
        if (open == wasCollapsed)
        {
            if (open) Settings.CollapsedCategories.Remove(group.CategoryId);
            else Settings.CollapsedCategories.Add(group.CategoryId);
            plugin.Save();
        }
        if (!open) return;
        ImGui.Spacing();
        if (Settings.ViewMode == ViewMode.Grid)
        {
            var cell = Settings.IconSize + 8f;
            var columns = Math.Max(1, (int)(ImGui.GetContentRegionAvail().X / cell));
            for (var i = 0; i < group.Items.Count; i++)
            {
                if (i % columns != 0) ImGui.SameLine(0, 8);
                DrawItem(group.Items[i], group.CategoryId, i, false);
            }
        }
        else
        {
            for (var i = 0; i < group.Items.Count; i++) DrawItem(group.Items[i], group.CategoryId, i, true);
        }
        ImGui.Spacing();
    }

    private void DrawCompactItems(BagGroup group)
    {
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(4, 4));
        var cell = Settings.IconSize + 4f;
        var available = adaptiveColumnWidth > 0 ? adaptiveColumnWidth : ImGui.GetContentRegionAvail().X;
        var columns = Math.Max(1, (int)(available / cell));
        for (var i = 0; i < group.Items.Count; i++)
        {
            if (i % columns != 0) ImGui.SameLine(0, 4);
            DrawItem(group.Items[i], group.CategoryId, i, false);
        }
        ImGui.PopStyleVar();
        ImGui.Spacing();
    }

    private void DrawItem(ItemStack item, string groupId, int index, bool list)
    {
        var entry = item.Entry;
        ImGui.PushID($"{groupId}:{index}:{entry.Container}:{entry.Slot}");
        var size = list ? 36f : Settings.IconSize;
        var start = ImGui.GetCursorScreenPos();
        var bounds = new Vector2(list ? ImGui.GetContentRegionAvail().X : size, size);
        ImGui.InvisibleButton("item", bounds);
        var hovered = ImGui.IsItemHovered();
        if (hovered && !plugin.IsNativeInteractionActive) ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        if (ImGui.IsItemActivated())
        {
            categoryDragGesture = ImGui.GetIO().KeyCtrl;
            nativeDragAttempted = false;
        }
        var draw = ImGui.GetWindowDrawList();
        draw.AddRectFilled(start, start + bounds, ImGui.GetColorU32(hovered ? new Vector4(0.18f, 0.25f, 0.27f, 1) : new Vector4(0.10f, 0.12f, 0.15f, 1)), 4);
        var texture = textures.GetFromGameIcon(new GameIconLookup(entry.IconId, entry.IsHq));
        if (texture.TryGetWrap(out var wrap, out _))
            draw.AddImage(wrap.Handle, start + new Vector2(2), start + new Vector2(size - 2));
        else draw.AddText(start + new Vector2(5, 10), ImGui.GetColorU32(Muted), "...");
        var favorite = Settings.Favorites.Contains(entry.ItemId);
        var border = item.IsNew && Settings.HighlightNew ? Accent : RarityColor(entry.Rarity);
        draw.AddRect(start, start + new Vector2(size), ImGui.GetColorU32(border), 4, ImDrawFlags.None, 1.5f);
        if (favorite) DrawShadowText(start + new Vector2(3, 1), "*", new(1, 0.83f, 0.35f, 1));
        if (!list && item.Quantity > 1)
        {
            var quantity = item.Quantity.ToString("N0");
            DrawShadowText(start + new Vector2(Math.Max(1, size - ImGui.CalcTextSize(quantity).X - 3), size - ImGui.GetTextLineHeight() - 1), quantity, Vector4.One);
        }
        if (item.IsNew && Settings.HighlightNew)
            DrawShadowText(start + new Vector2(size - 23, 1), "+", Accent);
        if (list)
        {
            draw.AddText(start + new Vector2(size + 10, 1), ImGui.GetColorU32(RarityColor(entry.Rarity)), entry.Name + (entry.IsHq ? " HQ" : "") + (entry.IsCollectable ? " [Sammlerstück]" : ""));
            draw.AddText(start + new Vector2(size + 10, 18), ImGui.GetColorU32(Muted), $"{item.Quantity:N0} × · {entry.UiCategory} · iLvl {entry.ItemLevel}");
        }
        if (hovered && ImGui.IsMouseReleased(ImGuiMouseButton.Right))
        {
            if (ImGui.GetIO().KeyCtrl) ImGui.OpenPopup("itemoptions");
            else if (item.Slots.Count == 1) OpenContext(entry);
            else ImGui.OpenPopup("itemslots");
        }
        if (hovered && ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left) && !ImGui.GetIO().KeyCtrl)
            UseItem(entry);
        if (categoryDragGesture) DragItem(entry.ItemId);
        else if (ImGui.IsItemActive() && ImGui.IsMouseDragging(ImGuiMouseButton.Left) && !nativeDragAttempted)
        {
            nativeDragAttempted = true;
            lastInteractionWasDrag = true;
            nativeDrag.TryBegin(entry);
        }
        if (ImGui.BeginPopup("itemoptions"))
        {
            DrawContext(item);
            ImGui.EndPopup();
        }
        if (ImGui.BeginPopup("itemslots"))
        {
            ImGui.TextUnformatted(entry.Name);
            ImGui.TextDisabled("Ursprünglichen Stapel auswählen:");
            foreach (var slot in item.Slots)
            {
                if (!ImGui.Selectable($"{SourceName(slot.Source)} · {slot.Container}/{slot.Slot + 1} ({slot.Quantity:N0} ×)")) continue;
                OpenContext(slot);
                ImGui.CloseCurrentPopup();
            }
            ImGui.EndPopup();
        }
        if (hovered && !ImGui.IsAnyItemActive() && !ImGui.IsPopupOpen("itemoptions") &&
            !ImGui.IsPopupOpen("itemslots") && !plugin.IsNativeInteractionActive) DrawTooltip(item);
        ImGui.PopID();
    }

    private static void DrawShadowText(Vector2 position, string text, Vector4 color)
    {
        var draw = ImGui.GetWindowDrawList();
        draw.AddText(position + Vector2.One, 0xff000000, text);
        draw.AddText(position, ImGui.GetColorU32(color), text);
    }

    private void DrawTooltip(ItemStack item)
    {
        ImGui.BeginTooltip();
        ImGui.TextColored(RarityColor(item.Entry.Rarity), item.Entry.Name + (item.Entry.IsHq ? " HQ" : ""));
        ImGui.TextUnformatted(item.Entry.UiCategory);
        ImGui.Text($"Menge: {item.Quantity:N0} · Itemlevel: {item.Entry.ItemLevel} · Stufe: {item.Entry.EquipLevel}");
        if (item.Entry.IsCollectable) ImGui.TextUnformatted("Sammlerstück · einzelner Gegenstand");
        if (item.IsNew) ImGui.TextColored(Accent, "Seit der letzten Markierung hinzugekommen");
        ImGui.Separator();
        foreach (var slot in item.Slots.Take(12))
            ImGui.Text($"{SourceName(slot.Source)} · Container {slot.Container}, Platz {slot.Slot + 1} · {slot.Quantity:N0} ×");
        if (item.Slots.Count > 12) ImGui.TextDisabled($"... und {item.Slots.Count - 12} weitere Plätze");
        ImGui.TextDisabled("Rechtsklick: Spielmenü · Doppelklick: Benutzen · Strg+Rechtsklick: Ordnen");
        ImGui.TextDisabled("Hotbar: ziehen · Kategorie: Strg+ziehen · Spielinventar für Menü und Hotbar öffnen.");
        ImGui.EndTooltip();
    }

    private void DrawContext(ItemStack item)
    {
        var entry = item.Entry;
        ImGui.TextUnformatted(entry.Name);
        ImGui.Separator();
        if (entry.Source == InventorySource.Bags && !entry.IsCollectable && !entry.IsEquippable && ImGui.MenuItem("Benutzen")) UseItem(entry);
        if (ImGui.MenuItem(Settings.Favorites.Contains(entry.ItemId) ? "Favorit entfernen" : "Als Favorit markieren")) ToggleFavorite(entry.ItemId);
        if (ImGui.BeginMenu("Kategorie zuweisen"))
        {
            if (ImGui.MenuItem("Automatisch", "", !Settings.CategoryOverrides.ContainsKey(entry.ItemId)))
            { Settings.CategoryOverrides.Remove(entry.ItemId); plugin.Save(); }
            foreach (var category in BuiltInCategories.All.Concat(Settings.CustomCategories.Select(c => new CategoryDefinition(c.Id, c.Name))))
            {
                if (ImGui.MenuItem($"{category.Name}##{category.Id}", "", Settings.CategoryOverrides.GetValueOrDefault(entry.ItemId) == category.Id))
                { Settings.CategoryOverrides[entry.ItemId] = category.Id; plugin.Save(); }
            }
            ImGui.EndMenu();
        }
        if (item.Slots.Count == 1)
        {
            if (ImGui.MenuItem("FFXIV-Kontextmenü öffnen"))
            { OpenContext(entry); ImGui.CloseCurrentPopup(); }
        }
        else if (ImGui.BeginMenu("FFXIV-Kontextmenü für Platz"))
        {
            foreach (var slot in item.Slots)
                if (ImGui.MenuItem($"{SourceName(slot.Source)} · {slot.Container}/{slot.Slot + 1} ({slot.Quantity:N0} ×)"))
                { OpenContext(slot); ImGui.CloseCurrentPopup(); }
            ImGui.EndMenu();
        }
        if (ImGui.MenuItem("Namen kopieren")) ImGui.SetClipboardText(entry.Name);
        if (ImGui.MenuItem("Item-ID kopieren")) ImGui.SetClipboardText(entry.ItemId.ToString());
    }

    private void ToggleFavorite(uint id)
    {
        if (!Settings.Favorites.Add(id)) Settings.Favorites.Remove(id);
        plugin.Save();
    }

    private void OpenContext(InventoryEntry entry)
    {
        lastInteractionWasDrag = false;
        actions.TryOpenContext(entry);
    }

    private void UseItem(InventoryEntry entry)
    {
        lastInteractionWasDrag = false;
        actions.TryUse(entry);
    }

    private static void DragItem(uint itemId)
    {
        if (!ImGui.BeginDragDropSource()) return;
        Span<byte> payload = stackalloc byte[sizeof(uint)];
        BitConverter.TryWriteBytes(payload, itemId);
        ImGui.SetDragDropPayload("ALXBAG_ITEM", payload);
        ImGui.TextUnformatted("Auf eine Kategorie ziehen");
        ImGui.EndDragDropSource();
    }

    private unsafe void AcceptCategoryDrop(string categoryId)
    {
        if (!ImGui.BeginDragDropTarget()) return;
        var payload = ImGui.AcceptDragDropPayload("ALXBAG_ITEM");
        if (payload.Handle != null && payload.DataSize == sizeof(uint))
        {
            Settings.CategoryOverrides[*(uint*)payload.Data] = categoryId;
            plugin.Save();
        }
        ImGui.EndDragDropTarget();
    }

    internal static string SourceName(InventorySource source) => source switch
    {
        InventorySource.Bags => "Taschen",
        InventorySource.Armory => "Arsenal",
        InventorySource.Equipped => "Angelegt",
        InventorySource.Saddlebag => "Sattel",
        InventorySource.PremiumSaddlebag => "Premium",
        _ => source.ToString(),
    };

    private static Vector4 RarityColor(byte rarity) => rarity switch
    {
        2 => new(0.43f, 0.83f, 0.50f, 1),
        3 => new(0.40f, 0.65f, 0.97f, 1),
        4 => new(0.79f, 0.50f, 0.95f, 1),
        7 => new(0.98f, 0.65f, 0.85f, 1),
        _ => new(0.85f, 0.85f, 0.89f, 1),
    };
}
