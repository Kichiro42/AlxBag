namespace SphereBag.Core;

/// <summary>Preserves a manual Bag close while the game tears down its storage windows.</summary>
public sealed class StorageBagDismissal
{
    private const int CloseDelayMs = 500;
    private bool retainerDismissed;
    private bool saddlebagDismissed;
    private long closingUntil = long.MinValue;

    public bool GameInventoryFollowSuspended { get; private set; }

    public void Dismiss(bool retainerOpen, bool saddlebagOpen)
    {
        retainerDismissed |= retainerOpen;
        saddlebagDismissed |= saddlebagOpen;
        GameInventoryFollowSuspended |= retainerOpen || saddlebagOpen;
    }

    public bool IsDismissed(InventorySource? storage) => storage switch
    {
        InventorySource.Retainer => retainerDismissed,
        InventorySource.Saddlebag => saddlebagDismissed,
        _ => false,
    };

    public void StorageOpened(InventorySource storage)
    {
        if (storage == InventorySource.Retainer) retainerDismissed = false;
        if (storage == InventorySource.Saddlebag) saddlebagDismissed = false;
    }

    public void StorageClosing(InventorySource storage, long now)
    {
        if (IsDismissed(storage)) closingUntil = now + CloseDelayMs;
    }

    public bool SuppressesRefresh(InventorySource? storage, bool bagOpen, long now) =>
        IsDismissed(storage) || (storage is null && !bagOpen && now < closingUntil);

    public void UpdateGameInventoryFollow(bool retainerOpen, bool saddlebagOpen, bool gameInventoryOpen, long now)
    {
        if (GameInventoryFollowSuspended && !retainerOpen && !saddlebagOpen && !gameInventoryOpen && now >= closingUntil)
            GameInventoryFollowSuspended = false;
    }
}
