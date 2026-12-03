using System.Numerics;
using SphereBag.Core;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Nodes;
using KamiToolKit.Premade.Node.Simple;
using Lumina.Excel.Sheets;

namespace SphereBag.Windows;

internal sealed unsafe partial class NativeConfigWindow
{
    private sealed class CategoryEditor
    {
        private TextDropDownNode? categoryDropdown;
        private CheckboxNode? categoryEnabled;
        private TextNode? categoryNameLabel;
        private TextInputNode? categoryNameInput;
        private TextNode? customRulesLabel;
        private ScrollingListNode? categoryRuleList;
        private readonly List<TextInputNode> categoryRuleInputs = [];
        private float categoryRuleListWidth;
        private TextButtonNode? addRuleButton;
        private TextButtonNode? deleteCategoryButton;
        private SimpleComponentNode? categoryDetails;
        private SimpleComponentNode? manualAssignments;
        private TextNode? emptyAssignmentsLabel;
        private readonly List<AssignmentRow> assignmentRows = [];
        private uint[] displayedAssignmentIds = [];
        private readonly List<CategoryOrderRow> categoryOrderRows = [];
        private TextNode? categoryStatus;
        private readonly Dictionary<string, string> categoryOptionIds = [];
        private string? selectedCategoryId;
        private bool refreshingCategoryEditor;
        private bool confirmCategoryDelete;
        private bool categoryRefreshPending;

        private const float RetainerEditorTop = 116;
        private const float CategoryRowHeight = 34;
        private const float CategoryListTop = 78;
        private const float CategoryDropdownTop = 34;
        private const float AssignmentRowHeight = 34;
        private const float AssignmentRowsTop = 24;
        private const uint SectionLabelFontSize = 14;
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
            else if (!categoryRefreshPending && RefreshManualAssignments())
                ApplyLayout();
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
            var assignmentsTop = CanEdit ? GetAssignmentsTop() : 0;
            var assignmentHeight = AssignmentRowsTop + Math.Max(1, displayedAssignmentIds.Length) * AssignmentRowHeight;
            var detailHeight = CanEdit ? assignmentsTop + assignmentHeight + 8 : 0;
            var detailOffset = CanEdit
                ? CategoryListTop + (BuiltInCategories.All.Count + Settings.CustomCategories.Count) * CategoryRowHeight + 16
                : 0;
            var height = detailOffset + detailHeight;
            if (isRetainer)
                categoryPage.Size = new Vector2(configPage.Content.Width, Math.Max(1, height));
            if (CanEdit)
            {
                if (categoryDetails is not null)
                {
                    categoryDetails.Y = detailOffset;
                    categoryDetails.Size = new Vector2(categoryPage.Width, detailHeight);
                }
                if (manualAssignments is not null)
                {
                    manualAssignments.Y = assignmentsTop;
                    manualAssignments.Size = new Vector2(categoryPage.Width, assignmentHeight);
                    foreach (var row in assignmentRows)
                        row.ApplyWidth(categoryPage.Width - 8);
                }
                RefreshCategoryOrder();
                ApplyCategoryPageLayout(categoryPage.Width);
            }
            configPage.Scroller.ContentHeight = (isRetainer ? RetainerEditorTop : 0) + height;
        }

        private void BuildCategoriesPage(SimpleComponentNode page)
        {
            AddHeading(page, "Category Rule Priority", 0);
            AddDescription(page,
                "The first matching rule wins. Use Up or Down to change rule priority. Inventory display order is independent.", 28);

            categoryDetails = new SimpleComponentNode
            {
                Size = new Vector2(page.Width, 292),
                DisableCollisionNode = true,
            };
            categoryDetails.AttachNode(page);
            page = categoryDetails;
            AddHeading(page, "Category Rules & Assignments", 0);

            categoryDropdown = new TextDropDownNode
            {
                Position = new Vector2(4, CategoryDropdownTop),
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

            AddButton(page, new Vector2(376, CategoryDropdownTop), new Vector2(160, 28), "+ Custom category", AddCustomCategory);
            deleteCategoryButton = AddButton(page, new Vector2(548, CategoryDropdownTop), new Vector2(152, 28), "Delete custom", DeleteCustomCategory);

            categoryEnabled = AddCheckbox(page, "Enabled", 84, value =>
            {
                if (!CanEdit || refreshingCategoryEditor || selectedCategoryId is null) return;
                var custom = FindCustomCategory(selectedCategoryId);
                if (custom is not null) custom.Enabled = value;
                else if (value) Settings.DisabledCategories.Remove(selectedCategoryId);
                else Settings.DisabledCategories.Add(selectedCategoryId);
                plugin.Save();
            });

            categoryNameLabel = AddLabel(page, "Category name", 120);
            categoryNameLabel.FontSize = SectionLabelFontSize;
            categoryNameInput = new TextInputNode
            {
                Position = new Vector2(4, 142),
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
                    RefreshCategoryOrder();
                },
            };
            categoryNameInput.AttachNode(page);

            customRulesLabel = AddLabel(page, "Custom rules", RulesTop);
            customRulesLabel.FontSize = SectionLabelFontSize;
            categoryRuleList = new ScrollingListNode
            {
                Position = new Vector2(4, RulesTop + 22),
                Size = new Vector2(page.Width - 8, 96),
                AutoHideScrollBar = true,
                ScrollSpeed = 38,
                ItemSpacing = 6,
            };
            categoryRuleList.AttachNode(page);

            addRuleButton = AddButton(page, new Vector2(4, 320), new Vector2(140, 28), "+ Add rule", AddRule);

            categoryStatus = new TextNode
            {
                Position = new Vector2(156, 320),
                Size = new Vector2(page.Width - 160, 44),
                TextFlags = TextFlags.MultiLine | TextFlags.WordWrap,
            };
            categoryStatus.AttachNode(page);

            manualAssignments = new SimpleComponentNode
            {
                Size = new Vector2(page.Width, 48),
                DisableCollisionNode = true,
            };
            manualAssignments.AttachNode(page);
            AddLabel(manualAssignments, "Manual item assignments:", 0).FontSize = SectionLabelFontSize;
            emptyAssignmentsLabel = AddLabel(manualAssignments, "No manually assigned items.", AssignmentRowsTop);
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
                foreach (var category in BuiltInCategories.All)
                    AddCategoryOption(options, BuiltInCategories.WithName(category, Settings).Name, category.Id);
                foreach (var category in Settings.CustomCategories)
                    AddCategoryOption(options, category.Name, category.Id, isCustom: true);

                if (selectedCategoryId is null ||
                    !BuiltInCategories.All.Any(value => value.Id == selectedCategoryId) &&
                    Settings.CustomCategories.All(value => value.Id != selectedCategoryId))
                    selectedCategoryId = BuiltInCategories.Favorites.Id;

                if (!categoryDropdown.Options.SequenceEqual(options, StringComparer.Ordinal))
                {
                    categoryDropdown.Options = options;
                    var list = categoryDropdown.OptionListNode;
                    if (options.Count > list.Nodes.Count && list.Nodes.Count > 0)
                    {
                        // The toolkit includes one pixel of padding in the viewport height.
                        // Use whole row steps so the scrollbar can reach the final option.
                        var bar = list.ScrollBarNode;
                        var hiddenRows = options.Count - list.Nodes.Count;
                        bar.UpdateScrollParams((int)bar.Height, (int)(bar.Height + hiddenRows * list.Nodes[0].Height));
                    }
                }
                var selectedOption = categoryOptionIds.FirstOrDefault(pair => pair.Value == selectedCategoryId).Key;
                if (selectedOption is not null) categoryDropdown.SelectedOption = selectedOption;

                var custom = FindCustomCategory(selectedCategoryId);
                var builtIn = BuiltInCategories.All.FirstOrDefault(value => value.Id == selectedCategoryId);
                var canEditCategory = selectedCategoryId != BuiltInCategories.Other.Id;
                categoryEnabled.IsVisible = categoryNameInput.IsVisible = canEditCategory;
                if (categoryNameLabel is not null) categoryNameLabel.IsVisible = canEditCategory;
                categoryEnabled.IsChecked = custom?.Enabled ?? !Settings.DisabledCategories.Contains(selectedCategoryId);
                categoryNameInput.String = custom?.Name ??
                    (builtIn is null ? string.Empty : BuiltInCategories.WithName(builtIn, Settings).Name);

                if (custom is not null)
                    EnsureCustomRules(custom);
                var rules = GetEditableRules();
                RebuildCategoryRuleList(rules ?? []);
                var ruleCount = rules?.Count ?? 0;
                SetCategoryStatus(custom is not null
                    ? $"{ruleCount} custom rule{(ruleCount == 1 ? string.Empty : "s")}"
                    : "Added rules take priority over automatic categorization.");

                if (categoryRuleList is not null) categoryRuleList.IsVisible = ruleCount > 0;
                if (deleteCategoryButton is not null)
                {
                    deleteCategoryButton.IsVisible = custom is not null;
                    deleteCategoryButton.String = confirmCategoryDelete ? "Confirm delete" : "Delete custom";
                }
                RefreshManualAssignments();
                ApplyLayout();
            }
            finally
            {
                refreshingCategoryEditor = false;
            }
        }

        private bool RefreshManualAssignments()
        {
            if (manualAssignments is null) return false;
            var itemIds = Settings.CategoryOverrides
                .Where(pair => pair.Value == selectedCategoryId)
                .Select(pair => pair.Key)
                .Order()
                .ToArray();
            if (displayedAssignmentIds.SequenceEqual(itemIds)) return false;
            displayedAssignmentIds = itemIds;

            var sheet = Plugin.Data.GetExcelSheet<Item>();
            var assignments = itemIds.Select(id =>
                {
                    var name = sheet.TryGetRow(id, out var item) ? item.Name.ExtractText() : null;
                    return (Id: id, Name: string.IsNullOrWhiteSpace(name) ? $"Item #{id}" : name);
                })
                .OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToArray();
            for (var index = 0; index < assignments.Length; index++)
            {
                if (index == assignmentRows.Count)
                {
                    var row = new AssignmentRow(RemoveAssignment)
                    {
                        Position = new Vector2(4, AssignmentRowsTop + index * AssignmentRowHeight),
                    };
                    row.AttachNode(manualAssignments);
                    assignmentRows.Add(row);
                }
                var (id, name) = assignments[index];
                assignmentRows[index].Bind(id, name);
            }
            for (var index = assignments.Length; index < assignmentRows.Count; index++)
                assignmentRows[index].IsVisible = false;
            if (emptyAssignmentsLabel is not null) emptyAssignmentsLabel.IsVisible = assignments.Length == 0;
            return true;
        }

        private void RemoveAssignment(uint itemId)
        {
            if (!CanEdit || categoryRefreshPending ||
                !Settings.CategoryOverrides.TryGetValue(itemId, out var categoryId) ||
                categoryId != selectedCategoryId) return;

            Settings.CategoryOverrides.Remove(itemId);
            // Defer rebinding rows until the native click event has finished.
            categoryRefreshPending = true;
            plugin.Save();
        }

        private sealed class AssignmentRow : SimpleComponentNode
        {
            private readonly TextNode label;
            private readonly TextButtonNode removeButton;
            private uint itemId;

            public AssignmentRow(Action<uint> remove)
            {
                Size = new Vector2(320, AssignmentRowHeight);
                DisableCollisionNode = true;
                label = AddLabel(this, string.Empty, 7);
                label.TextFlags |= TextFlags.Ellipsis;
                removeButton = AddButton(this, new Vector2(0, 3), new Vector2(88, 28), "Remove",
                    () => remove(itemId));
                NativeInventoryScrollArea.ClipHitTargets(this);
                NativeInventoryScrollArea.ClipHitTargets(removeButton);
            }

            public void Bind(uint id, string name)
            {
                itemId = id;
                label.String = name;
                IsVisible = true;
            }

            public void ApplyWidth(float width)
            {
                Width = width;
                removeButton.X = width - removeButton.Width - 4;
                label.Width = removeButton.X - 12;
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

        private List<string>? GetEditableRules()
        {
            if (selectedCategoryId is null) return null;
            return FindCustomCategory(selectedCategoryId)?.Rules ??
                Settings.BuiltInCategoryRules.GetValueOrDefault(selectedCategoryId);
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
            Settings.CategoryPriorityOrder.Remove(category.Id);
            foreach (var itemId in Settings.CategoryOverrides.Where(pair => pair.Value == category.Id)
                         .Select(pair => pair.Key).ToArray())
                Settings.CategoryOverrides.Remove(itemId);
            Settings.CollapsedCategories.Remove(category.Id);
            selectedCategoryId = null;
            confirmCategoryDelete = false;
            plugin.Save();
            RefreshCategoryEditor();
        }

        private void MoveCategoryPriority(string id, int direction)
        {
            if (!CanEdit || categoryRefreshPending) return;
            var categories = Settings.GetCategoryPriorityOrder();
            var index = categories.IndexOf(id);
            var destination = index + direction;
            if (index < 0 || destination < 0 || destination >= categories.Count) return;

            (categories[index], categories[destination]) = (categories[destination], categories[index]);
            Settings.CategoryPriorityOrder = categories;
            confirmCategoryDelete = false;
            CloseDropdown();
            categoryRefreshPending = true;
            plugin.Save();
        }

        private void RefreshCategoryOrder()
        {
            var priorities = Settings.GetCategoryPriorityOrder();
            var width = categoryPage.Width - 8;
            for (var index = 0; index < priorities.Count; index++)
            {
                var id = priorities[index];
                var custom = FindCustomCategory(id);
                var builtIn = BuiltInCategories.All.FirstOrDefault(category => category.Id == id);
                var name = custom?.Name ?? (builtIn is null ? id : BuiltInCategories.WithName(builtIn, Settings).Name);
                if (string.IsNullOrWhiteSpace(name)) name = "Unnamed category";
                var enabled = custom?.Enabled ?? (id == BuiltInCategories.Other.Id || !Settings.DisabledCategories.Contains(id));
                if (index == categoryOrderRows.Count)
                {
                    var row = new CategoryOrderRow(MoveCategoryPriority);
                    row.AttachNode(categoryPage);
                    categoryOrderRows.Add(row);
                }
                categoryOrderRows[index].Bind(index, width, $"{index + 1}. {name}", id, enabled,
                    index > 0, index + 1 < priorities.Count);
            }

            for (var index = priorities.Count; index < categoryOrderRows.Count; index++)
                categoryOrderRows[index].IsVisible = false;
        }

        private sealed class CategoryOrderRow : SimpleComponentNode
        {
            private readonly TextNode label;
            private readonly TextButtonNode up;
            private readonly TextButtonNode down;
            private string? id;

            public CategoryOrderRow(Action<string, int> move)
            {
                Size = new Vector2(320, CategoryRowHeight);
                DisableCollisionNode = true;
                label = AddLabel(this, string.Empty, 7);
                up = AddButton(this, new Vector2(0, 3), new Vector2(100, 28), "Up",
                    () => { if (id is { } categoryId) move(categoryId, -1); });
                down = AddButton(this, new Vector2(0, 3), new Vector2(100, 28), "Down",
                    () => { if (id is { } categoryId) move(categoryId, 1); });
                NativeInventoryScrollArea.ClipHitTargets(this);
                NativeInventoryScrollArea.ClipHitTargets(up);
                NativeInventoryScrollArea.ClipHitTargets(down);
            }

            public void Bind(int index, float width, string name, string categoryId, bool enabled,
                bool canMoveUp, bool canMoveDown)
            {
                id = categoryId;
                Position = new Vector2(4, CategoryListTop + index * CategoryRowHeight);
                Size = new Vector2(width, CategoryRowHeight);
                down.X = width - down.Width - 4;
                up.X = down.X - up.Width - 8;
                label.Width = up.X - 8;
                label.String = enabled ? name : $"{name} (disabled)";
                up.IsEnabled = canMoveUp;
                down.IsEnabled = canMoveDown;
                IsVisible = true;
            }
        }

        private void AddRule()
        {
            if (!CanEdit || selectedCategoryId is null) return;
            var rules = GetEditableRules();
            if (rules is null)
                Settings.BuiltInCategoryRules[selectedCategoryId] = rules = [];
            rules.Add(string.Empty);
            SaveRules(rules);
            RefreshCategoryEditor();
            if (categoryDetails is not null && manualAssignments is not null)
                configPage.Scroller.ScrollPosition = Math.Max(0,
                    (int)((isRetainer ? RetainerEditorTop : 0) + categoryDetails.Y +
                        manualAssignments.Y - configPage.Scroller.Height));
        }

        private void RemoveRule(string categoryId, int index)
        {
            if (!CanEdit || categoryRefreshPending || selectedCategoryId != categoryId) return;
            var rules = GetEditableRules();
            if (rules is null || index < 0 || index >= rules.Count) return;
            if (rules.Count == 1 && FindCustomCategory(categoryId) is not null)
            {
                SetCategoryStatus("A custom category must keep at least one rule field; it may be empty for manual assignments only.");
                return;
            }
            rules.RemoveAt(index);
            if (rules.Count == 0) Settings.BuiltInCategoryRules.Remove(categoryId);
            // Rebuild on the next update; disposing the clicked row from inside
            // its own native click callback can invalidate FFXIV's event target.
            categoryRefreshPending = true;
            SaveRules(rules);
        }

        private void RebuildCategoryRuleList(IReadOnlyList<string> rules)
        {
            if (categoryRuleList is null || selectedCategoryId is not { } categoryId) return;
            ClearCategoryRuleList();
            var rowWidth = Math.Max(320, categoryRuleList.ContentWidth);
            for (var index = 0; index < rules.Count; index++)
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
                    String = rules[index],
                    OnInputReceived = text => UpdateRule(categoryId, ruleIndex, text.ToString()),
                };
                input.AttachNode(row);
                categoryRuleInputs.Add(input);
                AddButton(row, new Vector2(rowWidth - 92, 1), new Vector2(88, 28), "Remove",
                    () => RemoveRule(categoryId, ruleIndex));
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
            var rules = GetEditableRules();
            if (rules is null || index < 0 || index >= rules.Count) return;
            rules[index] = value;
            SaveRules(rules);
        }

        private void SaveRules(List<string> rules)
        {
            if (FindCustomCategory(selectedCategoryId) is { } category)
                category.Query = rules.Count > 0 ? rules[0] : string.Empty;
            plugin.Save();
        }

        private void ApplyCategoryPageLayout(float pageWidth)
        {
            var width = Math.Max(320, pageWidth - 8);
            var rules = GetEditableRules();
            var listHeight = (rules?.Count ?? 0) * 38;
            if (customRulesLabel is not null) customRulesLabel.Y = RulesTop;
            if (categoryRuleList is not null)
            {
                categoryRuleList.Y = RulesTop + 22;
                categoryRuleList.Size = new Vector2(width, Math.Max(38, listHeight));
                categoryRuleList.RecalculateLayout();
                if (Math.Abs(categoryRuleListWidth - categoryRuleList.ContentWidth) > 0.5f)
                {
                    categoryRuleListWidth = categoryRuleList.ContentWidth;
                    if (rules is not null && categoryRuleInputs.All(input => !input.IsFocused))
                        RebuildCategoryRuleList(rules);
                }
            }
            var controlsY = RulesTop + 34 + listHeight;
            if (addRuleButton is not null) addRuleButton.Position = new Vector2(4, controlsY);
            if (categoryStatus is not null)
            {
                categoryStatus.Position = new Vector2(156, controlsY + 2);
                categoryStatus.Size = new Vector2(Math.Max(1, pageWidth - categoryStatus.X - 4), 44);
            }

        }

        private float RulesTop => selectedCategoryId == BuiltInCategories.Other.Id ? 84 : 190;

        private float GetAssignmentsTop() => RulesTop + 34 + (GetEditableRules()?.Count ?? 0) * 38 + 58;

        private void SetCategoryStatus(string message)
        {
            if (categoryStatus is not null) categoryStatus.String = message;
        }
    }
}
