# Native inventory UI research notes

## Scope

Research for replacing SphereBag's ImGui-rendered item presentation with FFXIV native addon nodes and game-owned item drag/drop. The reference inventory plugin and KamiToolKit checkouts listed in the Rebuild Plan were reviewed before implementation. See [Third-party notices](../THIRD-PARTY-NOTICES.md#native-inventory-implementation-reference) for the upstream source.

## Verified from KamiToolKit source

- `UI/Nodes/ComponentNode/DragDropNode.cs` wraps FFXIV's `AtkComponentDragDrop`.
- The native drag-begin event writes the node's `DragDropPayload` to the game's drag interface. Native insert events call `OnPayloadAccepted` with the incoming game payload. The game owns the drag icon and component-level drag visuals.
- A `DragDropNode` creates its child icon and event wiring in its constructor. The node should receive its fixed `Size` at construction, before attachment; do not resize these component nodes during per-frame drawing.
- The reference plugin's KamiToolKit submodule exposes `KamiToolKit.Classes.RentedAtkValues`. SphereBag uses a stack-allocated four-value `AtkValue` buffer for the corresponding game item-move call because the 3.0.16 package API lacks that helper.

## Verified from the reference inventory plugin source

- `Nodes/Inventory/InventoryCategoryNode.cs` maps real item slots through `ItemOrderModule` into UI container IDs and a reference index before setting a native node payload.
- Its local `InventoryTypeExtensions.cs` defines bag UI container IDs 48–51 and a 35-slot UI page size. The display index is `page * 35 + visualSlot`.
- `Helpers/InventoryMoveHelper.cs` routes occupied-slot drops through `RaptureAtkModule.HandleItemMove`; its direct-move path uses `InventoryManager.MoveItemSlot`.
- `Addons/InventoryAddonBase.cs` and the native category nodes keep components attached to the native addon tree, rather than drawing item textures in an overlay.

## Current SphereBag implementation

- `NativeInventoryWindow` creates 140 fixed-size native `DragDropNode`s for the four standard bag pages.
- Occupied slots receive native icon, HQ folder, quantity, tooltip, and a live sorter-derived payload. Item drags use the native component and the game's payload/reference scheme.
- Native drop handling now rejects non-item and incomplete sorter payloads, validates source and occupied-target snapshots against live inventory immediately before the move, requests a refresh after drag completion, and routes outside-window discards through the game's confirmation flow after revalidating the source slot. Manual in-game checks remain pending in `docs/IN_GAME_TESTS.md`.
- The native inventory window now has KamiToolKit text search, a source dropdown (individual sources or all configured sources), and a category dropdown driven by `Organizer`. Non-bag sources are displayed with non-draggable native icons pending their interaction migration.
- Drops onto occupied bag slots use the game's `HandleItemMove` flow. Drops onto empty bag slots use `MoveItemSlot` after checking that the destination is still empty. Inventory refresh is requested afterward.
- This code compiles, but item movement and drag appearance still require manual in-game verification. No live drag/drop behavior is claimed as verified yet.

## Hotbar drop investigation

- The failing native drag reached `_ActionBar05` with `Item`, UI container 49, slot 6, and reference 41. The icon in the game's inventory array matched the dragged icon with the HQ offset.
- A direct save fallback was tried. The reported hotbar drops ended without passing its input and target checks, so it was removed.
- The installed reference plugin's 1.0.0.5 DLL identifies commit `368bd4677b16594d9d4624efc8269ada7408d4f5`, which matches the local reference source. Its installed KamiToolKit DLL identifies `ff7332e3ca9b396fb6bc8efca069505a31820731`, which predates SphereBag's former 3.0.16 dependency. The older component base leaves the game's component virtual table in place, whereas 3.0.16 wraps it.
- During the investigation, a developer build recorded a main-bag drag from each addon through the same FFXIV drag manager. The trace captured the source payload, ancestry, final mouse state and hotbar target. It resolved the source from the native component or the previously hovered window.
- The side-by-side trace showed identical payloads and an unlocked `_ActionBar05` slot 5 for both drags. The reference plugin used separate native components for a category and its item grid, with local slot node IDs. SphereBag now uses that structure. Slots remain attached to their grids and are rebound after the game ends a drag.
- A subsequent failed SphereBag attempt confirmed the new component ancestry and local slot IDs at runtime. The user confirmed that the comparison build using the KamiToolKit binary shipped with the reference plugin placed the item on the hotbar. The regular build now compiles KamiToolKit from that binary's upstream revision and includes the corresponding assets and licenses.
- The user also confirmed that hotbar drops work with the regular source build. Its log shows the native window opening, item drags, and a discard confirmation request.

## Key item interactions

- The installed client structs describe the hotbar's `KeyItem` drag type as a physical index into the `KeyItems` container. The game resolves it to an `EventItem` when assigned to a hotbar. SphereBag resolves the drag type with `UIGlobals.GetHotbarSlotTypeFromDragDropType`.
- Key item icons use the same drag component and resource-node clipping as regular inventory slots. Their clicks and drags use the physical slot even when the displayed grid places occupied slots first.

## Crystal inventory symbols

- The installed `ui/uld/InventoryEvent.uld` references the six element symbols and three tier symbols in `ui/uld/Inventory.tex`. Element parts are 40 × 32 at X 0, and tier parts are 48 × 48 at X 40. The elemental texture order is Fire, Wind, Lightning, Ice, Earth, Water. SphereBag reads the texture from the game client when drawing its crystal tables.
