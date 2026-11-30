using SphereBag.Core;
using SphereBag.Services;
using SphereBag.Windows;
using System.Numerics;
using Dalamud.Game.Command;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Dalamud.Bindings.ImGui;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit;

namespace SphereBag;

public sealed partial class Plugin : IDalamudPlugin
{
    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager Commands { get; private set; } = null!;
    [PluginService] internal static IGameInventory GameInventory { get; private set; } = null!;
    [PluginService] internal static IDataManager Data { get; private set; } = null!;
    [PluginService] internal static IClientState Client { get; private set; } = null!;
    [PluginService] internal static ICondition Conditions { get; private set; } = null!;
    [PluginService] internal static IPlayerState Player { get; private set; } = null!;
    [PluginService] internal static IFramework Framework { get; private set; } = null!;
    [PluginService] internal static IGameGui GameGui { get; private set; } = null!;
    [PluginService] internal static ITextureProvider Textures { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;
    [PluginService] internal static IChatGui Chat { get; private set; } = null!;
    [PluginService] internal static IAddonLifecycle AddonLifecycle { get; private set; } = null!;

    private static readonly string[] RetainerInventoryAddons = ["InventoryRetainer", "InventoryRetainerLarge"];
    private const string InventoryCommand = "/spherebag";
    private const string LegacyInventoryCommand = "/alxbag";
    private const string ArmouryInventoryAddon = "ArmouryBoard";
    private const string EquippedInventoryAddon = "Character";
    private static readonly bool EnableNativeArmoury = false;
    private static readonly bool EnableNativeEquipped = false;

    private readonly InventoryService inventory;
    private readonly ItemActions actions;
    private readonly DefaultInventoryVisibility defaultInventoryVisibility;
    private NativeInventoryWindow? nativeInventory;
    private NativeInventoryWindow? nativeRetainerInventory;
    private NativeInventoryWindow? nativeSaddlebagInventory;
    private NativeInventoryWindow? nativeArmouryInventory;
    private NativeInventoryWindow? nativeEquippedInventory;
    private NativeConfigWindow? nativeConfig;
    private volatile bool nativeUiReady;
    private volatile bool kamiToolKitInitialized;
    private volatile bool disposing;
    private bool defaultInventoryVisibilityFailed;
    private bool wasRetainerOpen;
    private bool wasFollowingRetainer;
    private bool nativeRetainerOpenedAutomatically;
    private bool nativeBagOpenedWithRetainer;
    private volatile bool retainerLifecycleOpen;
    private volatile bool retainerLifecycleObserved;
    private bool wasSaddlebagOpen;
    private bool wasFollowingSaddlebag;
    private bool nativeSaddlebagOpenedAutomatically;
    private bool nativeSaddlebagAutoOpenPending;
    private bool nativeBagOpenedWithSaddlebag;
    private volatile bool armouryLifecycleOpen;
    private volatile bool armouryLifecycleObserved;
    private bool wasArmouryOpen;
    private bool nativeArmouryPairPositioned;
    private bool nativeBagOpenedWithArmoury;
    private volatile bool equippedLifecycleOpen;
    private volatile bool equippedLifecycleObserved;
    private bool wasEquippedOpen;
    private bool nativeEquippedPairPositioned;
    private bool nativeBagOpenedWithEquipped;
    private bool wasFollowingGameInventory;
    private bool nativeBagAutoOpenPending;
    private bool nativeBagOpenedWithGameInventory;
    private bool nativeInteractionWasActive;
    private bool gameOwnsCursor;
    private bool previousCursorOverride;
    private bool ownsSoftwareCursor;
    private bool previousSoftwareCursor;

    internal Configuration Configuration { get; }
    internal GameCurrencyService Currencies { get; }
    internal bool IsSaddlebagSessionOpen =>
        DefaultInventoryVisibility.SaddlebagAddons.Any(defaultInventoryVisibility.IsOpen);
    internal bool IsArmourySessionOpen =>
        EnableNativeArmoury &&
        (armouryLifecycleObserved ? armouryLifecycleOpen : GameGui.GetAddonByName(ArmouryInventoryAddon).IsVisible);
    internal bool IsEquippedSessionOpen =>
        EnableNativeEquipped &&
        (equippedLifecycleObserved ? equippedLifecycleOpen : GameGui.GetAddonByName(EquippedInventoryAddon).IsVisible);

    public Plugin()
    {
        Configuration = PluginInterface.GetPluginConfig() as Configuration ?? new();
        Configuration.Normalize();
        PluginInterface.SavePluginConfig(Configuration);
        Currencies = new(Data, Client, Player, Log);
        defaultInventoryVisibility = new(GameGui);
        inventory = new(GameInventory, Data, Client, Player, GameGui, Framework, Log, defaultInventoryVisibility.IsOpen);
        actions = new(GameInventory, GameGui, Client, Framework, Log);
        Commands.AddHandler(InventoryCommand, new CommandInfo(OnCommand)
        {
            HelpMessage = "Open your inventory. Subcommands: config, refresh, help; /spherebag <query>.",
        });
        Commands.AddHandler(LegacyInventoryCommand, new CommandInfo(OnCommand) { ShowInHelp = false });
        PluginInterface.UiBuilder.Draw += DrawUi;
        PluginInterface.UiBuilder.OpenMainUi += OpenMain;
        PluginInterface.UiBuilder.OpenConfigUi += OpenConfig;
        AddonLifecycle.RegisterListener(AddonEvent.PostSetup, RetainerInventoryAddons, OnRetainerPostSetup);
        AddonLifecycle.RegisterListener(AddonEvent.PreFinalize, RetainerInventoryAddons, OnRetainerPreFinalize);
        AddonLifecycle.RegisterListener(AddonEvent.PostSetup, DefaultInventoryVisibility.SaddlebagAddons, OnSaddlebagShown);
        AddonLifecycle.RegisterListener(AddonEvent.PostShow, DefaultInventoryVisibility.SaddlebagAddons, OnSaddlebagShown);
        if (EnableNativeArmoury)
        {
            AddonLifecycle.RegisterListener(AddonEvent.PostSetup, ArmouryInventoryAddon, OnArmouryPostSetup);
            AddonLifecycle.RegisterListener(AddonEvent.PreFinalize, ArmouryInventoryAddon, OnArmouryPreFinalize);
        }
        if (EnableNativeEquipped)
        {
            AddonLifecycle.RegisterListener(AddonEvent.PostSetup, EquippedInventoryAddon, OnEquippedPostSetup);
            AddonLifecycle.RegisterListener(AddonEvent.PreFinalize, EquippedInventoryAddon, OnEquippedPreFinalize);
        }
        AddonLifecycle.RegisterListener(AddonEvent.PostSetup, ItemActions.BagInventoryAddons, OnBagPostSetup);
        AddonLifecycle.RegisterListener(AddonEvent.PreRefresh, ItemActions.BagInventoryAddons, OnBagPreRefresh);
        AddonLifecycle.RegisterListener(AddonEvent.PreFinalize, ItemActions.BagInventoryAddons, OnBagPreFinalize);
        AddonLifecycle.RegisterListener(AddonEvent.PreFinalize, DefaultInventoryVisibility.SaddlebagAddons,
            defaultInventoryVisibility.OnGameWindowClosing);
        AddonLifecycle.RegisterListener(AddonEvent.PostHide, DefaultInventoryVisibility.SaddlebagAddons,
            defaultInventoryVisibility.OnGameWindowClosing);
        AddonLifecycle.RegisterListener(AddonEvent.PreFinalize, DefaultInventoryVisibility.RetainerAddons,
            defaultInventoryVisibility.OnGameWindowClosing);
        Framework.Update += OnFramework;
        inventory.Start();
        _ = InitializeNativeUi();
        Log.Information("SphereBag {Version} loaded with native context menus, item use and hotbar drag.", typeof(Plugin).Assembly.GetName().Version?.ToString() ?? "unknown");
    }

    internal void Save()
    {
        PluginInterface.SavePluginConfig(Configuration);
        nativeInventory?.RefreshFromSettings();
        nativeRetainerInventory?.RefreshFromSettings();
        nativeSaddlebagInventory?.RefreshFromSettings();
        nativeArmouryInventory?.RefreshFromSettings();
        nativeEquippedInventory?.RefreshFromSettings();
        nativeConfig?.RefreshFromSettings();
    }

    private void DrawUi()
    {
        var active = actions.IsInteractionActive;
        UpdateSoftwareCursor(active);
        if (active)
        {
            if (!nativeInteractionWasActive)
            {
                ImGuiP.ClearActiveID();
                ImGuiP.ClearDragDrop();
                ImGui.GetIO().MouseDownOwned.Clear();
            }
            ImGui.SetNextFrameWantCaptureMouse(false);
            ImGui.SetNextFrameWantCaptureKeyboard(false);
            ImGui.GetIO().WantCaptureMouse = false;
            ImGui.GetIO().WantCaptureKeyboard = false;
        }
        nativeInteractionWasActive = active;
    }

    private void UpdateGameCursorOwnership(bool active)
    {
        if (active && !gameOwnsCursor)
        {
            // OverrideGameCursor controls the shared backend. Change it once per
            // owned interaction and restore its previous value on leave/unload.
            previousCursorOverride = PluginInterface.UiBuilder.OverrideGameCursor;
            PluginInterface.UiBuilder.OverrideGameCursor = false;
            gameOwnsCursor = true;
        }
        else if (!active && gameOwnsCursor)
        {
            PluginInterface.UiBuilder.OverrideGameCursor = previousCursorOverride;
            gameOwnsCursor = false;
        }
    }

    private void UpdateSoftwareCursor(bool active)
    {
        if (active)
        {
            if (!ownsSoftwareCursor)
            {
                previousSoftwareCursor = ImGui.GetIO().MouseDrawCursor;
                ownsSoftwareCursor = true;
            }
            // FFXIV may itself use a software cursor. Never draw ImGui's cursor
            // over that cursor while our own inventory owns this interaction.
            ImGui.GetIO().MouseDrawCursor = false;
        }
        else if (ownsSoftwareCursor)
        {
            ImGui.GetIO().MouseDrawCursor = previousSoftwareCursor;
            ownsSoftwareCursor = false;
        }
    }


    private void OpenMain() => OpenNativeBag();

    private void OpenNativeBag(bool toggle = false, string? query = null)
    {
        _ = Framework.RunOnFrameworkThread(() =>
        {
            if (disposing) return;
            if (!Client.IsLoggedIn || !nativeUiReady || nativeInventory is not { } bag)
            {
                Chat.Print("SphereBag's native inventory is unavailable. Log in and wait for the plugin to initialize.", "SphereBag");
                return;
            }

            nativeBagAutoOpenPending = false;
            nativeBagOpenedWithGameInventory = false;
            nativeBagOpenedWithRetainer = false;
            nativeBagOpenedWithSaddlebag = false;
            nativeBagOpenedWithArmoury = false;
            nativeBagOpenedWithEquipped = false;
            redirectedBagOwnsWindow = false;

            if (query is not null) bag.SetSearch(query);
            if (toggle) bag.Toggle();
            else bag.Open();
        });
    }
    internal void OpenConfig()
    {
        if (nativeUiReady && nativeConfig is not null)
            nativeConfig.Open();
        else
            Chat.Print("SphereBag's settings are unavailable. Wait for the plugin to initialize.", "SphereBag");
    }

    private async Task InitializeNativeUi()
    {
        var previousLogLevel = Log.MinimumLogLevel;
        try
        {
            await Framework.RunOnFrameworkThread(() =>
            {
                if (disposing) return;
                KamiToolKitLibrary.Initialize(PluginInterface);
                Log.MinimumLogLevel = previousLogLevel;
                kamiToolKitInitialized = true;
                nativeInventory = new NativeInventoryWindow(inventory, GameInventory, actions, this, Log);
                nativeRetainerInventory = new NativeInventoryWindow(inventory, GameInventory, actions, this, Log,
                    InventorySource.Retainer);
                nativeSaddlebagInventory = new NativeInventoryWindow(inventory, GameInventory, actions, this, Log,
                    InventorySource.Saddlebag);
                if (EnableNativeArmoury)
                    nativeArmouryInventory = new NativeInventoryWindow(inventory, GameInventory, actions, this, Log,
                        InventorySource.Armory);
                if (EnableNativeEquipped)
                    nativeEquippedInventory = new NativeInventoryWindow(inventory, GameInventory, actions, this, Log,
                        InventorySource.Equipped);
                nativeConfig = new NativeConfigWindow(this);
                nativeUiReady = true;
            });
            if (nativeUiReady) Log.Information("SphereBag native inventory and configuration windows initialized and ready to open.");
        }
        catch (Exception ex)
        {
            Log.MinimumLogLevel = previousLogLevel;
            Log.Error(ex, "SphereBag could not initialize its native inventory window.");
            if (!disposing) Chat.Print("SphereBag could not open its native inventory window. See /xllog for details.", "SphereBag");
        }
    }

    private void OnCommand(string command, string args)
    {
        switch (args.Trim().ToLowerInvariant())
        {
            case "": case "native": OpenNativeBag(toggle: true); break;
            case "config": case "settings": OpenConfig(); break;
            case "refresh": inventory.RequestRefresh(); break;
            case "native-retainer":
                if (!nativeUiReady || !inventory.IsRetainerOpen)
                    Chat.Print("Open a retainer inventory first.", "SphereBag");
                else _ = Framework.RunOnFrameworkThread(() => nativeRetainerInventory?.Toggle());
                break;
            case "native-saddlebag":
                if (!nativeUiReady || !IsSaddlebagSessionOpen)
                    Chat.Print("Open the Chocobo Saddlebag first.", "SphereBag");
                else _ = Framework.RunOnFrameworkThread(() => nativeSaddlebagInventory?.Toggle());
                break;
            case "native-armoury":
            case "native-armory":
                Chat.Print("The native Armoury integration is currently disabled.", "SphereBag");
                break;
            case "native-equipped":
                Chat.Print("The native Equipped integration is currently disabled.", "SphereBag");
                break;
            case "dragdebug": _ = Framework.RunOnFrameworkThread(() =>
            {
                if (Client.IsLoggedIn) InventoryDragDiagnostics.LogDiagnostics(GameGui, Log);
            }); break;
            case "help":
                Chat.Print("/spherebag: open · config: settings · refresh: reload. Example: hq ilvl:>=600 or source:bags -collectable", "SphereBag");
                break;
            default: OpenNativeBag(query: args.Trim()); break;
        }
    }

    private void OnFramework(IFramework framework)
    {
        if (disposing) return;
        try
        {
            UpdateGameCursorOwnership(actions.IsInteractionActive);
            UpdateNativeRetainerWindow();
            UpdateNativeSaddlebagWindow();
            UpdateNativeArmouryWindow();
            UpdateNativeEquippedWindow();
            UpdateRedirectedBag();
            UpdateNativeBagWindow();
            UpdateDefaultInventoryVisibility();
        }
        catch (Exception ex) when (defaultInventoryVisibility.HasHiddenWindows || redirectedBagAddon != 0)
        {
            RestoreDefaultInventoryAfterFailure(ex);
        }
    }

    internal void RestoreDefaultInventoryAfterFailure(Exception error)
    {
        if (!defaultInventoryVisibility.HasHiddenWindows && redirectedBagAddon == 0) return;
        defaultInventoryVisibilityFailed = true;
        defaultInventoryVisibility.RestoreAll();
        RestoreRedirectedBag();
        Log.Error(error, "SphereBag restored the default inventory windows after a native UI update failed.");
    }

    private void UpdateDefaultInventoryVisibility()
    {
        if (defaultInventoryVisibilityFailed || !nativeUiReady || !CanUseGameInventory || !inventory.IsReady)
        {
            if (defaultInventoryVisibility.HasHiddenWindows) defaultInventoryVisibility.RestoreAll();
            return;
        }

        var settings = Configuration.Settings;
        defaultInventoryVisibility.Update(DefaultInventoryVisibility.SaddlebagAddons,
            settings.AutoOpenSaddlebag && settings.HideDefaultSaddlebag && CanReplaceDefaultSaddlebag());
        defaultInventoryVisibility.Update(DefaultInventoryVisibility.RetainerAddons,
            settings.AutoOpenRetainer && settings.HideDefaultRetainer && IsRetainerSessionOpen &&
            nativeRetainerInventory?.CanReplaceDefaultWindow(InventorySource.Retainer) == true);
    }

    private bool CanReplaceDefaultSaddlebag()
    {
        if (!IsSaddlebagSessionOpen || nativeSaddlebagInventory is not { } window) return false;
        // Both sources remain accessible from the native source selector when loaded.
        return window.CanReplaceDefaultWindow(InventorySource.Saddlebag) ||
            window.CanReplaceDefaultWindow(InventorySource.PremiumSaddlebag);
    }

    internal void CloseReplacedStorageWithNativeWindow(InventorySource source)
    {
        storageBagDismissal.StorageClosing(source, Environment.TickCount64);
        if (!ShouldCloseReplacedStorage(source)) return;
        var isRetainer = source == InventorySource.Retainer;
        var close = defaultInventoryVisibility.CaptureGameWindowClose(
            isRetainer ? DefaultInventoryVisibility.RetainerAddons : DefaultInventoryVisibility.SaddlebagAddons,
            isRetainer);
        if (close is null) return;

        // Let the native addon finish hiding before closing any game-owned addon.
        _ = Framework.RunOnTick(() =>
        {
            if (!ShouldCloseReplacedStorage(source)) return;
            storageBagDismissal.StorageClosing(source, Environment.TickCount64);
            close();
        }, delayTicks: 1);
    }

    private bool ShouldCloseReplacedStorage(InventorySource source)
    {
        if (disposing || defaultInventoryVisibilityFailed || !CanUseGameInventory) return false;
        var settings = Configuration.Settings;
        return source switch
        {
            InventorySource.Retainer => settings.AutoOpenRetainer && settings.HideDefaultRetainer && IsRetainerSessionOpen,
            InventorySource.Saddlebag => settings.AutoOpenSaddlebag && settings.HideDefaultSaddlebag && IsSaddlebagSessionOpen,
            _ => false,
        };
    }

    private void UpdateNativeRetainerWindow()
    {
        if (!nativeUiReady || nativeRetainerInventory is null)
            return;

        var retainerOpen = IsRetainerSessionOpen;
        if (retainerOpen && !wasRetainerOpen) storageBagDismissal.StorageOpened(InventorySource.Retainer);
        var follow = retainerOpen && Configuration.Settings.AutoOpenRetainer;
        if (follow && !wasFollowingRetainer)
        {
            var openBag = !storageBagDismissal.IsDismissed(InventorySource.Retainer);
            nativeBagOpenedWithRetainer = openBag && redirectedBagAddon == 0 &&
                nativeInventory is { IsOpen: false };
            nativeRetainerOpenedAutomatically = !nativeRetainerInventory.IsOpen;
            if (openBag && nativeInventory is { IsOpen: false } && PluginInterface.IsDev)
                Log.Information("SphereBag requested the Bag for a newly followed Retainer session.");
            if (openBag) nativeInventory?.Open();
            nativeRetainerInventory.Open();
        }
        else if ((!retainerOpen && wasRetainerOpen) || (!follow && wasFollowingRetainer))
        {
            if (!retainerOpen || nativeRetainerOpenedAutomatically) nativeRetainerInventory.Close();
            nativeRetainerOpenedAutomatically = false;
            if (nativeBagOpenedWithRetainer)
            {
                var bagWindow = nativeInventory;
                Framework.RunOnTick(() =>
                {
                    if (!disposing && (!IsRetainerSessionOpen || !Configuration.Settings.AutoOpenRetainer))
                        CloseNativeBagAfterStorageSession(bagWindow);
                }, delayTicks: 1);
            }
            nativeBagOpenedWithRetainer = false;
        }
        wasRetainerOpen = retainerOpen;
        wasFollowingRetainer = follow;
    }

    // The game can reuse inventory addons, so read their live visibility each tick.
    private bool ShouldFollowGameInventory =>
        !storageBagDismissal.GameInventoryFollowSuspended && redirectedBagAddon == 0 && Configuration.Settings.AutoOpen &&
        Client.IsLoggedIn && actions.IsNativeInventoryOpen;

    private unsafe void UpdateNativeBagWindow()
    {
        if (disposing || !nativeUiReady || nativeInventory is not { } bagWindow)
            return;

        if (storageBagDismissal.GameInventoryFollowSuspended)
            storageBagDismissal.UpdateGameInventoryFollow(
                IsRetainerSessionOpen || nativeRetainerInventory is { IsOpen: true },
                IsSaddlebagSessionOpen || nativeSaddlebagInventory is { IsOpen: true },
                actions.IsNativeInventoryOpen, Environment.TickCount64);

        var follow = ShouldFollowGameInventory;
        if (follow && !wasFollowingGameInventory)
            nativeBagAutoOpenPending = !bagWindow.IsOpen;

        if (!follow)
            nativeBagAutoOpenPending = false;
        else if (nativeBagAutoOpenPending)
        {
            if (bagWindow.IsOpen)
                nativeBagAutoOpenPending = false;
            else if ((AtkUnitBase*)bagWindow is null)
            {
                // A rapid reopen may need to wait for the previous addon to finalize.
                nativeBagAutoOpenPending = false;
                nativeBagOpenedWithGameInventory = true;
                bagWindow.Open();
                if (PluginInterface.IsDev)
                    Log.Information("SphereBag requested the native Bag for the visible game inventory.");
            }
        }

        if (!follow && wasFollowingGameInventory && nativeBagOpenedWithGameInventory)
        {
            Framework.RunOnTick(() =>
            {
                if (disposing || !nativeBagOpenedWithGameInventory || ShouldFollowGameInventory)
                    return;
                nativeBagOpenedWithGameInventory = false;
                if (Configuration.Settings.AutoOpenRetainer && IsRetainerSessionOpen)
                {
                    nativeBagOpenedWithRetainer = true;
                    return;
                }
                if (Configuration.Settings.AutoOpenSaddlebag && IsSaddlebagSessionOpen)
                {
                    nativeBagOpenedWithSaddlebag = true;
                    return;
                }
                if (IsArmourySessionOpen)
                {
                    nativeBagOpenedWithArmoury = true;
                    return;
                }
                if (IsEquippedSessionOpen)
                {
                    nativeBagOpenedWithEquipped = true;
                    return;
                }
                bagWindow.Close();
            }, delayTicks: 1);
        }
        wasFollowingGameInventory = follow;
    }

    private void CloseNativeBagAfterStorageSession(NativeInventoryWindow? bagWindow)
    {
        if (redirectedBagAddon != 0 || bagWindow is not { IsOpen: true }) return;
        if (ShouldFollowGameInventory)
            nativeBagOpenedWithGameInventory = true;
        else if (Configuration.Settings.AutoOpenRetainer && IsRetainerSessionOpen)
            nativeBagOpenedWithRetainer = true;
        else if (Configuration.Settings.AutoOpenSaddlebag && IsSaddlebagSessionOpen)
            nativeBagOpenedWithSaddlebag = true;
        else
            bagWindow.Close();
    }

    private unsafe void UpdateNativeSaddlebagWindow()
    {
        if (!nativeUiReady || nativeSaddlebagInventory is null)
            return;

        var saddlebagOpen = IsSaddlebagSessionOpen;
        if (saddlebagOpen && !wasSaddlebagOpen) storageBagDismissal.StorageOpened(InventorySource.Saddlebag);
        var follow = saddlebagOpen && Configuration.Settings.AutoOpenSaddlebag;
        if (follow && !wasFollowingSaddlebag)
        {
            var openBag = !storageBagDismissal.IsDismissed(InventorySource.Saddlebag);
            nativeBagOpenedWithSaddlebag = openBag && redirectedBagAddon == 0 &&
                nativeInventory is { IsOpen: false };
            nativeSaddlebagOpenedAutomatically = !nativeSaddlebagInventory.IsOpen;
            nativeSaddlebagAutoOpenPending = nativeSaddlebagOpenedAutomatically;
            inventory.RequestRefresh();
            if (openBag) nativeInventory?.Open();
        }
        else if ((!saddlebagOpen && wasSaddlebagOpen) || (!follow && wasFollowingSaddlebag))
        {
            if (!saddlebagOpen || nativeSaddlebagOpenedAutomatically) nativeSaddlebagInventory.Close();
            nativeSaddlebagOpenedAutomatically = false;
            nativeSaddlebagAutoOpenPending = false;
            if (nativeBagOpenedWithSaddlebag)
            {
                var bagWindow = nativeInventory;
                Framework.RunOnTick(() =>
                {
                    if (!disposing && (!IsSaddlebagSessionOpen || !Configuration.Settings.AutoOpenSaddlebag))
                        CloseNativeBagAfterStorageSession(bagWindow);
                }, delayTicks: 1);
            }
            nativeBagOpenedWithSaddlebag = false;
        }
        wasSaddlebagOpen = saddlebagOpen;
        wasFollowingSaddlebag = follow;

        if (!follow || !nativeSaddlebagAutoOpenPending) return;
        if (nativeSaddlebagInventory.IsOpen)
            nativeSaddlebagAutoOpenPending = false;
        else if ((AtkUnitBase*)nativeSaddlebagInventory is null)
        {
            // KamiToolKit ignores Open until the previous addon instance is deallocated.
            nativeSaddlebagAutoOpenPending = false;
            nativeSaddlebagInventory.Open();
        }
    }

    private bool IsRetainerSessionOpen =>
        retainerLifecycleObserved ? retainerLifecycleOpen : inventory.IsRetainerOpen;

    private void UpdateNativeArmouryWindow()
    {
        if (!nativeUiReady || nativeArmouryInventory is null)
            return;

        var armouryOpen = IsArmourySessionOpen;
        if (armouryOpen && !wasArmouryOpen)
        {
            nativeBagOpenedWithArmoury = nativeInventory is { IsOpen: false };
            nativeInventory?.Open();
            nativeArmouryInventory.Open();
            nativeArmouryPairPositioned = false;
        }
        else if (!armouryOpen && wasArmouryOpen)
        {
            nativeArmouryInventory.Close();
            if (nativeBagOpenedWithArmoury)
            {
                var bagWindow = nativeInventory;
                Framework.RunOnTick(() =>
                {
                    if (!disposing && !IsArmourySessionOpen)
                        bagWindow?.Close();
                }, delayTicks: 1);
            }
            nativeBagOpenedWithArmoury = false;
            nativeArmouryPairPositioned = false;
        }
        wasArmouryOpen = armouryOpen;

        if (!nativeArmouryPairPositioned && nativeInventory is { IsOpen: true } && nativeArmouryInventory.IsOpen)
        {
            PositionNativePair(nativeArmouryInventory);
            nativeArmouryPairPositioned = true;
        }
    }

    private void UpdateNativeEquippedWindow()
    {
        if (!nativeUiReady || nativeEquippedInventory is null)
            return;

        var equippedOpen = IsEquippedSessionOpen;
        if (equippedOpen && !wasEquippedOpen)
        {
            nativeBagOpenedWithEquipped = nativeInventory is { IsOpen: false };
            nativeInventory?.Open();
            nativeEquippedInventory.Open();
            nativeEquippedPairPositioned = false;
        }
        else if (!equippedOpen && wasEquippedOpen)
        {
            nativeEquippedInventory.Close();
            if (nativeBagOpenedWithEquipped)
            {
                var bagWindow = nativeInventory;
                Framework.RunOnTick(() =>
                {
                    if (!disposing && !IsEquippedSessionOpen)
                        bagWindow?.Close();
                }, delayTicks: 1);
            }
            nativeBagOpenedWithEquipped = false;
            nativeEquippedPairPositioned = false;
        }
        wasEquippedOpen = equippedOpen;

        if (!nativeEquippedPairPositioned && nativeInventory is { IsOpen: true } && nativeEquippedInventory.IsOpen)
        {
            PositionNativePair(nativeEquippedInventory);
            nativeEquippedPairPositioned = true;
        }
    }

    private void OnRetainerPostSetup(AddonEvent _, AddonArgs args)
    {
        retainerLifecycleObserved = true;
        retainerLifecycleOpen = true;
        inventory.RequestRefresh();
        UpdateNativeRetainerWindow();
        Log.Debug("SphereBag observed Retainer PostSetup from {AddonName}.", args.AddonName);
    }

    private void OnBagPostSetup(AddonEvent _, AddonArgs args)
    {
        inventory.RequestRefresh();
        Log.Debug("SphereBag observed Bag PostSetup from {AddonName}.", args.AddonName);
    }

    private void OnRetainerPreFinalize(AddonEvent _, AddonArgs args)
    {
        storageBagDismissal.StorageClosing(InventorySource.Retainer, Environment.TickCount64);
        retainerLifecycleObserved = true;
        retainerLifecycleOpen = false;
        UpdateNativeRetainerWindow();
        Log.Debug("SphereBag observed Retainer PreFinalize from {AddonName}.", args.AddonName);
    }

    private void OnSaddlebagShown(AddonEvent addonEvent, AddonArgs args)
    {
        inventory.RequestRefresh();
        Log.Debug("SphereBag observed Saddlebag {Event} from {AddonName}.", addonEvent, args.AddonName);
    }

    private void OnArmouryPostSetup(AddonEvent _, AddonArgs args)
    {
        armouryLifecycleObserved = true;
        armouryLifecycleOpen = true;
        inventory.RequestRefresh();
        UpdateNativeArmouryWindow();
        Log.Debug("SphereBag observed Armoury PostSetup from {AddonName}.", args.AddonName);
    }

    private void OnArmouryPreFinalize(AddonEvent _, AddonArgs args)
    {
        armouryLifecycleObserved = true;
        armouryLifecycleOpen = false;
        UpdateNativeArmouryWindow();
        Log.Debug("SphereBag observed Armoury PreFinalize from {AddonName}.", args.AddonName);
    }

    private void OnEquippedPostSetup(AddonEvent _, AddonArgs args)
    {
        equippedLifecycleObserved = true;
        equippedLifecycleOpen = true;
        inventory.RequestRefresh();
        UpdateNativeEquippedWindow();
        Log.Debug("SphereBag observed Equipped PostSetup from {AddonName}.", args.AddonName);
    }

    private void OnEquippedPreFinalize(AddonEvent _, AddonArgs args)
    {
        equippedLifecycleObserved = true;
        equippedLifecycleOpen = false;
        UpdateNativeEquippedWindow();
        Log.Debug("SphereBag observed Equipped PreFinalize from {AddonName}.", args.AddonName);
    }

    private unsafe void PositionNativePair(NativeInventoryWindow storageWindow)
    {
        var stage = AtkStage.Instance();
        if (stage == null || nativeInventory is null)
            return;

        const float windowWidth = 780;
        const float windowHeight = 650;
        const float gap = 12;
        var screen = (Vector2)stage->ScreenSize;
        var pairWidth = windowWidth * 2 + gap;
        var left = Math.Max(8, (screen.X - pairWidth) / 2);
        var top = Math.Max(8, (screen.Y - windowHeight) / 2);
        nativeInventory.SetWindowPosition(new Vector2(left, top));
        storageWindow.SetWindowPosition(new Vector2(Math.Min(screen.X - windowWidth - 8,
            left + windowWidth + gap), top));
    }

    public void Dispose()
    {
        disposing = true;
        Framework.Update -= OnFramework;
        if ((defaultInventoryVisibility.HasHiddenWindows || redirectedBagAddon != 0) && !Framework.IsFrameworkUnloading)
        {
            try
            {
                Framework.RunOnFrameworkThread(() =>
                {
                    defaultInventoryVisibility.RestoreAll();
                    RestoreRedirectedBag();
                }).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                Log.Error(ex, "SphereBag could not restore default inventory windows during unload.");
            }
        }
        AddonLifecycle.UnregisterListener(defaultInventoryVisibility.OnGameWindowClosing);
        AddonLifecycle.UnregisterListener(OnRetainerPostSetup, OnRetainerPreFinalize);
        AddonLifecycle.UnregisterListener(OnSaddlebagShown);
        if (EnableNativeArmoury)
            AddonLifecycle.UnregisterListener(OnArmouryPostSetup, OnArmouryPreFinalize);
        if (EnableNativeEquipped)
            AddonLifecycle.UnregisterListener(OnEquippedPostSetup, OnEquippedPreFinalize);
        AddonLifecycle.UnregisterListener(OnBagPostSetup, OnBagPreRefresh, OnBagPreFinalize);
        nativeEquippedInventory?.Dispose();
        nativeEquippedInventory = null;
        nativeConfig?.Dispose();
        nativeConfig = null;
        nativeArmouryInventory?.Dispose();
        nativeArmouryInventory = null;
        nativeSaddlebagInventory?.Dispose();
        nativeSaddlebagInventory = null;
        nativeRetainerInventory?.Dispose();
        nativeRetainerInventory = null;
        nativeInventory?.Dispose();
        nativeInventory = null;
        if (kamiToolKitInitialized) KamiToolKitLibrary.Dispose();
        UpdateGameCursorOwnership(false);
        if (ownsSoftwareCursor && PluginInterface.UiBuilder.UiPrepared) UpdateSoftwareCursor(false);
        PluginInterface.UiBuilder.Draw -= DrawUi;
        PluginInterface.UiBuilder.OpenMainUi -= OpenMain;
        PluginInterface.UiBuilder.OpenConfigUi -= OpenConfig;
        Commands.RemoveHandler(InventoryCommand);
        Commands.RemoveHandler(LegacyInventoryCommand);
        actions.Dispose();
        inventory.Dispose();
    }
}
