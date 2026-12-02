using SphereBag.Core;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Game.ClientState.Conditions;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace SphereBag;

public sealed partial class Plugin
{
    private const int RetainerTransferTitleId = 4;
    private const int SaddlebagTransferTitleId = 29;
    private nint redirectedBagAddon;
    private bool redirectedBagOwnsWindow;
    private InventorySource? redirectedBagStorage;
    private bool redirectedStorageObservedOpen;
    private bool redirectedBagReady;
    private long redirectedBagOpenDeadline;
    private long bagReplacementBypassUntil;
    private readonly StorageBagDismissal storageBagDismissal = new();
    private readonly SaddlebagInventoryHandoff saddlebagInventoryHandoff = new();

    private bool IsFollowingSaddlebagForBag =>
        redirectedBagStorage == InventorySource.Saddlebag || wasFollowingSaddlebag || IsSaddlebagSessionOpen;

    internal bool CanUseGameInventory => Client.IsLoggedIn && Player.IsLoaded &&
        !Conditions[ConditionFlag.BetweenAreas] && !Conditions[ConditionFlag.BetweenAreas51];

    private bool ShouldReplaceDefaultBag => Configuration.Settings is { AutoOpen: true, HideDefaultInventory: true } &&
        !defaultInventoryVisibilityFailed && inventory.IsReady && inventory.Capacity.ContainsKey(InventorySource.Bags);

    private unsafe void OnBagPreRefresh(AddonEvent _, AddonArgs args)
    {
        var now = Environment.TickCount64;
        if (disposing || !nativeUiReady || !CanUseGameInventory || !ShouldReplaceDefaultBag ||
            now < bagReplacementBypassUntil || nativeInventory is not { } bag ||
            args is not AddonRefreshArgs { AtkValueCount: >= 7 } refresh || !bag.HasBagsSelected)
            return;

        var values = (AtkValue*)refresh.AtkValues;
        if (values == null || refresh.Addon.Address == 0 ||
            values[5].Type != AtkValueType.ManagedString || values[6].Type != AtkValueType.ManagedString)
            return;

        // Storage transfers explicitly open the player bag. Other title IDs can require game-only pickers.
        var titleId = values[1].Int;
        if (titleId is not (0 or RetainerTransferTitleId or SaddlebagTransferTitleId)) return;
        var storage = titleId switch
        {
            RetainerTransferTitleId => (InventorySource?)InventorySource.Retainer,
            SaddlebagTransferTitleId => InventorySource.Saddlebag,
            _ => null,
        };
        if (storage == InventorySource.Retainer)
            saddlebagInventoryHandoff.CancelToggle();

        if (storageBagDismissal.SuppressesRefresh(storage, bag.IsOpen, now))
        {
            // Teardown can send both a transfer refresh and an ordinary inventory toggle.
            refresh.AtkValueCount = 0;
            if (PluginInterface.IsDev)
                Log.Information("SphereBag ignored a Bag refresh (title {TitleId}) after a manual close during storage.", titleId);
            return;
        }
        var toggle = titleId == 0;

        // Let an already visible game window close normally when the option is enabled mid-session.
        if (toggle && redirectedBagAddon == 0 && wasFollowingGameInventory && actions.IsNativeInventoryOpen)
            return;

        if (toggle && (redirectedBagAddon != 0 || bag.IsOpen))
        {
            if (bag.IsOpen && IsFollowingSaddlebagForBag && !IsRetainerSessionOpen)
            {
                // FFXIV sends an ordinary inventory toggle before the retainer transfer starts.
                saddlebagInventoryHandoff.RequestToggle(now);
                refresh.AtkValueCount = 0;
                return;
            }

            saddlebagInventoryHandoff.Cancel();
            bag.Close();
            ClearRedirectedBag();
        }
        else
        {
            var ownsWindow = redirectedBagOwnsWindow || !bag.IsOpen || nativeBagOpenedWithGameInventory ||
                (storage == InventorySource.Retainer && saddlebagInventoryHandoff.OwnedClosePending);
            if (!bag.IsOpen && PluginInterface.IsDev)
                Log.Information("SphereBag requested the Bag from an FFXIV refresh (title {TitleId}).", titleId);
            bag.Open();
            if ((AtkUnitBase*)bag == null) return;
            if (storage != redirectedBagStorage) redirectedStorageObservedOpen = false;
            redirectedBagAddon = refresh.Addon.Address;
            redirectedBagOwnsWindow = ownsWindow;
            redirectedBagStorage = storage;
            redirectedBagOpenDeadline = now + 1000;
        }

        // Suppress the refresh payload before FFXIV draws the bag and its slot addons.
        refresh.AtkValueCount = 0;
        wasFollowingGameInventory = false;
        nativeBagAutoOpenPending = false;
        nativeBagOpenedWithGameInventory = false;
        inventory.RequestRefresh();
    }

    internal void OnNativeBagHidden()
    {
        if (disposing) return;
        saddlebagInventoryHandoff.Cancel();
        var retainerOpen = redirectedBagStorage == InventorySource.Retainer || IsRetainerSessionOpen ||
            nativeRetainerInventory is { IsOpen: true };
        var saddlebagOpen = redirectedBagStorage == InventorySource.Saddlebag || IsSaddlebagSessionOpen ||
            nativeSaddlebagInventory is { IsOpen: true };
        if (!retainerOpen && !saddlebagOpen) return;

        storageBagDismissal.Dismiss(retainerOpen, saddlebagOpen);
        nativeBagAutoOpenPending = false;
        nativeBagOpenedWithGameInventory = false;
        nativeBagOpenedWithRetainer = false;
        nativeBagOpenedWithSaddlebag = false;
        ClearRedirectedBag();
        if (PluginInterface.IsDev)
            Log.Information("SphereBag recorded a Bag close during storage (Retainer={Retainer}, Saddlebag={Saddlebag}).",
                retainerOpen, saddlebagOpen);
    }

    private void OnBagPreFinalize(AddonEvent _, AddonArgs args)
    {
        if (redirectedBagAddon == 0 || redirectedBagAddon != args.Addon.Address) return;
        EndRedirectedBagSession();
    }

    private void UpdateRedirectedBag()
    {
        if (redirectedBagAddon == 0) return;
        if (!CanUseGameInventory)
        {
            var ownsWindow = redirectedBagOwnsWindow;
            ClearRedirectedBag();
            if (ownsWindow) nativeInventory?.Close();
            return;
        }
        if (redirectedBagReady && nativeInventory is { IsOpen: false })
        {
            ClearRedirectedBag();
            return;
        }
        if (redirectedBagStorage is { } storage)
        {
            if (storage == InventorySource.Retainer ? IsRetainerSessionOpen : IsSaddlebagSessionOpen)
                redirectedStorageObservedOpen = true;
            else if (redirectedStorageObservedOpen)
            {
                EndRedirectedBagSession();
                return;
            }
        }
        if (!ShouldReplaceDefaultBag || nativeInventory is not { HasBagsSelected: true } bag)
        {
            RestoreRedirectedBag();
            return;
        }
        if (bag.CanReplaceDefaultWindow(InventorySource.Bags))
            redirectedBagReady = true;
        else if (Environment.TickCount64 >= redirectedBagOpenDeadline)
            RestoreRedirectedBag();
    }

    private void ClearRedirectedBag()
    {
        redirectedBagAddon = 0;
        redirectedBagOwnsWindow = false;
        redirectedBagStorage = null;
        redirectedStorageObservedOpen = false;
        redirectedBagReady = false;
        redirectedBagOpenDeadline = 0;
    }

    private void EndRedirectedBagSession()
    {
        var ownsWindow = redirectedBagOwnsWindow;
        var bag = nativeInventory;
        var fromSaddlebag = (redirectedBagStorage is null or InventorySource.Saddlebag) && IsFollowingSaddlebagForBag;
        ClearRedirectedBag();
        if (disposing || !ownsWindow) return;
        if (fromSaddlebag)
        {
            saddlebagInventoryHandoff.RequestOwnedClose(Environment.TickCount64);
            return;
        }

        _ = Framework.RunOnTick(() =>
        {
            if (!disposing) CloseNativeBagAfterStorageSession(bag);
        }, delayTicks: 1);
    }

    private void UpdatePendingSaddlebagInventoryClose()
    {
        if (!CanUseGameInventory || nativeInventory is not { IsOpen: true } bag)
        {
            saddlebagInventoryHandoff.Cancel();
            return;
        }

        var retainerOpen = IsRetainerSessionOpen;
        var openingRetainer = Configuration.Settings.AutoOpenRetainer &&
            Conditions[ConditionFlag.OccupiedSummoningBell];
        switch (saddlebagInventoryHandoff.Resolve(Environment.TickCount64, retainerOpen, openingRetainer))
        {
            case SaddlebagInventoryClose.Toggle:
                bag.Close();
                ClearRedirectedBag();
                break;
            case SaddlebagInventoryClose.OwnedWindow:
                CloseNativeBagAfterStorageSession(bag);
                break;
        }
    }

    private unsafe void RestoreRedirectedBag()
    {
        if (redirectedBagAddon == 0) return;
        ClearRedirectedBag();
        if (!CanUseGameInventory || actions.IsNativeInventoryOpen) return;
        // Allow the game's restoration request through the same lifecycle listener.
        bagReplacementBypassUntil = Environment.TickCount64 + 1000;
        var ui = UIModule.Instance();
        if (ui != null) ui->OpenInventory(0);
    }
}
