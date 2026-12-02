using System.Numerics;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Nodes;
using SphereBag.Core;

namespace SphereBag.Windows;

internal sealed class NativeInventorySourceDropDown : DropDownNode<EnumButtonListNode<InventorySource>, InventorySource>
{
    private readonly Dictionary<InventorySource, CheckboxNode> checkboxes = [];

    internal NativeInventorySourceDropDown(Action<InventorySource, bool> toggle)
    {
        Size = new Vector2(190, 30);
        var sources = Enum.GetValues<InventorySource>();
        const int rowHeight = 24;
        OptionListNode.Height = sources.Length * rowHeight + 16;
        // The stock list sizes its clip when it builds rows. We supply the checkbox rows ourselves.
        OptionListNode.ContainerNode.Size = OptionListNode.Size;
        OptionListNode.ScrollBarNode.IsVisible = false;
        OptionListNode.ContainerNode.RemoveEvent(AtkEventType.MouseWheel);
        DropDownFocusCollisionNode.RemoveEvent(AtkEventType.MouseWheel);

        for (var index = 0; index < sources.Length; index++)
        {
            var source = sources[index];
            var checkbox = new CheckboxNode
            {
                Position = new Vector2(8, 8 + rowHeight * index),
                String = NativeInventoryWindow.SourceLabel(source),
                Size = new Vector2(OptionListNode.ContainerNode.Width - 8, rowHeight),
                OnClick = enabled =>
                {
                    toggle(source, enabled);
                    UpdateLabel(source);
                },
            };
            checkbox.AttachNode(OptionListNode.ContainerNode);
            checkboxes.Add(source, checkbox);
        }
        UpdateLabel(default);
    }

    internal void SetSelection(IReadOnlySet<InventorySource> enabled)
    {
        foreach (var (source, checkbox) in checkboxes)
        {
            var selected = enabled.Contains(source);
            if (checkbox.IsChecked != selected) checkbox.IsChecked = selected;
        }
        UpdateLabel(default);
    }

    protected override void UpdateLabel(InventorySource _) =>
        LabelNode.String = $"Sources ({checkboxes.Values.Count(checkbox => checkbox.IsChecked)})";
}
