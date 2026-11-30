using KamiToolKit;
using KamiToolKit.Nodes;
using KamiToolKit.Premade.Node.Simple;
using KamiToolKit.Classes;
using System.Numerics;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace SphereBag.Windows;

internal sealed class NativeCategorySidebar : SimpleComponentNode
{
    private const float ScrollBarWidth = 8;
    private readonly CollisionNode wheelCollision;
    private readonly ResNode clip;
    private readonly SimpleComponentNode content;
    private readonly ScrollBarNode scrollBar;
    private readonly TextNode heading;
    private readonly List<ListButtonNode> rows = [];
    private readonly TextButtonNode addCategory;
    private readonly TextNode help;
    private readonly Action<string> select;
    private IReadOnlyList<(string Id, string Label)> currentOptions = [];

    public NativeCategorySidebar(Action<string> select, Action addCategory)
    {
        this.select = select;

        wheelCollision = new CollisionNode();
        wheelCollision.AttachNode(this);
        clip = new ResNode
        {
            NodeFlags = NodeFlags.Clip | NodeFlags.EmitsEvents | NodeFlags.Visible,
        };
        clip.AttachNode(this);
        content = new SimpleComponentNode();
        NativeInventoryScrollArea.ClipHitTargets(content);
        content.AttachNode(clip);
        scrollBar = new ScrollBarNode
        {
            HideWhenDisabled = true,
            ScrollSpeed = 22,
        };
        scrollBar.AttachNode(this);
        scrollBar.ContentNode = content;
        scrollBar.ContentCollisionNode = wheelCollision;

        NodeBase[] wheelEventNodes = [clip, wheelCollision, content];
        unsafe
        {
            foreach (AtkResNode* node in wheelEventNodes)
                node->AtkEventManager.RegisterEvent(AtkEventType.MouseWheel, 5, null, wheelCollision, scrollBar, false);
        }

        heading = new TextNode { Position = new Vector2(6, 0), Size = new Vector2(150, 22), String = "CATEGORIES" };
        heading.AttachNode(content);
        this.addCategory = new TextButtonNode
        {
            Position = new Vector2(4, 0),
            Size = new Vector2(118, 26),
            String = "+ Category",
            OnClick = addCategory,
        };
        this.addCategory.AttachNode(content);
        help = new TextNode
        {
            Position = new Vector2(6, 0),
            Size = new Vector2(148, 64),
            TextFlags = TextFlags.WordWrap | TextFlags.MultiLine,
            String = "Custom rules and category order are available in Settings.",
        };
        help.AttachNode(content);
    }

    public void SetViewportSize(Vector2 size)
    {
        Size = size;
        var contentWidth = Math.Max(1, size.X - ScrollBarWidth - 2);
        var viewportSize = new Vector2(contentWidth, Math.Max(1, size.Y));
        wheelCollision.Size = viewportSize;
        clip.Size = viewportSize;
        content.Width = contentWidth;
        heading.Width = Math.Max(1, contentWidth - 8);
        foreach (var row in rows) row.Width = Math.Max(1, contentWidth - 4);
        addCategory.Width = Math.Min(118, Math.Max(1, contentWidth - 8));
        help.Width = Math.Max(1, contentWidth - 8);
        scrollBar.Position = new Vector2(size.X - ScrollBarWidth, 0);
        scrollBar.Size = new Vector2(ScrollBarWidth, size.Y);
        scrollBar.UpdateScrollParams();
    }

    public void Update(IReadOnlyList<(string Id, string Label)> options, string selected)
    {
        currentOptions = options;
        while (rows.Count < options.Count)
        {
            var row = new ListButtonNode { Size = new Vector2(158, 22) };
            row.OnClick = () =>
            {
                var index = rows.IndexOf(row);
                if (index >= 0 && index < currentOptions.Count) select(currentOptions[index].Id);
            };
            row.AttachNode(content);
            rows.Add(row);
        }
        for (var index = 0; index < rows.Count; index++)
        {
            var visible = index < options.Count;
            rows[index].IsVisible = visible;
            if (!visible) continue;
            rows[index].Position = new Vector2(2, 22 + index * 22);
            rows[index].String = options[index].Label;
            rows[index].Selected = options[index].Id == selected;
        }
        var bottom = 26 + options.Count * 22;
        addCategory.Position = new Vector2(4, bottom);
        help.Position = new Vector2(6, bottom + 30);
        content.Height = bottom + 98;
        scrollBar.UpdateScrollParams();
    }
}
