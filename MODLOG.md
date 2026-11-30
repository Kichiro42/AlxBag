# Retainer drag investigation

## Confirmed findings

- SphereBag's current native drag path is built around normal `InventoryGrid` components and `ItemOrderModule.InventorySorter`.
- Public Dalamud plugin code identifies the retainer inventory through `RetainerGrid0` / `RetainerGrid1` and `InventoryRetainer` rather than the normal inventory grid names.
- `RetainerItemTransferList` is a transfer dialog, not the item grid itself.
- The current `NativeItemDrag` implementation explicitly rejects `InventorySource.Retainer`; allowing it without a retainer-specific slot lookup would be unsafe.
- FFXIVClientStructs contains dedicated `AddonInventoryRetainer` (`InventoryRetainer`) and `AddonInventoryRetainerLarge` structs. Their public definitions expose the addon shell/ULD manager but no normal `InventoryGrid` field or documented item-slot mapping.
- Therefore the remaining mapping must be discovered by traversing the live retainer addon's ULD/component tree and matching `AtkComponentDragDrop` instances to the loaded retainer container slots.

## Sources

- QuickTransfer's public `InventoryHelpers` checks `RetainerGrid0`, `RetainerSellList`, and `RetainerGrid` for retainer inventory visibility.
- AutoRetainer uses `InventoryRetainer` and `RetainerItemTransferList` for retainer UI flows.
- Dalamud/FFXIVClientStructs expose the generic `AtkComponentDragDrop`, but the retainer grid's concrete component/slot mapping still needs confirmation against the installed game client.
- FFXIVClientStructs API documentation: `AddonInventoryRetainer` and `AddonInventoryRetainerLarge`.

## Next safe step

Identify the visible retainer grid's actual `AtkComponentDragDrop` instances and their item-to-container mapping, then add a separate retainer implementation to `NativeItemDrag`. Do not reuse the normal `InventorySorter` mapping for retainer slots.
