using System.Numerics;
using AlxBag.Core;
using AlxBag.Services;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;

namespace AlxBag.Windows;

internal sealed class RetainerWindow : NativeAwareWindow
{
    private readonly Plugin plugin; private readonly InventoryService inventory; private readonly ItemActions actions; private readonly ITextureProvider textures; private Action openConfig = static () => { };
    private IReadOnlyList<BagGroup> groups = []; private string search = string.Empty; private ViewMode view = ViewMode.Grid; private bool compact; private string? selectedCategory; private float categorySidebarWidth = 155f;
    public RetainerWindow(Plugin plugin, InventoryService inventory, ItemActions actions, ITextureProvider textures) : base("AlxBag · Retainer###AlxBagRetainer", plugin)
    { this.plugin = plugin; this.inventory = inventory; this.actions = actions; this.textures = textures; IsClickthrough = false; InhibitAtkCollision = true; Flags = ImGuiWindowFlags.None; Size = new(850, 640); SizeCondition = ImGuiCond.FirstUseEver; inventory.Changed += Refresh; Refresh(); }
    private void Refresh()
    { IsOpen = inventory.IsRetainerOpen; var s = plugin.Configuration.Settings.SeparateRetainerCategories ? plugin.Configuration.Settings.RetainerCategories! : plugin.Configuration.Settings; var old = s.IncludedSources; s.IncludedSources = [InventorySource.Retainer]; groups = Organizer.Build(inventory.Entries.Where(e => e.Source == InventorySource.Retainer), s, search); s.IncludedSources = old; if (view is ViewMode.List or ViewMode.ListMini) groups = groups.OrderBy(g => g.CategoryName, StringComparer.CurrentCultureIgnoreCase).ToArray(); if (selectedCategory is not null && groups.All(g => g.CategoryId != selectedCategory)) selectedCategory = null; }
    internal void RefreshView() => Refresh();
    public override void Draw()
    {
        ApplyNativeInputInheritance();
        if (!inventory.IsRetainerOpen) { IsOpen = false; return; }
        ImGui.SetNextItemWidth(Math.Max(140, ImGui.GetContentRegionAvail().X - 540)); if (ImGui.InputTextWithHint("##retainer-search", "Search ...", ref search, 512)) Refresh(); ImGui.SameLine();
        var sort = (int)plugin.Configuration.Settings.SortMode; ImGui.SetNextItemWidth(105); if (ImGui.Combo("##retainer-sort", ref sort, "Name\0Quantity\0Item level\0Rarity\0Quality\0Source\0Newest\0")) { plugin.Configuration.Settings.SortMode = (SortMode)sort; plugin.Save(); Refresh(); } ImGui.SameLine();
        if (ImGui.Button(plugin.Configuration.Settings.Descending ? "Desc" : "Asc")) { plugin.Configuration.Settings.Descending = !plugin.Configuration.Settings.Descending; plugin.Save(); Refresh(); } ImGui.SameLine();
        if (ImGui.Button(view switch { ViewMode.GridFreeSlots => "Grid", ViewMode.Grid => "Grid mini", ViewMode.List => "List", _ => "List mini" })) ImGui.OpenPopup("retainer-view");
        if (ImGui.BeginPopup("retainer-view")) { foreach (var option in new[] { (Mode: ViewMode.GridFreeSlots, Label: "Grid"), (Mode: ViewMode.Grid, Label: "Grid mini"), (Mode: ViewMode.List, Label: "List"), (Mode: ViewMode.ListMini, Label: "List mini") }) if (ImGui.MenuItem(option.Label, "", view == option.Mode)) { view = option.Mode; ImGui.CloseCurrentPopup(); } ImGui.EndPopup(); } ImGui.SameLine(); if (ImGui.Button(compact ? "Normal" : "Compact")) compact = !compact; ImGui.SameLine(); if (ImGui.Button("Settings")) openConfig();
        ImGui.SameLine();
        var capacity = inventory.Capacity.GetValueOrDefault(InventorySource.Retainer);
        var free = Math.Max(0, capacity.Capacity - capacity.Used);
        var capacityColor = free == 0 ? new Vector4(1f, 0.40f, 0.35f, 1f) : free <= 10 ? new Vector4(1f, 0.78f, 0.35f, 1f) : new Vector4(0.47f, 0.83f, 0.73f, 1f);
        ImGui.TextColored(capacityColor, $"Retainer: {free} free · {capacity.Used}/{capacity.Capacity} used");
        ImGui.Separator();
        if (actions.Error is { } error) ImGui.TextColored(new Vector4(1f, .45f, .4f, 1f), error);
        if (!compact)
        {
        var categorySettings = plugin.Configuration.Settings.SeparateRetainerCategories ? plugin.Configuration.Settings.RetainerCategories! : plugin.Configuration.Settings;
        var footerHeight = ImGui.GetTextLineHeightWithSpacing() * 2;
        ImGui.BeginChild("retainer-categories", new Vector2(categorySidebarWidth, -footerHeight), true); ImGui.TextDisabled("CATEGORIES"); if (ImGui.Selectable($"All ({groups.Sum(g => g.Items.Count)})", selectedCategory is null)) selectedCategory = null; var sidebarGroups = groups.Select(g => (Id: g.CategoryId, Name: g.CategoryName, Count: g.Items.Count)).ToList(); foreach (var g in sidebarGroups.OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase)) if (ImGui.Selectable($"{g.Name} ({g.Count})##{g.Id}", selectedCategory == g.Id)) selectedCategory = g.Id; ImGui.Separator(); if (ImGui.Selectable($"Free slots ({Math.Max(0, capacity.Capacity - capacity.Used)})", selectedCategory == "__free_slots")) selectedCategory = "__free_slots"; ImGui.Spacing(); if (ImGui.SmallButton("+ Category")) openConfig(); ImGui.Spacing(); ImGui.TextWrapped("Custom rules and category order are available in Settings."); ImGui.EndChild(); ImGui.SameLine(0, 0); ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(0, 0, 0, 0)); ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new Vector4(.35f, .75f, .85f, .35f)); ImGui.PushStyleColor(ImGuiCol.ButtonActive, new Vector4(.35f, .75f, .85f, .65f)); ImGui.Button("##retainer-category-splitter", new Vector2(6, -footerHeight)); if (ImGui.IsItemActive()) { categorySidebarWidth = Math.Clamp(categorySidebarWidth + ImGui.GetIO().MouseDelta.X, 140f, 320f); } ImGui.PopStyleColor(3); ImGui.SameLine(0, 0);
        }
        if (ImGui.BeginChild("retainer-items", new Vector2(0, -ImGui.GetTextLineHeightWithSpacing() * 2), false))
        {
            var visible = groups.Where(g => selectedCategory is null || selectedCategory == g.CategoryId).ToArray();
            if (view == ViewMode.Grid || view == ViewMode.GridFreeSlots) DrawGridGroups(visible);
            else foreach (var g in visible) DrawGroup(g);
            ImGui.EndChild();
        }
        ImGui.Separator();
    }
    private void DrawGridGroups(IReadOnlyList<BagGroup> visible)
    {
        var columns = Math.Clamp((int)(ImGui.GetContentRegionAvail().X / 280f), 1, 4);
        if (plugin.Configuration.Settings.AdaptiveCategories)
            visible = visible.OrderByDescending(g => g.Items.Count).ThenBy(g => g.CategoryName, StringComparer.CurrentCulture).ToArray();
        if (!ImGui.BeginTable("retainer-category-grid", columns, ImGuiTableFlags.SizingStretchSame))
        {
            foreach (var group in visible) DrawGroup(group);
            return;
        }

        foreach (var group in visible)
        {
            ImGui.TableNextColumn();
            DrawGroup(group);
        }
        ImGui.EndTable();
    }

    private void DrawGroup(BagGroup group)
    { if (!ImGui.CollapsingHeader($"{group.CategoryName} · {group.Items.Count}##{group.CategoryId}", ImGuiTreeNodeFlags.DefaultOpen)) return; var size = (float)plugin.Configuration.Settings.IconSize; var list = view == ViewMode.GridFreeSlots || view == ViewMode.List; var columns = list ? 1 : Math.Max(1, (int)(ImGui.GetContentRegionAvail().X / (size + 8f))); for (var i = 0; i < group.Items.Count; i++) { if (i % columns != 0) ImGui.SameLine(0, 8); var item = group.Items[i]; var width = list ? ImGui.GetContentRegionAvail().X : size; var pos = ImGui.GetCursorScreenPos(); ImGui.InvisibleButton($"item##{group.CategoryId}:{i}", new Vector2(width, size)); var hovered = ImGui.IsItemHovered(); var rightClicked = ImGui.IsItemClicked(ImGuiMouseButton.Right); var doubleClicked = ImGui.IsItemHovered() && ImGui.IsMouseDoubleClicked(ImGuiMouseButton.Left); var popup = $"retainer-item-options##{group.CategoryId}:{i}"; var draw = ImGui.GetWindowDrawList(); var tex = textures.GetFromGameIcon(new GameIconLookup(item.Entry.IconId, item.Entry.IsHq)); if (tex.TryGetWrap(out var wrap, out _)) draw.AddImage(wrap.Handle, pos, pos + new Vector2(size)); draw.AddRect(pos, pos + new Vector2(size), ImGui.GetColorU32(hovered ? new Vector4(.18f,.25f,.27f,1) : Vector4.One), 4, ImDrawFlags.None, 1.5f); if (item.Quantity > 1) draw.AddText(pos + new Vector2(2, size - 17), ImGui.GetColorU32(Vector4.One), item.Quantity.ToString("N0")); if (list) { draw.AddText(pos + new Vector2(size + 8, 2), ImGui.GetColorU32(Vector4.One), item.Entry.Name); draw.AddText(pos + new Vector2(size + 8, 19), ImGui.GetColorU32(new Vector4(.65f,.68f,.73f,1)), $"{item.Quantity:N0} × · iLvl {item.Entry.ItemLevel}"); } if (rightClicked && item.Slots.Count > 0) { if (ImGui.GetIO().KeyCtrl) ImGui.OpenPopup(popup); else actions.TryOpenContext(item.Slots[0]); } if (ImGui.BeginPopup(popup)) { DrawCategoryContext(item); ImGui.EndPopup(); } if (doubleClicked && !ImGui.GetIO().KeyCtrl && item.Slots.Count > 0) actions.TryUse(item.Slots[0]); if (hovered) { ImGui.BeginTooltip(); ImGui.TextUnformatted(item.Entry.Name); ImGui.Text($"{item.Quantity:N0} ×"); ImGui.EndTooltip(); } } ImGui.Spacing(); }

    private void DrawCategoryContext(ItemStack item)
    {
        var settings = plugin.Configuration.Settings.SeparateRetainerCategories ? plugin.Configuration.Settings.RetainerCategories! : plugin.Configuration.Settings;
        ImGui.TextUnformatted(item.Entry.Name);
        ImGui.Separator();
        if (item.Entry.Source == InventorySource.Retainer && !item.Entry.IsCollectable && !item.Entry.IsEquippable && ImGui.MenuItem("Use")) actions.TryUse(item.Slots[0]);
        if (ImGui.MenuItem(settings.Favorites.Contains(item.Entry.ItemId) ? "Remove favorite" : "Mark as favorite"))
        {
            if (!settings.Favorites.Add(item.Entry.ItemId)) settings.Favorites.Remove(item.Entry.ItemId);
            plugin.Save(); Refresh();
        }
        if (ImGui.MenuItem(settings.PinnedItems.Contains(item.Entry.ItemId) ? "Unpin item" : "Pin item"))
        {
            if (!settings.PinnedItems.Add(item.Entry.ItemId)) settings.PinnedItems.Remove(item.Entry.ItemId);
            plugin.Save(); Refresh();
        }
        if (ImGui.BeginMenu("Assign category"))
        {
            if (ImGui.MenuItem("Automatic", "", !settings.CategoryOverrides.ContainsKey(item.Entry.ItemId))) { settings.CategoryOverrides.Remove(item.Entry.ItemId); plugin.Save(); Refresh(); }
            foreach (var category in BuiltInCategories.All.Concat(settings.CustomCategories.Select(c => new CategoryDefinition(c.Id, c.Name))))
                if (ImGui.MenuItem(category.Name, "", settings.CategoryOverrides.GetValueOrDefault(item.Entry.ItemId) == category.Id)) { settings.CategoryOverrides[item.Entry.ItemId] = category.Id; plugin.Save(); Refresh(); }
            ImGui.EndMenu();
        }
        if (item.Slots.Count > 0 && ImGui.MenuItem("Open FFXIV context menu")) { actions.TryOpenContext(item.Slots[0]); ImGui.CloseCurrentPopup(); }
        if (ImGui.MenuItem("Copy name")) ImGui.SetClipboardText(item.Entry.Name);
        if (ImGui.MenuItem("Copy item ID")) ImGui.SetClipboardText(item.Entry.ItemId.ToString());
    }
    public void SetOpenConfig(Action action) => openConfig = action;
    public void Dispose() => inventory.Changed -= Refresh;
}
