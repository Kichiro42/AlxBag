using System.Numerics;
using AlxBag.Core;
using AlxBag.Services;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;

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
    private float categorySidebarWidth = 166f;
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
            ImGui.TextDisabled("Your bags. Your system.");
            ImGui.SameLine(Math.Max(ImGui.GetCursorPosX(), ImGui.GetWindowWidth() - 135));
            if (ImGui.SmallButton("Settings")) openConfig();
            ImGui.Spacing();
            DrawToolbar();
            DrawSources();
            DrawCapacitySummary();
        }
        else DrawMinimalToolbar();
        ImGui.Separator();

        if (!inventory.IsLoggedIn)
        {
            ImGui.TextWrapped("Log in with a character to display your inventory.");
            return;
        }
        if (!inventory.IsReady)
        {
            ImGui.TextDisabled("Loading inventory ...");
            if (inventory.Error is { } initialError) ImGui.TextWrapped(initialError);
            return;
        }
        if (Interlocked.Exchange(ref dirty, 0) != 0)
        {
            groups = Organizer.Build(inventory.Entries, Settings, search);
            if (Settings.MinimalistMode || Settings.ViewMode == ViewMode.List || Settings.ViewMode == ViewMode.ListMini)
                groups = groups.OrderBy(g => g.CategoryName, StringComparer.CurrentCultureIgnoreCase).ToArray();
            if (selectedCategory is not null && selectedCategory != FreeSlotsCategory && groups.All(g => g.CategoryId != selectedCategory) &&
                Settings.CustomCategories.All(c => c.Id != selectedCategory))
                selectedCategory = null;
        }

        var footerHeight = ImGui.GetTextLineHeightWithSpacing() * 3 + 12;
        if (!Settings.MinimalistMode && ImGui.BeginChild("categories", new Vector2(categorySidebarWidth, -footerHeight), true)) DrawSidebar();
        if (!Settings.MinimalistMode)
        {
            ImGui.EndChild();
            ImGui.SameLine(0, 0);
            ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0, 0, 0, 0));
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(0.35f, 0.75f, 0.85f, 0.35f));
            ImGui.PushStyleColor(ImGuiCol.ButtonActive, new Vector4(0.35f, 0.75f, 0.85f, 0.65f));
            ImGui.Button("##category-splitter", new Vector2(6, -footerHeight));
            if (ImGui.IsItemActive())
            {
                categorySidebarWidth = Math.Clamp(categorySidebarWidth + ImGui.GetIO().MouseDelta.X, 140f, 320f);
                Invalidate();
            }
            ImGui.PopStyleColor(3);
            ImGui.SameLine(0, 0);
        }
        if (ImGui.BeginChild(Settings.MinimalistMode ? "minimal-items" : "items", new Vector2(0, -footerHeight), false))
        {
            var shown = 0;
            var visible = groups.Where(g => selectedCategory is null || selectedCategory == g.CategoryId).ToArray();
            shown = visible.Sum(g => g.Items.Count);
            if (Settings.ViewMode == ViewMode.Grid || Settings.ViewMode == ViewMode.GridFreeSlots)
            {
                if (visible.Length > 0) DrawGridGroups(visible);
            }
            else foreach (var group in visible) DrawGroup(group);
            if (shown == 0 && selectedCategory != FreeSlotsCategory)
            {
                ImGui.Spacing();
                ImGui.TextColored(Muted, "No matching items.");
                ImGui.TextWrapped("Check your search and selected sources. Saddlebags become available once the game has loaded them.");
                if (ImGui.Button("Clear search")) SetSearch(string.Empty);
            }
            if (Settings.ViewMode == ViewMode.GridFreeSlots)
            {
                ImGui.Separator();
                DrawEmptySlots();
            }
            else DrawEmptySlots();
        }
        ImGui.EndChild();

        ImGui.Separator();
        var visibleGroups = groups.Where(g => selectedCategory is null || selectedCategory == g.CategoryId).ToArray();
        var stackCount = visibleGroups.Sum(g => g.Items.Count);
        var slotCount = visibleGroups.Sum(g => g.Items.Sum(i => i.Slots.Count));
        if (selectedCategory == FreeSlotsCategory) ImGui.TextDisabled($"{CountFreeSlots()} free slots in selected, loaded sources");
        else ImGui.TextDisabled($"{stackCount} stacks · {slotCount} occupied slots in selection");
        var error = inventory.Error ?? (lastInteractionWasDrag ? nativeDrag.Error : actions.Error);
        if (error is not null) ImGui.TextWrapped(error);
        else ImGui.TextWrapped("Right-click: game menu · Double-click: use · Drag: hotbar · Ctrl+right-click / Ctrl+drag: organize");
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

    // Grid columns share the parent item scroll region. Unlike the old adaptive
    // layout, no child window is created for an individual column.
    private void DrawGridGroups(IReadOnlyList<BagGroup> visible)
    {
        var columns = Math.Clamp((int)(ImGui.GetContentRegionAvail().X / 280f), 1, 4);
        if (Settings.AdaptiveCategories)
            visible = visible.OrderByDescending(g => g.Items.Count).ThenBy(g => g.CategoryName, StringComparer.CurrentCulture).ToArray();
        if (!ImGui.BeginTable("category-grid", columns, ImGuiTableFlags.SizingStretchSame))
        {
            foreach (var group in visible) DrawGroup(group);
            return;
        }
        for (var index = 0; index < visible.Count; index++)
        {
            ImGui.TableNextColumn();
            DrawGroup(visible[index]);
        }
        ImGui.EndTable();
    }

    private void DrawMinimalToolbar()
    {
        ImGui.SetNextItemWidth(Math.Max(140, ImGui.GetContentRegionAvail().X - 470));
        if (ImGui.InputTextWithHint("##minimal-search", "Search ...", ref search, 512)) Invalidate();
        ImGui.SameLine();
        if (ImGui.SmallButton("...") ) ImGui.OpenPopup("minimal-options");
        if (ImGui.BeginPopup("minimal-options"))
        {
            ImGui.Separator();
            foreach (var source in Enum.GetValues<InventorySource>())
            {
                var enabled = Settings.IncludedSources.Contains(source);
                if (ImGui.MenuItem(SourceName(source), "", enabled)) { if (enabled) Settings.IncludedSources.Remove(source); else Settings.IncludedSources.Add(source); plugin.Save(); inventory.RequestRefresh(); }
            }
            ImGui.Separator();
            if (ImGui.MenuItem("Settings")) openConfig();
            if (ImGui.MenuItem("Clear new markers")) inventory.ClearNew();
            ImGui.EndPopup();
        }
        ImGui.SameLine();
        ImGui.TextColored(new Vector4(1f, 0.82f, 0.25f, 1f), $"Gil: {CurrentGil():N0}");
        ImGui.SameLine();
        if (inventory.Capacity.TryGetValue(InventorySource.Bags, out var bagCapacity))
        {
            var free = Math.Max(0, bagCapacity.Capacity - bagCapacity.Used);
            ImGui.TextColored(Accent, $"Bags: {free} free · {bagCapacity.Used}/{bagCapacity.Capacity} used");
        }
        else ImGui.TextDisabled("Bags: not loaded");
        ImGui.SameLine();
        if (ImGui.Button(Settings.Descending ? "Desc##compact-sortdir" : "Asc##compact-sortdir"))
        {
            Settings.Descending = !Settings.Descending;
            plugin.Save();
            Invalidate();
        }
        ImGui.SameLine();
        var compactViewLabel = Settings.ViewMode switch { ViewMode.Grid => "Grid mini", ViewMode.List => "List", ViewMode.ListMini => "List mini", _ => "Grid" };
        if (ImGui.Button($"{compactViewLabel}##compact-viewmode")) ImGui.OpenPopup("compact-viewmode-menu");
        if (ImGui.BeginPopup("compact-viewmode-menu"))
        {
            var viewModes = new[]
            {
                (Mode: ViewMode.GridFreeSlots, Label: "Grid"),
                (Mode: ViewMode.Grid, Label: "Grid mini"),
                (Mode: ViewMode.List, Label: "List"),
                (Mode: ViewMode.ListMini, Label: "List mini"),
            };
            foreach (var (mode, label) in viewModes)
            {
                if (ImGui.MenuItem(label, "", Settings.ViewMode == mode))
                {
                    Settings.ViewMode = mode;
                    plugin.Save();
                    Invalidate();
                }
            }
            ImGui.EndPopup();
        }
        ImGui.SameLine();
        if (ImGui.Button("Normal##leave-compact"))
        {
            Settings.MinimalistMode = false;
            plugin.Save();
            Invalidate();
        }
    }

    private void DrawToolbar()
    {
        ImGui.SetNextItemWidth(Math.Max(140, ImGui.GetContentRegionAvail().X - 500));
        if (ImGui.InputTextWithHint("##search", "Suchen ... z. B. hq ilvl:>=600", ref search, 512)) Invalidate();
        ImGui.SameLine();
        var sort = (int)Settings.SortMode;
        ImGui.SetNextItemWidth(115);
        if (ImGui.Combo("##sort", ref sort, "Name\0Quantity\0Item level\0Rarity\0Quality\0Source\0Newest\0"))
        { Settings.SortMode = (SortMode)sort; plugin.Save(); }
        ImGui.SameLine();
        if (ImGui.Button(Settings.Descending ? "Desc##sortdir" : "Asc##sortdir"))
        { Settings.Descending = !Settings.Descending; plugin.Save(); }
        ImGui.SameLine();
        var viewLabel = Settings.ViewMode switch { ViewMode.Grid => "Grid mini", ViewMode.List => "List", ViewMode.ListMini => "List mini", _ => "Grid" };
        if (ImGui.Button($"{viewLabel}##viewmode")) ImGui.OpenPopup("viewmode-menu");
        if (ImGui.BeginPopup("viewmode-menu"))
        {
            var viewModes = new[]
            {
                (Mode: ViewMode.GridFreeSlots, Label: "Grid"),
                (Mode: ViewMode.Grid, Label: "Grid mini"),
                (Mode: ViewMode.List, Label: "List"),
                (Mode: ViewMode.ListMini, Label: "List mini"),
            };
            foreach (var (mode, label) in viewModes)
            {
                var selected = Settings.ViewMode == mode;
                if (ImGui.MenuItem(label, "", selected)) { Settings.ViewMode = mode; plugin.Save(); Invalidate(); }
            }
            ImGui.EndPopup();
        }
        ImGui.SameLine();
        if (ImGui.Button("Compact##enter-compact"))
        {
            Settings.MinimalistMode = true;
            plugin.Save();
            Invalidate();
        }
        ImGui.SameLine();
        if (ImGui.Button("Clear NEW")) inventory.ClearNew();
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
                    ImGui.Text($"{Math.Max(0, capacity.Capacity - capacity.Used)} free · {capacity.Used} / {capacity.Capacity} slots used");
                else ImGui.TextUnformatted("Not loaded or unavailable. Open the corresponding game inventory.");
                ImGui.EndTooltip();
            }
        }
    }

    private void DrawCapacitySummary()
    {
        if (!inventory.IsLoggedIn || !inventory.IsReady) return;
        var availableWidth = ImGui.GetContentRegionAvail().X;
        var rowWidth = 0f;
        var gilLabel = $"Gil: {CurrentGil():N0}";
        ImGui.TextColored(new Vector4(1f, 0.82f, 0.25f, 1f), gilLabel);
        rowWidth = ImGui.CalcTextSize(gilLabel).X;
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
                label = $"{SourceName(source)}: {free} free · {capacity.Used}/{capacity.Capacity} used";
                color = free == 0 ? new(1f, 0.40f, 0.35f, 1) :
                    free <= 10 ? new(1f, 0.78f, 0.35f, 1) : Accent;
            }
            else label = $"{SourceName(source)}: not loaded";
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
                ImGui.TextUnformatted("Actual inventory slots, independent of search, categories and merged stacks.");
                ImGui.EndTooltip();
            }
        }
    }

    private static unsafe uint CurrentGil()
    {
        var manager = InventoryManager.Instance();
        return manager == null ? 0u : manager->GetGil();
    }

    private void DrawSidebar()
    {
        ImGui.TextColored(Muted, "CATEGORIES");
        if (ImGui.Selectable($"All ({groups.Sum(g => g.Items.Count)})", selectedCategory is null)) selectedCategory = null;
        var sidebarGroups = groups
            .Select(group => (Id: group.CategoryId, Name: group.CategoryName, Count: group.Items.Count))
            .ToList();
        sidebarGroups = sidebarGroups.OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        foreach (var group in sidebarGroups)
        {
            if (ImGui.Selectable($"{group.Name} ({group.Count})##{group.Id}", selectedCategory == group.Id))
                selectedCategory = group.Id;
            if (!IsVirtualCategory(group.Id)) AcceptCategoryDrop(group.Id);
        }
        ImGui.Separator();
        if (ImGui.Selectable($"Free slots ({CountFreeSlots()})", selectedCategory == FreeSlotsCategory))
            selectedCategory = FreeSlotsCategory;
        ImGui.Spacing();
        if (ImGui.SmallButton("+ Category")) openConfig();
        ImGui.Spacing();
        ImGui.TextWrapped("Custom rules and category order are available in Settings.");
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
            var open = ImGui.CollapsingHeader($"Free slots · {SourceName(source)} · {free}##{id}");
            if (open == collapsed)
            {
                if (open) Settings.CollapsedCategories.Remove(id);
                else Settings.CollapsedCategories.Add(id);
                plugin.Save();
            }
            if (!open) continue;
            if (free == 0)
            {
        ImGui.TextDisabled("No free slots");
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
            ImGui.TextUnformatted($"Free inventory slot · {SourceName(source)}");
                    ImGui.EndTooltip();
                }
            }
            ImGui.Spacing();
        }
        if (selectedCategory == FreeSlotsCategory && inventory.Capacity.All(p => !Settings.IncludedSources.Contains(p.Key)))
            ImGui.TextDisabled("No loaded inventory source selected.");
    }

    private void DrawGroup(BagGroup group)
    {
        var wasCollapsed = Settings.CollapsedCategories.Contains(group.CategoryId);
        if (Settings.ViewMode == ViewMode.ListMini)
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
        else if (Settings.ViewMode == ViewMode.GridFreeSlots || Settings.ViewMode == ViewMode.List)
        {
            for (var i = 0; i < group.Items.Count; i++) DrawItem(group.Items[i], group.CategoryId, i, true);
        }
        else
        {
            for (var i = 0; i < group.Items.Count; i++) DrawItem(group.Items[i], group.CategoryId, i, false);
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
        var size = (float)Settings.IconSize;
        var start = ImGui.GetCursorScreenPos();
        var bounds = new Vector2(list ? ImGui.GetContentRegionAvail().X : size, size);
        ImGui.InvisibleButton("item", bounds);
        var hovered = ImGui.IsItemHovered();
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
        if (Settings.PinnedItems.Contains(entry.ItemId)) DrawShadowText(start + new Vector2(3, size - 17), "P", new(0.45f, 0.85f, 1f, 1));
        if (!list && item.Quantity > 1)
        {
            var quantity = item.Quantity.ToString("N0");
            DrawShadowText(start + new Vector2(Math.Max(1, size - ImGui.CalcTextSize(quantity).X - 3), size - ImGui.GetTextLineHeight() - 1), quantity, Vector4.One);
        }
        if (item.IsNew && Settings.HighlightNew)
            DrawShadowText(start + new Vector2(size - 23, 1), "+", Accent);
        if (list)
        {
            draw.AddText(start + new Vector2(size + 10, 1), ImGui.GetColorU32(RarityColor(entry.Rarity)), entry.Name + (entry.IsHq ? " HQ" : "") + (entry.IsCollectable ? " [Collectable]" : ""));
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
        ImGui.TextDisabled("Select the original stack:");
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
        ImGui.Text($"Quantity: {item.Quantity:N0} · Item level: {item.Entry.ItemLevel} · Level: {item.Entry.EquipLevel}");
        if (item.Entry.IsCollectable) ImGui.TextUnformatted("Collectable · individual item");
        if (item.IsNew) ImGui.TextColored(Accent, "Added since the last marker reset");
        ImGui.Separator();
        foreach (var slot in item.Slots.Take(12))
            ImGui.Text($"{SourceName(slot.Source)} · Container {slot.Container}, Slot {slot.Slot + 1} · {slot.Quantity:N0} ×");
        if (item.Slots.Count > 12) ImGui.TextDisabled($"... and {item.Slots.Count - 12} more slots");
        ImGui.TextDisabled("Right-click: game menu · Double-click: use · Ctrl+right-click: organize");
        ImGui.TextDisabled("Hotbar: drag · Category: Ctrl+drag · Open the game inventory for menus and hotbar actions.");
        ImGui.EndTooltip();
    }

    private void DrawContext(ItemStack item)
    {
        var entry = item.Entry;
        ImGui.TextUnformatted(entry.Name);
        ImGui.Separator();
            if (entry.Source == InventorySource.Bags && !entry.IsCollectable && !entry.IsEquippable && ImGui.MenuItem("Use")) UseItem(entry);
        if (ImGui.MenuItem(Settings.Favorites.Contains(entry.ItemId) ? "Remove favorite" : "Mark as favorite")) ToggleFavorite(entry.ItemId);
        if (ImGui.MenuItem(Settings.PinnedItems.Contains(entry.ItemId) ? "Unpin item" : "Pin item")) TogglePinned(entry.ItemId);
        if (ImGui.BeginMenu("Assign category"))
        {
            if (ImGui.MenuItem("Automatic", "", !Settings.CategoryOverrides.ContainsKey(entry.ItemId)))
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
            if (ImGui.MenuItem("Open FFXIV context menu"))
            { OpenContext(entry); ImGui.CloseCurrentPopup(); }
        }
        else if (ImGui.BeginMenu("FFXIV context menu for slot"))
        {
            foreach (var slot in item.Slots)
                if (ImGui.MenuItem($"{SourceName(slot.Source)} · {slot.Container}/{slot.Slot + 1} ({slot.Quantity:N0} ×)"))
                { OpenContext(slot); ImGui.CloseCurrentPopup(); }
            ImGui.EndMenu();
        }
        if (ImGui.MenuItem("Copy name")) ImGui.SetClipboardText(entry.Name);
        if (ImGui.MenuItem("Copy item ID")) ImGui.SetClipboardText(entry.ItemId.ToString());
    }

    private void ToggleFavorite(uint id)
    {
        if (!Settings.Favorites.Add(id)) Settings.Favorites.Remove(id);
        plugin.Save();
        Invalidate();
    }

    private void TogglePinned(uint id)
    {
        if (!Settings.PinnedItems.Add(id)) Settings.PinnedItems.Remove(id);
        plugin.Save();
        Invalidate();
    }

    private static bool IsVirtualCategory(string id) => id is
        BagPreferences.PinnedCategoryId or BagPreferences.RecentCategoryId;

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
        ImGui.TextUnformatted("Drag onto a category");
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
        InventorySource.Bags => "Bags",
        InventorySource.Armory => "Armoury",
        InventorySource.Equipped => "Equipped",
        InventorySource.Saddlebag => "Saddlebag",
        InventorySource.PremiumSaddlebag => "Premium",
        InventorySource.Retainer => "Retainer",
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
