using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;

namespace AlxBag.Windows;

/// <summary>Keeps the inventory visible while native game UI owns input.</summary>
internal abstract class NativeAwareWindow(string name, Plugin plugin) : Window(name)
{
    private ImGuiWindowFlags? previousFlags;
    private bool previousCollision;
    private bool previousCloseHotkey;
    private bool previousBlur;

    public override void PreDraw()
    {
        if (plugin.IsNativeInteractionActive)
        {
            if (previousFlags is null)
            {
                previousFlags = Flags;
                previousCollision = InhibitAtkCollision;
                previousCloseHotkey = RespectCloseHotkey;
                previousBlur = AllowBackgroundBlur;
            }
            Flags |= ImGuiWindowFlags.NoInputs;
            InhibitAtkCollision = false;
            RespectCloseHotkey = false;
            AllowBackgroundBlur = false;
        }
        else if (previousFlags is { } flags)
        {
            Flags = flags;
            InhibitAtkCollision = previousCollision;
            RespectCloseHotkey = previousCloseHotkey;
            AllowBackgroundBlur = previousBlur;
            previousFlags = null;
        }
    }

    protected void ApplyNativeInputInheritance() =>
        ImGuiP.GetCurrentWindow().InheritNoInputs = plugin.IsNativeInteractionActive || IsClickthrough;
}
