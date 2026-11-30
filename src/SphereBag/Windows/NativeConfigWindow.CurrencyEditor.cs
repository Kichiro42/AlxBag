using System.Globalization;
using System.Numerics;
using SphereBag.Core;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Nodes;
using KamiToolKit.Premade.Node.Simple;

namespace SphereBag.Windows;

internal sealed unsafe partial class NativeConfigWindow
{
    private sealed class CurrencyEditor
    {
        private const float HeaderHeight = 134;
        private const float RowHeight = 46;
        private const float HeadingHeight = 28;

        private sealed record Line(float Y, string? Heading, CurrencyReading? Reading,
            int Order = 0, uint? Up = null, uint? Down = null);

        private readonly Plugin plugin;
        private readonly ScrollingAreaNode<SimpleComponentNode> scroller;
        private readonly SimpleComponentNode header;
        private readonly TextButtonNode selectedButton;
        private readonly TextButtonNode browseButton;
        private readonly TextButtonNode restoreButton;
        private readonly TextInputNode searchInput;
        private readonly TextNode status;
        private readonly List<Line> lines = [];
        private readonly List<CurrencyRow> rows = [];
        private readonly List<TextNode> headings = [];
        private readonly HashSet<uint> selectedItems = [];
        private IReadOnlyList<CurrencyReading> readings = [];
        private BagPreferences? displayedProfile;
        private CurrencyCatalog catalog = CurrencyCatalog.Empty;
        private string search = string.Empty;
        private bool browse;
        private bool linesDirty = true;
        private bool viewportDirty = true;
        private bool scrollToTop = true;
        private long nextRead;
        private float lastContentOffset = -1;

        public CurrencyEditor(Plugin plugin, NativeConfigWindow window, ScrollingAreaNode<SimpleComponentNode> scroller)
        {
            this.plugin = plugin;
            this.scroller = scroller;
            header = new SimpleComponentNode { Size = new Vector2(scroller.ContentNode.Width, HeaderHeight), IsVisible = false };
            header.AttachNode(window);

            AddHeading(header, "Currency", 0);
            AddDescription(header, "Choose the currencies and their left-to-right order for this profile.", 30);
            selectedButton = AddButton(header, new Vector2(4, 62), new Vector2(150, 28), "Selected",
                () => ShowBrowse(false));
            browseButton = AddButton(header, new Vector2(164, 62), new Vector2(150, 28), "Browse currencies",
                () => ShowBrowse(true));
            restoreButton = AddButton(header, new Vector2(324, 62), new Vector2(150, 28), "Restore defaults",
                RestoreDefaults);
            restoreButton.TextTooltip = "Restore Gil and both current tomestones for this profile.";
            searchInput = new TextInputNode
            {
                Position = new Vector2(4, 96),
                Size = new Vector2(320, 28),
                PlaceholderString = "Search currencies",
                MaxCharacters = 128,
                ShowLimitText = false,
                IsVisible = false,
                OnInputReceived = value =>
                {
                    search = value.ExtractText().Trim();
                    linesDirty = true;
                    scrollToTop = true;
                },
            };
            searchInput.AttachNode(header);
            status = AddLabel(header, string.Empty, 100);
            selectedButton.IsEnabled = false;
        }

        public void SetVisible(bool visible)
        {
            header.IsVisible = visible;
            if (visible) nextRead = 0;
        }

        public void ApplyLayout(Vector2 origin, Vector2 size)
        {
            header.Position = origin;
            header.Width = Math.Max(1, size.X - 16);
            restoreButton.X = Math.Max(324, header.Width - restoreButton.Width - 4);
            status.X = browse ? 338 : 4;
            status.Width = Math.Max(1, header.Width - status.X - 4);
            scroller.Position = origin + new Vector2(0, HeaderHeight);
            scroller.Size = new Vector2(size.X, Math.Max(1, size.Y - HeaderHeight));
            viewportDirty = true;
        }

        public void RefreshFromSettings() => nextRead = 0;

        public void Update()
        {
            if (!header.IsVisible) return;
            var profile = plugin.Configuration.Settings;
            if (!ReferenceEquals(displayedProfile, profile))
            {
                displayedProfile = profile;
                scrollToTop = true;
                nextRead = 0;
            }
            var now = Environment.TickCount64;
            if (now >= nextRead)
            {
                catalog = plugin.Currencies.GetCatalog();
                readings = browse ? plugin.Currencies.GetAvailable() : plugin.Currencies.GetSelected(profile.FooterCurrencies);
                nextRead = now + 1000;
                linesDirty = true;
            }
            if (linesDirty) BuildLines(profile);

            // The native scrollbar can move the content before committing ScrollPosition during a drag.
            var contentOffset = Math.Max(0, -scroller.ContentNode.Y);
            if (viewportDirty || lastContentOffset != contentOffset)
                RenderViewport(contentOffset);
        }

        private void ShowBrowse(bool show)
        {
            if (browse == show) return;
            browse = show;
            selectedButton.IsEnabled = show;
            browseButton.IsEnabled = !show;
            searchInput.IsVisible = show;
            status.X = show ? 338 : 4;
            status.Width = Math.Max(1, header.Width - status.X - 4);
            nextRead = 0;
            linesDirty = true;
            scrollToTop = true;
        }

        private void BuildLines(BagPreferences profile)
        {
            lines.Clear();
            selectedItems.Clear();
            foreach (var selected in catalog.ResolveSelection(profile.FooterCurrencies))
                selectedItems.Add(selected.ItemId);

            var y = 4f;
            if (browse)
            {
                foreach (var group in readings.Where(MatchesSearch).GroupBy(reading => reading.Definition.Group))
                {
                    AddGroupHeading(group.Key.ToString());
                    foreach (var expansion in group.GroupBy(reading => reading.Definition.Society?.ExpansionId))
                    {
                        if (expansion.Key is { } id)
                            AddGroupHeading(expansion.First().Definition.Society?.ExpansionName ?? $"Expansion {id}");
                        foreach (var reading in expansion)
                        {
                            lines.Add(new Line(y, null, reading));
                            y += RowHeight;
                        }
                    }
                }
                status.String = catalog.Definitions.Count == 0 ? "Currency data unavailable."
                    : lines.Count == 0 ? "No currencies match." : $"{lines.Count(line => line.Reading is not null)} results";
            }
            else
            {
                for (var i = 0; i < readings.Count; i++)
                {
                    var up = i > 0 ? readings[i - 1].Definition.Id : (uint?)null;
                    var down = i + 1 < readings.Count ? readings[i + 1].Definition.Id : (uint?)null;
                    lines.Add(new Line(y, null, readings[i], i + 1, up, down));
                    y += RowHeight;
                }
                status.String = readings.Count == 0 ? "No currencies to show. Open Browse currencies to add some."
                    : $"{readings.Count} selected. Use Up and Down to change the order.";
            }
            if (scroller.ContentHeight != y) scroller.ContentHeight = y;
            if (scrollToTop) scroller.ScrollPosition = 0;
            scrollToTop = false;
            linesDirty = false;
            viewportDirty = true;

            void AddGroupHeading(string label)
            {
                lines.Add(new Line(y, label, null));
                y += HeadingHeight;
            }
        }

        private bool MatchesSearch(CurrencyReading reading)
        {
            var currency = reading.Definition;
            return search.Length == 0 ||
                currency.Name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                currency.Group.ToString().Contains(search, StringComparison.OrdinalIgnoreCase) ||
                currency.Society?.ExpansionName?.Contains(search, StringComparison.OrdinalIgnoreCase) == true ||
                currency.ItemId.ToString(CultureInfo.InvariantCulture) == search;
        }

        private void RenderViewport(float contentOffset)
        {
            lastContentOffset = contentOffset;
            var top = Math.Max(0, contentOffset - RowHeight);
            var bottom = contentOffset + scroller.Height + RowHeight;
            var width = Math.Max(1, scroller.ContentNode.Width - 8);
            var usedRows = 0;
            var usedHeadings = 0;

            foreach (var line in lines)
            {
                if (line.Y + RowHeight < top) continue;
                if (line.Y > bottom) break;
                if (line.Heading is { } heading)
                {
                    if (usedHeadings == headings.Count)
                        headings.Add(AddLabel(scroller.ContentNode, string.Empty, line.Y));
                    var node = headings[usedHeadings++];
                    node.Position = new Vector2(4, line.Y + 2);
                    node.Size = new Vector2(width, 22);
                    node.String = heading;
                    node.IsVisible = true;
                }
                else if (line.Reading is { } reading)
                {
                    if (usedRows == rows.Count) rows.Add(new CurrencyRow(this, scroller.ContentNode));
                    rows[usedRows++].Bind(line, reading, width, browse, selectedItems.Contains(reading.Definition.ItemId));
                }
            }

            for (var i = usedRows; i < rows.Count; i++) rows[i].IsVisible = false;
            for (var i = usedHeadings; i < headings.Count; i++) headings[i].IsVisible = false;
            viewportDirty = false;
        }

        private void ChangeSelection(uint id, bool fromBrowse, uint? swapWith = null, bool add = false)
        {
            if (linesDirty || browse != fromBrowse || !ReferenceEquals(displayedProfile, plugin.Configuration.Settings))
                return;
            var selection = plugin.Configuration.Settings.FooterCurrencies;
            var changed = swapWith is { } neighbor ? catalog.TrySwapSelection(selection, id, neighbor)
                : add ? catalog.TryAddSelection(selection, id)
                : catalog.RemoveFromSelection(selection, id);
            if (!changed) return;

            // Refresh on the next update, outside the row's native click callback.
            linesDirty = true;
            plugin.Save();
        }

        private void RestoreDefaults()
        {
            if (!ReferenceEquals(displayedProfile, plugin.Configuration.Settings)) return;
            plugin.Configuration.Settings.FooterCurrencies = CurrencyIds.CreateDefaultSelection();
            ShowBrowse(false);
            linesDirty = true;
            scrollToTop = true;
            plugin.Save();
        }

        private sealed class CurrencyRow : SimpleComponentNode
        {
            private readonly IconImageNode icon;
            private readonly TextNode name;
            private readonly TextNode amount;
            private readonly TextButtonNode primary;
            private readonly TextButtonNode up;
            private readonly TextButtonNode down;
            private uint id;
            private uint? upId;
            private uint? downId;
            private bool browse;
            private bool addOnClick;

            public CurrencyRow(CurrencyEditor editor, SimpleComponentNode parent)
            {
                Size = new Vector2(560, RowHeight);
                icon = new IconImageNode { FitTexture = true, Position = new Vector2(0, 6), Size = new Vector2(28) };
                icon.AttachNode(this);
                name = AddLabel(this, string.Empty, 1);
                name.X = 36;
                amount = AddLabel(this, string.Empty, 21);
                amount.X = 36;
                primary = AddButton(this, new Vector2(0, 7), new Vector2(88, 28), string.Empty,
                    () => { if (IsVisible) editor.ChangeSelection(id, browse, add: addOnClick); });
                up = AddButton(this, new Vector2(0, 7), new Vector2(48, 28), "Up", () =>
                {
                    if (IsVisible && upId is { } previous) editor.ChangeSelection(id, false, previous);
                });
                down = AddButton(this, new Vector2(0, 7), new Vector2(58, 28), "Down", () =>
                {
                    if (IsVisible && downId is { } next) editor.ChangeSelection(id, false, next);
                });
                AttachNode(parent);
            }

            public void Bind(Line line, CurrencyReading reading, float width, bool fromBrowse, bool isSelected)
            {
                var currency = reading.Definition;
                id = currency.Id;
                browse = fromBrowse;
                addOnClick = fromBrowse && !isSelected;
                upId = line.Up;
                downId = line.Down;
                Position = new Vector2(4, line.Y);
                Width = width;
                if (icon.IconId != currency.IconId) icon.IconId = currency.IconId;
                name.String = fromBrowse ? currency.Name : $"{line.Order}. {currency.Name}";
                name.Width = amount.Width = Math.Max(1, width - (fromBrowse ? 136 : 250));
                amount.String = DescribeAmount(reading);
                primary.X = width - primary.Width;
                primary.String = addOnClick ? "+ Add" : "Remove";
                down.X = primary.X - down.Width - 8;
                up.X = down.X - up.Width - 8;
                up.IsVisible = down.IsVisible = !fromBrowse;
                up.IsEnabled = upId is not null;
                down.IsEnabled = downId is not null;
                IsVisible = true;
            }

            private static string DescribeAmount(CurrencyReading reading)
            {
                var text = reading.Balance is { } balance ? balance.Amount.ToString("N0") : "Balance unavailable";
                if (reading.HoldingLimit is { } cap) text += $" / {cap:N0}";
                if (reading.WeeklyLimit is { } weekly)
                    text += reading.Balance?.WeeklyAcquired is { } earned
                        ? $"  |  Weekly {earned:N0} / {weekly:N0}" : $"  |  Weekly cap {weekly:N0}";
                if (reading.Definition.Availability == CurrencyAvailability.ExchangeOnly) text += "  |  Exchange only";
                if (reading.Definition.Availability == CurrencyAvailability.ExistingBalanceOnly) text += "  |  Retired";
                return text;
            }
        }
    }
}
