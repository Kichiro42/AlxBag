using SphereBag.Core;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Classes;
using KamiToolKit.Nodes;
using KamiToolKit.Premade.Node.Simple;
using System.Numerics;

namespace SphereBag.Windows;

/// <summary>Native inventory-style currency row and compact slot counter.</summary>
internal sealed class NativeInventoryFooter : SimpleComponentNode
{
    private const float RowHeight = 28;
    private const float CurrencySpacing = 12;
    private const float CounterRightPadding = 24;

    private readonly TextNode slotCounter;
    private readonly ScrollingAreaNode<SimpleComponentNode>? currencyArea;
    private readonly List<CurrencyNode> currencies = [];
    private int currencyCount;

    public NativeInventoryFooter(bool showCurrencies)
    {
        if (showCurrencies)
        {
            currencyArea = new ScrollingAreaNode<SimpleComponentNode>
            {
                ContentHeight = RowHeight,
                Size = new Vector2(500, RowHeight),
            };
            currencyArea.AttachNode(this);
        }
        slotCounter = new TextNode
        {
            Size = new Vector2(86, 22),
            AlignmentType = AlignmentType.Right,
            FontType = FontType.MiedingerMed,
            TextFlags = TextFlags.Glare,
            TextColor = ColorHelper.GetColor(50),
            TextOutlineColor = ColorHelper.GetColor(32),
        };
        slotCounter.AttachNode(this);
    }

    public bool ShowsCurrencies => currencyArea is not null;

    public void SetSlotCount(string slotText) => slotCounter.String = slotText;

    public bool SetCurrencies(IReadOnlyList<CurrencyReading> readings)
    {
        if (currencyArea is null) return false;
        var layoutChanged = currencyCount != readings.Count;
        for (var i = 0; i < readings.Count; i++)
        {
            if (i == currencies.Count)
            {
                var node = new CurrencyNode();
                NativeInventoryScrollArea.ClipHitTargets(node);
                node.AttachNode(currencyArea.ContentNode);
                currencies.Add(node);
            }
            var currency = currencies[i];
            layoutChanged |= currency.Bind(readings[i]);
            if (!currency.IsVisible) currency.IsVisible = true;
        }
        for (var i = readings.Count; i < currencyCount; i++)
            currencies[i].IsVisible = false;
        currencyCount = readings.Count;
        return layoutChanged;
    }

    public void ApplyLayout(float width, float maxHeight)
    {
        var counterX = Math.Max(0, width - slotCounter.Width - CounterRightPadding);
        var height = currencyArea is { } area ? LayoutCurrencies(area, counterX, maxHeight) : RowHeight;
        var size = new Vector2(width, height);
        if (Size != size) Size = size;
        slotCounter.Position = new Vector2(counterX, height - RowHeight + 10);
    }

    private float LayoutCurrencies(ScrollingAreaNode<SimpleComponentNode> area, float counterX, float maxHeight)
    {
        var viewportWidth = Math.Max(16, counterX - CurrencySpacing);
        if (area.Width != viewportWidth) area.Width = viewportWidth;
        var lineWidth = area.ContentNode.Width;
        var x = 0f;
        var y = 0f;
        for (var i = 0; i < currencyCount; i++)
        {
            var node = currencies[i];
            if (x > 0 && x + node.Width > lineWidth)
            {
                x = 0;
                y += RowHeight;
            }
            node.Position = new Vector2(x, y);
            x += node.Width + CurrencySpacing;
        }

        var contentHeight = y + RowHeight;
        var height = Math.Min(contentHeight, Math.Max(RowHeight, MathF.Floor(maxHeight / RowHeight) * RowHeight));
        if (area.Height != height) area.Height = height;
        if (area.ContentHeight != contentHeight) area.ContentHeight = contentHeight;
        return height;
    }

    private sealed class CurrencyNode : SimpleComponentNode
    {
        private readonly IconImageNode icon;
        private readonly TextNode amount;
        private CurrencyReading? displayed;

        public CurrencyNode()
        {
            icon = new IconImageNode { FitTexture = true, Position = new Vector2(0, 2), Size = new Vector2(24) };
            icon.AttachNode(this);
            amount = new TextNode
            {
                Position = new Vector2(26, 0),
                Size = new Vector2(120, RowHeight),
                AlignmentType = AlignmentType.Left,
                FontSize = 14,
                TextFlags = TextFlags.Emboss,
                TextOutlineColor = ColorHelper.GetColor(7),
            };
            amount.AttachNode(this);
            Size = new Vector2(80, RowHeight);
        }

        public bool Bind(CurrencyReading reading)
        {
            if (displayed == reading) return false;
            displayed = reading;
            if (icon.IconId != reading.Definition.IconId) icon.IconId = reading.Definition.IconId;
            var balance = reading.Balance;
            var amountText = balance?.Amount.ToString("N0") ?? "—";
            amount.String = amountText;
            var weeklyCapped = reading.WeeklyLimit is > 0 and { } weekly && balance?.WeeklyAcquired >= weekly;
            var holdingCapped = reading.HoldingLimit is > 0 and { } cap && balance?.Amount >= cap;
            amount.TextColor = ColorHelper.GetColor(weeklyCapped ? 17u : holdingCapped ? 43u : 8u);

            var tooltip = reading.Definition.Name;
            if (reading.HoldingLimit is { } holdingLimit) tooltip += $"\n{amountText} / {holdingLimit:N0}";
            if (reading.WeeklyLimit is { } weeklyLimit)
                tooltip += balance?.WeeklyAcquired is { } earned ? $"\nWeekly {earned:N0} / {weeklyLimit:N0}"
                    : $"\nWeekly cap {weeklyLimit:N0}";
            TextTooltip = tooltip;

            var width = 26 + MathF.Ceiling(amount.GetTextDrawSize(considerScale: false).X);
            if (Width == width) return false;
            Width = width;
            return true;
        }
    }
}
