namespace SphereBag.Core;

public enum SaddlebagInventoryClose { None, Toggle, OwnedWindow }

/// <summary>Lets the game's retainer setup arrive before closing the player bag after Saddlebag teardown.</summary>
public sealed class SaddlebagInventoryHandoff
{
    private const int SettleMs = 200;
    private bool togglePending;
    private long settleAt;

    public bool OwnedClosePending { get; private set; }

    public void RequestToggle(long now)
    {
        StartIfIdle(now);
        togglePending = true;
    }

    public void RequestOwnedClose(long now)
    {
        StartIfIdle(now);
        OwnedClosePending = true;
    }

    public void CancelToggle() => togglePending = false;

    public SaddlebagInventoryClose Resolve(long now, bool retainerOpen, bool openingRetainer)
    {
        if (retainerOpen || openingRetainer) CancelToggle();
        if (!togglePending && !OwnedClosePending) return SaddlebagInventoryClose.None;
        if (!retainerOpen && (openingRetainer || now < settleAt)) return SaddlebagInventoryClose.None;

        var result = togglePending ? SaddlebagInventoryClose.Toggle : SaddlebagInventoryClose.OwnedWindow;
        Cancel();
        return result;
    }

    public void Cancel()
    {
        togglePending = false;
        OwnedClosePending = false;
    }

    private void StartIfIdle(long now)
    {
        if (!togglePending && !OwnedClosePending) settleAt = now + SettleMs;
    }
}
