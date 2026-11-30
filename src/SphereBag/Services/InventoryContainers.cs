using SphereBag.Core;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace SphereBag.Services;

internal static class InventoryContainers
{
    // InventoryType IDs are shared by Dalamud's generated GameInventoryType enum.
    // The removed waist slot is deliberately omitted.
    internal static readonly (InventorySource Source, int[] Containers)[] Sources =
    [
        (InventorySource.Bags, [0, 1, 2, 3]),
        (InventorySource.Armory, [3500, 3200, 3201, 3202, 3203, 3205, 3206, 3207, 3208, 3209, 3300, 3400]),
        (InventorySource.Equipped, [1000]),
        (InventorySource.Saddlebag, [4000, 4001]),
        (InventorySource.PremiumSaddlebag, [4100, 4101]),
        // Retainer pages are exposed only while the corresponding retainer UI is open.
        (InventorySource.Retainer, [10000, 10001, 10002, 10003, 10004, 10005, 10006]),
    ];

    internal static unsafe bool IsLoaded(int containerId)
    {
        var manager = InventoryManager.Instance();
        if (manager == null)
            return false;

        var container = manager->GetInventoryContainer((InventoryType)containerId);
        return container != null && container->IsLoaded && container->Items != null && container->Size > 0;
    }

    internal static bool BelongsTo(InventorySource source, int containerId) =>
        Sources.Any(x => x.Source == source && x.Containers.Contains(containerId));
}
