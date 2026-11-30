using System.Numerics;
using KamiToolKit.Enums;
using KamiToolKit.Nodes;
using KamiToolKit.Premade.Node.Simple;
using AtkNodeFlags = FFXIVClientStructs.FFXIV.Component.GUI.NodeFlags;

namespace SphereBag.Windows;

internal sealed class NativeInventoryItemSlot : DragDropNode
{
    private SimpleImageNode? recentGlow;
    private bool recent;
    private bool hovered;

    public void SetRecent(bool marked)
    {
        recent = marked;
        if (marked && recentGlow is null)
        {
            var nativeGlow = IconNode.IconExtras.HoveredBorderImageNode;
            recentGlow = new SimpleImageNode
            {
                NodeId = 30,
                TexturePath = "ui/uld/IconA_Frame.tex",
                TextureCoordinates = new Vector2(240, 0),
                TextureSize = new Vector2(72),
                Position = nativeGlow.Position,
                Size = nativeGlow.Size,
                WrapMode = WrapMode.Tile,
                MultiplyColor = new Vector3(0.35f, 1, 0.55f),
                NodeFlags = AtkNodeFlags.Enabled,
            };
            recentGlow.AttachNode(IconNode.IconExtras);
        }
        RefreshGlow();
    }

    public void SetHovered(bool value)
    {
        if (hovered == value) return;
        hovered = value;
        RefreshGlow();
    }

    private void RefreshGlow()
    {
        if (recentGlow is not null)
            recentGlow.IsVisible = recent && !hovered;
    }
}
