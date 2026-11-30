using System.Numerics;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Classes;
using KamiToolKit.Enums;
using KamiToolKit.Nodes;
using KamiToolKit.Premade.Node.Simple;

namespace SphereBag.Windows;

/// <summary>A native bottom-right-only resize handle.</summary>
internal sealed unsafe class NativeResizeHandle : SimpleComponentNode
{
    private readonly ViewportEventListener dragEvents;
    private readonly Action<Vector2> resize;
    private readonly Action complete;
    private Vector2 previousMousePosition;
    private bool isDragging;

    public NativeResizeHandle(Action<Vector2> resize, Action complete)
    {
        this.resize = resize;
        this.complete = complete;
        Size = new Vector2(20, 20);

        var image = new SimpleImageNode
        {
            Position = new Vector2(2, 2),
            Size = new Vector2(16, 16),
            TexturePath = "ui/uld/ChatLog.tex",
            TextureCoordinates = new Vector2(32, 34),
            TextureSize = new Vector2(18, 18),
            WrapMode = WrapMode.Tile,
            ImageNodeFlags = ImageNodeFlags.FlipV,
        };
        image.AttachNode(this);

        dragEvents = new ViewportEventListener(OnDragEvent);
        AddEvent(AtkEventType.MouseDown, BeginResize);
    }

    protected override void Dispose(bool disposing, bool isNativeDestructor)
    {
        if (disposing) dragEvents.Dispose();
        base.Dispose(disposing, isNativeDestructor);
    }

    private void BeginResize(AtkEventListener* _, AtkEventType __, int ___, AtkEvent* atkEvent, AtkEventData* data)
    {
        if (isDragging || data == null) return;
        isDragging = true;
        previousMousePosition = new Vector2(data->MouseData.PosX, data->MouseData.PosY);
        dragEvents.AddEvent(AtkEventType.MouseMove, &Node->AtkResNode);
        dragEvents.AddEvent(AtkEventType.MouseUp, &Node->AtkResNode);
        atkEvent->SetEventIsHandled(true);
    }

    private void OnDragEvent(AtkEventListener* _, AtkEventType eventType, int __, AtkEvent* atkEvent, AtkEventData* data)
    {
        if (!isDragging || data == null) return;
        if (eventType == AtkEventType.MouseMove)
        {
            var mousePosition = new Vector2(data->MouseData.PosX, data->MouseData.PosY);
            resize(mousePosition - previousMousePosition);
            previousMousePosition = mousePosition;
            atkEvent->SetEventIsHandled(true);
        }
        else if (eventType == AtkEventType.MouseUp)
        {
            isDragging = false;
            dragEvents.RemoveEvent(AtkEventType.MouseMove);
            dragEvents.RemoveEvent(AtkEventType.MouseUp);
            complete();
            atkEvent->SetEventIsHandled(true);
        }
    }
}
