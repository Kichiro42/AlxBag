using KamiToolKit;
using KamiToolKit.Nodes;
using KamiToolKit.Premade.Node.Simple;
using System.Numerics;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace SphereBag.Windows;

/// <summary>Scrolls native inventory slots inside a clipped viewport.</summary>
internal sealed unsafe class NativeInventoryScrollArea : SimpleComponentNode
{
    private const float ScrollBarWidth = 8;
    private readonly ScrollBarNode scrollBar;
    private readonly CollisionNode wheelCollision;
    private readonly ResNode clip;

    public SimpleComponentNode ContentNode { get; }
    public int ScrollPosition
    {
        get => scrollBar.ScrollPosition;
        set => scrollBar.ScrollPosition = value;
    }
    public float ViewportHeight => Height;
    public event Action<int>? ViewportChanged;

    public NativeInventoryScrollArea(Vector2 position, Vector2 size)
    {
        // Keep the wheel collision beside the clip. A component at the clip
        // boundary can prevent FFXIV from handing the item to a hotbar.
        var viewportSize = new Vector2(size.X - 2 * ScrollBarWidth, size.Y);
        wheelCollision = new CollisionNode { Size = viewportSize };
        wheelCollision.AttachNode(this);

        clip = new ResNode
        {
            Size = viewportSize,
            NodeFlags = NodeFlags.Clip | NodeFlags.EmitsEvents | NodeFlags.Visible,
        };
        clip.AttachNode(this);

        ContentNode = new SimpleComponentNode { Size = viewportSize };
        ClipHitTargets(ContentNode);
        ContentNode.AttachNode(clip);

        scrollBar = new ScrollBarNode
        {
            Position = new Vector2(size.X - ScrollBarWidth, 0),
            Size = new Vector2(ScrollBarWidth, size.Y),
            HideWhenDisabled = true,
            ScrollSpeed = 24,
        };
        scrollBar.AttachNode(this);
        scrollBar.ContentNode = ContentNode;
        scrollBar.ContentCollisionNode = wheelCollision;
        // ValueUpdate fires before ScrollPosition is committed. Forward the
        // pending value supplied by KamiToolKit.
        scrollBar.OnValueChanged = position => ViewportChanged?.Invoke(position);

        NodeBase[] wheelEventNodes = [clip, wheelCollision, ContentNode];
        foreach (AtkResNode* node in wheelEventNodes)
            node->AtkEventManager.RegisterEvent(AtkEventType.MouseWheel, 5, null, wheelCollision, scrollBar, false);

        Position = position;
        Size = size;
    }

    public void SetViewportGeometry(Vector2 position, Vector2 size)
    {
        Position = position;
        Size = size;
        var viewportSize = new Vector2(size.X - 2 * ScrollBarWidth, size.Y);
        wheelCollision.Size = viewportSize;
        clip.Size = viewportSize;
        ContentNode.Width = viewportSize.X;
        scrollBar.Position = new Vector2(size.X - ScrollBarWidth, 0);
        scrollBar.Size = new Vector2(ScrollBarWidth, size.Y);
        scrollBar.UpdateScrollParams();
    }

    public void SetContentHeight(float height)
    {
        ContentNode.Height = height;
        scrollBar.UpdateScrollParams();
        ViewportChanged?.Invoke(scrollBar.ScrollPosition);
    }

    internal static void ClipHitTargets(ComponentNode component)
    {
        // Both the component and its collision node can be used for mouse hit testing.
        component.Node->AtkResNode.IsCollisionClipped = true;
        component.CollisionNode.Node->AtkResNode.IsCollisionClipped = true;
    }
}
