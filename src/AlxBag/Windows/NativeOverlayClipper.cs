using System.Numerics;
using System.Runtime.InteropServices;
using AlxBag.Core;
using AlxBag.Services;
using Dalamud.Bindings.ImGui;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace AlxBag.Windows;

/// <summary>Leaves native menus and the mouse-relative drag preview unobscured.</summary>
internal sealed class NativeOverlayClipper(IGameGui gui)
{
    private readonly List<Vector4> holes = [];
    private readonly List<ImDrawCmd> replacement = [];
    private List<Vector4> pieces = [];
    private List<Vector4> nextPieces = [];
    private Vector4? previousPreview;

    public unsafe void Apply(string mainName, string retainerName, string configName, IEnumerable<string> nativeAddons, NativeItemDrag drag)
    {
        holes.Clear();
        foreach (var name in nativeAddons) AddBounds(name);
        // Unlike menus, the drag preview's addon frame stays at (0,0). Use the
        // exact grab offset that started this drag and ImGui's desktop mouse point.
        if (drag.TryGetPreviewBounds(ImGui.GetMousePos(), out var preview))
        {
            holes.Add(preview);
            // The game renders before ImGui samples this frame's mouse position.
            // Retain the preceding frame too, so rapid motion cannot cover its icon.
            if (previousPreview is { } previous && previous != preview) holes.Add(previous);
            previousPreview = preview;
        }
        else previousPreview = null;
        if (holes.Count == 0) return;

        var context = ImGui.GetCurrentContext();
        for (var i = 0; i < context.Windows.Size; i++)
        {
            var window = context.Windows[i];
            if (!window.Active) continue;
            var root = window.RootWindow;
            var name = Marshal.PtrToStringUTF8((nint)root.Name);
            if (name != mainName && name != retainerName && name != configName) continue;
            Clip(window.DrawList);
        }
    }

    private unsafe void AddBounds(string name)
    {
        var addon = gui.GetAddonByName(name);
        if (!addon.IsVisible) return;
        var unit = (AtkUnitBase*)addon.Address;
        var width = unit->GetScaledWidth(true);
        var height = unit->GetScaledHeight(true);
        if (width <= 0 || height <= 0) return;
        var origin = ImGui.GetMainViewport().Pos;
        holes.Add(new(origin.X + unit->X - 3, origin.Y + unit->Y - 3,
            origin.X + unit->X + width + 3, origin.Y + unit->Y + height + 3));
    }

    private unsafe void Clip(ImDrawListPtr drawList)
    {
        replacement.Clear();
        ref var commands = ref drawList.CmdBuffer;
        for (var index = 0; index < commands.Size; index++)
        {
            var command = commands.Data[index];
            if (command.UserCallback != null || command.ElemCount == 0)
            {
                replacement.Add(command);
                continue;
            }
            pieces.Clear();
            pieces.Add(command.ClipRect);
            foreach (var hole in holes)
            {
                nextPieces.Clear();
                foreach (var rect in pieces) RectangleClipping.Subtract(rect, hole, nextPieces);
                (pieces, nextPieces) = (nextPieces, pieces);
                if (pieces.Count == 0) break;
            }
            foreach (var piece in pieces)
            {
                var clipped = command;
                clipped.ClipRect = piece;
                replacement.Add(clipped);
            }
        }
        if (replacement.Count == 0) replacement.Add(default);
        commands.Resize(replacement.Count);
        for (var index = 0; index < replacement.Count; index++) commands.Data[index] = replacement[index];
    }
}
