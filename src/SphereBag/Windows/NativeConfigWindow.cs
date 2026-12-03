using System.Numerics;
using System.Diagnostics.CodeAnalysis;
using SphereBag.Core;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit;
using KamiToolKit.Nodes;
using KamiToolKit.Premade.Node.Simple;

namespace SphereBag.Windows;

/// <summary>
/// Native configuration window for SphereBag.
/// </summary>
internal sealed unsafe partial class NativeConfigWindow : NativeAddon
{
    private sealed record ConfigPage(ScrollingAreaNode<SimpleComponentNode> Scroller,
        SimpleComponentNode Content, float MinimumContentHeight)
    {
        public CategoryEditor? Editor { get; set; }
        public CurrencyEditor? Currencies { get; set; }
        public AboutContent? About { get; set; }
    }

    private readonly Plugin plugin;
    private readonly List<ConfigPage> pages = [];
    private readonly List<TabBarRadioButtonNode> tabs = [];
    private const string CategoriesTabLabel = "Categories & Rules";
    private SimpleComponentNode? tabBar;
    private NativeResizeHandle? resizeHandle;
    private Vector2 lastLayoutSize;
    private readonly List<(InventorySource Source, string Label, TextButtonNode Window, TextButtonNode Layout)>
        windowLayoutControls = [];
    private CheckboxNode? adaptiveCategories;
    private CheckboxNode? autoOpen;
    private CheckboxNode? autoOpenSaddlebag;
    private CheckboxNode? autoOpenRetainer;
    private CheckboxNode? hideDefaultInventory;
    private CheckboxNode? hideDefaultSaddlebag;
    private CheckboxNode? hideDefaultRetainer;
    private CheckboxNode? mergeStacks;
    private CheckboxNode? showRecent;
    private TextButtonNode? expandCategoriesButton;
    private TextButtonNode? resetAssignmentsButton;
    private TextButtonNode? cancelAssignmentsResetButton;
    private TextNode? resetStatus;
    private BagPreferences? pendingAssignmentsReset;
    private TextDropDownNode? profileDropdown;
    private TextInputNode? profileNameInput;
    private TextButtonNode? deleteProfileButton;
    private TextButtonNode? cancelProfileDeleteButton;
    private TextNode? profileStatus;
    private ConfigPage? profilesPage;
    private string? pendingProfileDelete;
    private BagPreferences Settings => plugin.Configuration.Settings;

    [SetsRequiredMembers]
    public NativeConfigWindow(Plugin plugin)
    {
        this.plugin = plugin;
        InternalName = ProjectInfo.NativeAddonPrefix + "Config";
        Title = "SphereBag Settings";
        Subtitle = "Inventory, Retainer & Saddlebag";
        Size = new Vector2(
            Math.Clamp(plugin.Configuration.NativeConfigWindowWidth, 740, 1400),
            Math.Clamp(plugin.Configuration.NativeConfigWindowHeight, 480, 1000));
        OpenWindowSoundEffectId = 0;
        RespectCloseAll = false;
    }

    protected override void OnSetup(AtkUnitBase* addon, Span<AtkValue> atkValueSpan)
    {
        addon->EnableCollisionClipping = true;
        if (WindowNode is not null)
            WindowNode.EnableResizing = false;

        tabBar = new SimpleComponentNode
        {
            Position = ContentStartPosition + new Vector2(6, 6),
            Size = new Vector2(ContentSize.X - 12, 28),
            DisableCollisionNode = true,
        };
        tabBar.AttachNode(this);

        AddPage("General", BuildGeneralPage, 744);
        profilesPage = AddPage("Profiles", 290);
        BuildProfilesPage(profilesPage.Content);
        AddCategoryPage(CategoriesTabLabel, isRetainer: false);
        AddCategoryPage("Retainer", isRetainer: true);
        var currencyPage = AddPage("Currency", 1);
        currencyPage.Currencies = new CurrencyEditor(plugin, this, currencyPage.Scroller);
        AddPage("Search", BuildSearchHelpPage, 610);
        var aboutPage = AddPage("About", 200);
        aboutPage.About = new AboutContent(aboutPage);

        resizeHandle = new NativeResizeHandle(ResizeWindowBy, CompleteWindowResize);
        resizeHandle.AttachNode(this);

        SwitchPage(0);
        ApplyResponsiveLayout();
        RefreshFromSettings();
        base.OnSetup(addon, atkValueSpan);
    }

    protected override void OnUpdate(AtkUnitBase* addon)
    {
        if (WindowNode is not null && Vector2.DistanceSquared(lastLayoutSize, WindowNode.Size) > 0.25f)
            ApplyResponsiveLayout();
        foreach (var page in pages)
        {
            page.Editor?.Update();
            page.Currencies?.Update();
            page.About?.Update();
        }
        base.OnUpdate(addon);
    }

    protected override void OnFinalize(AtkUnitBase* addon)
    {
        tabBar = null;
        tabs.Clear();
        resizeHandle = null;
        lastLayoutSize = Vector2.Zero;
        pages.Clear();
        windowLayoutControls.Clear();
        adaptiveCategories = null;
        autoOpen = null;
        autoOpenSaddlebag = null;
        autoOpenRetainer = null;
        hideDefaultInventory = null;
        hideDefaultSaddlebag = null;
        hideDefaultRetainer = null;
        mergeStacks = null;
        showRecent = null;
        expandCategoriesButton = null;
        resetAssignmentsButton = null;
        cancelAssignmentsResetButton = null;
        resetStatus = null;
        pendingAssignmentsReset = null;
        profileDropdown = null;
        profileNameInput = null;
        deleteProfileButton = null;
        cancelProfileDeleteButton = null;
        profileStatus = null;
        profilesPage = null;
        pendingProfileDelete = null;
        base.OnFinalize(addon);
    }

    internal void RefreshFromSettings()
    {
        if (!IsOpen) return;
        foreach (var (source, label, window, layout) in windowLayoutControls)
        {
            var view = Settings.GetNativeWindowView(source);
            window.String = $"{label} window: {(view.MinimalistMode ? "Compact" : "Main")}";
            layout.String = $"{label} layout: {LayoutLabel(view.ViewMode)}";
        }
        if (adaptiveCategories is not null) adaptiveCategories.IsChecked = Settings.AdaptiveCategories;
        if (autoOpen is not null) autoOpen.IsChecked = Settings.AutoOpen;
        if (autoOpenSaddlebag is not null) autoOpenSaddlebag.IsChecked = Settings.AutoOpenSaddlebag;
        if (autoOpenRetainer is not null) autoOpenRetainer.IsChecked = Settings.AutoOpenRetainer;
        RefreshHideOption(hideDefaultInventory, Settings.AutoOpen, Settings.HideDefaultInventory);
        RefreshHideOption(hideDefaultSaddlebag, Settings.AutoOpenSaddlebag, Settings.HideDefaultSaddlebag);
        RefreshHideOption(hideDefaultRetainer, Settings.AutoOpenRetainer, Settings.HideDefaultRetainer);
        if (mergeStacks is not null) mergeStacks.IsChecked = Settings.MergeStacks;
        if (showRecent is not null) showRecent.IsChecked = Settings.ShowRecentItems;
        RefreshResetControls();
        RefreshProfileControls();
        foreach (var page in pages)
        {
            page.Editor?.RefreshFromSettings();
            page.Currencies?.RefreshFromSettings();
        }
    }

    private void AddCategoryPage(string label, bool isRetainer)
    {
        var page = AddPage(label, 430);
        page.Editor = new CategoryEditor(plugin, page, isRetainer);
    }

    private void AddPage(string label, Action<SimpleComponentNode> build, float minimumContentHeight = 160)
        => build(AddPage(label, minimumContentHeight).Content);

    private ConfigPage AddPage(string label, float minimumContentHeight)
    {
        var index = pages.Count;
        var scroller = new ScrollingAreaNode<SimpleComponentNode>
        {
            AutoHideScrollBar = false,
            Position = ContentStartPosition + new Vector2(10, 46),
            Size = new Vector2(ContentSize.X - 20, ContentSize.Y - 56),
            ContentHeight = minimumContentHeight,
            ScrollSpeed = 38,
            IsVisible = index == 0,
        };
        // The pinned toolkit can hide these during construction and does not
        // restore them when auto-hide is turned off.
        scroller.ScrollBarNode.BackgroundButtonNode.IsVisible = true;
        scroller.ScrollBarNode.ForegroundButtonNode.IsVisible = true;
        scroller.AttachNode(this);
        var page = new ConfigPage(scroller, scroller.ContentNode, minimumContentHeight);
        pages.Add(page);
        var tab = new TabBarRadioButtonNode
        {
            String = label,
            OnClick = () => SwitchPage(index),
        };
        tab.AttachNode(tabBar!);
        tabs.Add(tab);
        return page;
    }

    private void SwitchPage(int selected)
    {
        if (selected != 0) CancelAssignmentsReset();
        for (var index = 0; index < pages.Count; index++)
        {
            var page = pages[index];
            var tab = tabs[index];
            tab.IsChecked = tab.IsSelected = index == selected;
            if (index != selected)
            {
                page.Editor?.CloseDropdown();
                if (ReferenceEquals(page, profilesPage))
                {
                    profileDropdown?.Collapse(playSoundEffect: false);
                    CancelProfileDelete();
                }
            }
            page.Scroller.IsVisible = index == selected;
            page.Currencies?.SetVisible(index == selected);
        }
    }

    private void ApplyResponsiveLayout()
    {
        if (WindowNode is null) return;
        lastLayoutSize = WindowNode.Size;

        if (tabBar is not null)
        {
            tabBar.Position = ContentStartPosition + new Vector2(6, 6);
            tabBar.Size = new Vector2(Math.Max(1, ContentSize.X - 12), 28);
            const float categoriesExtraWidth = 48;
            var standardWidth = (tabBar.Width - categoriesExtraWidth) / tabs.Count;
            var x = -5f;
            foreach (var tab in tabs)
            {
                var width = standardWidth + (tab.String == CategoriesTabLabel ? categoriesExtraWidth : 0);
                tab.Position = new Vector2(x, 0);
                tab.Size = new Vector2(width + 5, tabBar.Height);
                x += width;
            }
        }

        var pageSize = new Vector2(Math.Max(1, ContentSize.X - 20), Math.Max(1, ContentSize.Y - 56));
        foreach (var page in pages)
        {
            if (page.Currencies is { } currencies)
            {
                currencies.ApplyLayout(ContentStartPosition + new Vector2(10, 46), pageSize);
                continue;
            }
            page.Scroller.Position = ContentStartPosition + new Vector2(10, 46);
            page.Scroller.Size = pageSize;
            if (page.Editor is { } editor)
                editor.ApplyLayout();
            else if (page.About is { } about)
                about.ApplyLayout();
            else
                page.Scroller.ContentHeight = page.MinimumContentHeight;
        }

        if (profileStatus is not null && profilesPage is not null)
            profileStatus.Width = Math.Max(1, profilesPage.Content.Width - 8);
        if (resizeHandle is not null)
            resizeHandle.Position = new Vector2(WindowNode.Width - 22, WindowNode.Height - 30);
    }

    private void ResizeWindowBy(Vector2 delta)
    {
        if (WindowNode is null) return;
        var width = Math.Clamp(WindowNode.Width + delta.X, 740, 1400);
        var height = Math.Clamp(WindowNode.Height + delta.Y, 480, 1000);
        SetWindowSize(width, height);
        ApplyResponsiveLayout();
    }

    private void CompleteWindowResize()
    {
        if (WindowNode is null) return;
        var width = Math.Clamp(WindowNode.Width, 740, 1400);
        var height = Math.Clamp(WindowNode.Height, 480, 1000);
        SetWindowSize(width, height);
        plugin.Configuration.NativeConfigWindowWidth = width;
        plugin.Configuration.NativeConfigWindowHeight = height;
        plugin.Save();
        ApplyResponsiveLayout();
    }

    private void BuildGeneralPage(SimpleComponentNode page)
    {
        AddHeading(page, "General", 0);
        AddDescription(page, "Choose the view and item layout for each inventory window.", 30);
        AddWindowLayoutControls(page, InventorySource.Bags, "Inventory", 78);
        AddWindowLayoutControls(page, InventorySource.Retainer, "Retainer", 116);
        AddWindowLayoutControls(page, InventorySource.Saddlebag, "Saddlebag", 154);

        adaptiveCategories = AddCheckbox(page, "Largest category as anchor", 202, value =>
        {
            Settings.AdaptiveCategories = value;
            plugin.Save();
        });
        mergeStacks = AddCheckbox(page, "Merge identical stacks", 234, value =>
        {
            Settings.MergeStacks = value;
            plugin.Save();
        });
        showRecent = AddCheckbox(page, "Show Recent Items category", 266, value =>
        {
            Settings.ShowRecentItems = value;
            plugin.Save();
        });

        AddHeading(page, "Category actions", 344);
        expandCategoriesButton = AddButton(page, new Vector2(4, 380), new Vector2(218, 30),
            "Expand all categories", () =>
            {
                Settings.CollapsedCategories.Clear();
                plugin.Save();
            });
        resetAssignmentsButton = AddButton(page, new Vector2(234, 380), new Vector2(240, 30),
            "Reset manual assignments", ResetManualAssignments);
        cancelAssignmentsResetButton = AddButton(page, new Vector2(486, 380), new Vector2(108, 30),
            "Cancel", CancelAssignmentsReset);
        resetStatus = new TextNode
        {
            Position = new Vector2(4, 418),
            Size = new Vector2(610, 38),
            TextFlags = TextFlags.MultiLine | TextFlags.WordWrap,
        };
        resetStatus.AttachNode(page);
        RefreshResetControls();

        AddHeading(page, "FFXIV inventory windows", 470);
        autoOpen = AddCheckbox(page, "Open SphereBag with default inventory", 504, value =>
        {
            Settings.AutoOpen = value;
            plugin.Save();
        });
        hideDefaultInventory = AddCheckbox(page, "Hide default inventory", 532, value =>
        {
            Settings.HideDefaultInventory = value;
            plugin.Save();
        });
        hideDefaultInventory.X = 24;

        autoOpenSaddlebag = AddCheckbox(page, "Open SphereBag Saddlebags with default Saddlebags", 566, value =>
        {
            Settings.AutoOpenSaddlebag = value;
            plugin.Save();
        });
        hideDefaultSaddlebag = AddCheckbox(page, "Hide default Saddlebags", 594, value =>
        {
            Settings.HideDefaultSaddlebag = value;
            plugin.Save();
        });
        hideDefaultSaddlebag.X = 24;

        autoOpenRetainer = AddCheckbox(page, "Open SphereBag Retainer with default Retainer inventory", 628, value =>
        {
            Settings.AutoOpenRetainer = value;
            plugin.Save();
        });
        hideDefaultRetainer = AddCheckbox(page, "Hide default Retainer inventory", 656, value =>
        {
            Settings.HideDefaultRetainer = value;
            plugin.Save();
        });
        hideDefaultRetainer.X = 24;
        AddDescription(page, "Each hide option applies only while its matching Open SphereBag option is enabled.", 690);

    }

    private void AddWindowLayoutControls(SimpleComponentNode page, InventorySource source, string label, float y)
    {
        var window = AddButton(page, new Vector2(4, y), new Vector2(250, 30), string.Empty, () =>
        {
            var view = Settings.GetNativeWindowView(source);
            Settings.SetNativeWindowView(source, view with { MinimalistMode = !view.MinimalistMode });
            plugin.Save();
        });
        var layout = AddButton(page, new Vector2(266, y), new Vector2(250, 30), string.Empty, () =>
        {
            var view = Settings.GetNativeWindowView(source);
            var next = view.ViewMode switch
            {
                ViewMode.GridFreeSlots => ViewMode.Grid,
                ViewMode.Grid => ViewMode.List,
                ViewMode.List => ViewMode.ListMini,
                _ => ViewMode.GridFreeSlots,
            };
            Settings.SetNativeWindowView(source, view with { ViewMode = next });
            plugin.Save();
        });
        windowLayoutControls.Add((source, label, window, layout));
    }

    private static void RefreshHideOption(CheckboxNode? checkbox, bool autoOpen, bool hide)
    {
        if (checkbox is null) return;
        checkbox.IsChecked = hide;
        checkbox.IsEnabled = autoOpen;
    }

    private void ResetManualAssignments()
    {
        var settings = Settings;
        if (settings.CategoryOverrides.Count == 0) return;
        if (!ReferenceEquals(pendingAssignmentsReset, settings))
        {
            pendingAssignmentsReset = settings;
            RefreshResetControls();
            return;
        }

        pendingAssignmentsReset = null;
        settings.CategoryOverrides.Clear();
        plugin.Save();
        if (resetStatus is not null) resetStatus.String = "Manual assignments cleared.";
    }

    private void CancelAssignmentsReset()
    {
        if (pendingAssignmentsReset is null) return;
        pendingAssignmentsReset = null;
        RefreshResetControls();
    }

    private void RefreshResetControls()
    {
        var count = Settings.CategoryOverrides.Count;
        if (!ReferenceEquals(pendingAssignmentsReset, Settings) || count == 0)
            pendingAssignmentsReset = null;
        var confirming = pendingAssignmentsReset is not null;
        if (expandCategoriesButton is not null)
            expandCategoriesButton.IsEnabled = Settings.CollapsedCategories.Count > 0;
        if (resetAssignmentsButton is not null)
        {
            resetAssignmentsButton.IsEnabled = count > 0;
            resetAssignmentsButton.String = confirming ? "Confirm reset" : "Reset manual assignments";
        }
        if (cancelAssignmentsResetButton is not null) cancelAssignmentsResetButton.IsVisible = confirming;
        if (resetStatus is not null)
            resetStatus.String = confirming
                ? $"Clear {count} manual item assignment(s) from the active profile?"
                : "These actions apply to the main inventory settings of the active profile.";
    }

    private static void BuildSearchHelpPage(SimpleComponentNode page)
    {
        AddHeading(page, "Search Help", 0);
        AddDescription(page,
            "Search is case-insensitive. All terms must match. Item names and game categories follow your game language.", 34);

        (string Query, string Meaning)[] examples =
        [
            ("Mythril", "Name or game category contains Mythril"),
            ("name:\"Holy Rainbow\"", "Item name contains the quoted phrase"),
            ("hq / nq", "High quality or normal quality"),
            ("favorite", "Marked as a favorite"),
            ("new", "Recently added items"),
            ("collectable", "Collectable items"),
            ("-collectable", "Exclude collectable items"),
            ("source:bags", "Normal bags"),
            ("source:armory", "Armoury Chest"),
            ("source:equipped", "Equipped gear"),
            ("source:saddlebag", "Chocobo Saddlebag"),
            ("source:premium", "Premium Saddlebag"),
            ("source:retainer", "Retainer inventory"),
            ("source:bags|retainer", "Either bags or Retainer inventory"),
            ("id:10", "Specific item ID"),
            ("ilvl:>=600", "Item level at least 600"),
            ("category:Materia", "Game or built-in category contains Materia"),
            ("hq -favorite", "High quality items that are not favorites"),
        ];

        var y = 86f;
        foreach (var (query, meaning) in examples)
        {
            AddLabel(page, query, y).Width = 198;
            var description = AddLabel(page, meaning, y);
            description.X = 218;
            description.Width = page.Width - 226;
            y += 25;
        }

        AddDescription(page,
            "Custom category rules use the same syntax. Manual assignments take priority, then the first matching custom category wins.", y + 8);
    }

    private void BuildProfilesPage(SimpleComponentNode page)
    {
        AddHeading(page, "Profiles", 0);
        AddDescription(page,
            "Profiles keep independent layouts, categories, rules, favorites, Recent Items, and Retainer settings.", 34);

        profileDropdown = new TextDropDownNode
        {
            Position = new Vector2(4, 82),
            Size = new Vector2(300, 28),
            MaxListOptions = 10,
            OnOptionSelected = name =>
            {
                if (!plugin.Configuration.Profiles.ContainsKey(name) ||
                    name == plugin.Configuration.ActiveProfile)
                    return;
                CancelProfileDelete();
                plugin.Configuration.SwitchProfile(name);
                plugin.Save();
            },
        };
        profileDropdown.AttachNode(page);

        profileNameInput = new TextInputNode
        {
            Position = new Vector2(4, 132),
            Size = new Vector2(300, 30),
            MaxCharacters = 80,
            ShowLimitText = false,
            PlaceholderString = "Profile name",
        };
        profileNameInput.AttachNode(page);

        AddButton(page, new Vector2(316, 132), new Vector2(110, 30), "Duplicate", DuplicateProfile);
        AddButton(page, new Vector2(438, 132), new Vector2(110, 30), "Rename", RenameProfile);
        deleteProfileButton = AddButton(page, new Vector2(560, 132), new Vector2(116, 30), "Delete", DeleteProfile);

        profileStatus = new TextNode
        {
            Position = new Vector2(4, 178),
            Size = new Vector2(page.Width - 8, 44),
            TextFlags = TextFlags.MultiLine | TextFlags.WordWrap,
        };
        profileStatus.AttachNode(page);

        cancelProfileDeleteButton = AddButton(page, new Vector2(4, 236), new Vector2(120, 30), "Cancel delete",
            CancelProfileDelete);
        cancelProfileDeleteButton.IsVisible = false;
    }

    private static TextNode AddLabel(SimpleComponentNode page, string text, float y)
    {
        var label = new TextNode
        {
            Position = new Vector2(4, y),
            Size = new Vector2(page.Width - 8, 20),
            String = text,
        };
        label.AttachNode(page);
        return label;
    }

    private void RefreshProfileControls()
    {
        if (profileDropdown is null || profileNameInput is null) return;
        var names = plugin.Configuration.Profiles.Keys
            .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase).ToList();
        if (!profileDropdown.Options.SequenceEqual(names, StringComparer.Ordinal))
            profileDropdown.Options = names;
        profileDropdown.SelectedOption = plugin.Configuration.ActiveProfile;
        if (!profileNameInput.IsFocused)
            profileNameInput.String = $"{plugin.Configuration.ActiveProfile} Copy";
        if (pendingProfileDelete is not null && pendingProfileDelete != plugin.Configuration.ActiveProfile)
        {
            pendingProfileDelete = null;
            SetProfileStatus("Profile deletion cancelled.");
        }
        RefreshProfileDeleteControls();
    }

    private void RefreshProfileDeleteControls()
    {
        var confirming = pendingProfileDelete is not null;
        if (deleteProfileButton is not null)
        {
            deleteProfileButton.String = confirming ? "Confirm delete" : "Delete";
            deleteProfileButton.IsEnabled = plugin.Configuration.ActiveProfile != "Default";
        }
        if (cancelProfileDeleteButton is not null)
            cancelProfileDeleteButton.IsVisible = confirming;
    }

    private void CancelProfileDelete()
    {
        if (pendingProfileDelete is null) return;
        pendingProfileDelete = null;
        RefreshProfileDeleteControls();
        SetProfileStatus("Profile deletion cancelled.");
    }

    private string RequestedProfileName() => profileNameInput?.String.ToString().Trim() ?? string.Empty;

    private bool ValidateProfileName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            SetProfileStatus("Enter a profile name first.");
            return false;
        }
        if (plugin.Configuration.Profiles.ContainsKey(name))
        {
            SetProfileStatus($"A profile named '{name}' already exists.");
            return false;
        }
        return true;
    }

    private void DuplicateProfile()
    {
        var name = RequestedProfileName();
        if (!ValidateProfileName(name)) return;
        plugin.Configuration.AddProfile(name, true);
        plugin.Configuration.SwitchProfile(name);
        pendingProfileDelete = null;
        SetProfileStatus($"Created and activated '{name}'.");
        plugin.Save();
    }

    private void RenameProfile()
    {
        var active = plugin.Configuration.ActiveProfile;
        if (active == "Default")
        {
            SetProfileStatus("The Default profile cannot be renamed.");
            return;
        }
        var name = RequestedProfileName();
        if (!ValidateProfileName(name)) return;
        plugin.Configuration.RenameProfile(active, name);
        pendingProfileDelete = null;
        SetProfileStatus($"Renamed '{active}' to '{name}'.");
        plugin.Save();
    }

    private void DeleteProfile()
    {
        var active = plugin.Configuration.ActiveProfile;
        if (active == "Default")
        {
            SetProfileStatus("The Default profile cannot be deleted.");
            return;
        }
        if (pendingProfileDelete != active)
        {
            pendingProfileDelete = active;
            SetProfileStatus($"Remove profile '{active}'?");
            RefreshProfileDeleteControls();
            return;
        }
        plugin.Configuration.SwitchProfile("Default");
        plugin.Configuration.RemoveProfile(active);
        pendingProfileDelete = null;
        SetProfileStatus($"Deleted '{active}' and activated Default.");
        plugin.Save();
    }

    private void SetProfileStatus(string message)
    {
        if (profileStatus is not null) profileStatus.String = message;
    }

    private static void AddHeading(SimpleComponentNode page, string text, float y)
    {
        new TextNode
        {
            Position = new Vector2(4, y),
            Size = new Vector2(page.Width - 8, 26),
            FontSize = 18,
            String = text,
        }.AttachNode(page);
    }

    private static void AddDescription(SimpleComponentNode page, string text, float y)
    {
        new TextNode
        {
            Position = new Vector2(4, y),
            Size = new Vector2(page.Width - 8, 44),
            TextFlags = TextFlags.MultiLine | TextFlags.WordWrap,
            String = text,
        }.AttachNode(page);
    }

    private static TextButtonNode AddButton(SimpleComponentNode page, Vector2 position, Vector2 size,
        string text, Action onClick)
    {
        var button = new TextButtonNode
        {
            Position = position,
            Size = size,
            String = text,
            OnClick = onClick,
        };
        button.AttachNode(page);
        return button;
    }

    private static CheckboxNode AddCheckbox(SimpleComponentNode page, string text, float y, Action<bool> onClick)
    {
        var checkbox = new CheckboxNode
        {
            Position = new Vector2(4, y),
            Height = 24,
            String = text,
            OnClick = onClick,
        };
        checkbox.AttachNode(page);
        return checkbox;
    }

    private static string LayoutLabel(ViewMode mode) => mode switch
    {
        ViewMode.GridFreeSlots => "Grid",
        ViewMode.Grid => "Icon grid",
        ViewMode.List => "List",
        _ => "Icon list",
    };
}
