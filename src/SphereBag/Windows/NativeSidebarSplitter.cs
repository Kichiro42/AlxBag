using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Classes;
using KamiToolKit.Nodes;
using KamiToolKit.Premade.Node.Simple;

namespace SphereBag.Windows;

/// <summary>Native draggable divider between the category sidebar and inventory.</summary>
internal sealed unsafe class NativeSidebarSplitter : SimpleComponentNode
{
    private readonly ViewportEventListener dragEvents;
    private readonly VerticalLineNode line;
    private readonly Action<float> move;
    private readonly Action complete;
    private float previousMouseX;
    private bool isDragging;

    public NativeSidebarSplitter(Action<float> move, Action complete)
    {
        this.move = move;
        this.complete = complete;
        line = new VerticalLineNode { Position = new(3, 0), Width = 2 };
        line.AttachNode(this);
        dragEvents = new ViewportEventListener(OnDragEvent);
        AddEvent(AtkEventType.MouseDown, BeginDrag);
    }

    public void SetGeometry(System.Numerics.Vector2 position, float height)
    {
        Position = position;
        Size = new(8, height);
        line.Height = height;
    }

    protected override void Dispose(bool disposing, bool isNativeDestructor)
    {
        if (disposing) dragEvents.Dispose();
        base.Dispose(disposing, isNativeDestructor);
    }

    private void BeginDrag(AtkEventListener* _, AtkEventType __, int ___, AtkEvent* atkEvent, AtkEventData* data)
    {
        if (isDragging || data == null) return;
        isDragging = true;
        previousMouseX = data->MouseData.PosX;
        dragEvents.AddEvent(AtkEventType.MouseMove, &Node->AtkResNode);
        dragEvents.AddEvent(AtkEventType.MouseUp, &Node->AtkResNode);
        atkEvent->SetEventIsHandled(true);
    }

    private void OnDragEvent(AtkEventListener* _, AtkEventType eventType, int __, AtkEvent* atkEvent, AtkEventData* data)
    {
        if (!isDragging || data == null) return;
        if (eventType == AtkEventType.MouseMove)
        {
            var mouseX = data->MouseData.PosX;
            move(mouseX - previousMouseX);
            previousMouseX = mouseX;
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
