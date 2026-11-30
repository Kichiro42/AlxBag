using SphereBag.Core;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Extensions;
using KamiToolKit.Nodes;
using KamiToolKit.Premade.Node.Simple;
using System.Numerics;

namespace SphereBag.Windows;

/// <summary>A native category header and item grid, with local node IDs in each component.</summary>
internal sealed unsafe class NativeInventoryCategory : SimpleComponentNode
{
    private readonly TextNode heading;
    private readonly CollisionNode headingCollision;
    private readonly SimpleComponentNode grid;
    private readonly TextButtonNode? clearRecent;
    private readonly List<NativeInventoryItemSlot> slots = [];
    private readonly List<(TextNode Name, TextNode Metadata)> details = [];
    private int activeSlotCount;
    private float headerHeight;

    public bool IsCollapsed { get; private set; }
    public bool IsInLayout { get; private set; }

    public NativeInventoryCategory(Action toggle, Action? clear = null)
    {
        NativeInventoryScrollArea.ClipHitTargets(this);
        heading = new TextNode { NodeId = 2 };
        heading.AttachNode(this);
        grid = new SimpleComponentNode { NodeId = 3 };
        NativeInventoryScrollArea.ClipHitTargets(grid);
        grid.AttachNode(this);

        headingCollision = new CollisionNode { NodeId = 4, ShowClickableCursor = true };
        headingCollision.Node->AtkResNode.IsCollisionClipped = true;
        headingCollision.AddEvent(AtkEventType.MouseClick, (_, _, _, _, data) =>
        {
            if (data != null && data->IsLeftClick && !data->IsDragging)
                toggle();
        });
        headingCollision.AttachNode(this);

        if (clear is not null)
        {
            clearRecent = new TextButtonNode { NodeId = 5, String = "Clear recent", OnClick = clear };
            NativeInventoryScrollArea.ClipHitTargets(clearRecent);
            clearRecent.AttachNode(this);
        }
    }

    public void Arrange(Vector2 position, float width, float headerHeight, float gridHeight, string title, int slotCount,
        bool collapsed, bool canClearRecent = false)
    {
        IsCollapsed = collapsed;
        IsInLayout = true;
        activeSlotCount = collapsed ? 0 : slotCount;
        this.headerHeight = headerHeight;
        Position = position;
        Size = new Vector2(width, headerHeight + gridHeight);
        var headingWidth = width;
        if (clearRecent is not null)
        {
            const float gap = 4;
            clearRecent.Size = new Vector2(96, headerHeight);
            clearRecent.IsEnabled = canClearRecent;
            clearRecent.Position = new Vector2(width - clearRecent.Width, 0);
            headingWidth = clearRecent.X - gap;
        }
        heading.Size = new Vector2(headingWidth, headerHeight);
        heading.String = collapsed ? $"+ {title}" : $"- {title}";
        headingCollision.Size = heading.Size;
        grid.Position = new Vector2(0, headerHeight);
        grid.Size = new Vector2(width, gridHeight);
        grid.IsVisible = !collapsed && slotCount > 0;
        for (var index = collapsed ? 0 : slotCount; index < slots.Count; index++)
        {
            slots[index].IsVisible = false;
            slots[index].SetHovered(false);
            details[index].Name.IsVisible = false;
            details[index].Metadata.IsVisible = false;
        }
        IsVisible = true;
    }

    public void RemoveFromLayout()
    {
        IsInLayout = false;
        IsVisible = false;
    }

    public void ApplyViewport(float viewportTop, float viewportBottom, float buffer)
    {
        if (!IsInLayout)
            return;

        var categoryTop = Y;
        var categoryBottom = categoryTop + Height;
        var bufferedTop = viewportTop - buffer;
        var bufferedBottom = viewportBottom + buffer;
        var categoryVisible = categoryBottom >= bufferedTop && categoryTop <= bufferedBottom;
        IsVisible = categoryVisible;
        if (!categoryVisible)
        {
            for (var index = 0; index < activeSlotCount; index++)
                slots[index].SetHovered(false);
            return;
        }
        if (IsCollapsed)
            return;

        for (var index = 0; index < activeSlotCount; index++)
        {
            var slot = slots[index];
            var slotTop = categoryTop + headerHeight + slot.Y;
            var slotBottom = slotTop + slot.Height;
            slot.IsVisible = slotBottom >= bufferedTop && slotTop <= bufferedBottom;
            if (slotBottom <= viewportTop || slotTop >= viewportBottom)
                slot.SetHovered(false);
            details[index].Name.IsVisible = !string.IsNullOrEmpty(details[index].Name.String.ToString()) && slot.IsVisible;
            details[index].Metadata.IsVisible = !string.IsNullOrEmpty(details[index].Metadata.String.ToString()) && slot.IsVisible;
        }
    }

    public NativeInventoryItemSlot GetSlot(int index, Func<NativeInventoryItemSlot> createSlot)
    {
        while (slots.Count <= index)
        {
            var slot = createSlot();
            slot.NodeId = (uint)slots.Count + 2;
            slot.AttachNode(grid);
            slots.Add(slot);
            var name = new TextNode
            {
                TextFlags = TextFlags.OverflowHidden | TextFlags.Ellipsis,
                IsVisible = false,
            };
            name.AttachNode(grid);
            var metadata = new TextNode
            {
                TextFlags = TextFlags.OverflowHidden | TextFlags.Ellipsis,
                IsVisible = false,
            };
            metadata.AttachNode(grid);
            details.Add((name, metadata));
        }
        return slots[index];
    }

    public void ArrangeSlot(int index, DragDropNode slot, Vector2 position, float rowWidth, InventoryEntry? entry,
        bool detailed)
    {
        slot.Position = position;
        var detail = details[index];
        if (!detailed || entry is null)
        {
            detail.Name.String = string.Empty;
            detail.Metadata.String = string.Empty;
            detail.Name.IsVisible = false;
            detail.Metadata.IsVisible = false;
            return;
        }

        var textWidth = Math.Max(1, rowWidth - 52);
        detail.Name.Position = position + new Vector2(50, 1);
        detail.Name.Size = new Vector2(textWidth, 22);
        detail.Name.String = entry.Name;
        detail.Name.IsVisible = slot.IsVisible;
        detail.Metadata.Position = position + new Vector2(50, 23);
        detail.Metadata.Size = new Vector2(textWidth, 20);
        detail.Metadata.String = $"{entry.Quantity:N0} x | {entry.UiCategory} | iLvl {entry.ItemLevel}";
        detail.Metadata.IsVisible = slot.IsVisible;
    }
}
