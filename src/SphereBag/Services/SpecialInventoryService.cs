using Dalamud.Game.Inventory;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;
using Lumina.Excel.Sheets;

namespace SphereBag.Services;

internal readonly record struct SpecialInventorySlot(uint ItemId, uint IconId, string Name, uint Quantity, short Slot = -1)
{
    internal bool HasItem => Slot >= 0 && ItemId != 0 && Quantity != 0;
}

internal sealed record SpecialInventorySnapshot(IReadOnlyList<SpecialInventorySlot>? KeyItems, IReadOnlyList<SpecialInventorySlot>? Crystals)
{
    internal static readonly SpecialInventorySnapshot Unavailable = new(null, null);
}

/// <summary>Reads the dedicated inventory containers on the framework thread. A null list means unavailable.</summary>
internal sealed class SpecialInventoryService(IDataManager data, IGameInventory gameInventory)
{
    private const uint FireShardId = 2;
    private const int CrystalTypeCount = 18;
    private readonly Dictionary<uint, (uint Icon, string Name)> metadata = [];

    internal SpecialInventorySnapshot Read(bool retainer)
    {
        if (retainer)
            return new(null, HasActiveRetainer() ? ReadCrystals(InventoryType.RetainerCrystals) : null);

        return new(ReadKeyItems(), ReadCrystals(InventoryType.Crystals));
    }

    private static unsafe bool HasActiveRetainer()
    {
        var manager = RetainerManager.Instance();
        return manager != null && manager->GetActiveRetainer() != null;
    }

    private SpecialInventorySlot[]? ReadKeyItems()
    {
        if (!InventoryContainers.IsLoaded((int)InventoryType.KeyItems)) return null;
        var slots = gameInventory.GetInventoryItems((GameInventoryType)InventoryType.KeyItems);
        if (slots.IsEmpty) return null;

        var result = new SpecialInventorySlot[slots.Length];
        Array.Fill(result, new SpecialInventorySlot(0, 0, string.Empty, 0));
        for (var index = 0; index < slots.Length; index++)
        {
            ref readonly var slot = ref slots[index];
            if (slot.IsEmpty) continue;
            var itemId = slot.ItemId;
            var (icon, name) = GetMetadata(itemId, keyItem: true);
            result[index] = new(itemId, icon, name, (uint)Math.Max(slot.Quantity, 0), checked((short)slot.InventorySlot));
        }
        return result;
    }

    private SpecialInventorySlot[]? ReadCrystals(InventoryType container)
    {
        if (!InventoryContainers.IsLoaded((int)container)) return null;
        var slots = gameInventory.GetInventoryItems((GameInventoryType)container);
        if (slots.IsEmpty) return null;

        // Item IDs 2–19 are six elements each of shards, crystals and clusters.
        var amounts = new uint[CrystalTypeCount];
        var physicalSlots = new short[CrystalTypeCount];
        Array.Fill(physicalSlots, (short)-1);
        foreach (ref readonly var slot in slots)
        {
            if (slot.IsEmpty) continue;
            var id = slot.ItemId;
            if (id < FireShardId || id >= FireShardId + CrystalTypeCount || slot.Quantity <= 0) continue;
            var index = id - FireShardId;
            physicalSlots[index] = amounts[index] == 0 ? checked((short)slot.InventorySlot) : (short)-1;
            amounts[index] += (uint)slot.Quantity;
        }

        var result = new SpecialInventorySlot[CrystalTypeCount];
        for (var index = 0; index < result.Length; index++)
        {
            var id = FireShardId + (uint)index;
            var (icon, name) = GetMetadata(id, keyItem: false);
            result[index] = new(id, icon, name, amounts[index], physicalSlots[index]);
        }
        return result;
    }

    private (uint Icon, string Name) GetMetadata(uint id, bool keyItem)
    {
        if (metadata.TryGetValue(id, out var cached)) return cached;

        if (keyItem && data.GetExcelSheet<EventItem>().TryGetRow(id, out var eventItem))
        {
            var name = eventItem.Name.ExtractText();
            return metadata[id] = (eventItem.Icon, name.Length != 0 ? name : eventItem.Singular.ExtractText());
        }
        if (data.GetExcelSheet<Item>().TryGetRow(id, out var item))
            return metadata[id] = (item.Icon, item.Name.ExtractText());
        return (0, $"Item #{id}");
    }
}
