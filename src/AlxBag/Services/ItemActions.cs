using AlxBag.Core;
using Dalamud.Game.Inventory;
using Dalamud.Game.NativeWrapper;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;

namespace AlxBag.Services;

/// <summary>Hands individual user requests to the game after revalidating their live slot.</summary>
public sealed class ItemActions : IDisposable
{
    internal static IEnumerable<string> NativeInteractionAddons => InteractionAddons;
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
    /// Set before queuing the native call, so the overlay can release mouse input and
    /// stop covering the game's menu before that menu first appears.
    /// </summary>
    public bool IsInteractionActive => interaction.IsActive;

    public bool IsNativeInventoryOpen => GetOwner(InventorySource.Bags).IsVisible;

    /// <returns>True when opened, or queued for validation on the framework thread.</returns>
    public bool TryOpenContext(InventoryEntry entry)
    {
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
        if (entry.Source != InventorySource.Bags || entry.IsCollectable || entry.IsEquippable)
            return Fail("Benutzen ist hier nur für normale Gegenstände in deinen Taschen verfügbar. Verwende sonst das Spiel-Kontextmenü.");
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

            var owner = GetOwner(entry.Source);
            if (!owner.IsVisible)
                return Fail("Öffne zuerst das zugehörige Spielinventar (Tasche, Arsenal, Charakter oder Satteltasche).");

            var agent = AgentInventoryContext.Instance();
            if (agent == null)
                return Fail("Das Spiel-Kontextmenü ist gerade nicht verfügbar.");

            BeginInteraction(expectingMenu: true);
            agent->OpenForItemSlot((InventoryType)entry.Container, entry.Slot, 0, owner.Id);
            Error = null;
            return true;
        }
        catch (Exception ex)
        {
            log.Error(ex, "AlxBag could not open the native inventory context menu.");
            return Fail("Das Spiel-Kontextmenü konnte nicht geöffnet werden. Details unter /xllog.");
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
                return Fail("Die Spielaktion ist gerade nicht verfügbar.");

            // UseItem accepts the live quality-aware ID and an exact inventory/slot.
            // It applies the same restrictions as selecting Use in the game menu.
            BeginInteraction(expectingMenu: false);
            agent->UseItem(liveItemId, (InventoryType)entry.Container, (uint)entry.Slot);
            Error = null;
            return true;
        }
        catch (Exception ex)
        {
            log.Error(ex, "AlxBag could not request item use.");
            return Fail("Der Gegenstand konnte nicht benutzt werden. Details unter /xllog.");
        }
    }

    private bool TryValidate(InventoryEntry entry, out uint liveItemId)
    {
        liveItemId = 0;
        if (!client.IsLoggedIn || !InventoryContainers.BelongsTo(entry.Source, entry.Container) ||
            !InventoryContainers.IsLoaded(entry.Container))
            return Fail("Diese Tasche ist gerade nicht geladen.");

        foreach (ref readonly var current in inventory.GetInventoryItems((GameInventoryType)entry.Container))
        {
            if (current.InventorySlot != entry.Slot)
                continue;
            if (!current.IsEmpty && current.BaseItemId == entry.ItemId && current.IsHq == entry.IsHq &&
                current.IsCollectable == entry.IsCollectable && current.Quantity == entry.Quantity)
            {
                liveItemId = current.ItemId;
                return true;
            }
            break;
        }
        return Fail("Der Inventarplatz hat sich geändert. Bitte nach der Aktualisierung erneut anklicken.");
    }

    private void BeginInteraction(bool expectingMenu) =>
        interaction.Begin(Environment.TickCount64, expectingMenu);

    private void UpdateInteraction(IFramework _)
    {
        if (!interaction.IsActive || disposed)
            return;
        // Poll only inside our own interaction, never hide AlxBag for unrelated game menus.
        var loggedIn = client.IsLoggedIn;
        var visible = loggedIn && InteractionAddons.Any(name => gui.GetAddonByName(name).IsVisible);
        if (interaction.Update(Environment.TickCount64, loggedIn, visible))
            Error = "Das Spiel hat kein Kontextmenü geöffnet. Bitte das zugehörige Originalinventar geöffnet lassen und erneut versuchen.";
    }

    public void Dispose()
    {
        disposed = true;
        interaction.End();
        framework.Update -= UpdateInteraction;
    }

    private AtkUnitBasePtr GetOwner(InventorySource source)
    {
        string[] names = source switch
        {
            InventorySource.Bags => ["Inventory", "InventoryLarge", "InventoryExpansion"],
            InventorySource.Armory => ["ArmouryBoard"],
            InventorySource.Equipped => ["Character"],
            InventorySource.Saddlebag or InventorySource.PremiumSaddlebag => ["InventoryBuddy", "InventoryBuddy2"],
            _ => [],
        };
        foreach (var name in names)
        {
            var addon = gui.GetAddonByName(name);
            if (addon.IsVisible)
                return addon;
        }
        return default;
    }

    private bool Fail(string message)
    {
        Error = message;
        interaction.End();
        return false;
    }
}
