using SphereBag.Core;
using Dalamud.Game.Inventory;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;

namespace SphereBag.Services;

/// <summary>Hands individual user requests to the game after revalidating their live slot.</summary>
public sealed class ItemActions : IDisposable
{
    internal static readonly string[] BagInventoryAddons = ["Inventory", "InventoryLarge", "InventoryExpansion"];
    private static readonly string[] InteractionAddons =
    [
        "ContextMenu", "AddonContextSub", "ContextSub", "ContextIconMenu", "ContextIconMenuSub",
        "SelectYesno", "InputNumeric", "MateriaAttachDialog", "MateriaRetrieveDialog",
        "SalvageDialog", "ColorantColorPicker",
    ];
    private readonly IGameInventory inventory;
    private readonly IGameGui gui;
    private readonly IClientState client;
    private readonly IFramework framework;
    private readonly IPluginLog log;
    private readonly NativeInteractionSession interaction = new();
    private volatile bool disposed;

    public ItemActions(IGameInventory inventory, IGameGui gui, IClientState client,
        IFramework framework, IPluginLog log)
    {
        this.inventory = inventory;
        this.gui = gui;
        this.client = client;
        this.framework = framework;
        this.log = log;
        framework.Update += UpdateInteraction;
    }

    public string? Error { get; private set; }

    /// <summary>
    /// Set before queuing the native call so FFXIV receives input as soon as its menu appears.
    /// </summary>
    public bool IsInteractionActive => interaction.IsActive;

    public bool IsNativeInventoryOpen => BagInventoryAddons.Any(name => gui.GetAddonByName(name).IsVisible);

    internal bool TryOpenNativeContext(SpecialInventorySlot item, InventoryType container) =>
        TryOpenNativeContext(SpecialItemEntry(item, container));

    internal bool TryUseKeyItem(SpecialInventorySlot item) => TryUse(SpecialItemEntry(item, InventoryType.KeyItems));

    internal bool IsCurrent(SpecialInventorySlot item, InventoryType container) =>
        item.HasItem && TryValidate(SpecialItemEntry(item, container), out _, reportFailure: false);

    internal unsafe void RequestCrystalTransfer(InventoryType source, uint itemId, int slot, int referenceSlot)
    {
        if (disposed || interaction.IsActive || !client.IsLoggedIn) return;
        var retainers = RetainerManager.Instance();
        if (retainers == null || retainers->GetActiveRetainer() == null) return;
        var retainerId = retainers->LastSelectedRetainerId;
        _ = framework.RunOnTick(() => OpenCrystalTransfer(source, itemId, slot, referenceSlot, retainerId),
            delayTicks: 1);
    }

    private unsafe void OpenCrystalTransfer(InventoryType source, uint itemId, int slot, int referenceSlot, ulong retainerId)
    {
        if (disposed || interaction.IsActive || !client.IsLoggedIn) return;
        var retainers = RetainerManager.Instance();
        var agent = AgentRetainer.Instance();
        if (retainers == null || retainers->GetActiveRetainer() == null ||
            retainers->LastSelectedRetainerId != retainerId || agent == null || !agent->IsAgentActive() ||
            !InventoryContainers.IsLoaded((int)InventoryType.Crystals) ||
            !InventoryContainers.IsLoaded((int)InventoryType.RetainerCrystals))
            return;

        foreach (ref readonly var stack in inventory.GetInventoryItems((GameInventoryType)source))
        {
            if ((stack.InventorySlot != slot && stack.InventorySlot != referenceSlot) ||
                stack.IsEmpty || stack.ItemId != itemId || stack.Quantity <= 0)
                continue;

            // AgentRetainer's quantity commands open the same native dialog as the game UI.
            const ulong retrieveQuantity = 3;
            const ulong entrustQuantity = 4;
            BeginInteraction(expectingMenu: true);
            agent->InventoryContextEvent.HandleCallback(stack.InventorySlot, source, 0,
                source == InventoryType.Crystals ? entrustQuantity : retrieveQuantity);
            return;
        }
    }

    private static InventoryEntry SpecialItemEntry(SpecialInventorySlot item, InventoryType container) => new()
    {
        Source = container == InventoryType.RetainerCrystals ? InventorySource.Retainer : InventorySource.Bags,
        Container = (int)container,
        Slot = item.Slot,
        ItemId = item.ItemId,
        Quantity = item.Quantity,
    };

    /// <returns>True when opened, or queued for validation on the framework thread.</returns>
    internal bool TryOpenNativeContext(InventoryEntry entry)
    {
        if (entry.Source is not (InventorySource.Bags or InventorySource.Retainer or InventorySource.Saddlebag or
            InventorySource.PremiumSaddlebag or InventorySource.Armory or InventorySource.Equipped)) return false;
        Error = null;
        if (disposed || interaction.IsActive)
            return false;
        BeginInteraction(expectingMenu: true);
        if (!framework.IsInFrameworkUpdateThread)
        {
            _ = framework.RunOnFrameworkThread(() => OpenContextNow(entry));
            return true;
        }
        return OpenContextNow(entry);
    }

    /// <summary>Requests one use, with the game's normal restrictions and feedback.</summary>
    public bool TryUse(InventoryEntry entry)
    {
        Error = null;
        if (disposed || interaction.IsActive)
            return false;
        if ((entry.Source != InventorySource.Bags && entry.Source != InventorySource.Retainer) || entry.IsCollectable || entry.IsEquippable)
            return Fail("Using this item is not available here. Use the game context menu instead.");
        BeginInteraction(expectingMenu: false);
        if (!framework.IsInFrameworkUpdateThread)
        {
            _ = framework.RunOnFrameworkThread(() => UseNow(entry));
            return true;
        }
        return UseNow(entry);
    }

    private unsafe bool OpenContextNow(InventoryEntry entry)
    {
        // A queued UI request may outlive plugin unload.
        if (disposed)
            return false;
        try
        {
            if (!TryValidate(entry, out _))
                return false;

            var agent = AgentInventoryContext.Instance();
            if (agent == null)
            return Fail("The game context menu is currently unavailable.");

            // Native bag slots use the inventory context agent's addon ID.
            BeginInteraction(expectingMenu: true);
            agent->OpenForItemSlot((InventoryType)entry.Container, entry.Slot, 0, agent->AddonId);
            log.Information("SphereBag requested the game context menu for native {Source} slot {Container}/{Slot}.",
                entry.Source, entry.Container, entry.Slot);
            Error = null;
            return true;
        }
        catch (Exception ex)
        {
            log.Error(ex, "SphereBag could not open the native inventory context menu.");
            return Fail("The game context menu could not be opened. See /xllog for details.");
        }
    }

    private unsafe bool UseNow(InventoryEntry entry)
    {
        if (disposed)
            return false;
        try
        {
            if (!TryValidate(entry, out var liveItemId))
                return false;
            var agent = AgentInventoryContext.Instance();
            if (agent == null)
            return Fail("The game action is currently unavailable.");

            // UseItem accepts the live quality-aware ID and an exact inventory/slot.
            // It applies the same restrictions as selecting Use in the game menu.
            BeginInteraction(expectingMenu: false);
            agent->UseItem(liveItemId, (InventoryType)entry.Container, (uint)entry.Slot);
            Error = null;
            return true;
        }
        catch (Exception ex)
        {
            log.Error(ex, "SphereBag could not request item use.");
            return Fail("The item could not be used. See /xllog for details.");
        }
    }

    private bool TryValidate(InventoryEntry entry, out uint liveItemId, bool reportFailure = true)
    {
        liveItemId = 0;
        var keyItems = entry.Container == (int)InventoryType.KeyItems && entry.Source == InventorySource.Bags;
        var crystals = (entry.Source, (InventoryType)entry.Container) is
            (InventorySource.Bags, InventoryType.Crystals) or (InventorySource.Retainer, InventoryType.RetainerCrystals);
        if (!client.IsLoggedIn || (!keyItems && !crystals && !InventoryContainers.BelongsTo(entry.Source, entry.Container)) ||
            !InventoryContainers.IsLoaded(entry.Container))
            return reportFailure && Fail("This bag is not currently loaded.");

        foreach (ref readonly var current in inventory.GetInventoryItems((GameInventoryType)entry.Container))
        {
            if (current.InventorySlot != entry.Slot)
                continue;
            if (!current.IsEmpty && current.Quantity == entry.Quantity &&
                (keyItems || crystals ? current.ItemId == entry.ItemId :
                    current.BaseItemId == entry.ItemId && current.IsHq == entry.IsHq &&
                    current.IsCollectable == entry.IsCollectable))
            {
                liveItemId = current.ItemId;
                return true;
            }
            break;
        }
        return reportFailure && Fail("The inventory slot changed. Click again after the inventory refreshes.");
    }

    private void BeginInteraction(bool expectingMenu) =>
        interaction.Begin(Environment.TickCount64, expectingMenu);

    private void UpdateInteraction(IFramework _)
    {
        if (!interaction.IsActive || disposed)
            return;
        // Poll only inside our own interaction, never hide SphereBag for unrelated game menus.
        var loggedIn = client.IsLoggedIn;
        var visible = loggedIn && InteractionAddons.Any(name => gui.GetAddonByName(name).IsVisible);
        if (interaction.Update(Environment.TickCount64, loggedIn, visible))
            Error = "The game did not open a context menu. Try again.";
    }

    public void Dispose()
    {
        disposed = true;
        interaction.End();
        framework.Update -= UpdateInteraction;
    }


    private bool Fail(string message)
    {
        Error = message;
        interaction.End();
        return false;
    }
}
