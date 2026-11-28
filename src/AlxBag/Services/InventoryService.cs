using AlxBag.Core;
using Dalamud.Game.Inventory;
using Dalamud.Plugin.Services;
using Item = Lumina.Excel.Sheets.Item;

namespace AlxBag.Services;

/// <summary>
/// Reads live containers on the framework thread and publishes immutable managed snapshots.
/// No inventories, item pointers or character inventories are persisted.
/// </summary>
public sealed class InventoryService : IDisposable
{
    private readonly IGameInventory inventory;
    private readonly IDataManager data;
    private readonly IClientState client;
    private readonly IPlayerState player;
    private readonly IGameGui gui;
    private readonly IFramework framework;
    private readonly IPluginLog log;
    private readonly Dictionary<uint, InventoryEntry> metadata = [];
    private readonly HashSet<ItemKey> newItems = [];
    private Dictionary<ItemKey, ulong> previousTotals = [];
    private HashSet<InventorySource> previousSources = [];
    private ulong characterId;
    private long nextRefresh;
    private bool started;
    private bool hasSnapshot;
    private volatile bool refreshRequested = true;
    private volatile bool clearNewRequested;

    public InventoryService(IGameInventory inventory, IDataManager data, IClientState client,
        IPlayerState player, IGameGui gui, IFramework framework, IPluginLog log)
    {
        this.inventory = inventory;
        this.data = data;
        this.client = client;
        this.player = player;
        this.gui = gui;
        this.framework = framework;
        this.log = log;
    }

    public IReadOnlyList<InventoryEntry> Entries { get; private set; } = Array.Empty<InventoryEntry>();
    public IReadOnlyDictionary<InventorySource, (int Used, int Capacity)> Capacity { get; private set; } =
        new Dictionary<InventorySource, (int, int)>();
    public bool IsLoggedIn { get; private set; }
    public bool IsReady { get; private set; }
    public bool IsRetainerOpen { get; private set; }
    public string? Error { get; private set; }
    public event Action? Changed;

    public void Start()
    {
        if (started)
            return;
        started = true;
        framework.Update += OnUpdate;
        RequestRefresh();
    }

    public void RequestRefresh() => refreshRequested = true;

    public void ClearNew()
    {
        clearNewRequested = true;
        RequestRefresh();
    }

    public void Dispose()
    {
        if (started)
            framework.Update -= OnUpdate;
        started = false;
        Changed = null;
        Reset();
    }

    private void OnUpdate(IFramework _)
    {
        var loggedIn = client.IsLoggedIn && player.IsLoaded && player.ContentId != 0;
        if (!loggedIn)
        {
            if (IsLoggedIn || Entries.Count != 0 || Error != null)
            {
                Reset();
                Changed?.Invoke();
            }
            return;
        }

        if (characterId != player.ContentId)
        {
            Reset();
            characterId = player.ContentId;
            IsLoggedIn = true;
            refreshRequested = true;
        }

        var now = Environment.TickCount64;
        if (!refreshRequested && now < nextRefresh)
            return;
        refreshRequested = false;
        nextRefresh = now + 500;

        try
        {
            Refresh();
        }
        catch (Exception ex)
        {
            var message = "The inventory could not be read. See /xllog for details.";
            var changed = Error != message || Entries.Count != 0 || IsReady;
            if (Error != message)
                log.Error(ex, "AlxBag could not refresh the live inventory.");
            Error = message;
            IsReady = false;
            Entries = Array.Empty<InventoryEntry>();
            Capacity = new Dictionary<InventorySource, (int, int)>();
            previousTotals.Clear();
            previousSources.Clear();
            hasSnapshot = false;
            if (changed)
                Changed?.Invoke();
        }
    }

    private void Refresh()
    {
        var entries = new List<InventoryEntry>();
        var capacities = new Dictionary<InventorySource, (int Used, int Capacity)>();
        var availableSources = new HashSet<InventorySource>();

        var retainerOpen = IsRetainerUiOpen();
        foreach (var (source, containers) in InventoryContainers.Sources)
        {
            if (source == InventorySource.Retainer && !retainerOpen)
                continue;
            // In particular, saddlebag memory can exist without its contents being loaded.
            // Require the entire source before exposing it or counting free slots.
            var loaded = source == InventorySource.Retainer
                ? containers.Any(InventoryContainers.IsLoaded)
                : containers.All(InventoryContainers.IsLoaded);
            if (!loaded)
                continue;
            availableSources.Add(source);
            var used = 0;
            var capacity = 0;
            foreach (var container in containers)
            {
                var slots = inventory.GetInventoryItems((GameInventoryType)container);
                capacity += slots.Length;
                foreach (ref readonly var item in slots)
                {
                    if (item.IsEmpty || item.Quantity <= 0)
                        continue;
                    used++;
                    entries.Add(GetMetadata(item.BaseItemId) with
                    {
                        Quantity = (uint)item.Quantity,
                        Container = container,
                        Slot = checked((int)item.InventorySlot),
                        Source = source,
                        IsHq = item.IsHq,
                        IsCollectable = item.IsCollectable,
                    });
                }
            }
            capacities[source] = (used, capacity);
        }

        var totals = new Dictionary<ItemKey, ulong>();
        foreach (var entry in entries)
        {
            var key = ItemKey.From(entry);
            totals[key] = totals.GetValueOrDefault(key) + entry.Quantity;
        }

        // Compare across all loaded sources, so moving/equipping/splitting a stack
        // does not make an old item look newly acquired. Availability changes are
        // conservative baselines, never a new-item event.
        if (clearNewRequested)
        {
            clearNewRequested = false;
            newItems.Clear();
        }
        else if (hasSnapshot && previousSources.SetEquals(availableSources))
        {
            foreach (var (key, quantity) in totals)
                if (quantity > previousTotals.GetValueOrDefault(key))
                    newItems.Add(key);
        }
        newItems.IntersectWith(totals.Keys);
        for (var i = 0; i < entries.Count; i++)
            entries[i] = entries[i] with { IsNew = newItems.Contains(ItemKey.From(entries[i])) };

        var ready = availableSources.Contains(InventorySource.Bags);
        var changed = Error != null || IsReady != ready || IsRetainerOpen != retainerOpen || !Entries.SequenceEqual(entries) ||
            Capacity.Count != capacities.Count || capacities.Any(x =>
                !Capacity.TryGetValue(x.Key, out var old) || old != x.Value);
        Error = null;
        IsReady = ready;
        IsRetainerOpen = retainerOpen;
        Entries = entries.ToArray();
        Capacity = capacities;
        previousTotals = totals;
        previousSources = availableSources;
        hasSnapshot = true;
        if (changed)
            Changed?.Invoke();
    }

    private bool IsRetainerUiOpen() =>
        gui.GetAddonByName("Retainer").IsVisible ||
        gui.GetAddonByName("RetainerItemList").IsVisible ||
        gui.GetAddonByName("RetainerItemTransferList").IsVisible ||
        gui.GetAddonByName("InventoryRetainer").IsVisible ||
        gui.GetAddonByName("RetainerGrid0").IsVisible ||
        gui.GetAddonByName("RetainerGrid1").IsVisible ||
        gui.GetAddonByName("RetainerList").IsVisible;

    private InventoryEntry GetMetadata(uint itemId)
    {
        if (metadata.TryGetValue(itemId, out var cached))
            return cached;

        InventoryEntry entry;
        if (data.GetExcelSheet<Item>().TryGetRow(itemId, out var item))
        {
            entry = new InventoryEntry
            {
                ItemId = itemId,
                Name = item.Name.ExtractText(),
                IconId = item.Icon,
                ItemLevel = item.LevelItem.RowId,
                EquipLevel = item.LevelEquip,
                Rarity = item.Rarity,
                UiCategoryId = item.ItemUICategory.RowId,
                UiCategory = item.ItemUICategory.Value.Name.ExtractText(),
                SearchCategoryId = item.ItemSearchCategory.RowId,
                SearchCategory = item.ItemSearchCategory.Value.Name.ExtractText(),
                IsEquippable = item.EquipSlotCategory.RowId != 0,
            };
        }
        else
        {
            entry = new InventoryEntry { ItemId = itemId, Name = $"Item #{itemId}" };
        }
        metadata[itemId] = entry;
        return entry;
    }

    private void Reset()
    {
        Entries = Array.Empty<InventoryEntry>();
        Capacity = new Dictionary<InventorySource, (int, int)>();
        IsLoggedIn = false;
        IsReady = false;
        Error = null;
        IsRetainerOpen = false;
        characterId = 0;
        hasSnapshot = false;
        previousTotals.Clear();
        previousSources.Clear();
        newItems.Clear();
        metadata.Clear();
        clearNewRequested = false;
    }

    private readonly record struct ItemKey(uint ItemId, bool IsHq, bool IsCollectable)
    {
        internal static ItemKey From(InventoryEntry entry) =>
            new(entry.ItemId, entry.IsHq, entry.IsCollectable);
    }
}
