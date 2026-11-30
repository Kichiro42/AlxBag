using System.Numerics;
using SphereBag.Core;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Nodes;
using KamiToolKit.Premade.Node.Simple;

namespace SphereBag.Windows;

internal sealed unsafe partial class NativeConfigWindow
{
    private sealed class CategoryEditor
    {
        private TextDropDownNode? categoryDropdown;
        private CheckboxNode? categoryEnabled;
        private TextInputNode? categoryNameInput;
        private TextNode? customRulesLabel;
        private ScrollingListNode? categoryRuleList;
        private readonly List<TextInputNode> categoryRuleInputs = [];
        private float categoryRuleListWidth;
        private TextButtonNode? addRuleButton;
        private TextButtonNode? deleteCategoryButton;
        private TextNode? categoryStatus;
        private readonly Dictionary<string, string> categoryOptionIds = [];
        private string? selectedCategoryId;
        private bool refreshingCategoryEditor;
        private bool confirmCategoryDelete;
        private bool categoryRefreshPending;

        private const float RetainerEditorTop = 116;
        private readonly Plugin plugin;
        private readonly ConfigPage configPage;
        private readonly bool isRetainer;
        private readonly SimpleComponentNode categoryPage;
        private readonly CheckboxNode? separateRetainerCategories;
        private BagPreferences? displayedSettings;

        private BagPreferences MainSettings => plugin.Configuration.Settings;
        private BagPreferences Settings => isRetainer ? MainSettings.RetainerCategories! : MainSettings;
        private bool CanEdit => !isRetainer || MainSettings.SeparateRetainerCategories;

        public CategoryEditor(Plugin plugin, ConfigPage configPage, bool isRetainer)
        {
            this.plugin = plugin;
            this.configPage = configPage;
            this.isRetainer = isRetainer;
            categoryPage = configPage.Content;
            if (isRetainer)
            {
                AddHeading(configPage.Content, "Retainer Categories", 0);
                AddDescription(configPage.Content,
                    "Retainers use the main inventory categories unless separate categories are enabled.", 34);
                separateRetainerCategories = AddCheckbox(configPage.Content, "Use separate Retainer categories", 82, value =>
                {
                    if (MainSettings.SeparateRetainerCategories == value) return;
                    MainSettings.SeparateRetainerCategories = value;
                    plugin.Save();
                });
                categoryPage = new SimpleComponentNode
                {
                    Position = new Vector2(0, RetainerEditorTop),
                    Size = new Vector2(configPage.Content.Width, 292),
                };
                categoryPage.AttachNode(configPage.Content);
            }
            BuildCategoriesPage(categoryPage);
            RefreshFromSettings();
        }

        public void RefreshFromSettings()
        {
            if (separateRetainerCategories is not null)
            {
                separateRetainerCategories.IsChecked = MainSettings.SeparateRetainerCategories;
                if (!CanEdit) CloseDropdown();
                categoryPage.IsVisible = CanEdit;
            }
            if (!CanEdit)
            {
                ApplyLayout();
                return;
            }

            var settingsChanged = !ReferenceEquals(displayedSettings, Settings);
            if (settingsChanged || !categoryRefreshPending && categoryNameInput is not { IsFocused: true } &&
                categoryRuleInputs.All(input => !input.IsFocused))
                RefreshCategoryEditor();
        }

        public void Update()
        {
            if (!categoryRefreshPending) return;
            categoryRefreshPending = false;
            RefreshCategoryEditor();
        }

        public void CloseDropdown() => categoryDropdown?.Collapse(playSoundEffect: false);

        public void ApplyLayout()
        {
            var height = CanEdit ? GetCategoryContentHeight() : 0;
            if (isRetainer)
                categoryPage.Size = new Vector2(configPage.Content.Width, Math.Max(1, height));
            if (CanEdit)
                ApplyCategoryPageLayout(categoryPage.Width);
            configPage.Scroller.ContentHeight = (isRetainer ? RetainerEditorTop : 0) + height;
        }

        private void BuildCategoriesPage(SimpleComponentNode page)
        {
            AddHeading(page, "Categories & Rules", 0);
            AddDescription(page,
                "Rename or disable automatic categories. Custom categories use one or more search rules; the first matching custom category wins.", 34);

            categoryDropdown = new TextDropDownNode
            {
                Position = new Vector2(4, 82),
                Size = new Vector2(360, 28),
                MaxListOptions = 14,
                OnOptionSelected = option =>
                {
                    if (!categoryOptionIds.TryGetValue(option, out var id)) return;
                    selectedCategoryId = id;
                    confirmCategoryDelete = false;
                    RefreshCategoryEditor();
                },
            };
            // The popup's backdrop toggles the dropdown on wheel events that miss a row.
            // The option list keeps its own wheel handler, and the backdrop still handles clicks.
            categoryDropdown.DropDownFocusCollisionNode.RemoveEvent(AtkEventType.MouseWheel);
            categoryDropdown.AttachNode(page);

            AddButton(page, new Vector2(376, 82), new Vector2(160, 28), "+ Custom category", AddCustomCategory);
            deleteCategoryButton = AddButton(page, new Vector2(548, 82), new Vector2(152, 28), "Delete custom", DeleteCustomCategory);

            categoryEnabled = AddCheckbox(page, "Enabled", 132, value =>
            {
                if (!CanEdit || refreshingCategoryEditor || selectedCategoryId is null) return;
                var custom = FindCustomCategory(selectedCategoryId);
                if (custom is not null) custom.Enabled = value;
                else if (value) Settings.DisabledCategories.Remove(selectedCategoryId);
                else Settings.DisabledCategories.Add(selectedCategoryId);
                plugin.Save();
            });

            AddLabel(page, "Category name", 168);
            categoryNameInput = new TextInputNode
            {
                Position = new Vector2(4, 190),
                Size = new Vector2(360, 30),
                MaxCharacters = 80,
                ShowLimitText = false,
                PlaceholderString = "Category name",
                OnInputReceived = text =>
                {
                    if (!CanEdit || refreshingCategoryEditor || selectedCategoryId is null) return;
                    var value = text.ToString();
                    var custom = FindCustomCategory(selectedCategoryId);
                    if (custom is not null) custom.Name = value;
                    else Settings.CategoryNames[selectedCategoryId] = value;
                    plugin.Save();
                },
            };
            categoryNameInput.AttachNode(page);

            customRulesLabel = AddLabel(page, "Custom rules", 238);
            categoryRuleList = new ScrollingListNode
            {
                Position = new Vector2(4, 260),
                Size = new Vector2(page.Width - 8, 96),
                AutoHideScrollBar = true,
                ScrollSpeed = 38,
                ItemSpacing = 6,
            };
            categoryRuleList.AttachNode(page);

            addRuleButton = AddButton(page, new Vector2(4, 368), new Vector2(140, 28), "+ Add rule", AddRule);

            categoryStatus = new TextNode
            {
                Position = new Vector2(156, 368),
                Size = new Vector2(page.Width - 160, 44),
                TextFlags = TextFlags.MultiLine | TextFlags.WordWrap,
            };
            categoryStatus.AttachNode(page);

        }

        private void RefreshCategoryEditor()
        {
            if (!CanEdit || categoryDropdown is null || categoryNameInput is null || categoryEnabled is null) return;
            if (!ReferenceEquals(displayedSettings, Settings))
            {
                displayedSettings = Settings;
                CloseDropdown();
                selectedCategoryId = null;
                confirmCategoryDelete = false;
                categoryRefreshPending = false;
            }
            refreshingCategoryEditor = true;
            try
            {
                categoryOptionIds.Clear();
                var options = new List<string>();
                foreach (var category in BuiltInCategories.All.Where(value => value.Id != BuiltInCategories.Other.Id))
                    AddCategoryOption(options, BuiltInCategories.WithName(category, Settings).Name, category.Id);
                foreach (var category in Settings.CustomCategories)
                    AddCategoryOption(options, category.Name, category.Id, isCustom: true);

                if (selectedCategoryId is null ||
                    !BuiltInCategories.All.Any(value => value.Id == selectedCategoryId) &&
                    Settings.CustomCategories.All(value => value.Id != selectedCategoryId))
                    selectedCategoryId = BuiltInCategories.All.First(value => value.Id != BuiltInCategories.Other.Id).Id;

                if (!categoryDropdown.Options.SequenceEqual(options, StringComparer.Ordinal))
                    categoryDropdown.Options = options;
                var selectedOption = categoryOptionIds.FirstOrDefault(pair => pair.Value == selectedCategoryId).Key;
                if (selectedOption is not null) categoryDropdown.SelectedOption = selectedOption;

                var custom = FindCustomCategory(selectedCategoryId);
                var builtIn = BuiltInCategories.All.FirstOrDefault(value => value.Id == selectedCategoryId);
                categoryEnabled.IsChecked = custom?.Enabled ?? !Settings.DisabledCategories.Contains(selectedCategoryId);
                categoryNameInput.String = custom?.Name ??
                    (builtIn is null ? string.Empty : BuiltInCategories.WithName(builtIn, Settings).Name);

                var customVisible = custom is not null;
                if (custom is not null)
                {
                    EnsureCustomRules(custom);
                    RebuildCategoryRuleList(custom);
                    SetCategoryStatus($"{custom.Rules.Count} custom rule{(custom.Rules.Count == 1 ? string.Empty : "s")}");
                }
                else
                {
                    ClearCategoryRuleList();
                    SetCategoryStatus("Built-in category with fixed rules. Disabled matches fall back to Other.");
                }

                if (customRulesLabel is not null) customRulesLabel.IsVisible = customVisible;
                if (categoryRuleList is not null) categoryRuleList.IsVisible = customVisible;
                if (addRuleButton is not null) addRuleButton.IsVisible = customVisible;
                if (deleteCategoryButton is not null)
                {
                    deleteCategoryButton.IsVisible = customVisible;
                    deleteCategoryButton.String = confirmCategoryDelete ? "Confirm delete" : "Delete custom";
                }
                ApplyLayout();
            }
            finally
            {
                refreshingCategoryEditor = false;
            }
        }

        private void AddCategoryOption(List<string> options, string name, string id, bool isCustom = false)
        {
            var label = string.IsNullOrWhiteSpace(name) ? "Unnamed category" : name;
            if (isCustom) label = $"[Custom] {label}";
            var unique = label;
            var suffix = 2;
            while (categoryOptionIds.ContainsKey(unique)) unique = $"{label} ({suffix++})";
            categoryOptionIds[unique] = id;
            options.Add(unique);
        }

        private CategoryRule? FindCustomCategory(string? id) =>
            id is null ? null : Settings.CustomCategories.FirstOrDefault(value => value.Id == id);

        private static void EnsureCustomRules(CategoryRule category)
        {
            category.Rules ??= [];
            if (category.Rules.Count == 0) category.Rules.Add(category.Query ?? string.Empty);
        }

        private void AddCustomCategory()
        {
            if (!CanEdit) return;
            var category = new CategoryRule();
            category.Rules.Add(string.Empty);
            Settings.CustomCategories.Add(category);
            selectedCategoryId = category.Id;
            confirmCategoryDelete = false;
            plugin.Save();
            RefreshCategoryEditor();
        }

        private void DeleteCustomCategory()
        {
            if (!CanEdit) return;
            var category = FindCustomCategory(selectedCategoryId);
            if (category is null) return;
            if (!confirmCategoryDelete)
            {
                confirmCategoryDelete = true;
                RefreshCategoryEditor();
                SetCategoryStatus($"Click Delete custom again to remove '{category.Name}'.");
                return;
            }
            Settings.CustomCategories.Remove(category);
            foreach (var itemId in Settings.CategoryOverrides.Where(pair => pair.Value == category.Id)
                         .Select(pair => pair.Key).ToArray())
                Settings.CategoryOverrides.Remove(itemId);
            Settings.CollapsedCategories.Remove(category.Id);
            selectedCategoryId = null;
            confirmCategoryDelete = false;
            plugin.Save();
            RefreshCategoryEditor();
        }

        private void AddRule()
        {
            if (!CanEdit) return;
            var category = FindCustomCategory(selectedCategoryId);
            if (category is null) return;
            EnsureCustomRules(category);
            category.Rules.Add(string.Empty);
            category.Query = category.Rules[0];
            plugin.Save();
            RefreshCategoryEditor();
            configPage.Scroller.ScrollPosition = Math.Max(0,
                (int)configPage.Scroller.ContentHeight - (int)configPage.Scroller.Height);
        }

        private void RemoveRule(int index)
        {
            if (!CanEdit) return;
            var category = FindCustomCategory(selectedCategoryId);
            if (category is null) return;
            EnsureCustomRules(category);
            if (category.Rules.Count <= 1)
            {
                SetCategoryStatus("A custom category must keep at least one rule field; it may be empty for manual assignments only.");
                return;
            }
            if (index < 0 || index >= category.Rules.Count) return;
            category.Rules.RemoveAt(index);
            category.Query = category.Rules[0];
            // Rebuild on the next update; disposing the clicked row from inside
            // its own native click callback can invalidate FFXIV's event target.
            categoryRefreshPending = true;
            plugin.Save();
        }

        private void RebuildCategoryRuleList(CategoryRule category)
        {
            if (categoryRuleList is null) return;
            ClearCategoryRuleList();
            var rowWidth = Math.Max(320, categoryRuleList.ContentWidth);
            for (var index = 0; index < category.Rules.Count; index++)
            {
                var ruleIndex = index;
                var row = new SimpleComponentNode { Size = new Vector2(rowWidth, 32) };
                new TextNode
                {
                    Position = new Vector2(0, 6),
                    Size = new Vector2(64, 22),
                    String = $"Rule {index + 1}",
                }.AttachNode(row);
                var input = new TextInputNode
                {
                    Position = new Vector2(68, 0),
                    Size = new Vector2(Math.Max(140, rowWidth - 168), 30),
                    MaxCharacters = 512,
                    ShowLimitText = false,
                    PlaceholderString = "e.g. name:\"AAC Illustrated\"",
                    String = category.Rules[index],
                    OnInputReceived = text => UpdateRule(category.Id, ruleIndex, text.ToString()),
                };
                input.AttachNode(row);
                categoryRuleInputs.Add(input);
                AddButton(row, new Vector2(rowWidth - 92, 1), new Vector2(88, 28), "Remove",
                    () => RemoveRule(ruleIndex));
                categoryRuleList.AddNode(row);
            }
            categoryRuleList.RecalculateLayout();
        }

        private void ClearCategoryRuleList()
        {
            categoryRuleInputs.Clear();
            categoryRuleList?.Clear();
        }

        private void UpdateRule(string categoryId, int index, string value)
        {
            if (!CanEdit || refreshingCategoryEditor || selectedCategoryId != categoryId) return;
            var category = FindCustomCategory(categoryId);
            if (category is null || index < 0 || index >= category.Rules.Count) return;
            category.Rules[index] = value;
            category.Query = category.Rules[0];
            plugin.Save();
        }

        private void ApplyCategoryPageLayout(float pageWidth)
        {
            var width = Math.Max(320, pageWidth - 8);
            var category = FindCustomCategory(selectedCategoryId);
            var listHeight = category is null ? 38 : Math.Max(38, category.Rules.Count * 38);
            if (categoryRuleList is not null)
            {
                categoryRuleList.Size = new Vector2(width, listHeight);
                categoryRuleList.RecalculateLayout();
                if (Math.Abs(categoryRuleListWidth - categoryRuleList.ContentWidth) > 0.5f)
                {
                    categoryRuleListWidth = categoryRuleList.ContentWidth;
                    var selectedCategory = FindCustomCategory(selectedCategoryId);
                    if (selectedCategory is not null && categoryRuleInputs.All(input => !input.IsFocused))
                        RebuildCategoryRuleList(selectedCategory);
                }
            }
            var controlsY = 272 + listHeight;
            if (addRuleButton is not null) addRuleButton.Position = new Vector2(4, controlsY);
            if (categoryStatus is not null)
            {
                categoryStatus.Position = category is null ? new Vector2(4, 238) : new Vector2(156, controlsY + 2);
                categoryStatus.Size = new Vector2(Math.Max(1, pageWidth - categoryStatus.X - 4), 44);
            }

        }

        private float GetCategoryContentHeight()
        {
            var category = FindCustomCategory(selectedCategoryId);
            if (category is null) return 292;
            var ruleHeight = Math.Max(38, category.Rules.Count * 38);
            return 272 + ruleHeight + 58;
        }

        private void SetCategoryStatus(string message)
        {
            if (categoryStatus is not null) categoryStatus.String = message;
        }
    }
}
