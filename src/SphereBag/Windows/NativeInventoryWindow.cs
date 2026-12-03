using KamiToolKit;
using KamiToolKit.Classes;
using KamiToolKit.ContextMenu;
using KamiToolKit.Extensions;
using KamiToolKit.Nodes;
using Dalamud.Bindings.ImGui;
using NativeContextMenu = KamiToolKit.ContextMenu.ContextMenu;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using SphereBag.Core;
using SphereBag.Services;
using Dalamud.Game.Inventory;
using Dalamud.Game.ClientState.Keys;
using Dalamud.Plugin.Services;
using Dalamud.Utility;
using FFXIVClientStructs.FFXIV.Client.Enums;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Agent;
using FFXIVClientStructs.FFXIV.Client.UI.Arrays;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace SphereBag.Windows;

/// <summary>Displays native FFXIV inventory slots and handles game drag/drop.</summary>
internal sealed unsafe class NativeInventoryWindow : NativeAddon
{
    private const float ViewportBuffer = CellSize * 2;
    private const int BagCount = 4;
    private const int SlotsPerBag = 35;
    private const int RetainerPageCount = 7;
    private const int SlotsPerRetainerPage = 25;
    private const int RetainerUiPageCount = 5;
    private const int SlotsPerRetainerUiPage = 35;
    private const byte NumberArraySubscription = 1;
    private const int FirstBagAgentContainerId = 48;
    private const int EquippedAgentContainerId = 4;
    private const int FirstRetainerAgentContainerId = 52;
    private const int SaddlebagPageCount = 2;
    private const int SlotsPerSaddlebagPage = 35;
    private const int SaddlebagUiPageSize = 70;
    private const int FirstSaddlebagAgentContainerId = 69;
    private const int FirstPremiumSaddlebagAgentContainerId = 71;
    private const int ArmouryUiPageSize = 50;
    private const float CellSize = 48;
    private const float CategorySpacing = 10;
    private const float CategoryHeaderHeight = 22;
    private const float ToolbarRowSpacing = 35;
    private const float ViewportTop = 101;
    private const float MinimumViewportHeight = 180;
    private const float FooterPaddingAndHelpHeight = 26;
    private const string AllCategoriesId = "__all_categories";
    private const string FreeSlotsCategoryId = "__free_slots";
    private const string AllSaddlebagsLabel = "All saddlebags";

    private readonly InventoryService inventory;
    private readonly IGameInventory gameInventory;
    private readonly ItemActions actions;
    private readonly Plugin plugin;
    private readonly IPluginLog log;
    private readonly InventorySource? fixedSource;
    private readonly Dictionary<DragDropNode, SlotBinding> slots = [];
    private readonly Dictionary<string, NativeInventoryCategory> categories = [];
    private readonly NativeContextMenu organizationMenu = new();
    private TextNode? emptyStatus;
    private DragDropNode? backgroundDropTarget;
    private NativeInventoryScrollArea? scrollingContent;
    private NativeInventoryScrollArea? freeSlotContent;
    private NativeInventoryCategory? freeSlotCategory;
    private TextInputNode? searchInput;
    private EnumDropDownNode<SortMode>? sortDropdown;
    private TextButtonNode? sortDirectionButton;
    private TextDropDownNode? viewDropdown;
    private TextButtonNode? windowViewButton;
    private TextButtonNode? specialInventoryButton;
    private NativeSpecialInventoryPanel? specialInventoryPanel;
    private bool showingSpecialInventory;
    private long nextSpecialInventoryRefresh;
    private NativeInventoryFooter? inventoryFooter;
    private TextNode? interactionHelp;
    private CircleButtonNode? settingsButton;
    private TextDropDownNode? sourceDropdown;
    private NativeInventorySourceDropDown? playerSourceDropdown;
    private CategoryDropDown? categoryDropdown;
    private NativeCategorySidebar? categorySidebar;
    private NativeSidebarSplitter? sidebarSplitter;
    private NativeResizeHandle? resizeHandle;
    private string search = string.Empty;
    private string sourceSelection = "Bags";
    private string selectedCategoryId = AllCategoriesId;
    private InventorySource freeSlotsSource = InventorySource.Bags;
    private bool isDisposed;
    private bool isFinalizing;
    private bool inventoryArraySubscribed;
    private bool setupComplete;
    private bool closeReported;
    private IReadOnlySet<InventorySource>? displayedSources;
    private bool refreshItemsPending;
    private bool settingsRefreshPending;
    private long nextCurrencyRefresh;
    private (DragDropNode Node, InventoryEntry Entry)? itemTooltip;
    private NativeInventoryItemSlot? hoveredSlot;
    private Vector2 lastLayoutSize;
    private int layoutColumnCount = 2;
    private int columnsPerCategory = 7;
    private float categoryColumnSpacing = 370;
    private float categoryWidth = 340;
    private bool detailedItems;
    private bool freeSlotTrayVisible;
    private int freeSlotCount;
    private int freeSlotColumns = 1;
    private float freeSlotCategoryWidth = CellSize;
    private bool IsMainView => !WindowView.MinimalistMode;
    private InventorySource RecentResetBag => fixedSource ?? InventorySource.Bags;

    private InventoryWindowView WindowView
    {
        get => plugin.Configuration.Settings.GetNativeWindowView(fixedSource);
        set => plugin.Configuration.Settings.SetNativeWindowView(fixedSource, value);
    }

    private BagPreferences Preferences => fixedSource == InventorySource.Retainer &&
        plugin.Configuration.Settings.SeparateRetainerCategories
            ? plugin.Configuration.Settings.RetainerCategories!
            : plugin.Configuration.Settings;

    private Vector2 ConfiguredWindowSize
    {
        get
        {
            var size = plugin.Configuration.Settings.GetNativeWindowSize(fixedSource);
            return new Vector2(size.Width, size.Height);
        }
    }

    private sealed record CategoryChoice(string Id, string Label);
    private readonly record struct SlotBinding((int Container, int Slot) Location, InventoryEntry? Entry,
        IReadOnlyList<InventoryEntry>? StackSlots);
    private sealed class CategoryList : ButtonListNode<CategoryChoice>
    {
        protected override string GetLabelForOption(CategoryChoice option) => option.Label;
    }

    private sealed class CategoryDropDown : DropDownNode<CategoryList, CategoryChoice>
    {
        public CategoryDropDown()
        {
            // Wheel events at the edge of a row can hit the popup backdrop.
            DropDownFocusCollisionNode.RemoveEvent(AtkEventType.MouseWheel);
            OptionListNode.OnOptionSelected += option =>
            {
                OnOptionSelected?.Invoke(option);
                UpdateLabel(option);
                Collapse();
            };
        }

        public Action<CategoryChoice>? OnOptionSelected { get; set; }

        protected override void UpdateLabel(CategoryChoice? option) => LabelNode.String = option?.Label ?? string.Empty;
    }


    private static bool IsGameDragActive
    {
        get
        {
            var stage = AtkStage.Instance();
            return stage != null && stage->DragDropManager.IsDragging;
        }
    }

    [SetsRequiredMembers]
    public NativeInventoryWindow(InventoryService inventory, IGameInventory gameInventory, ItemActions actions,
        Plugin plugin, IPluginLog log, InventorySource? fixedSource = null)
    {
        this.inventory = inventory;
        this.gameInventory = gameInventory;
        this.actions = actions;
        this.plugin = plugin;
        this.log = log;
        this.fixedSource = fixedSource;
        sourceSelection = fixedSource == InventorySource.Saddlebag
            ? AllSaddlebagsLabel
            : fixedSource is { } source ? SourceLabel(source) : "Bags";
        InternalName = ProjectInfo.NativeAddonPrefix + (fixedSource switch
        {
            InventorySource.Retainer => "Retainer",
            InventorySource.Saddlebag => "Saddlebag",
            InventorySource.Armory => "Armoury",
            InventorySource.Equipped => "Equipped",
            _ => "Inventory",
        });
        Title = fixedSource switch
        {
            InventorySource.Retainer => "SphereBag Retainer",
            InventorySource.Saddlebag => "SphereBag Saddlebag",
            InventorySource.Armory => "SphereBag Armoury Chest",
            InventorySource.Equipped => "SphereBag Equipped Items",
            _ => "SphereBag Inventory",
        };
        Subtitle = "Game-owned item slots and drag/drop";
        Size = ConfiguredWindowSize;
        OpenWindowSoundEffectId = 0;
        RespectCloseAll = false;
        inventory.Changed += OnInventoryChanged;
    }

    protected override void OnSetup(AtkUnitBase* addon, Span<AtkValue> atkValueSpan)
    {
        setupComplete = false;
        closeReported = false;
        addon->EnableCollisionClipping = true;
        if (WindowNode is not null)
        {
            // KamiToolKit's generic edit overlay resizes from every edge and
            // overlaps native title-bar controls. SphereBag uses one corner grip.
            WindowNode.EnableResizing = false;
        }
        CreateInventoryContent();
        CreateNativeControls();
        addon->SubscribeAtkArrayData(NumberArraySubscription, (byte)NumberArrayType.Inventory);
        inventoryArraySubscribed = true;
        RefreshFooterCurrencies(Environment.TickCount64);
        RefreshItems();
        base.OnSetup(addon, atkValueSpan);
        setupComplete = true;
    }

    internal bool CanReplaceDefaultWindow(InventorySource source) => setupComplete && !isDisposed && IsOpen &&
        inventory.Capacity.ContainsKey(source) && (showingSpecialInventory
            ? source == (fixedSource ?? InventorySource.Bags)
            : displayedSources?.Contains(source) == true);

    internal bool HasBagsSelected => fixedSource is null &&
        (showingSpecialInventory || Preferences.IncludedSources.Contains(InventorySource.Bags));

    protected override void OnRequestedUpdate(AtkUnitBase* addon, NumberArrayData** numberArrays, StringArrayData** stringArrays)
    {
        base.OnRequestedUpdate(addon, numberArrays, stringArrays);
        refreshItemsPending = true;
    }

    protected override void OnUpdate(AtkUnitBase* addon)
    {
        try
        {
            if (settingsRefreshPending && WindowNode is not null && scrollingContent is not null)
            {
                settingsRefreshPending = false;
                var size = ConfiguredWindowSize;
                if (WindowNode.Size != size) SetWindowSize(size);
                ApplyResponsiveLayout();
                refreshItemsPending = true;
            }
            if (WindowNode is not null && Vector2.DistanceSquared(lastLayoutSize, WindowNode.Size) > 0.25f)
            {
                ApplyResponsiveLayout();
                refreshItemsPending = true;
            }
            var now = Environment.TickCount64;
            if (IsOpen && !isDisposed && !IsGameDragActive)
            {
                if (showingSpecialInventory && now >= nextSpecialInventoryRefresh)
                    RefreshSpecialInventory(now);
                else if (!showingSpecialInventory && now >= nextCurrencyRefresh)
                    RefreshFooterCurrencies(now);
            }
            if (refreshItemsPending && !isDisposed && IsOpen && scrollingContent is not null)
                RefreshItems();
            base.OnUpdate(addon);
        }
        catch (Exception ex)
        {
            setupComplete = false;
            plugin.RestoreDefaultInventoryAfterFailure(ex);
            throw;
        }
    }

    protected override void OnFinalize(AtkUnitBase* addon)
    {
        setupComplete = false;
        // FFXIV can raise finalize more than once while an addon is being
        // torn down. KamiToolKit owns the native nodes, so running its base
        // finalizer twice can dispose an Atk node after the game already did.
        if (isFinalizing)
            return;

        isFinalizing = true;
        ReportClose();
        HideItemTooltip();
        if (inventoryArraySubscribed)
        {
            addon->UnsubscribeAtkArrayData(NumberArraySubscription, (byte)NumberArrayType.Inventory);
            inventoryArraySubscribed = false;
        }
        refreshItemsPending = false;
        settingsRefreshPending = false;
        ReleaseNodeReferences();
        try
        {
            base.OnFinalize(addon);
        }
        finally
        {
            isFinalizing = false;
        }
    }

    protected override void OnHide(AtkUnitBase* addon)
    {
        setupComplete = false;
        if (showingSpecialInventory) specialInventoryPanel?.HideTooltip();
        ReportClose();
        base.OnHide(addon);
    }

    private void ReportClose()
    {
        if (isDisposed || closeReported) return;
        closeReported = true;
        if (fixedSource is null)
            plugin.OnNativeBagHidden();
        else if (fixedSource is InventorySource.Retainer or InventorySource.Saddlebag)
            plugin.CloseReplacedStorageWithNativeWindow(fixedSource.Value);
    }

    public override void Dispose()
    {
        if (isDisposed) return;
        isDisposed = true;
        inventory.Changed -= OnInventoryChanged;
        organizationMenu.Dispose();
        // OnFinalize owns node cleanup when FFXIV is finalizing the addon.
        // Avoid entering KamiToolKit's disposer concurrently from Dispose().
        if (!isFinalizing)
            base.Dispose();
    }

    internal void RefreshFromSettings()
    {
        if (isDisposed) return;
        if (!IsOpen || scrollingContent is null)
        {
            Size = ConfiguredWindowSize;
            return;
        }
        settingsRefreshPending = true;
        refreshItemsPending = true;
        nextCurrencyRefresh = 0;
    }

    private void CreateInventoryContent()
    {
        ReleaseNodeReferences();
        backgroundDropTarget = new DragDropNode
        {
            Position = ContentStartPosition,
            Size = ContentSize,
            IsVisible = true,
            IsDraggable = false,
            IsClickable = false,
            AcceptedType = DragDropType.Everything,
            OnPayloadAccepted = OnBackgroundPayloadAccepted,
        };
        backgroundDropTarget.DragDropBackgroundNode.IsVisible = false;
        backgroundDropTarget.IconId = 0;
        backgroundDropTarget.IconNode.IsVisible = false;
        backgroundDropTarget.AttachNode(this);

        scrollingContent = new NativeInventoryScrollArea(ContentStartPosition + new Vector2(8, 42 + ToolbarRowSpacing),
            new Vector2(750, 515 - ToolbarRowSpacing));
        scrollingContent.ViewportChanged += UpdateViewportVisibility;
        scrollingContent.AttachNode(this);
        freeSlotContent = new NativeInventoryScrollArea(ContentStartPosition + new Vector2(8, 450),
            new Vector2(750, 112));
        freeSlotContent.ViewportChanged += UpdateFreeSlotViewportVisibility;
        freeSlotContent.IsVisible = false;
        freeSlotContent.AttachNode(this);
        freeSlotCategory = new NativeInventoryCategory(() => { }) { NodeId = 2 };
        freeSlotCategory.AttachNode(freeSlotContent.ContentNode);
        freeSlotCategory.RemoveFromLayout();
        emptyStatus = new TextNode
        {
            Position = new Vector2(12, 4),
            Size = new Vector2(700, 24),
            IsVisible = false,
        };
        emptyStatus.AttachNode(scrollingContent.ContentNode);

        categorySidebar = new NativeCategorySidebar(
            id => { selectedCategoryId = id; RefreshItems(); },
            plugin.OpenConfig)
        {
            Position = ContentStartPosition + new Vector2(8, 42 + ToolbarRowSpacing),
            Size = new Vector2(164, 480),
        };
        categorySidebar.AttachNode(this);

        sidebarSplitter = new NativeSidebarSplitter(ResizeSidebarBy, CompleteSidebarResize);
        sidebarSplitter.AttachNode(this);

        resizeHandle = new NativeResizeHandle(ResizeWindowBy, CompleteWindowResize);
        resizeHandle.AttachNode(this);

        var showCurrencies = fixedSource is not (InventorySource.Retainer or InventorySource.Saddlebag or
            InventorySource.PremiumSaddlebag);
        inventoryFooter = new NativeInventoryFooter(showCurrencies) { Size = new Vector2(700, 28) };
        inventoryFooter.AttachNode(this);
        interactionHelp = new TextNode
        {
            Size = new Vector2(700, 20),
            String = "Right-click: game menu | Double-click: use | Drag: hotbar | Ctrl+right-click: organize",
        };
        interactionHelp.AttachNode(this);
    }

    internal void SetSearch(string query)
    {
        if (showingSpecialInventory) ShowSpecialInventory(false);
        search = query;
        if (searchInput is not null) searchInput.String = query;
        refreshItemsPending = true;
    }

    private void CreateNativeControls()
    {
        searchInput = new TextInputNode
        {
            Position = ContentStartPosition + new Vector2(8, 4),
            Size = new Vector2(250, 30),
            MaxCharacters = 512,
            String = search,
            OnInputReceived = value =>
            {
                search = value.ExtractText();
                RefreshItems();
            },
        };
        searchInput.AttachNode(this);

        var sortModes = Enum.GetValues<SortMode>();
        sortDropdown = new EnumDropDownNode<SortMode>
        {
            Position = ContentStartPosition + new Vector2(266, 4),
            Size = new Vector2(125, 30),
            // Set the limit while the list is empty. Changing it afterwards disposes the rows.
            MaxListOptions = sortModes.Length,
            Options = [.. sortModes],
            TextTooltip = "Sort items",
            OnOptionSelected = mode =>
            {
                var view = WindowView;
                if (view.SortMode == mode) return;
                WindowView = view with { SortMode = mode };
                plugin.Save();
            },
        };
        sortDropdown.AttachNode(this);
        sortDropdown.SelectedOption = WindowView.SortMode;

        sortDirectionButton = new TextButtonNode
        {
            Position = ContentStartPosition + new Vector2(399, 4),
            Size = new Vector2(52, 30),
            OnClick = () =>
            {
                var view = WindowView;
                WindowView = view with { Descending = !view.Descending };
                plugin.Save();
            },
        };
        sortDirectionButton.AttachNode(this);

        viewDropdown = new TextDropDownNode
        {
            Position = ContentStartPosition + new Vector2(487, 4),
            Size = new Vector2(124, 30),
            MaxListOptions = 4,
            Options = ["Grid", "Icon grid", "List", "Icon list"],
            TextTooltip = "Inventory view",
            OnOptionSelected = option =>
            {
                var mode = ViewModeFromLabel(option);
                var view = WindowView;
                if (view.ViewMode == mode) return;
                WindowView = view with { ViewMode = mode };
                plugin.Save();
                ApplyResponsiveLayout();
                RefreshItems();
            },
        };
        viewDropdown.AttachNode(this);
        viewDropdown.SelectedOption = NativeViewLabel(WindowView.ViewMode);

        windowViewButton = new TextButtonNode
        {
            Position = ContentStartPosition + new Vector2(600, 4),
            Size = new Vector2(106, 30),
            OnClick = () =>
            {
                var view = WindowView;
                WindowView = view with { MinimalistMode = !view.MinimalistMode };
                plugin.Save();
                ApplyResponsiveLayout();
                RefreshItems();
            },
        };
        windowViewButton.AttachNode(this);

        if (fixedSource is null or InventorySource.Retainer)
        {
            specialInventoryButton = new TextButtonNode
            {
                Size = new Vector2(fixedSource is null ? 150 : 94, 30),
                String = fixedSource is null ? "Key Items & Crystals" : "Crystals",
                OnClick = () => ShowSpecialInventory(!showingSpecialInventory),
            };
            specialInventoryButton.AttachNode(this);
        }

        settingsButton = new CircleButtonNode
        {
            Position = ContentStartPosition + new Vector2(714, 5),
            Size = new Vector2(28),
            Icon = ButtonIcon.GearCog,
            TextTooltip = "Settings",
            OnClick = plugin.OpenConfig,
        };
        settingsButton.AttachNode(this);

        if (fixedSource is { } storageSource)
        {
            sourceDropdown = new TextDropDownNode
            {
                Size = new Vector2(190, 30),
                MaxListOptions = storageSource == InventorySource.Saddlebag ? 3 : 1,
                Options = storageSource == InventorySource.Saddlebag
                    ? [AllSaddlebagsLabel, "Saddlebag", "Premium Saddlebag"]
                    : [SourceLabel(storageSource)],
                OnOptionSelected = option =>
                {
                    if (storageSource != InventorySource.Saddlebag) return;
                    sourceSelection = option;
                    selectedCategoryId = AllCategoriesId;
                    RefreshItems();
                },
            };
            sourceDropdown.AttachNode(this);
            sourceDropdown.SelectedOption = sourceSelection;
        }
        else
        {
            playerSourceDropdown = new NativeInventorySourceDropDown(ToggleSource);
            playerSourceDropdown.SetSelection(Preferences.IncludedSources);
            playerSourceDropdown.AttachNode(this);
        }

        categoryDropdown = new CategoryDropDown
        {
            Position = ContentStartPosition + new Vector2(206, 4 + ToolbarRowSpacing),
            Size = new Vector2(230, 30),
            MaxListOptions = 8,
            OnOptionSelected = option =>
            {
                selectedCategoryId = option.Id;
                RefreshItems();
            },
        };
        categoryDropdown.AttachNode(this);
        ApplyResponsiveLayout();
    }

    private void OnInventoryChanged()
    {
        if (!isDisposed && IsOpen && scrollingContent is not null)
        {
            nextCurrencyRefresh = 0;
            RefreshItems();
        }
    }

    private void ShowSpecialInventory(bool show)
    {
        if (specialInventoryButton is null || IsGameDragActive) return;
        if (show)
        {
            HideItemTooltip();
            sortDropdown?.Collapse(false);
            sourceDropdown?.Collapse(false);
            playerSourceDropdown?.Collapse(false);
            categoryDropdown?.Collapse(false);
            viewDropdown?.Collapse(false);
            if (specialInventoryPanel is null)
            {
                specialInventoryPanel = new NativeSpecialInventoryPanel(actions, fixedSource == InventorySource.Retainer);
                specialInventoryPanel.AttachNode(this);
            }
        }

        showingSpecialInventory = show;
        NodeBase?[] itemNodes = [searchInput, sortDropdown, sortDirectionButton, viewDropdown, windowViewButton,
            sourceDropdown, playerSourceDropdown, categoryDropdown, categorySidebar, sidebarSplitter, scrollingContent, freeSlotContent,
            backgroundDropTarget, inventoryFooter, interactionHelp];
        foreach (var node in itemNodes)
            if (node is not null) node.IsVisible = !show;

        if (specialInventoryPanel is not null)
        {
            if (!show) specialInventoryPanel.HideTooltip();
            specialInventoryPanel.IsVisible = show;
        }
        specialInventoryButton.String = show ? "Items" : fixedSource is null ? "Key Items & Crystals" : "Crystals";
        ApplyResponsiveLayout();
        if (show)
        {
            RefreshSpecialInventory(Environment.TickCount64);
            specialInventoryPanel?.ScrollToTop();
        }
        else RefreshItems();
    }

    private void RefreshSpecialInventory(long now)
    {
        nextSpecialInventoryRefresh = now + 500;
        var retainer = fixedSource == InventorySource.Retainer;
        var snapshot = plugin.CanUseGameInventory && (!retainer || plugin.IsRetainerSessionOpen)
            ? plugin.SpecialInventory.Read(retainer)
            : SpecialInventorySnapshot.Unavailable;
        specialInventoryPanel?.Bind(snapshot);
    }

    private void RefreshFooterCurrencies(long now)
    {
        nextCurrencyRefresh = now + 1000;
        if (inventoryFooter is not { ShowsCurrencies: true } footer) return;
        var selection = plugin.Configuration.Settings.FooterCurrencies;
        if (!footer.SetCurrencies(plugin.Currencies.GetSelected(selection))) return;

        var previousHeight = footer.Height;
        ApplyResponsiveLayout();
        if (footer.Height != previousHeight) refreshItemsPending = true;
    }

    private void RefreshItems()
    {
        if (scrollingContent is null) return;

        // Do not update the native drag's source or targets while the game owns it.
        if (IsGameDragActive)
        {
            refreshItemsPending = true;
            return;
        }
        refreshItemsPending = false;
        if (showingSpecialInventory) return;
        displayedSources = null;

        var view = WindowView;
        if (sortDropdown is not null && sortDropdown.SelectedOption != view.SortMode)
            sortDropdown.SelectedOption = view.SortMode;
        if (sortDirectionButton is not null)
            sortDirectionButton.String = view.Descending ? "Desc" : "Asc";
        if (viewDropdown is not null && viewDropdown.SelectedOption != NativeViewLabel(view.ViewMode))
            viewDropdown.SelectedOption = NativeViewLabel(view.ViewMode);
        playerSourceDropdown?.SetSelection(Preferences.IncludedSources);

        var selectedSources = GetSelectedSources();
        var selectedEntries = inventory.Entries.Where(entry => selectedSources.Contains(entry.Source)).ToArray();
        var groups = Organizer.Build(selectedEntries, CreateCategoryPreferences(selectedSources, view), search).ToArray();
        if (view.ViewMode is ViewMode.List or ViewMode.ListMini)
            groups = OrderCategoryHeaders(groups).ToArray();
        var bagsSelected = selectedSources.Contains(InventorySource.Bags);
        var hasSaddlebagSession = plugin.IsSaddlebagSessionOpen;
        var saddlebagWindow = fixedSource == InventorySource.Saddlebag && hasSaddlebagSession;
        var armouryWindow = fixedSource == InventorySource.Armory && plugin.IsArmourySessionOpen;
        var equippedWindow = fixedSource == InventorySource.Equipped && plugin.IsEquippedSessionOpen;
        var retainerOnly = selectedSources.Count == 1 && selectedSources.Contains(InventorySource.Retainer)
            && inventory.IsRetainerOpen;
        freeSlotsSource = retainerOnly ? InventorySource.Retainer :
            saddlebagWindow && sourceSelection == SourceLabel(InventorySource.PremiumSaddlebag)
                ? InventorySource.PremiumSaddlebag :
            saddlebagWindow ? InventorySource.Saddlebag : InventorySource.Bags;
        if (armouryWindow) freeSlotsSource = InventorySource.Armory;
        if (equippedWindow) freeSlotsSource = InventorySource.Equipped;
        var sourceSupportsFreeSlots = retainerOnly || saddlebagWindow || armouryWindow || equippedWindow || bagsSelected;
        var showFreeSlots = sourceSupportsFreeSlots;
        var emptySlots = saddlebagWindow && sourceSelection == AllSaddlebagsLabel
            ? GetEmptySlots(InventorySource.Saddlebag).Concat(GetEmptySlots(InventorySource.PremiumSaddlebag)).ToList()
            : showFreeSlots ? GetEmptySlots(freeSlotsSource) : [];
        var trayGeometryChanged = freeSlotTrayVisible != showFreeSlots || freeSlotCount != emptySlots.Count;
        freeSlotTrayVisible = showFreeSlots;
        freeSlotCount = emptySlots.Count;
        if (trayGeometryChanged)
            ApplyResponsiveLayout();
        UpdateCategoryOptions(groups, showFreeSlots, emptySlots.Count);
        UpdateSidebarOptions(groups, showFreeSlots, emptySlots.Count);

        var displayedGroups = selectedCategoryId switch
        {
            AllCategoriesId => groups,
            FreeSlotsCategoryId => [],
            _ => groups.Where(group => group.CategoryId == selectedCategoryId).ToArray(),
        };

        inventoryFooter?.SetSlotCount(GetSlotCounterText(selectedSources));

        foreach (var category in categories.Values)
            category.RemoveFromLayout();
        freeSlotCategory?.RemoveFromLayout();
        slots.Clear();

        var columnY = new float[layoutColumnCount];
        var recent = displayedGroups.FirstOrDefault(group => group.CategoryId == BagPreferences.RecentCategoryId);
        if (recent is not null)
        {
            var width = scrollingContent.ContentNode.Width - 8;
            var columns = detailedItems ? layoutColumnCount : Math.Max(1, (int)(width / CellSize));
            var rows = (recent.Items.Count + columns - 1) / columns;
            var category = GetCategory(recent.CategoryId);
            var collapsed = Preferences.CollapsedCategories.Contains(GetCollapseKey(recent.CategoryId));
            var height = collapsed ? 0 : rows * (detailedItems ? 52 : CellSize);
            category.Arrange(new Vector2(4, 0), width, CategoryHeaderHeight, height,
                $"{recent.CategoryName} · {CategoryCount(recent)}", recent.Items.Count, collapsed,
                canClearRecent: inventory.Entries.Any(entry =>
                    entry.IsNew && RecentInventoryItems.IsInBag(entry.Source, RecentResetBag)));
            BindCategoryItems(category, recent, hasSaddlebagSession, columns, width / (detailedItems ? columns : 1));
            Array.Fill(columnY, CategoryHeaderHeight + height + CategorySpacing);
        }

        var regularGroups = displayedGroups.Where(group => group.CategoryId != BagPreferences.RecentCategoryId);
        var useLargestCategoryAnchor = Preferences.AdaptiveCategories &&
            view.ViewMode is ViewMode.GridFreeSlots or ViewMode.Grid;
        var layoutGroups = useLargestCategoryAnchor
            ? regularGroups.OrderByDescending(group => group.Items.Count)
                .ThenBy(group => group.CategoryName, StringComparer.CurrentCultureIgnoreCase).ToArray()
            : regularGroups.ToArray();
        // Keep columns independent of category height so folding a grid cannot move other categories sideways.
        for (var groupIndex = 0; groupIndex < layoutGroups.Length; groupIndex++)
        {
            var group = layoutGroups[groupIndex];
            var column = useLargestCategoryAnchor
                ? Array.IndexOf(columnY, columnY.Min())
                : groupIndex % layoutColumnCount;
            var title = $"{group.CategoryName} · {group.Items.Count}";
            var category = ArrangeCategory(group.CategoryId, title, group.Items.Count, column, columnY);
            BindCategoryItems(category, group, hasSaddlebagSession);
        }

        if (showFreeSlots && freeSlotCategory is not null && freeSlotContent is not null)
        {
            var rows = (emptySlots.Count + freeSlotColumns - 1) / freeSlotColumns;
            var gridHeight = rows * CellSize;
            freeSlotCategory.Arrange(new Vector2(4, 0), freeSlotCategoryWidth, CategoryHeaderHeight,
                gridHeight, $"Free slots · {emptySlots.Count}", emptySlots.Count, false);
            for (var index = 0; index < emptySlots.Count; index++)
            {
                var node = BindSlot(freeSlotCategory, index, emptySlots[index], null,
                    freeSlotColumns, freeSlotCategoryWidth);
                node.AcceptedType = DragDropType.Item;
            }
            freeSlotContent.SetContentHeight(Math.Max(freeSlotContent.Height,
                CategoryHeaderHeight + gridHeight + 4));
            UpdateFreeSlotViewportVisibility(freeSlotContent.ScrollPosition);
        }

        if (emptyStatus is not null)
        {
            emptyStatus.IsVisible = displayedGroups.Length == 0 && selectedCategoryId != FreeSlotsCategoryId;
            if (emptyStatus.IsVisible)
                emptyStatus.String = string.IsNullOrWhiteSpace(search)
                    ? "No items are currently available for this source."
                    : "No items match the current search.";
        }
        scrollingContent.SetContentHeight(Math.Max(scrollingContent.Height, columnY.Max() + 12));
        UpdateViewportVisibility(scrollingContent.ScrollPosition);

        if (itemTooltip is { } shown &&
            (!slots.TryGetValue(shown.Node, out var binding) || binding.Entry != shown.Entry))
            HideItemTooltip();
        if (hoveredSlot is { } hovered && !slots.ContainsKey(hovered))
        {
            hovered.SetHovered(false);
            hoveredSlot = null;
        }
        displayedSources = selectedSources;
    }

    private void BindCategoryItems(NativeInventoryCategory category, BagGroup group, bool hasSaddlebagSession,
        int? columns = null, float? slotWidth = null)
    {
        if (category.IsCollapsed) return;
        for (var index = 0; index < group.Items.Count; index++)
        {
            var item = group.Items[index];
            var entry = item.Entry;
            var node = BindSlot(category, index, (entry.Container, entry.Slot), entry, columns, slotWidth, item.Slots);
            node.IconId = entry.IconId;
            node.IconNode.Component->IconSubFolder = entry.IsHq ? IconSubFolder.HighQuality : (IconSubFolder)0;
            node.QuantityString = entry.Quantity > 1 ? entry.Quantity.ToString("N0") : string.Empty;
            node.DragDropBackgroundNode.IsVisible = false;
            if (entry.Source == InventorySource.Bags ||
                (entry.Source == InventorySource.Retainer && inventory.IsRetainerOpen) ||
                (entry.Source is InventorySource.Saddlebag or InventorySource.PremiumSaddlebag &&
                 hasSaddlebagSession) ||
                (entry.Source == InventorySource.Armory && plugin.IsArmourySessionOpen) ||
                (entry.Source == InventorySource.Equipped && plugin.IsEquippedSessionOpen))
            {
                node.AcceptedType = DragDropType.Item;
                node.IsDraggable = TryCreatePayload(entry.Container, entry.Slot, out var payload);
                if (node.IsDraggable) node.Payload = payload;
            }
            else
            {
                node.AcceptedType = DragDropType.Nothing;
            }
        }
    }

    private void UpdateViewportVisibility(int scrollPosition)
    {
        if (scrollingContent is null || isDisposed || !IsOpen || IsGameDragActive)
            return;

        var viewportTop = scrollPosition;
        var viewportBottom = viewportTop + scrollingContent.ViewportHeight;
        foreach (var category in categories.Values)
        {
            if (category.IsInLayout)
                category.ApplyViewport(viewportTop, viewportBottom, ViewportBuffer);
        }
    }

    private void UpdateFreeSlotViewportVisibility(int scrollPosition)
    {
        if (freeSlotContent is null || freeSlotCategory is null || isDisposed || !IsOpen || IsGameDragActive)
            return;

        freeSlotCategory.ApplyViewport(scrollPosition,
            scrollPosition + freeSlotContent.ViewportHeight, ViewportBuffer);
    }

    private NativeInventoryCategory GetCategory(string id)
    {
        if (categories.TryGetValue(id, out var category)) return category;
        category = id == BagPreferences.RecentCategoryId
            ? new NativeInventoryCategory(() => ToggleCategory(id), () => inventory.ClearNewBag(RecentResetBag))
            : new NativeInventoryCategory(() => ToggleCategory(id));
        category.NodeId = (uint)categories.Count + 2;
        category.AttachNode(scrollingContent!.ContentNode);
        categories.Add(id, category);
        return category;
    }

    private NativeInventoryCategory ArrangeCategory(string id, string title, int slotCount, int column, float[] columnY)
    {
        var category = GetCategory(id);
        var origin = new Vector2(4 + column * categoryColumnSpacing, columnY[column]);
        var categoryUsesDetails = detailedItems && id != FreeSlotsCategoryId;
        var rows = categoryUsesDetails ? slotCount : (slotCount + columnsPerCategory - 1) / columnsPerCategory;
        var collapsed = Preferences.CollapsedCategories.Contains(GetCollapseKey(id));
        var gridHeight = collapsed ? 0 : rows * (categoryUsesDetails ? 52 : CellSize);
        category.Arrange(origin, categoryWidth, CategoryHeaderHeight, gridHeight, title, slotCount, collapsed);
        columnY[column] += CategoryHeaderHeight + gridHeight + CategorySpacing;
        return category;
    }

    private void ToggleCategory(string id)
    {
        if (isDisposed || !IsOpen || IsGameDragActive)
            return;

        var key = GetCollapseKey(id);
        var collapsed = Preferences.CollapsedCategories;
        if (!collapsed.Remove(key))
            collapsed.Add(key);
        plugin.Save();
    }

    private string GetCollapseKey(string id) =>
        id == FreeSlotsCategoryId ? $"{FreeSlotsCategoryId}:{freeSlotsSource}" : id;

    private DragDropNode BindSlot(NativeInventoryCategory category, int index, (int Container, int Slot) location,
        InventoryEntry? entry = null, int? columnOverride = null, float? widthOverride = null,
        IReadOnlyList<InventoryEntry>? stackSlots = null)
    {
        var slot = category.GetSlot(index, CreateItemNode);
        ClearNode(slot);
        var categoryUsesDetails = detailedItems && entry is not null;
        var slotColumns = columnOverride ?? columnsPerCategory;
        var slotWidth = widthOverride ?? categoryWidth;
        var detailColumns = columnOverride ?? 1;
        var position = categoryUsesDetails
            ? new Vector2((index % detailColumns) * slotWidth, (index / detailColumns) * 52)
            : new Vector2((index % slotColumns) * CellSize, (index / slotColumns) * CellSize);
        slot.IsVisible = true;
        category.ArrangeSlot(index, slot, position, slotWidth, entry, categoryUsesDetails);
        slot.SetRecent(entry?.IsNew == true);
        slots[slot] = new SlotBinding(location, entry, stackSlots);
        return slot;
    }

    private List<(int Container, int Slot)> GetEmptySlots(InventorySource source)
    {
        var containers = source switch
        {
            InventorySource.Bags => Enumerable.Range((int)InventoryType.Inventory1, BagCount),
            InventorySource.Retainer => Enumerable.Range((int)InventoryType.RetainerPage1, RetainerPageCount)
                .Where(InventoryContainers.IsLoaded),
            InventorySource.Saddlebag => Enumerable.Range((int)InventoryType.SaddleBag1, SaddlebagPageCount)
                .Where(InventoryContainers.IsLoaded),
            InventorySource.PremiumSaddlebag => Enumerable.Range((int)InventoryType.PremiumSaddleBag1, SaddlebagPageCount)
                .Where(InventoryContainers.IsLoaded),
            InventorySource.Armory => InventoryContainers.Sources
                .First(value => value.Source == InventorySource.Armory).Containers
                .Where(InventoryContainers.IsLoaded),
            InventorySource.Equipped => InventoryContainers.Sources
                .First(value => value.Source == InventorySource.Equipped).Containers
                .Where(InventoryContainers.IsLoaded),
            _ => [],
        };
        var occupied = inventory.Entries.Where(entry => entry.Source == source)
            .Select(entry => (entry.Container, entry.Slot)).ToHashSet();
        var empty = new List<(int Container, int Slot)>();
        foreach (var container in containers)
        {
            var slots = gameInventory.GetInventoryItems((GameInventoryType)container);
            for (var slot = 0; slot < slots.Length; slot++)
            {
                if (!occupied.Contains((container, slot)))
                    empty.Add((container, slot));
            }
        }
        return empty;
    }

    private IReadOnlySet<InventorySource> GetSelectedSources()
    {
        if (fixedSource is not { } source)
            return new HashSet<InventorySource>(Preferences.IncludedSources);
        if (source != InventorySource.Saddlebag)
            return new HashSet<InventorySource> { source };
        if (sourceSelection == AllSaddlebagsLabel)
            return new HashSet<InventorySource> { InventorySource.Saddlebag, InventorySource.PremiumSaddlebag };
        return new HashSet<InventorySource> { sourceSelection == SourceLabel(InventorySource.PremiumSaddlebag)
            ? InventorySource.PremiumSaddlebag : InventorySource.Saddlebag };
    }

    private BagPreferences CreateCategoryPreferences(IReadOnlySet<InventorySource> selectedSources, InventoryWindowView view) => new()
    {
        IncludedSources = new HashSet<InventorySource>(selectedSources),
        Favorites = Preferences.Favorites,
        CategoryOverrides = Preferences.CategoryOverrides,
        CustomCategories = Preferences.CustomCategories,
        BuiltInCategoryRules = Preferences.BuiltInCategoryRules,
        CategoryPriorityOrder = Preferences.CategoryPriorityOrder,
        DisabledCategories = Preferences.DisabledCategories,
        CategoryNames = Preferences.CategoryNames,
        MergeStacks = false,
        SortMode = view.SortMode,
        Descending = view.Descending,
        ShowRecentItems = Preferences.ShowRecentItems,
    };

    private void UpdateCategoryOptions(IReadOnlyList<BagGroup> groups, bool showFreeSlots, int freeCount)
    {
        if (categoryDropdown is null) return;

        var options = new List<CategoryChoice> { new(AllCategoriesId, $"All categories · {groups.Sum(group => group.Items.Count)}") };
        options.AddRange(groups.Select(group => new CategoryChoice(group.CategoryId,
            $"{group.CategoryName} · {CategoryCount(group)}")));
        if (showFreeSlots)
            options.Add(new CategoryChoice(FreeSlotsCategoryId, $"Free slots · {freeCount}"));

        if (options.All(option => option.Id != selectedCategoryId))
            selectedCategoryId = AllCategoriesId;
        if (!categoryDropdown.Options.SequenceEqual(options))
            categoryDropdown.Options = options;
        var selectedOption = options.First(option => option.Id == selectedCategoryId);
        if (categoryDropdown.SelectedOption != selectedOption)
            categoryDropdown.SelectedOption = selectedOption;
    }

    private void UpdateSidebarOptions(IReadOnlyList<BagGroup> groups, bool showFreeSlots, int freeCount)
    {
        if (categorySidebar is null) return;
        var options = new List<(string Id, string Label)>
        {
            (AllCategoriesId, $"All ({groups.Sum(group => group.Items.Count)})"),
        };
        options.AddRange(OrderCategoryHeaders(groups)
            .Select(group => (group.CategoryId, $"{group.CategoryName} ({CategoryCount(group)})")));
        if (showFreeSlots)
            options.Add((FreeSlotsCategoryId, $"Free slots ({freeCount})"));
        categorySidebar.Update(options, selectedCategoryId);
    }

    private static IOrderedEnumerable<BagGroup> OrderCategoryHeaders(IEnumerable<BagGroup> groups) =>
        groups.OrderBy(group => group.CategoryId != BagPreferences.RecentCategoryId)
            .ThenBy(group => group.CategoryName, StringComparer.CurrentCultureIgnoreCase);

    private static int CategoryCount(BagGroup group) => group.CategoryId == BagPreferences.RecentCategoryId
        ? group.Items.DistinctBy(item => (item.Entry.ItemId, item.Entry.IsHq, item.Entry.IsCollectable)).Count()
        : group.Items.Count;

    private void ApplyResponsiveLayout()
    {
        if (scrollingContent is null || WindowNode is null) return;
        lastLayoutSize = WindowNode.Size;
        var available = ContentSize;
        var headerOrigin = ContentStartPosition + new Vector2(8, 4);
        var searchWidth = Math.Clamp(available.X - 517, 140, 300);
        if (searchInput is not null)
        {
            searchInput.Position = headerOrigin;
            searchInput.Size = new Vector2(searchWidth, 30);
        }
        var x = headerOrigin.X + searchWidth + 8;
        if (sortDropdown is not null) { sortDropdown.Position = new Vector2(x, headerOrigin.Y); x += 133; }
        if (sortDirectionButton is not null) { sortDirectionButton.Position = new Vector2(x, headerOrigin.Y); x += 60; }
        if (viewDropdown is not null) { viewDropdown.Position = new Vector2(x, headerOrigin.Y); x += 132; }
        if (windowViewButton is not null) windowViewButton.Position = new Vector2(x, headerOrigin.Y);
        var secondRowOrigin = ContentStartPosition + new Vector2(8, 4 + ToolbarRowSpacing);
        if (settingsButton is not null)
            settingsButton.Position = new Vector2(WindowNode.Width - 62, 6);
        if (resizeHandle is not null)
            resizeHandle.Position = new Vector2(WindowNode.Width - 22, WindowNode.Height - 30);
        if (playerSourceDropdown is not null) playerSourceDropdown.Position = secondRowOrigin;
        if (sourceDropdown is not null) sourceDropdown.Position = secondRowOrigin;
        var afterSource = secondRowOrigin + new Vector2(198, 0);
        if (categoryDropdown is not null)
            categoryDropdown.Position = afterSource;
        if (specialInventoryButton is not null)
        {
            specialInventoryButton.Position = !IsMainView && categoryDropdown is not null
                ? afterSource + new Vector2(categoryDropdown.Width + 8, 0) : afterSource;
            if (showingSpecialInventory && specialInventoryPanel is not null)
            {
                var top = specialInventoryButton.Y + specialInventoryButton.Height + 8;
                specialInventoryPanel.ApplyLayout(new Vector2(headerOrigin.X, top),
                    new Vector2(available.X - 16, ContentStartPosition.Y + available.Y - top - 24));
                return;
            }
        }

        var footerHeight = FooterPaddingAndHelpHeight;
        if (inventoryFooter is not null)
        {
            var maxCurrencyHeight = available.Y - ViewportTop - MinimumViewportHeight - FooterPaddingAndHelpHeight;
            inventoryFooter.ApplyLayout(Math.Max(1, available.X - 20), maxCurrencyHeight);
            footerHeight += inventoryFooter.Height;
            inventoryFooter.Position = new Vector2(ContentStartPosition.X + 10,
                ContentStartPosition.Y + available.Y - footerHeight + 2);
        }
        var origin = ContentStartPosition + new Vector2(8, ViewportTop);
        var viewportHeight = Math.Max(MinimumViewportHeight, available.Y - ViewportTop - footerHeight);
        var viewportWidth = Math.Max(360, available.X - 16);
        var itemOrigin = origin;
        var itemViewportWidth = viewportWidth;
        if (IsMainView)
        {
            if (categorySidebar is not null) categorySidebar.IsVisible = true;
            if (sidebarSplitter is not null) sidebarSplitter.IsVisible = true;
            if (categoryDropdown is not null) categoryDropdown.IsVisible = false;
            var sidebarWidth = Math.Clamp(Preferences.NativeSidebarWidth, 140,
                Math.Max(140, viewportWidth - 368));
            if (categorySidebar is not null)
            {
                categorySidebar.Position = origin;
                categorySidebar.SetViewportSize(new Vector2(sidebarWidth, viewportHeight));
            }
            if (sidebarSplitter is not null)
                sidebarSplitter.SetGeometry(origin + new Vector2(sidebarWidth, 0), viewportHeight);
            itemViewportWidth = Math.Max(360, viewportWidth - sidebarWidth - 8);
            itemOrigin = origin + new Vector2(sidebarWidth + 8, 0);
        }
        else
        {
            if (categorySidebar is not null) categorySidebar.IsVisible = false;
            if (sidebarSplitter is not null) sidebarSplitter.IsVisible = false;
            if (categoryDropdown is not null) categoryDropdown.IsVisible = true;
            itemOrigin = origin;
        }
        const float trayGap = 6;
        var trayHeight = freeSlotTrayVisible
            ? Math.Clamp(viewportHeight * 0.25f, 92, 132)
            : 0;
        var occupiedHeight = Math.Max(80, viewportHeight - trayHeight - (freeSlotTrayVisible ? trayGap : 0));
        scrollingContent.SetViewportGeometry(itemOrigin, new Vector2(itemViewportWidth, occupiedHeight));
        if (freeSlotContent is not null)
        {
            freeSlotContent.IsVisible = freeSlotTrayVisible;
            if (freeSlotTrayVisible)
                freeSlotContent.SetViewportGeometry(itemOrigin + new Vector2(0, occupiedHeight + trayGap),
                    new Vector2(itemViewportWidth, trayHeight));
        }
        var viewMode = WindowView.ViewMode;
        var verticalLayout = viewMode is ViewMode.List or ViewMode.ListMini;
        detailedItems = viewMode is ViewMode.GridFreeSlots or ViewMode.List;
        layoutColumnCount = verticalLayout
            ? 1
            : Math.Clamp((int)(itemViewportWidth / (IsMainView ? 260 : 340)), 1, 4);
        categoryColumnSpacing = itemViewportWidth / layoutColumnCount;
        categoryWidth = verticalLayout
            ? Math.Max(CellSize, itemViewportWidth - 10)
            : Math.Max(CellSize, categoryColumnSpacing - 10);
        columnsPerCategory = Math.Max(1, (int)((categoryWidth - 4) / CellSize));
        freeSlotCategoryWidth = Math.Max(CellSize, itemViewportWidth - 10);
        freeSlotColumns = Math.Max(1, (int)((freeSlotCategoryWidth - 4) / CellSize));
        if (backgroundDropTarget is not null) backgroundDropTarget.Size = ContentSize;
        if (interactionHelp is not null)
        {
            interactionHelp.Position = new Vector2(ContentStartPosition.X + 10,
                ContentStartPosition.Y + available.Y - 20);
            interactionHelp.Width = Math.Max(1, available.X - 20);
        }
        if (windowViewButton is not null)
            windowViewButton.String = IsMainView ? "Compact" : "Main view";
    }

    private void ResizeWindowBy(Vector2 delta)
    {
        if (WindowNode is null || isDisposed) return;
        var size = new InventoryWindowSize(WindowNode.Width + delta.X, WindowNode.Height + delta.Y).Clamp();
        SetWindowSize(size.Width, size.Height);
        ApplyResponsiveLayout();
        refreshItemsPending = true;
    }

    private void ResizeSidebarBy(float delta)
    {
        if (WindowNode is null || isDisposed || !IsMainView) return;
        var availableWidth = Math.Max(360, ContentSize.X - 16);
        Preferences.NativeSidebarWidth = Math.Clamp(Preferences.NativeSidebarWidth + delta, 140,
            Math.Min(320, Math.Max(140, availableWidth - 368)));
        ApplyResponsiveLayout();
        refreshItemsPending = true;
    }

    private void ToggleSource(InventorySource source, bool enabled)
    {
        if (enabled) Preferences.IncludedSources.Add(source);
        else Preferences.IncludedSources.Remove(source);
        plugin.Save();
        inventory.RequestRefresh();
        refreshItemsPending = true;
    }

    private void CompleteSidebarResize()
    {
        if (isDisposed) return;
        plugin.Save();
        RefreshItems();
    }

    private string GetSlotCounterText(IReadOnlySet<InventorySource> selectedSources)
    {
        var used = 0;
        var total = 0;
        foreach (var source in selectedSources)
        {
            if (!inventory.Capacity.TryGetValue(source, out var capacity)) continue;
            used += capacity.Used;
            total += capacity.Capacity;
        }
        return total > 0 ? $"{used}/{total}" : "-/-";
    }

    private void CompleteWindowResize()
    {
        if (WindowNode is null || isDisposed) return;
        var size = new InventoryWindowSize(WindowNode.Width, WindowNode.Height);
        plugin.Configuration.Settings.SetNativeWindowSize(fixedSource, size);
        plugin.Save();
        ApplyResponsiveLayout();
        RefreshItems();
    }

    private NativeInventoryItemSlot CreateItemNode()
    {
        var node = new NativeInventoryItemSlot
        {
            Size = new Vector2(44, 48),
            IsVisible = false,
            IsClickable = true,
            IsDraggable = false,
            OnPayloadAccepted = OnPayloadAccepted,
            OnDiscard = OnDiscard,
            OnBegin = OnDragBegin,
            OnEnd = OnDragEnd,
            OnRollOver = OnItemRollOver,
            OnRollOut = OnItemRollOut,
        };
        node.CollisionNode.AddEvent(AtkEventType.MouseDown, (_, _, _, _, data) =>
        {
            if (data != null && data->IsRightClick)
            {
                if (data->IsControlHeld)
                    OpenOrganizationMenu(node);
                else
                    OpenItemContext(node);
            }
        });
        NativeInventoryScrollArea.ClipHitTargets(node);
        NativeInventoryScrollArea.ClipHitTargets(node.IconNode);
        return node;
    }

    private void OpenItemContext(DragDropNode node)
    {
        if (isDisposed || !IsOpen || IsGameDragActive || !slots.TryGetValue(node, out var binding) ||
            binding.Entry is not { Source: InventorySource.Bags or InventorySource.Retainer or
                InventorySource.Saddlebag or InventorySource.PremiumSaddlebag or InventorySource.Armory or
                InventorySource.Equipped } entry ||
            (entry.Source == InventorySource.Retainer && !inventory.IsRetainerOpen) ||
            (entry.Source is InventorySource.Saddlebag or InventorySource.PremiumSaddlebag &&
             !plugin.IsSaddlebagSessionOpen) ||
            (entry.Source == InventorySource.Armory && !plugin.IsArmourySessionOpen) ||
            (entry.Source == InventorySource.Equipped && !plugin.IsEquippedSessionOpen))
            return;

        HideItemTooltip();
        if (!actions.TryOpenNativeContext(entry))
            inventory.RequestRefresh();
    }

    private void OpenOrganizationMenu(DragDropNode node)
    {
        if (isDisposed || !IsOpen || IsGameDragActive || !slots.TryGetValue(node, out var binding) ||
            binding.Entry is not { } entry)
            return;

        HideItemTooltip();
        organizationMenu.Clear();
        organizationMenu.AddItem(new ContextMenuItem
        {
            Name = entry.Name,
            IsEnabled = false,
            OnClick = () => { },
            DisplayPriority = 100,
        });

        if (entry.Source == InventorySource.Bags && !entry.IsCollectable && !entry.IsEquippable)
            organizationMenu.AddItem(MenuItem("Use", () => actions.TryUse(entry), 90));

        var favorite = Preferences.Favorites.Contains(entry.ItemId);
        organizationMenu.AddItem(MenuItem(favorite ? "Remove favorite" : "Mark as favorite",
            () => ApplyOrganizationChange(() =>
            {
                if (!Preferences.Favorites.Add(entry.ItemId)) Preferences.Favorites.Remove(entry.ItemId);
            }), 80));

        var settings = plugin.Configuration.Settings;
        organizationMenu.AddItem(CreateCategoryAssignmentMenu("Assign category", entry.ItemId, settings, 70));
        if (settings.SeparateRetainerCategories && settings.RetainerCategories is { } retainerSettings)
            organizationMenu.AddItem(CreateCategoryAssignmentMenu("Assign retainer category", entry.ItemId, retainerSettings, 65));

        if (entry.IsNew)
            organizationMenu.AddItem(MenuItem("Clear recent", () => inventory.ClearNew(entry), 60));

        var physicalSlots = binding.StackSlots is { Count: > 0 } ? binding.StackSlots : [entry];
        if (physicalSlots.Count == 1)
        {
            var slot = physicalSlots[0];
            organizationMenu.AddItem(MenuItem("Open FFXIV context menu",
                () => OpenPhysicalContext(slot), 50, IsContextSourceAvailable(slot.Source)));
        }
        else
        {
            var slotMenu = new ContextMenuSubItem
            {
                Name = "FFXIV context menu for slot",
                OnClick = () => { },
                DisplayPriority = 50,
            };
            foreach (var slot in physicalSlots)
            {
                var captured = slot;
                slotMenu.AddItem(MenuItem(
                    $"{SourceLabel(captured.Source)} {captured.Container}/{captured.Slot + 1} ({captured.Quantity:N0}x)",
                    () => OpenPhysicalContext(captured), isEnabled: IsContextSourceAvailable(captured.Source)));
            }
            organizationMenu.AddItem(slotMenu);
        }

        organizationMenu.AddItem(MenuItem("Copy name", () => ImGui.SetClipboardText(entry.Name), 40));
        organizationMenu.AddItem(MenuItem("Copy item ID",
            () => ImGui.SetClipboardText(entry.ItemId.ToString()), 30));
        organizationMenu.Open();
    }

    private ContextMenuSubItem CreateCategoryAssignmentMenu(string name, uint itemId, BagPreferences preferences, int priority)
    {
        var menu = new ContextMenuSubItem
        {
            Name = name,
            OnClick = () => { },
            DisplayPriority = priority,
        };
        var currentCategory = preferences.CategoryOverrides.GetValueOrDefault(itemId);
        foreach (var category in BuiltInCategories.All
                     .Select(value => BuiltInCategories.WithName(value, preferences))
                     .Concat(preferences.CustomCategories.Where(value => value.Enabled)
                         .Select(value => new CategoryDefinition(value.Id, value.Name))))
        {
            var label = currentCategory == category.Id ? $"* {category.Name}" : category.Name;
            menu.AddItem(MenuItem(label,
                () => ApplyOrganizationChange(() => preferences.CategoryOverrides[itemId] = category.Id)));
        }
        return menu;
    }

    private static ContextMenuItem MenuItem(string name, Action onClick, int priority = 0, bool isEnabled = true) => new()
    {
        Name = name,
        OnClick = onClick,
        IsEnabled = isEnabled,
        DisplayPriority = priority,
    };

    private void ApplyOrganizationChange(Action change)
    {
        change();
        plugin.Save();
        inventory.RequestRefresh();
        refreshItemsPending = true;
    }

    private void OpenPhysicalContext(InventoryEntry entry)
    {
        if (!IsContextSourceAvailable(entry.Source) || !actions.TryOpenNativeContext(entry))
            inventory.RequestRefresh();
    }

    private bool IsContextSourceAvailable(InventorySource source) => source switch
    {
        InventorySource.Bags => true,
        InventorySource.Retainer => inventory.IsRetainerOpen,
        InventorySource.Saddlebag or InventorySource.PremiumSaddlebag => plugin.IsSaddlebagSessionOpen,
        InventorySource.Armory => plugin.IsArmourySessionOpen,
        InventorySource.Equipped => plugin.IsEquippedSessionOpen,
        _ => false,
    };

    private void OnItemRollOver(DragDropNode node)
    {
        if (node is NativeInventoryItemSlot slot)
        {
            hoveredSlot?.SetHovered(false);
            hoveredSlot = slot;
            slot.SetHovered(true);
        }
        ShowItemTooltip(node);
    }

    private void ShowItemTooltip(DragDropNode node)
    {
        var stage = AtkStage.Instance();
        if (stage == null || AddonId == 0 || isDisposed || !IsOpen ||
            stage->DragDropManager.IsDragging || actions.IsInteractionActive ||
            !slots.TryGetValue(node, out var binding) || binding.Entry is not { } entry || !IsCurrentEntry(entry))
            return;

        var args = new AtkTooltipManager.AtkTooltipArgs();
        args.Ctor();
        args.ItemArgs.Kind = DetailKind.InventoryItem;
        args.ItemArgs.InventoryType = (InventoryType)entry.Container;
        args.ItemArgs.Slot = (short)entry.Slot;
        args.ItemArgs.BuyQuantity = -1;
        stage->TooltipManager.ShowTooltip(AtkTooltipType.Item, (ushort)AddonId, node, &args);
        itemTooltip = (node, entry);
    }

    private void OnItemRollOut(DragDropNode node)
    {
        if (node is NativeInventoryItemSlot slot) slot.SetHovered(false);
        if (ReferenceEquals(hoveredSlot, node)) hoveredSlot = null;
        if (itemTooltip is { } shown && ReferenceEquals(shown.Node, node))
            HideItemTooltip();
    }

    private void HideItemTooltip()
    {
        if (itemTooltip is null) return;
        itemTooltip = null;
        var stage = AtkStage.Instance();
        if (stage != null && AddonId != 0)
            stage->TooltipManager.HideTooltip((ushort)AddonId);
    }

    private static bool IsBagContainer(int container) => container is >= 0 and < BagCount;

    private static bool IsSaddlebagContainer(int container) =>
        container is (int)InventoryType.SaddleBag1 or (int)InventoryType.SaddleBag2 or
            (int)InventoryType.PremiumSaddleBag1 or (int)InventoryType.PremiumSaddleBag2;

    private static bool IsArmouryContainer(int container) =>
        InventoryContainers.BelongsTo(InventorySource.Armory, container);

    private static bool IsEquippedContainer(int container) => container == (int)InventoryType.EquippedItems;

    internal static string SourceLabel(InventorySource source) => source switch
    {
        InventorySource.Bags => "Bags",
        InventorySource.Armory => "Armoury",
        InventorySource.Equipped => "Equipped",
        InventorySource.Saddlebag => "Saddlebag",
        InventorySource.PremiumSaddlebag => "Premium Saddlebag",
        InventorySource.Retainer => "Retainer",
        _ => source.ToString(),
    };

    private static string NativeViewLabel(ViewMode mode) => mode switch
    {
        ViewMode.GridFreeSlots => "Grid",
        ViewMode.Grid => "Icon grid",
        ViewMode.List => "List",
        ViewMode.ListMini => "Icon list",
        _ => "Icon grid",
    };

    private static ViewMode ViewModeFromLabel(string label) => label switch
    {
        "Grid" => ViewMode.GridFreeSlots,
        "List" => ViewMode.List,
        "Icon list" => ViewMode.ListMini,
        _ => ViewMode.Grid,
    };

    private static void ClearNode(DragDropNode node)
    {
        node.Payload.Clear();
        node.IconId = 0;
        node.IconNode.Component->IconSubFolder = (IconSubFolder)0;
        node.QuantityString = string.Empty;
        node.IsDraggable = false;
        node.AcceptedType = DragDropType.Everything;
        node.DragDropBackgroundNode.IsVisible = true;
    }

    private void OnDragBegin(DragDropNode node)
    {
        HideItemTooltip();
        var payload = node.Payload;
        var gameInventoryArray = InventoryNumberArray.Instance();
        var gameIcon = gameInventoryArray != null && payload.ReferenceIndex is >= 0 and < BagCount * SlotsPerBag
            ? gameInventoryArray->Items[payload.ReferenceIndex].IconId
            : 0;
        log.Information(
            "SphereBag native game drag began: payloadType={Type} container={Container} slot={Slot} reference={Reference} slotIcon={SlotIcon} gameInventoryIcon={GameIcon}",
            payload.Type, payload.Int1, payload.Int2, payload.ReferenceIndex, node.IconId, gameIcon);
    }

    private void OnDragEnd(DragDropNode _)
    {
        inventory.RequestRefresh();
        refreshItemsPending = true;
    }

    private void OnPayloadAccepted(DragDropNode targetNode, DragDropPayload acceptedPayload)
    {
        try
        {
            if (!TryResolveMovableSource(acceptedPayload, out var source))
                return;
            if (!TryGetTargetLocation(targetNode, out var target) || source == target)
                return;
            var targetIsRetainer = IsRetainerContainer(target.Container);
            var targetIsSaddlebag = IsSaddlebagContainer(target.Container);
            var targetIsArmoury = IsArmouryContainer(target.Container);
            var targetIsEquipped = IsEquippedContainer(target.Container);
            if (!IsBagContainer(target.Container) && !targetIsRetainer && !targetIsSaddlebag && !targetIsArmoury &&
                !targetIsEquipped)
                return;
            if (targetIsRetainer && !inventory.IsRetainerOpen)
                return;
            if (targetIsSaddlebag && !plugin.IsSaddlebagSessionOpen)
                return;
            if (targetIsArmoury && !plugin.IsArmourySessionOpen)
                return;
            if (targetIsEquipped && !plugin.IsEquippedSessionOpen)
                return;

            var sourceEntry = inventory.Entries.FirstOrDefault(entry =>
                entry.Container == source.Container && entry.Slot == source.Slot &&
                entry.Source is InventorySource.Bags or InventorySource.Retainer or
                    InventorySource.Saddlebag or InventorySource.PremiumSaddlebag or InventorySource.Armory or
                    InventorySource.Equipped);
            if (sourceEntry is null || !IsCurrentEntry(sourceEntry) ||
                (sourceEntry.Source == InventorySource.Retainer && !inventory.IsRetainerOpen) ||
                (sourceEntry.Source is InventorySource.Saddlebag or InventorySource.PremiumSaddlebag &&
                 !plugin.IsSaddlebagSessionOpen) ||
                (sourceEntry.Source == InventorySource.Armory && !plugin.IsArmourySessionOpen) ||
                (sourceEntry.Source == InventorySource.Equipped && !plugin.IsEquippedSessionOpen))
            {
                inventory.RequestRefresh();
                return;
            }

            var targetEntry = inventory.Entries.FirstOrDefault(entry =>
                entry.Container == target.Container && entry.Slot == target.Slot &&
                entry.Source is InventorySource.Bags or InventorySource.Retainer or
                    InventorySource.Saddlebag or InventorySource.PremiumSaddlebag or InventorySource.Armory or
                    InventorySource.Equipped);
            if (targetEntry is not null)
            {
                if (!IsCurrentEntry(targetEntry))
                {
                    inventory.RequestRefresh();
                    return;
                }
                if (!TryCreatePayload(target.Container, target.Slot, out var targetPayload)) return;
                MoveItem(acceptedPayload, targetPayload);
            }
            else
            {
                MoveToEmpty(source, target);
            }
            inventory.RequestRefresh();
        }
        catch (Exception ex)
        {
            log.Error(ex, "SphereBag could not complete a native inventory drop.");
        }
    }

    private void OnBackgroundPayloadAccepted(DragDropNode _, DragDropPayload acceptedPayload)
    {
        try
        {
            if (!TryResolveMovableSource(acceptedPayload, out var source))
                return;

            // Armoury background drops have no unambiguous destination category.
            // Direct drops on a concrete empty Armoury slot remain supported.
            if (fixedSource is InventorySource.Armory or InventorySource.Equipped)
                return;

            var selectedSources = GetSelectedSources();
            InventorySource[] destinationSources;
            if (fixedSource == InventorySource.Saddlebag && plugin.IsSaddlebagSessionOpen)
                destinationSources = selectedSources.ToArray();
            else if (selectedSources.Count == 1 && selectedSources.Contains(InventorySource.Retainer) && inventory.IsRetainerOpen)
                destinationSources = [InventorySource.Retainer];
            else if (selectedSources.Contains(InventorySource.Bags))
                destinationSources = [InventorySource.Bags];
            else
                return;
            if ((destinationSources.Contains(InventorySource.Bags) && IsBagContainer(source.Container)) ||
                (destinationSources.Contains(InventorySource.Retainer) && IsRetainerContainer(source.Container)) ||
                (destinationSources.Any(value => value is InventorySource.Saddlebag or InventorySource.PremiumSaddlebag) &&
                 IsSaddlebagContainer(source.Container)))
                return;

            foreach (var target in destinationSources.SelectMany(GetEmptySlots))
            {
                if (IsLiveSlotOccupied(target.Container, target.Slot)) continue;
                MoveToEmpty(source, target);
                inventory.RequestRefresh();
                return;
            }

            log.Warning("SphereBag could not accept the external native drag because {Source} has no free slot.",
                string.Join(", ", destinationSources));
        }
        catch (Exception ex)
        {
            log.Error(ex, "SphereBag could not accept an external native inventory drop.");
        }
    }

    private bool TryResolveMovableSource(DragDropPayload payload, out (int Container, int Slot) location)
    {
        location = default;
        if (payload.Type == DragDropType.Item && TryResolveBagLocation(payload, out location))
            return IsLiveSlotOccupied(location.Container, location.Slot);
        if (payload.Type == DragDropType.Item && TryResolveSaddlebagLocation(payload, out location))
            return plugin.IsSaddlebagSessionOpen && IsLiveSlotOccupied(location.Container, location.Slot);
        if (payload.Type == DragDropType.Item && TryResolveArmouryLocation(payload, out location))
            return plugin.IsArmourySessionOpen && IsLiveSlotOccupied(location.Container, location.Slot);
        if (payload.Type == DragDropType.Item && TryResolveEquippedLocation(payload, out location))
            return plugin.IsEquippedSessionOpen && IsLiveSlotOccupied(location.Container, location.Slot);

        if (payload.Type == DragDropType.Inventory_Item)
        {
            var container = payload.Int1;
            var slot = payload.Int2;
            var validSlot = IsBagContainer(container) ? slot is >= 0 and < SlotsPerBag :
                IsRetainerContainer(container) ? slot is >= 0 and < SlotsPerRetainerPage :
                IsSaddlebagContainer(container) ? slot is >= 0 and < SlotsPerSaddlebagPage :
                IsArmouryContainer(container) ? slot is >= 0 and < ArmouryUiPageSize :
                IsEquippedContainer(container) ? slot >= 0 : false;
            if (!validSlot) return false;
            location = (container, slot);
            return IsLiveSlotOccupied(container, slot);
        }

        if (payload.Type is not (DragDropType.Item or DragDropType.RemoteInventory_Item))
            return false;

        // The retainer UI has five 35-slot pages, while storage is seven 25-slot
        // containers. Resolve its visible slot through the active retainer sorter.
        var visualContainer = payload.Int1;
        var visualSlot = payload.Int2;
        if (visualContainer is < 52 or > 56 || visualSlot is < 0 or >= 35)
            return false;
        var visualIndex = (visualContainer - 52) * 35 + visualSlot;
        var order = ItemOrderModule.Instance();
        var sorter = order == null ? null : order->GetActiveRetainerSorter();
        if (sorter == null || visualIndex < 0 || visualIndex >= sorter->Items.LongCount ||
            sorter->Items.LongCount > 175 || (sorter->SortFunctionIndex >= 0 && sorter->PercentComplete < 100))
            return false;
        var sortedItem = sorter->Items[visualIndex].Value;
        if (sortedItem == null || sortedItem->Page >= 7 || sortedItem->Slot >= 25)
            return false;
        var physicalContainer = (int)InventoryType.RetainerPage1 + (int)sortedItem->Page;
        location = (physicalContainer, sortedItem->Slot);
        return IsLiveSlotOccupied(physicalContainer, sortedItem->Slot);
    }

    private bool IsLiveSlotOccupied(int container, int slot)
    {
        foreach (ref readonly var item in gameInventory.GetInventoryItems((GameInventoryType)container))
        {
            if (item.InventorySlot == slot) return !item.IsEmpty;
        }
        return false;
    }

    private static bool IsRetainerContainer(int container) =>
        container >= (int)InventoryType.RetainerPage1 && container <= (int)InventoryType.RetainerPage7;

    private bool IsCurrentEntry(InventoryEntry entry)
    {
        foreach (ref readonly var item in gameInventory.GetInventoryItems((GameInventoryType)entry.Container))
        {
            if (item.InventorySlot != entry.Slot) continue;
            return !item.IsEmpty && item.BaseItemId == entry.ItemId && item.Quantity == entry.Quantity &&
                   item.IsHq == entry.IsHq && item.IsCollectable == entry.IsCollectable;
        }
        return false;
    }

    private void OnDiscard(DragDropNode node)
    {
        log.Information("SphereBag native item discard was requested.");
        try
        {
            if (!TryGetTargetLocation(node, out var location))
            {
                log.Warning("SphereBag rejected native discard: the source node is not mapped to a bag slot.");
                inventory.RequestRefresh();
                return;
            }

            var entry = inventory.Entries.FirstOrDefault(item =>
                item.Source is InventorySource.Bags or InventorySource.Retainer or
                    InventorySource.Saddlebag or InventorySource.PremiumSaddlebag or InventorySource.Armory or
                    InventorySource.Equipped &&
                item.Container == location.Container && item.Slot == location.Slot);
            if (entry is null || !IsCurrentEntry(entry) ||
                (entry.Source == InventorySource.Retainer && !inventory.IsRetainerOpen) ||
                (entry.Source is InventorySource.Saddlebag or InventorySource.PremiumSaddlebag &&
                 !plugin.IsSaddlebagSessionOpen) ||
                (entry.Source == InventorySource.Armory && !plugin.IsArmourySessionOpen) ||
                (entry.Source == InventorySource.Equipped && !plugin.IsEquippedSessionOpen))
            {
                log.Warning("SphereBag rejected native discard: the source slot no longer matches the live inventory snapshot.");
                inventory.RequestRefresh();
                return;
            }

            var manager = InventoryManager.Instance();
            var container = manager == null ? null : manager->GetInventoryContainer((InventoryType)entry.Container);
            if (container == null || !container->IsLoaded || entry.Slot < 0 || entry.Slot >= container->GetSize())
            {
                log.Warning("SphereBag rejected native discard: the source inventory container is unavailable.");
                inventory.RequestRefresh();
                return;
            }

            var item = container->GetInventorySlot((ushort)entry.Slot);
            if (item == null)
            {
                log.Warning("SphereBag rejected native discard: the live item slot pointer is null.");
                inventory.RequestRefresh();
                return;
            }

            var agent = AgentInventoryContext.Instance();
            if (agent == null)
            {
                log.Warning("SphereBag rejected native discard: the game's inventory context agent is unavailable.");
                inventory.RequestRefresh();
                return;
            }

            if (AddonId == 0)
            {
                log.Warning("SphereBag rejected native discard: the native addon ID is unavailable.");
                inventory.RequestRefresh();
                return;
            }

            agent->DiscardItem(item->GetLinkedItem(), (InventoryType)entry.Container, (ushort)entry.Slot, (uint)AddonId);
            log.Information("SphereBag passed item {ItemId} from {Container}/{Slot} to the game's discard confirmation.",
                entry.ItemId, entry.Container, entry.Slot);
            inventory.RequestRefresh();
        }
        catch (Exception ex)
        {
            log.Error(ex, "SphereBag could not start the game's item discard flow.");
        }
    }

    private bool TryGetTargetLocation(DragDropNode node, out (int Container, int Slot) location)
    {
        var found = slots.TryGetValue(node, out var binding);
        location = binding.Location;
        return found;
    }

    private static bool TryCreatePayload(int container, int slot, out DragDropPayload payload)
    {
        if (IsRetainerContainer(container))
            return TryCreateRetainerPayload(container, slot, out payload);
        if (IsSaddlebagContainer(container))
            return TryCreateSaddlebagPayload(container, slot, out payload);
        if (IsArmouryContainer(container))
            return TryCreateArmouryPayload(container, slot, out payload);
        if (IsEquippedContainer(container))
            return TryCreateEquippedPayload(slot, out payload);

        payload = new DragDropPayload();
        if (!IsBagContainer(container))
            return false;
        var baseType = InventoryType.Inventory1;
        var page = container - (int)baseType;
        var pageSize = SlotsPerBag;
        var order = ItemOrderModule.Instance();
        var sorter = order == null ? null : order->InventorySorter;
        if (page is < 0 or >= BagCount || slot is < 0 or >= SlotsPerBag || pageSize <= 0 || sorter == null ||
            sorter->InventoryType != baseType ||
            sorter->Items.LongCount is <= 0 or > BagCount * SlotsPerBag ||
            (sorter->SortFunctionIndex >= 0 && sorter->PercentComplete < 100))
            return false;

        for (var index = 0L; index < sorter->Items.LongCount; index++)
        {
            var sortedItem = sorter->Items[index].Value;
            if (sortedItem == null || (int)sortedItem->Page != page || sortedItem->Slot != slot)
                continue;

            var visualPage = (int)(index / pageSize);
            var visualSlot = (int)(index % pageSize);
            if (visualPage >= BagCount) return false;

            payload = new DragDropPayload
            {
                Type = DragDropType.Item,
                Int1 = FirstBagAgentContainerId + visualPage,
                Int2 = visualSlot,
                ReferenceIndex = (short)index,
            };
            return true;
        }
        return false;
    }

    private static bool TryCreateRetainerPayload(int container, int slot, out DragDropPayload payload)
    {
        payload = new DragDropPayload();
        var physicalPage = container - (int)InventoryType.RetainerPage1;
        var order = ItemOrderModule.Instance();
        var sorter = order == null ? null : order->GetActiveRetainerSorter();
        if (physicalPage is < 0 or >= RetainerPageCount || slot is < 0 or >= SlotsPerRetainerPage ||
            sorter == null || sorter->Items.LongCount is <= 0 or > RetainerPageCount * SlotsPerRetainerPage ||
            (sorter->SortFunctionIndex >= 0 && sorter->PercentComplete < 100))
            return false;

        for (var index = 0L; index < sorter->Items.LongCount; index++)
        {
            var sortedItem = sorter->Items[index].Value;
            if (sortedItem == null || sortedItem->Page != physicalPage || sortedItem->Slot != slot)
                continue;

            var visualPage = (int)(index / SlotsPerRetainerUiPage);
            var visualSlot = (int)(index % SlotsPerRetainerUiPage);
            if (visualPage >= RetainerUiPageCount)
                return false;
            payload = new DragDropPayload
            {
                Type = DragDropType.Item,
                Int1 = FirstRetainerAgentContainerId + visualPage,
                Int2 = visualSlot,
                ReferenceIndex = (short)index,
            };
            return true;
        }
        return false;
    }

    private static bool TryCreateSaddlebagPayload(int container, int slot, out DragDropPayload payload)
    {
        payload = new DragDropPayload();
        var premium = container is (int)InventoryType.PremiumSaddleBag1 or (int)InventoryType.PremiumSaddleBag2;
        var baseType = premium ? InventoryType.PremiumSaddleBag1 : InventoryType.SaddleBag1;
        var page = container - (int)baseType;
        var order = ItemOrderModule.Instance();
        var sorter = order == null ? null : premium ? order->PremiumSaddleBagSorter : order->SaddleBagSorter;
        if (page is < 0 or >= SaddlebagPageCount || slot is < 0 or >= SlotsPerSaddlebagPage ||
            sorter == null || sorter->InventoryType != baseType ||
            sorter->Items.LongCount is <= 0 or > SaddlebagPageCount * SaddlebagUiPageSize ||
            (sorter->SortFunctionIndex >= 0 && sorter->PercentComplete < 100))
            return false;

        for (var index = 0L; index < sorter->Items.LongCount; index++)
        {
            var sortedItem = sorter->Items[index].Value;
            if (sortedItem == null || sortedItem->Page != page || sortedItem->Slot != slot)
                continue;

            var visualPage = (int)(index / SaddlebagUiPageSize);
            var visualSlot = (int)(index % SaddlebagUiPageSize);
            if (visualPage >= SaddlebagPageCount)
                return false;
            payload = new DragDropPayload
            {
                Type = DragDropType.Item,
                Int1 = (premium ? FirstPremiumSaddlebagAgentContainerId : FirstSaddlebagAgentContainerId) + visualPage,
                Int2 = visualSlot,
                ReferenceIndex = (short)index,
            };
            return true;
        }
        return false;
    }

    private static bool TryResolveBagLocation(DragDropPayload payload, out (int Container, int Slot) location)
    {
        location = default;
        var baseType = InventoryType.Inventory1;
        var pageSize = SlotsPerBag;
        var agentContainerId = FirstBagAgentContainerId;
        var visualPage = payload.Int1 - agentContainerId;
        if (payload.Type != DragDropType.Item || pageSize <= 0 || visualPage is < 0 or >= BagCount ||
            payload.Int2 is < 0 || payload.Int2 >= pageSize)
            return false;

        var index = visualPage * pageSize + payload.Int2;
        if (index != payload.ReferenceIndex)
            return false;

        var order = ItemOrderModule.Instance();
        var sorter = order == null ? null : order->InventorySorter;
        if (sorter == null || sorter->InventoryType != baseType || sorter->Items.LongCount is <= 0 or > BagCount * SlotsPerBag ||
            (sorter->SortFunctionIndex >= 0 && sorter->PercentComplete < 100) || index >= sorter->Items.LongCount)
            return false;
        var sortedItem = sorter->Items[index].Value;
        if (sortedItem == null || sortedItem->Page >= BagCount || sortedItem->Slot >= SlotsPerBag)
            return false;

        location = ((int)baseType + (int)sortedItem->Page, sortedItem->Slot);
        return true;
    }

    private static bool TryResolveSaddlebagLocation(DragDropPayload payload,
        out (int Container, int Slot) location)
    {
        location = default;
        var premium = payload.Int1 is >= FirstPremiumSaddlebagAgentContainerId and
            < FirstPremiumSaddlebagAgentContainerId + SaddlebagPageCount;
        var normal = payload.Int1 is >= FirstSaddlebagAgentContainerId and
            < FirstSaddlebagAgentContainerId + SaddlebagPageCount;
        if (payload.Type != DragDropType.Item || (!normal && !premium) ||
            payload.Int2 is < 0 or >= SaddlebagUiPageSize)
            return false;

        var firstAgentContainer = premium ? FirstPremiumSaddlebagAgentContainerId : FirstSaddlebagAgentContainerId;
        var visualIndex = (payload.Int1 - firstAgentContainer) * SaddlebagUiPageSize + payload.Int2;
        var order = ItemOrderModule.Instance();
        var sorter = order == null ? null : premium ? order->PremiumSaddleBagSorter : order->SaddleBagSorter;
        var baseType = premium ? InventoryType.PremiumSaddleBag1 : InventoryType.SaddleBag1;
        if (sorter == null || sorter->InventoryType != baseType || visualIndex < 0 ||
            visualIndex >= sorter->Items.LongCount ||
            sorter->Items.LongCount > SaddlebagPageCount * SaddlebagUiPageSize ||
            (sorter->SortFunctionIndex >= 0 && sorter->PercentComplete < 100))
            return false;
        var sortedItem = sorter->Items[visualIndex].Value;
        if (sortedItem == null || sortedItem->Page >= SaddlebagPageCount ||
            sortedItem->Slot >= SlotsPerSaddlebagPage)
            return false;

        location = ((int)baseType + (int)sortedItem->Page, sortedItem->Slot);
        return true;
    }

    private static bool TryCreateArmouryPayload(int container, int slot, out DragDropPayload payload)
    {
        payload = new DragDropPayload();
        var type = (InventoryType)container;
        var agentContainer = ArmouryAgentContainer(type);
        var order = ItemOrderModule.Instance();
        var sorter = order == null ? null : type switch
        {
            InventoryType.ArmoryMainHand => order->ArmouryMainHandSorter,
            InventoryType.ArmoryHead => order->ArmouryHeadSorter,
            InventoryType.ArmoryBody => order->ArmouryBodySorter,
            InventoryType.ArmoryHands => order->ArmouryHandsSorter,
            InventoryType.ArmoryLegs => order->ArmouryLegsSorter,
            InventoryType.ArmoryFeets => order->ArmouryFeetSorter,
            InventoryType.ArmoryOffHand => order->ArmouryOffHandSorter,
            InventoryType.ArmoryEar => order->ArmouryEarsSorter,
            InventoryType.ArmoryNeck => order->ArmouryNeckSorter,
            InventoryType.ArmoryWrist => order->ArmouryWristsSorter,
            InventoryType.ArmoryRings => order->ArmouryRingsSorter,
            InventoryType.ArmorySoulCrystal => order->ArmourySoulCrystalSorter,
            _ => null,
        };
        if (agentContainer == 0 || slot is < 0 or >= ArmouryUiPageSize || sorter == null ||
            sorter->Items.LongCount is <= 0 or > ArmouryUiPageSize ||
            (sorter->SortFunctionIndex >= 0 && sorter->PercentComplete < 100))
            return false;

        for (var index = 0L; index < sorter->Items.LongCount; index++)
        {
            var sortedItem = sorter->Items[index].Value;
            if (sortedItem == null || sortedItem->Page != 0 || sortedItem->Slot != slot)
                continue;
            payload = new DragDropPayload
            {
                Type = DragDropType.Item,
                Int1 = agentContainer,
                Int2 = (int)index,
                ReferenceIndex = (short)index,
            };
            return true;
        }
        return false;
    }

    private static bool TryCreateEquippedPayload(int slot, out DragDropPayload payload)
    {
        payload = new DragDropPayload();
        var manager = InventoryManager.Instance();
        var container = manager == null ? null : manager->GetInventoryContainer(InventoryType.EquippedItems);
        if (container == null || !container->IsLoaded || slot < 0 || slot >= container->GetSize())
            return false;
        payload = new DragDropPayload
        {
            Type = DragDropType.Item,
            Int1 = EquippedAgentContainerId,
            Int2 = slot,
            ReferenceIndex = (short)slot,
        };
        return true;
    }

    private static bool TryResolveEquippedLocation(DragDropPayload payload, out (int Container, int Slot) location)
    {
        location = default;
        if (payload.Type != DragDropType.Item || payload.Int1 != EquippedAgentContainerId || payload.Int2 < 0)
            return false;
        var manager = InventoryManager.Instance();
        var container = manager == null ? null : manager->GetInventoryContainer(InventoryType.EquippedItems);
        if (container == null || !container->IsLoaded || payload.Int2 >= container->GetSize())
            return false;
        location = ((int)InventoryType.EquippedItems, payload.Int2);
        return true;
    }

    private static bool TryResolveArmouryLocation(DragDropPayload payload, out (int Container, int Slot) location)
    {
        location = default;
        var type = ArmouryTypeFromAgentContainer(payload.Int1);
        var order = ItemOrderModule.Instance();
        var sorter = order == null ? null : type switch
        {
            InventoryType.ArmoryMainHand => order->ArmouryMainHandSorter,
            InventoryType.ArmoryHead => order->ArmouryHeadSorter,
            InventoryType.ArmoryBody => order->ArmouryBodySorter,
            InventoryType.ArmoryHands => order->ArmouryHandsSorter,
            InventoryType.ArmoryLegs => order->ArmouryLegsSorter,
            InventoryType.ArmoryFeets => order->ArmouryFeetSorter,
            InventoryType.ArmoryOffHand => order->ArmouryOffHandSorter,
            InventoryType.ArmoryEar => order->ArmouryEarsSorter,
            InventoryType.ArmoryNeck => order->ArmouryNeckSorter,
            InventoryType.ArmoryWrist => order->ArmouryWristsSorter,
            InventoryType.ArmoryRings => order->ArmouryRingsSorter,
            InventoryType.ArmorySoulCrystal => order->ArmourySoulCrystalSorter,
            _ => null,
        };
        if (payload.Type != DragDropType.Item || type == 0 || payload.Int2 is < 0 or >= ArmouryUiPageSize ||
            sorter == null || payload.Int2 >= sorter->Items.LongCount || sorter->Items.LongCount > ArmouryUiPageSize ||
            (sorter->SortFunctionIndex >= 0 && sorter->PercentComplete < 100))
            return false;
        var sortedItem = sorter->Items[payload.Int2].Value;
        if (sortedItem == null || sortedItem->Page != 0 || sortedItem->Slot >= ArmouryUiPageSize)
            return false;
        location = ((int)type, sortedItem->Slot);
        return true;
    }

    private static int ArmouryAgentContainer(InventoryType type) => type switch
    {
        InventoryType.ArmoryMainHand => 57,
        InventoryType.ArmoryHead => 58,
        InventoryType.ArmoryBody => 59,
        InventoryType.ArmoryHands => 60,
        InventoryType.ArmoryLegs => 61,
        InventoryType.ArmoryFeets => 62,
        InventoryType.ArmoryOffHand => 63,
        InventoryType.ArmoryEar => 64,
        InventoryType.ArmoryNeck => 65,
        InventoryType.ArmoryWrist => 66,
        InventoryType.ArmoryRings => 67,
        InventoryType.ArmorySoulCrystal => 68,
        _ => 0,
    };

    private static InventoryType ArmouryTypeFromAgentContainer(int container) => container switch
    {
        57 => InventoryType.ArmoryMainHand,
        58 => InventoryType.ArmoryHead,
        59 => InventoryType.ArmoryBody,
        60 => InventoryType.ArmoryHands,
        61 => InventoryType.ArmoryLegs,
        62 => InventoryType.ArmoryFeets,
        63 => InventoryType.ArmoryOffHand,
        64 => InventoryType.ArmoryEar,
        65 => InventoryType.ArmoryNeck,
        66 => InventoryType.ArmoryWrist,
        67 => InventoryType.ArmoryRings,
        68 => InventoryType.ArmorySoulCrystal,
        _ => 0,
    };

    private static unsafe void MoveItem(DragDropPayload source, DragDropPayload target)
    {
        var raptureAtkModule = RaptureAtkModule.Instance();
        if (raptureAtkModule == null)
            throw new InvalidOperationException("The game's inventory action module is unavailable.");

        var values = stackalloc AtkValue[4];
        for (var index = 0; index < 4; index++)
            values[index].Type = AtkValueType.UInt;

        values[0].SetUInt((uint)source.Int1);
        values[1].SetUInt((uint)source.Int2);
        values[2].SetUInt((uint)target.Int1);
        values[3].SetUInt((uint)target.Int2);

        var result = stackalloc AtkValue[1];
        raptureAtkModule->HandleItemMove(result, values, 4);
    }

    private static unsafe void MoveToEmpty((int Container, int Slot) source, (int Container, int Slot) target)
    {
        var manager = InventoryManager.Instance();
        if (manager == null)
            throw new InvalidOperationException("The game's inventory manager is unavailable.");

        var destination = manager->GetInventoryContainer((InventoryType)target.Container);
        if (destination == null || !destination->IsLoaded || target.Slot < 0 || target.Slot >= destination->GetSize())
            return;
        var destinationItem = destination->GetInventorySlot((ushort)target.Slot);
        if (destinationItem == null || destinationItem->GetItemId() != 0)
            return;

        manager->MoveItemSlot((InventoryType)source.Container, (ushort)source.Slot,
            (InventoryType)target.Container, (ushort)target.Slot, true);
    }

    private void ReleaseNodeReferences()
    {
        displayedSources = null;
        searchInput = null;
        sortDropdown = null;
        sortDirectionButton = null;
        viewDropdown = null;
        windowViewButton = null;
        specialInventoryButton = null;
        specialInventoryPanel = null;
        showingSpecialInventory = false;
        inventoryFooter = null;
        interactionHelp = null;
        settingsButton = null;
        backgroundDropTarget = null;
        sidebarSplitter = null;
        resizeHandle = null;
        sourceDropdown = null;
        playerSourceDropdown = null;
        categoryDropdown = null;
        categorySidebar = null;
        scrollingContent = null;
        freeSlotContent = null;
        freeSlotCategory = null;
        freeSlotTrayVisible = false;
        freeSlotCount = 0;
        emptyStatus = null;
        hoveredSlot = null;
        slots.Clear();
        categories.Clear();
    }
}
