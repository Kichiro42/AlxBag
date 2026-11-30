using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace SphereBag.Services;

internal sealed unsafe class DefaultInventoryVisibility(IGameGui gui)
{
    internal static readonly string[] SaddlebagAddons = ["InventoryBuddy", "InventoryBuddy2"];
    internal static readonly string[] RetainerAddons =
    [
        "InventoryRetainer", "InventoryRetainerLarge", "RetainerGrid", "RetainerGrid0", "RetainerGrid1",
        "RetainerGrid2", "RetainerGrid3", "RetainerGrid4", "RetainerGrid5", "RetainerGridCrystal", "RetainerCrystalGrid",
    ];

    private readonly Dictionary<string, (nint Addon, nint Root)> hidden = new(StringComparer.Ordinal);

    internal bool HasHiddenWindows => hidden.Count != 0;

    internal bool IsOpen(string name)
    {
        var addon = gui.GetAddonByName(name);
        return addon.IsVisible || (hidden.TryGetValue(name, out var saved) &&
            Matches(saved, (AtkUnitBase*)addon.Address));
    }

    internal void Update(string[] names, bool hide)
    {
        foreach (var name in names)
        {
            if (!hide && !hidden.ContainsKey(name)) continue;
            var addon = gui.GetAddonByName(name);
            var unit = (AtkUnitBase*)addon.Address;
            if (!hide || unit == null || unit->RootNode == null)
            {
                Restore(name, unit);
                continue;
            }

            var root = unit->RootNode;
            var current = ((nint)unit, (nint)root);
            if (hidden.TryGetValue(name, out var previous) && previous != current)
                hidden.Remove(name);
            if (!addon.IsReady || !unit->IsVisible) continue;

            // The game can draw inventory slots separately from the window's root.
            hidden[name] = current;
            unit->IsVisible = false;
        }
    }

    internal void RestoreAll()
    {
        foreach (var name in hidden.Keys.ToArray())
            Restore(name, (AtkUnitBase*)gui.GetAddonByName(name).Address);
    }

    internal void OnGameWindowClosing(AddonEvent _, AddonArgs args)
    {
        // The game is closing this instance. Do not restore its visibility afterwards.
        if (hidden.TryGetValue(args.AddonName, out var saved) && saved.Addon == args.Addon.Address)
            hidden.Remove(args.AddonName);
    }

    internal Action? CaptureGameWindowClose(string[] names, bool isRetainer)
    {
        var promised = names.Where(hidden.ContainsKey).Select(name => (Name: name, Id: hidden[name])).ToArray();
        if (promised.Length == 0) return null;
        return () =>
        {
            foreach (var (name, id) in promised)
            {
                var unit = (AtkUnitBase*)gui.GetAddonByName(name).Address;
                // An earlier close may already have destroyed this window or replaced it.
                if (!Matches(id, unit)) continue;
                if (hidden.TryGetValue(name, out var saved) && saved == id) hidden.Remove(name);
                unit->IsVisible = true;
                if (isRetainer) unit->Hide2();
                else unit->Close(true);
            }
        };
    }

    private void Restore(string name, AtkUnitBase* unit)
    {
        if (!hidden.TryGetValue(name, out var saved)) return;
        if (Matches(saved, unit)) unit->IsVisible = true;
        hidden.Remove(name);
    }

    private static bool Matches((nint Addon, nint Root) saved, AtkUnitBase* unit) =>
        unit != null && saved.Addon == (nint)unit && saved.Root == (nint)unit->RootNode;
}
