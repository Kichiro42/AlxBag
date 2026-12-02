using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.Enums;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit;
using KamiToolKit.Classes;
using KamiToolKit.Enums;
using KamiToolKit.Extensions;
using KamiToolKit.Nodes;
using KamiToolKit.Premade.Node.Simple;
using SphereBag.Services;

namespace SphereBag.Windows;

internal sealed class NativeSpecialInventoryPanel : SimpleComponentNode
{
    private const float SlotPitch = 44;
    private const float ElementWidth = 108;
    private const float TierWidth = 108;
    private const float CrystalCellHeight = 48;
    private const float RowHeight = CrystalCellHeight + 6;
    private const float TableWidth = ElementWidth + 3 * TierWidth;
    private const float TableHeight = 52 + 6 * RowHeight;
    private static readonly string[] Elements = ["Fire", "Ice", "Wind", "Earth", "Lightning", "Water"];
    private static readonly string[] Tiers = ["Shards", "Crystals", "Clusters"];
    // Element rows in Inventory.tex follow a different order than the crystal item IDs.
    private static readonly int[] ElementTextureY = [0, 96, 32, 128, 64, 160];

    private readonly NativeInventoryScrollArea area = new(Vector2.Zero, new Vector2(TableWidth + 16, TableHeight));
    private readonly SimpleComponentNode table = new()
        { Size = new Vector2(TableWidth, TableHeight), DisableCollisionNode = true };
    private readonly TextNode? keyStatus;
    private readonly ItemActions actions;
    private readonly List<SpecialSlotNode> keyNodes = [];
    private readonly SpecialSlotNode[] crystalNodes = new SpecialSlotNode[Elements.Length * Tiers.Length];
    private IReadOnlyList<SpecialInventorySlot>? keys;
    private IReadOnlyList<SpecialInventorySlot>? crystals;
    private SpecialSlotNode? selectedKey;
    private readonly DragDropType keyDragType;

    public NativeSpecialInventoryPanel(ItemActions actions, bool retainer)
    {
        this.actions = actions;
        DisableCollisionNode = true;
        area.AttachNode(this);
        if (!retainer)
        {
            keyDragType = GetDragType(RaptureHotbarModule.HotbarSlotType.KeyItem);
            AddLabel(area.ContentNode, "Key Items", Vector2.Zero, new Vector2(180, 26));
            keyStatus = AddLabel(area.ContentNode, "Key items unavailable", new Vector2(0, 30), new Vector2(180, 22));
        }

        var crystalContainer = retainer ? InventoryType.RetainerCrystals : InventoryType.Crystals;
        table.AttachNode(area.ContentNode);
        AddLabel(table, "Crystals", Vector2.Zero, new Vector2(TableWidth, 26));
        for (var element = 0; element < Elements.Length; element++)
        {
            var y = 52 + element * RowHeight;
            AddCrystalSymbol(new Vector2(0, ElementTextureY[element]), new Vector2(40, 32),
                new Vector2(0, y + 11), new Vector2(32, 26));
            AddLabel(table, Elements[element], new Vector2(36, y + 13), new Vector2(ElementWidth - 36, 24));
        }
        for (var tier = 0; tier < Tiers.Length; tier++)
        {
            var x = ElementWidth + tier * TierWidth;
            AddCrystalSymbol(new Vector2(40, tier * 48), new Vector2(48),
                new Vector2(x + 4, 22), new Vector2(28));
            AddLabel(table, Tiers[tier], new Vector2(x + 35, 24), new Vector2(TierWidth - 39, 26));
            for (var element = 0; element < Elements.Length; element++)
            {
                var cell = new SpecialSlotNode(actions, crystalContainer, DragDropType.Crystal)
                {
                    Position = new Vector2(x, 52 + element * RowHeight),
                    NodeId = (uint)(2 + tier * Elements.Length + element),
                };
                cell.Bind(default, "—");
                cell.AttachNode(table);
                crystalNodes[tier * Elements.Length + element] = cell;
            }
        }
    }

    private void AddCrystalSymbol(Vector2 coordinates, Vector2 textureSize, Vector2 position, Vector2 size)
    {
        var image = new SimpleImageNode
        {
            TexturePath = "ui/uld/Inventory.tex",
            TextureCoordinates = coordinates,
            TextureSize = textureSize,
            Position = position,
            Size = size,
            WrapMode = WrapMode.Stretch,
        };
        image.AttachNode(table);
    }

    private static DragDropType GetDragType(RaptureHotbarModule.HotbarSlotType slotType) =>
        Enum.GetValues<DragDropType>().FirstOrDefault(type =>
            type != DragDropType.Nothing && type != DragDropType.Everything &&
            UIGlobals.GetHotbarSlotTypeFromDragDropType(type) == slotType, DragDropType.Nothing);

    public void ApplyLayout(Vector2 position, Vector2 size)
    {
        Position = position;
        Size = size;
        area.SetViewportGeometry(Vector2.Zero, size);
        ArrangeSlots();
    }

    public void ScrollToTop()
    {
        SelectKey(null);
        area.ScrollPosition = 0;
    }

    public void Bind(SpecialInventorySnapshot snapshot)
    {
        if (keyStatus is not null)
        {
            var next = snapshot.KeyItems;
            var count = next?.Count ?? 0;
            var layoutChanged = count != (keys?.Count ?? 0);
            for (var index = 0; index < count; index++)
            {
                if (index == keyNodes.Count)
                {
                    var slot = new SpecialSlotNode(actions, InventoryType.KeyItems, keyDragType, SelectKey)
                        { NodeId = (uint)(index + 2) };
                    slot.AttachNode(area.ContentNode);
                    keyNodes.Add(slot);
                }
                var item = next![index];
                if (keys is not null && index < keys.Count && keys[index] == item) continue;
                layoutChanged = true;
                var quantity = item.Quantity > 1 ? item.Quantity.ToString("N0") :
                    item.ItemId != 0 && item.IconId == 0 ? "?" : string.Empty;
                var node = keyNodes[index];
                if (ReferenceEquals(selectedKey, node) &&
                    (keys is null || item.ItemId == 0 || item.ItemId != keys[index].ItemId))
                    SelectKey(null);
                node.Bind(item, quantity);
                keyNodes[index].IsVisible = true;
            }
            for (var index = count; index < (keys?.Count ?? 0); index++)
            {
                if (ReferenceEquals(selectedKey, keyNodes[index])) SelectKey(null);
                keyNodes[index].IsVisible = false;
            }
            keys = next;
            keyStatus.IsVisible = next is null;
            if (layoutChanged)
            {
                HideTooltip();
                ArrangeSlots();
            }
        }

        for (var index = 0; index < crystalNodes.Length; index++)
        {
            var next = snapshot.Crystals;
            if (next is null)
            {
                if (crystals is not null)
                    crystalNodes[index].Bind(default, "—");
                continue;
            }
            var balance = next[index];
            if (crystals is null || crystals[index] != balance)
                crystalNodes[index].Bind(balance, balance.Quantity.ToString("N0"));
        }
        crystals = snapshot.Crystals;
    }

    private void ArrangeSlots()
    {
        var columns = Math.Clamp((int)((area.ContentNode.Width - TableWidth - 16) / SlotPitch), 1, 10);
        var count = keys?.Count ?? 0;
        var nextItem = 0;
        var nextEmpty = keys?.Count(item => item.ItemId != 0) ?? 0;
        for (var index = 0; index < count; index++)
        {
            var position = keys![index].ItemId != 0 ? nextItem++ : nextEmpty++;
            keyNodes[index].Position = new Vector2(position % columns * SlotPitch, 30 + position / columns * SlotPitch);
        }
        table.X = keyStatus is null ? 0 : columns * SlotPitch + 16;
        var keyHeight = 30 + ((count + columns - 1) / columns) * SlotPitch;
        var height = Math.Max(TableHeight, keyHeight);
        if (area.ContentNode.Height != height) area.SetContentHeight(height);
    }

    private void SelectKey(SpecialSlotNode? slot)
    {
        selectedKey?.SetSelected(false);
        selectedKey = slot;
        slot?.SetSelected(true);
    }

    private static TextNode AddLabel(SimpleComponentNode parent, string label, Vector2 position, Vector2 size,
        AlignmentType alignment = AlignmentType.Left)
    {
        var text = new TextNode { String = label, Position = position, Size = size, AlignmentType = alignment, FontSize = 14 };
        text.AttachNode(parent);
        return text;
    }

    private sealed unsafe class SpecialSlotNode : DragDropNode
    {
        private readonly ImageNode? selection;
        private readonly TextNode? crystalQuantity;
        private readonly InventoryType container;
        private SpecialInventorySlot item;
        private bool selected;
        private bool hovered;

        public SpecialSlotNode(ItemActions actions, InventoryType container, DragDropType dragType,
            Action<SpecialSlotNode?>? select = null)
        {
            this.container = container;
            var keyItem = container == InventoryType.KeyItems;
            Size = keyItem ? new Vector2(40, 40) : new Vector2(TierWidth - 6, CrystalCellHeight);
            AcceptedType = keyItem ? DragDropType.Nothing : DragDropType.Everything;
            IsClickable = false;
            IsDraggable = false;
            NativeInventoryScrollArea.ClipHitTargets(this);
            NativeInventoryScrollArea.ClipHitTargets(IconNode);
            if (keyItem)
            {
                var hoverBorder = IconNode.IconExtras.HoveredBorderImageNode;
                selection = new SimpleImageNode
                {
                    TexturePath = "ui/uld/IconA_Frame.tex",
                    TextureCoordinates = new Vector2(240, 0),
                    TextureSize = new Vector2(72),
                    Position = hoverBorder.Position,
                    Size = hoverBorder.Size,
                    WrapMode = hoverBorder.WrapMode,
                    IsVisible = false,
                    NodeFlags = NodeFlags.Enabled,
                };
                selection.AttachNode(IconNode.IconExtras);
            }
            else
            {
                var background = new SimpleNineGridNode
                {
                    TexturePath = "ui/uld/TextInputA.tex", TextureCoordinates = new Vector2(24, 0),
                    TextureSize = new Vector2(24), Offsets = new Vector4(10), Size = Size,
                };
                background.AttachNode(IconNode, NodePosition.BeforeTarget);
                crystalQuantity = new TextNode
                {
                    Position = new Vector2(49, 13), Size = new Vector2(47, 24),
                    AlignmentType = AlignmentType.Right, FontSize = 14,
                };
                crystalQuantity.AttachNode(this);
            }

            OnClicked = _ =>
            {
                if (select is not null && actions.IsCurrent(item, container)) select(this);
            };
            OnRollOver = _ =>
            {
                hovered = true;
                UpdateSelectionGlow();
                if (!actions.IsInteractionActive) ShowSpecialItemTooltip();
            };
            OnRollOut = _ =>
            {
                hovered = false;
                UpdateSelectionGlow();
                HideTooltip();
            };
            CollisionNode.AddEvent(AtkEventType.MouseOver, () =>
            {
                if (!actions.IsInteractionActive) ShowSpecialItemTooltip();
            });
            CollisionNode.AddEvent(AtkEventType.MouseOut, HideTooltip);
            if (!keyItem)
            {
                AddEvent(AtkEventType.DragDropInsert, (_, _, _, _, data) =>
                {
                    // KamiToolKit clears a drop target's icon and payload before raising this event.
                    Bind(item, crystalQuantity!.String.ExtractText());
                    if (item.ItemId == 0 || data == null || data->DragDropData.DragDropInterface == null) return;
                    var source = data->DragDropData.DragDropInterface;
                    var payload = DragDropPayload.FromDragDropInterface(source);
                    if (payload.Type is not (DragDropType.Crystal or DragDropType.Inventory_Crystal)) return;
                    var sourceContainer = GetCrystalSource(source, payload);
                    if (sourceContainer != InventoryType.Invalid && sourceContainer != container)
                        actions.RequestCrystalTransfer(sourceContainer, item.ItemId, payload.Int2, payload.ReferenceIndex);
                });
            }
            OnBegin = _ =>
            {
                HideTooltip();
                if (!actions.IsCurrent(item, container))
                {
                    var ui = UIModule.Instance();
                    if (ui != null) ui->CancelDragDrop(false);
                    return;
                }
                select?.Invoke(this);
            };
            CollisionNode.AddEvent(AtkEventType.MouseDown, (_, _, _, _, data) =>
            {
                if (!item.HasItem || data == null || !data->IsRightClick || data->IsDragging) return;
                HideTooltip();
                if (actions.TryOpenNativeContext(item, container)) select?.Invoke(this);
            });
            if (keyItem) CollisionNode.AddEvent(AtkEventType.MouseDoubleClick, (_, _, _, _, data) =>
            {
                if (!item.HasItem || data == null || !data->IsLeftClick || data->IsDragging) return;
                HideTooltip();
                if (actions.TryUseKeyItem(item)) select?.Invoke(this);
            });

            DragType = dragType;
        }

        private DragDropType DragType { get; }

        private static InventoryType GetCrystalSource(AtkDragDropInterface* source, DragDropPayload payload)
        {
            var payloadContainer = (InventoryType)payload.Int1;
            if (payloadContainer is InventoryType.Crystals or InventoryType.RetainerCrystals)
                return payloadContainer;

            var node = source->GetComponentNode();
            var manager = RaptureAtkUnitManager.Instance();
            var addon = manager == null || node == null ? null : manager->GetAddonByNode(&node->AtkResNode);
            var name = addon == null ? string.Empty : addon->NameString;
            if (name == ProjectInfo.NativeAddonPrefix + "Retainer" ||
                DefaultInventoryVisibility.RetainerAddons.Contains(name))
                return InventoryType.RetainerCrystals;
            if (name == ProjectInfo.NativeAddonPrefix + "Inventory" || name is "InventoryEvent" or "InventoryGrid" ||
                ItemActions.BagInventoryAddons.Contains(name))
                return InventoryType.Crystals;
            return InventoryType.Invalid;
        }

        private void ShowSpecialItemTooltip()
        {
            var stage = AtkStage.Instance();
            if (item.ItemId == 0 || stage == null || stage->DragDropManager.IsDragging)
                return;
            var manager = RaptureAtkUnitManager.Instance();
            var addon = manager == null ? null : manager->GetAddonByNode(&Node->AtkResNode);
            if (addon == null) return;

            var args = new AtkTooltipManager.AtkTooltipArgs();
            args.Ctor();
            args.ItemArgs.Kind = container == InventoryType.KeyItems ? DetailKind.KeyItem : DetailKind.Item;
            args.ItemArgs.ItemId = (int)item.ItemId;
            args.ItemArgs.BuyQuantity = -1;
            stage->TooltipManager.ShowTooltip(AtkTooltipType.Item, addon->Id, CollisionNode, &args);
        }

        public void SetSelected(bool value)
        {
            selected = value;
            UpdateSelectionGlow();
        }

        private void UpdateSelectionGlow()
        {
            if (selection is not null) selection.IsVisible = selected && !hovered;
        }

        public void Bind(SpecialInventorySlot value, string count)
        {
            item = value;
            if (IconId != item.IconId) IconId = item.IconId;
            if (crystalQuantity is not null)
            {
                crystalQuantity.String = count;
                QuantityString = string.Empty;
            }
            else
                QuantityString = count;
            DragDropBackgroundNode.IsVisible = container == InventoryType.KeyItems && item.ItemId == 0;
            IsClickable = item.HasItem;
            IsDraggable = IsClickable && DragType != DragDropType.Nothing;
            Payload = new DragDropPayload { Type = DragType, Int1 = (int)container, Int2 = item.Slot, ReferenceIndex = item.Slot };
        }
    }
}
