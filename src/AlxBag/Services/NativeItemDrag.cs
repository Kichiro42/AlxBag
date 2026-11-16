using AlxBag.Core;
using System.Numerics;
using System.Runtime.InteropServices;
using Dalamud.Game.Inventory;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace AlxBag.Services;

/// <summary>
/// Hands an explicitly initiated mouse drag to a real game inventory component.
/// The game supplies its original item payload, including quality and slot identity,
/// and handles hotbar acceptance, locking, dropping and cancellation itself.
/// </summary>
public sealed class NativeItemDrag : IDisposable
{
    // Names declared by the client structs' AddonInventoryGrid. The selected layout
    // exposes one, two or four grids. ReferenceIndex is a visual position in the
    // game's ItemOrderModule, not a physical inventory slot or a payload identity.
    private static readonly string[] GridNames =
        ["InventoryGrid", "InventoryGrid0", "InventoryGrid1", "InventoryGrid0E", "InventoryGrid1E", "InventoryGrid2E", "InventoryGrid3E"];

    private readonly IGameInventory inventory;
    private readonly IGameGui gui;
    private readonly IClientState client;
    private readonly IFramework framework;
    private readonly IPluginLog log;
    private volatile bool disposed;
    private volatile bool pending;
    private volatile bool dragging;
    private int requestSequence;
    private long pendingDeadline;
    private Task<bool>? queuedRequest;
    private Vector2 previewGrabOffset;
    private Vector2 previewSize;

    public NativeItemDrag(IGameInventory inventory, IGameGui gui, IClientState client,
        IFramework framework, IPluginLog log)
    {
        this.inventory = inventory;
        this.gui = gui;
        this.client = client;
        this.framework = framework;
        this.log = log;
        framework.Update += OnUpdate;
    }

    /// <summary>Includes a queued handoff so ImGui can release its capture immediately.</summary>
    public bool IsActive => pending || dragging;
    public string? Error { get; private set; }

    public bool TryGetPreviewBounds(Vector2 mouseScreenPosition, out Vector4 bounds)
    {
        bounds = default;
        if (!dragging) return false;
        return DragPreviewGeometry.TryGetBounds(mouseScreenPosition, previewGrabOffset, previewSize, out bounds);
    }

    /// <summary>Call once after the left-button drag threshold, while it is still held.</summary>
    public bool TryBegin(InventoryEntry entry)
    {
        if (disposed || IsActive)
            return false;
        Error = null;
        if (entry.Source != InventorySource.Bags)
            return Fail("Ziehen in die Hotbar ist derzeit für Gegenstände in den normalen Taschen verfügbar.");

        var requestId = Interlocked.Increment(ref requestSequence);
        pendingDeadline = Environment.TickCount64 + 2000;
        pending = true;
        try
        {
            // Always leave a draw frame for the caller to clear ImGui's active
            // widget and mouse capture before the game inspects its mouse input.
            queuedRequest = framework.RunOnTick(() => BeginNow(entry, requestId), delayTicks: 2);
            return true;
        }
        catch (Exception ex)
        {
            Interlocked.Increment(ref requestSequence);
            log.Error(ex, "AlxBag could not queue the native inventory drag.");
            return Fail("Das Ziehen konnte nicht an das Spiel übergeben werden. Details unter /xllog.");
        }
    }

    private unsafe bool BeginNow(InventoryEntry entry, int requestId)
    {
        // Logout/unload invalidates queued requests, including ones whose callback
        // would otherwise run after another request has been created.
        if (disposed || requestId != Volatile.Read(ref requestSequence))
            return false;
        try
        {
            if (!client.IsLoggedIn || !InventoryContainers.BelongsTo(entry.Source, entry.Container) ||
                !InventoryContainers.IsLoaded(entry.Container))
                return Fail("Diese Tasche ist gerade nicht geladen.");

            var stage = AtkStage.Instance();
            var input = UIInputData.Instance();
            if (stage == null || input == null)
                return Fail("Die Spieloberfläche ist gerade nicht verfügbar.");
            if (stage->DragDropManager.IsDragging)
                return Fail("Das Spiel führt bereits einen Ziehvorgang aus.");

            // The queued request must never turn a released click into a new drag.
            // Dalamud may have filtered the game's cursor state while ImGui owned
            // the original press. Check the actual held button, not that stale state.
            if (!IsPrimaryMouseDown())
                return Fail("Die Maustaste wurde vor der Übergabe an das Spiel losgelassen. Bitte erneut ziehen.");

            if (!IsCurrentSlot(entry))
                return Fail("Der Inventarplatz hat sich geändert. Bitte nach der Aktualisierung erneut ziehen.");

            var source = FindNativeSlot(entry);
            if (source == null)
                return Fail("Öffne das normale Spielinventar und die Seite mit diesem Gegenstand. In der erweiterten Ansicht sind alle vier Taschen gleichzeitig verfügbar.");
            if ((source->Flags & DragDropFlag.Locked) != 0)
                return Fail("Dieser Inventarplatz ist für das Ziehen gesperrt.");

            var manager = &stage->DragDropManager;
            // The native preview computes its grab offset against the original
            // component's screen position. The press happened in AlxBag instead;
            // initialize a small grab offset at the real component, rather than
            // treating the distance between the two windows as an icon offset.
            float sourceX = 0, sourceY = 0;
            source->AtkDragDropInterface.GetScreenPosition(&sourceX, &sourceY);
            if (!float.IsFinite(sourceX) || !float.IsFinite(sourceY))
                return Fail("Die Position des ursprünglichen Inventarsymbols ist nicht verfügbar.");
            // Grab near the lower-right corner so the preview sits NW of the
            // cursor hotspot without leaving a large gap around the game cursor.
            var sourceNode = source->AtkDragDropInterface.ComponentNode;
            var width = sourceNode == null ? 48f : sourceNode->AtkResNode.Width * sourceNode->AtkResNode.GetScaleX();
            var height = sourceNode == null ? 48f : sourceNode->AtkResNode.Height * sourceNode->AtkResNode.GetScaleY();
            width = float.IsFinite(width) ? Math.Clamp(width, 32, 192) : 48;
            height = float.IsFinite(height) ? Math.Clamp(height, 32, 192) : 48;
            var anchorX = (short)Math.Clamp(sourceX + width - 4, short.MinValue, short.MaxValue);
            var anchorY = (short)Math.Clamp(sourceY + height - 4, short.MinValue, short.MaxValue);
            previewGrabOffset = new(anchorX - sourceX, anchorY - sourceY);
            previewSize = new(width, height);
            source->AtkDragDropInterface.DragStartX = anchorX;
            source->AtkDragDropInterface.DragStartY = anchorY;
            // Let the original component populate the game's payload through its
            // owning addon's DragDropBegin event before the manager starts dragging.
            // Starting the manager alone could reuse the previous shared payload.
            var mouse = new AtkEventData.AtkMouseData
            {
                PosX = anchorX,
                PosY = anchorY,
                ButtonId = 0,
            };
            source->BeginDragDrop(&mouse);
            if (!manager->IsDragging)
                return Fail("Das Spiel hat den Ziehvorgang nicht gestartet. Bitte prüfe den Inventarplatz und die Hotbar-Sperre.");

            manager->DragStartX = anchorX;
            manager->DragStartY = anchorY;

            // This gesture started with a held mouse button, never click-to-pick-up.
            manager->ReclickToDrop = false;
            log.Information("AlxBag hotbar drag started: item={Item} HQ={Hq} source={Container}/{Slot} display={Index}",
                entry.ItemId, entry.IsHq, entry.Container, entry.Slot,
                source->AtkDragDropInterface.DragDropReferenceIndex);

            dragging = true;
            pending = false;
            return true;
        }
        catch (Exception ex)
        {
            log.Error(ex, "AlxBag could not start the native inventory drag.");
            return Fail("Das Ziehen ins Spiel konnte nicht gestartet werden. Details unter /xllog.");
        }
    }

    private bool IsCurrentSlot(InventoryEntry entry)
    {
        foreach (ref readonly var current in inventory.GetInventoryItems((GameInventoryType)entry.Container))
        {
            if (current.InventorySlot != entry.Slot) continue;
            return !current.IsEmpty && current.BaseItemId == entry.ItemId &&
                   current.IsHq == entry.IsHq && current.IsCollectable == entry.IsCollectable &&
                   current.Quantity == entry.Quantity;
        }
        return false;
    }

    private unsafe AtkComponentDragDrop* FindNativeSlot(InventoryEntry entry)
    {
        var order = ItemOrderModule.Instance();
        var sorter = order == null ? null : order->InventorySorter;
        if (sorter == null || sorter->Items.LongCount is <= 0 or > 140 ||
            (sorter->SortFunctionIndex >= 0 && sorter->PercentComplete < 100)) return null;
        foreach (var name in GridNames)
        {
            if (!gui.GetAddonByName(name).IsVisible) continue;
            var grid = gui.GetAddonByName<AddonInventoryGrid>(name);
            if (grid == null) continue;
            foreach (var candidate in grid->Slots)
            {
                var component = candidate.Value;
                if (component == null || component->AtkDragDropInterface.DragDropType != DragDropType.Item)
                    continue;
                var index = component->AtkDragDropInterface.DragDropReferenceIndex;
                if (index < 0 || index >= sorter->Items.LongCount) continue;
                var mapped = sorter->Items[index].Value;
                if (mapped == null || mapped->Page >= 4 || mapped->Slot >= 35) continue;
                if ((int)sorter->InventoryType + mapped->Page == entry.Container && mapped->Slot == entry.Slot)
                    return component;
            }
        }
        return null;
    }

    private unsafe void OnUpdate(IFramework _)
    {
        if (!client.IsLoggedIn)
        {
            if (pending || dragging) Interlocked.Increment(ref requestSequence);
            pending = false;
            dragging = false;
            queuedRequest = null;
            return;
        }
        if (pending && (Environment.TickCount64 >= pendingDeadline ||
                        queuedRequest is { IsCanceled: true } or { IsFaulted: true }))
        {
            Interlocked.Increment(ref requestSequence);
            if (queuedRequest?.Exception is { } exception)
                log.Error(exception, "AlxBag's queued native drag did not complete.");
            queuedRequest = null;
            Fail("Die Übergabe an das Spiel wurde unterbrochen. Bitte erneut ziehen.");
        }
        if (!dragging) return;
        var stage = AtkStage.Instance();
        // The manager may swap its internal interface while crossing targets.
        // Keep input handed to the game until the native operation actually ends.
        if (stage == null || !stage->DragDropManager.IsDragging)
            dragging = false;
    }

    private bool Fail(string message)
    {
        log.Warning("AlxBag hotbar drag: {Reason}", message);
        Error = message;
        pending = false;
        return false;
    }

    private static bool IsPrimaryMouseDown() =>
        (GetAsyncKeyState(GetSystemMetrics(23) == 0 ? 0x01 : 0x02) & 0x8000) != 0;

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern short GetAsyncKeyState(int virtualKey);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern int GetSystemMetrics(int index);

    public unsafe void LogDiagnostics()
    {
        if (disposed || !client.IsLoggedIn) return;
        try
        {
            var order = ItemOrderModule.Instance();
            var sorter = order == null ? null : order->InventorySorter;
            if (sorter == null) return;
            log.Information("AlxBag inventory display order: base={Base} count={Count} sort={Sort} complete={Complete}",
                sorter->InventoryType, sorter->Items.LongCount, sorter->SortFunctionIndex, sorter->PercentComplete);
            foreach (var name in GridNames)
            {
                var addon = gui.GetAddonByName(name);
                if (!addon.IsVisible) continue;
                var grid = gui.GetAddonByName<AddonInventoryGrid>(name);
                if (grid == null) continue;
                var count = 0;
                foreach (var candidate in grid->Slots)
                {
                    var component = candidate.Value;
                    if (component == null) continue;
                    var index = component->AtkDragDropInterface.DragDropReferenceIndex;
                    var mapped = index >= 0 && index < sorter->Items.LongCount ? sorter->Items[index].Value : null;
                    log.Information("AlxBag drag source {Grid} index={Index} type={Type} flags={Flags} physical={Page}/{Slot}",
                        name, index,
                        component->AtkDragDropInterface.DragDropType, component->Flags,
                        mapped == null ? -1 : mapped->Page, mapped == null ? -1 : mapped->Slot);
                    if (++count == 4) break;
                }
            }
        }
        catch (Exception ex) { log.Warning(ex, "AlxBag could not inspect native drag sources."); }
    }

    public void Dispose()
    {
        disposed = true;
        Interlocked.Increment(ref requestSequence);
        framework.Update -= OnUpdate;
        pending = false;
        // The native drag only references the game's own component, so it can finish
        // normally after unload without any plugin-owned native pointer or callback.
        dragging = false;
    }
}
