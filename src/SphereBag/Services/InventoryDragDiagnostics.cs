using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;

namespace SphereBag.Services;

/// <summary>Logs the game's inventory grid and sorter state for drag diagnostics.</summary>
internal static unsafe class InventoryDragDiagnostics
{
    private static readonly string[] GridNames =
        ["InventoryGrid", "InventoryGrid0", "InventoryGrid1", "InventoryGrid0E", "InventoryGrid1E", "InventoryGrid2E", "InventoryGrid3E"];

    public static void LogDiagnostics(IGameGui gui, IPluginLog log)
    {
        try
        {
            var order = ItemOrderModule.Instance();
            var sorter = order == null ? null : order->InventorySorter;
            if (sorter == null) return;
            log.Information("SphereBag inventory display order: base={Base} count={Count} sort={Sort} complete={Complete}",
                sorter->InventoryType, sorter->Items.LongCount, sorter->SortFunctionIndex, sorter->PercentComplete);
            foreach (var name in GridNames)
            {
                var addon = gui.GetAddonByName(name);
                if (!addon.IsVisible) continue;
                var grid = gui.GetAddonByName<AddonInventoryGrid>(name);
                if (grid == null) continue;
                var count = 0;
                foreach (var candidate in grid->Slots)
                {
                    var component = candidate.Value;
                    if (component == null) continue;
                    var index = component->AtkDragDropInterface.DragDropReferenceIndex;
                    var mapped = index >= 0 && index < sorter->Items.LongCount ? sorter->Items[index].Value : null;
                    log.Information("SphereBag drag source {Grid} index={Index} type={Type} flags={Flags} physical={Page}/{Slot}",
                        name, index,
                        component->AtkDragDropInterface.DragDropType, component->Flags,
                        mapped == null ? -1 : mapped->Page, mapped == null ? -1 : mapped->Slot);
                    if (++count == 4) break;
                }
            }
        }
        catch (Exception ex) { log.Warning(ex, "SphereBag could not inspect native drag sources."); }
    }

}
