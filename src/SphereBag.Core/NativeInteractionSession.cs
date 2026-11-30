namespace SphereBag.Core;

/// <summary>
/// Tracks an overlay's temporary handoff to a native game menu. Timestamps use a
/// monotonic millisecond clock; no game or rendering dependencies are required.
/// </summary>
public sealed class NativeInteractionSession
{
    private readonly object sync = new();
    private bool active;
    private bool observedInteraction;
    private bool expectingMenu;
    private long requestStarted;
    private long lastVisible;

    public bool IsActive
    {
        get { lock (sync) return active; }
    }

    /// <summary>Also renews the timeout when a queued request finally executes.</summary>
    public void Begin(long now, bool expectingMenu)
    {
        lock (sync)
        {
            this.expectingMenu = expectingMenu;
            observedInteraction = false;
            requestStarted = now;
            lastVisible = now;
            active = true;
        }
    }

    /// <returns>True only when an expected menu failed to appear before its timeout.</returns>
    public bool Update(long now, bool loggedIn, bool anyNativeAddonVisible)
    {
        lock (sync)
        {
            if (!active) return false;
            if (!loggedIn)
            {
                active = false;
                return false;
            }
            if (anyNativeAddonVisible)
            {
                observedInteraction = true;
                lastVisible = now;
                return false;
            }
            // Native submenus and confirmation dialogs can appear a frame after
            // the parent closes; retain the handoff across that brief gap.
            if (observedInteraction)
            {
                if (now - lastVisible >= 250) active = false;
                return false;
            }
            if (now - requestStarted < (expectingMenu ? 1500 : 700)) return false;
            active = false;
            return expectingMenu;
        }
    }

    public void End()
    {
        lock (sync) active = false;
    }
}
