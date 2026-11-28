using AlxBag.Services;
using AlxBag.Windows;
using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Dalamud.Bindings.ImGui;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace AlxBag;

public sealed class Plugin : IDalamudPlugin
{
    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager Commands { get; private set; } = null!;
    [PluginService] internal static IGameInventory GameInventory { get; private set; } = null!;
    [PluginService] internal static IDataManager Data { get; private set; } = null!;
    [PluginService] internal static IClientState Client { get; private set; } = null!;
    [PluginService] internal static IPlayerState Player { get; private set; } = null!;
    [PluginService] internal static IFramework Framework { get; private set; } = null!;
    [PluginService] internal static IGameGui GameGui { get; private set; } = null!;
    [PluginService] internal static ITextureProvider Textures { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;
    [PluginService] internal static IChatGui Chat { get; private set; } = null!;

    private readonly WindowSystem windows = new("AlxBag");
    private readonly InventoryService inventory;
    private readonly ItemActions actions;
    private readonly NativeItemDrag nativeDrag;
    private readonly NativeOverlayClipper nativeOverlay;
    private readonly MainWindow main;
    private readonly RetainerWindow retainer;
    private readonly ConfigWindow config;
    private bool wasNativeOpen;
    private bool openedWithInventory;
    private long lastVisibilityCheck;
    private bool nativeInteractionWasActive;
    private bool gameOwnsCursor;
    private bool previousCursorOverride;
    private bool ownsSoftwareCursor;
    private bool previousSoftwareCursor;
    private bool lastUiHovered;
    private bool wasUiCursor;
    private long lastUiDraw;

    internal Configuration Configuration { get; }
    internal bool IsNativeInteractionActive => actions.IsInteractionActive || nativeDrag.IsActive;

    public Plugin()
    {
        Configuration = PluginInterface.GetPluginConfig() as Configuration ?? new();
        Configuration.Normalize();
        PluginInterface.SavePluginConfig(Configuration);
        inventory = new(GameInventory, Data, Client, Player, GameGui, Framework, Log);
        actions = new(GameInventory, GameGui, Client, Framework, Log);
        nativeDrag = new(GameInventory, GameGui, Client, Framework, Log);
        nativeOverlay = new(GameGui);
        config = new(this);
        main = new(this, inventory, actions, nativeDrag, Textures, () => config.IsOpen = true);
        retainer = new(this, inventory, actions, Textures);
        retainer.SetOpenConfig(() => config.IsOpen = true);
        windows.AddWindow(main);
        windows.AddWindow(retainer);
        windows.AddWindow(config);
        Commands.AddHandler("/alxbag", new CommandInfo(OnCommand)
        {
            HelpMessage = "Open your inventory. Subcommands: config, refresh, clearnew, help; /alxbag <query>.",
        });
        PluginInterface.UiBuilder.Draw += DrawUi;
        PluginInterface.UiBuilder.OpenMainUi += OpenMain;
        PluginInterface.UiBuilder.OpenConfigUi += OpenConfig;
        Framework.Update += OnFramework;
        inventory.Start();
        Log.Information("AlxBag {Version} loaded with native context menus, item use and hotbar drag.", typeof(Plugin).Assembly.GetName().Version?.ToString() ?? "unknown");
    }

    internal void Save()
    {
        PluginInterface.SavePluginConfig(Configuration);
        main.Invalidate();
        retainer.RefreshView();
    }

    private void DrawUi()
    {
        windows.Draw();
        var nativeActive = IsNativeInteractionActive;
        lastUiDraw = Environment.TickCount64;
        lastUiHovered = (main.IsOpen && main.IsHovered) || (retainer.IsOpen && retainer.IsHovered) || (config.IsOpen && config.IsHovered);
        var exclusiveGameCursor = nativeActive || lastUiHovered;
        UpdateGameCursorOwnership(exclusiveGameCursor);
        UpdateSoftwareCursor(exclusiveGameCursor);
        if (lastUiHovered && !nativeActive) ApplyUiCursorToGame(!wasUiCursor);
        wasUiCursor = lastUiHovered && !nativeActive;
        if (!nativeActive)
        {
            nativeInteractionWasActive = false;
            return;
        }
        nativeOverlay.Apply(main.WindowName, retainer.WindowName, config.WindowName,
            actions.IsInteractionActive ? ItemActions.NativeInteractionAddons : [], nativeDrag);
        // The game renders below Dalamud. While its menu/drag owns the gesture,
        // let it receive mouse input and keep our window state for restoration.
        main.IsFocused = main.IsHovered = false;
        retainer.IsFocused = retainer.IsHovered = false;
        config.IsFocused = config.IsHovered = false;
        if (!nativeInteractionWasActive)
        {
            ImGuiP.ClearActiveID();
            ImGuiP.ClearDragDrop();
            ImGui.GetIO().MouseDownOwned.Clear();
        }
        if (!nativeInteractionWasActive || nativeDrag.IsActive)
        {
            ImGui.SetNextFrameWantCaptureMouse(false);
            ImGui.SetNextFrameWantCaptureKeyboard(false);
            ImGui.GetIO().WantCaptureMouse = false;
            ImGui.GetIO().WantCaptureKeyboard = false;
        }
        nativeInteractionWasActive = true;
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

    private static unsafe void ApplyUiCursorToGame(bool force)
    {
        var stage = AtkStage.Instance();
        if (stage == null) return;
        var type = ImGui.GetMouseCursor() switch
        {
            ImGuiMouseCursor.Hand => AtkCursor.CursorType.Hand,
            ImGuiMouseCursor.TextInput => AtkCursor.CursorType.TextInput,
            ImGuiMouseCursor.ResizeAll => AtkCursor.CursorType.Grab,
            ImGuiMouseCursor.ResizeEw => AtkCursor.CursorType.ResizeWE,
            ImGuiMouseCursor.ResizeNs => AtkCursor.CursorType.ResizeNS,
            ImGuiMouseCursor.ResizeNesw => AtkCursor.CursorType.ResizeNESW,
            ImGuiMouseCursor.ResizeNwse => AtkCursor.CursorType.ResizeNWSE,
            ImGuiMouseCursor.NotAllowed => AtkCursor.CursorType.NoAccess,
            _ => AtkCursor.CursorType.Arrow,
        };
        // Force once on entry, then only change the cursor when its role changes.
        // This avoids competing SetCursor calls on every frame.
        if (force || stage->AtkCursor.Type != type) stage->AtkCursor.SetCursorType(type, force);
    }

    private void OpenMain()
    {
        openedWithInventory = false;
        main.IsOpen = true;
    }
    private void OpenConfig() => config.IsOpen = true;

    private void OnCommand(string command, string args)
    {
        switch (args.Trim().ToLowerInvariant())
        {
            case "": openedWithInventory = false; main.Toggle(); break;
            case "config": case "settings": OpenConfig(); break;
            case "refresh": inventory.RequestRefresh(); break;
            case "clearnew": inventory.ClearNew(); break;
            case "dragdebug": _ = Framework.RunOnFrameworkThread(nativeDrag.LogDiagnostics); break;
            case "help":
                Chat.Print("/alxbag: open · config: settings · refresh: reload · clearnew: clear new markers. Example: hq ilvl:>=600 or source:bags -collectable", "AlxBag");
                break;
            default: main.SetSearch(args.Trim()); OpenMain(); break;
        }
    }

    private void OnFramework(IFramework framework)
    {
        // Also restore ownership when Draw is suppressed by logout/cutscenes.
        var now = Environment.TickCount64;
        UpdateGameCursorOwnership(IsNativeInteractionActive || (lastUiHovered && now - lastUiDraw < 250));
        if (now - lastVisibilityCheck < 200) return;
        lastVisibilityCheck = now;
        var open = Client.IsLoggedIn && actions.IsNativeInventoryOpen;
        if (!Configuration.Settings.AutoOpen) openedWithInventory = false;
        else if (open && !wasNativeOpen)
        {
            openedWithInventory = !main.IsOpen;
            main.IsOpen = true;
        }
        else if (!open && wasNativeOpen && openedWithInventory)
        {
            main.IsOpen = false;
            openedWithInventory = false;
        }
        wasNativeOpen = open;
    }

    public void Dispose()
    {
        UpdateGameCursorOwnership(false);
        if (ownsSoftwareCursor && PluginInterface.UiBuilder.UiPrepared) UpdateSoftwareCursor(false);
        Framework.Update -= OnFramework;
        PluginInterface.UiBuilder.Draw -= DrawUi;
        PluginInterface.UiBuilder.OpenMainUi -= OpenMain;
        PluginInterface.UiBuilder.OpenConfigUi -= OpenConfig;
        Commands.RemoveHandler("/alxbag");
        actions.Dispose();
        nativeDrag.Dispose();
        inventory.Dispose();
        main.Dispose();
        windows.RemoveAllWindows();
        retainer.Dispose();
    }
}
