# Recent Items

## Goal

Give recently acquired items a single, prominent place at the top of the inventory. Players should be able to recognize them at a glance, collapse the section, and clear one item or the markings for one bag window.

## Detection rules

- SphereBag marks an item as recent when its total quantity across loaded inventory sources increases between snapshots. Item ID, HQ status, and collectability identify an item for this comparison.
- The first snapshot and changes in which inventory sources are loaded establish a baseline. Moving, equipping, merging, or splitting items with the same total across loaded sources leaves their markings as they were.
- A marking lasts until the item disappears from all loaded sources, the player logs out or changes character, or the plugin reloads. There is no timer.
- Recent Items displays the current quantity. For example, receiving 5 of an item already held in a stack of 20 can show 25 in Recent Items.

## Presentation and controls

1. **Category membership.** While **Show Recent Items category** is enabled, show each recent item exclusively in Recent Items. This takes temporary display priority over favorites and manual assignments. When the mark ends, the item returns to its usual category with its existing assignment or favorite status. The current quantity, inventory occupancy, and free-slot count still reflect the actual inventory. When the category is disabled, show marked items in their usual categories and keep their recent status available to the glow and the `new` search.
2. **Top placement and layout.** In **All**, place Recent Items above the regular categories and outside their column or largest-category anchoring rules. It is the first category after **All** in the Main sidebar and Compact selector. Use the active item layout for the section in Main and Compact, covering Grid, Icon grid, List, and Icon list. Keep the section in the same scrollable area as the rest of the inventory. Scroll, resize, and layout switching preserve existing category behavior and the free-slot area. Use deterministic ordering and avoid scrolling the user back to the top when a fresh item arrives.
3. **Header and visibility.** Make the section collapsible with a distinct-entry count, for example **Recent Items · 4**. Keep the heading, count, and clear actions available while collapsed. Apply the active source and search filters to the entries and the count. When the current bag or source selection has no matching recent items, remove the whole section and its navigation entry, even if another bag still contains recent items. The layout then uses its usual category placement, with no space reserved for Recent Items and no effect on the free-slot area. If Recent Items was selected, return to **All** while retaining the active source and search.
4. **Item glow.** Show a green-tinted version of the normal hover glow whenever a recent item is idle. On actual mouseover, show the ordinary hover glow in its place. On mouse leave, restore green only if the item is still marked. Hovering leaves the marking intact. Once cleared, the item has the usual hover behavior. The glow follows the bound item when slots are recycled or reflowed and preserves tooltips, context menus, and drag/drop.
5. **Clear by window or item.** The section header has a single **Clear recent** button. Its scope is the window's own storage. Inventory clears the regular bags, Retainer clears the retainer inventory, and Saddlebag clears its normal and premium storage. Source and search filters affect the display. The button uses the same scope regardless of those filters and is disabled when the window's storage has no marks. The Ctrl+right-click menu clears the selected item variant in the source the slot belongs to. Both actions update the category, glow, and `new` search together. A later quantity increase can mark a cleared item again. Preserve the aggregate quantity comparison so stack transfers alone do not trigger a new marking.

## Acceptance checks

- With a fresh session and no acquisitions, the Recent Items section and navigation entry are absent.
- Acquire an item already in a regular category, including a favorite or manually assigned item. Confirm it moves to Recent Items only, displays its current quantity, and leaves the total inventory occupancy accurate. Moving or splitting the stack leaves the recent count unchanged.
- Exercise Main and Compact with all four item layouts, including narrow and wide windows and **Largest category as anchor** enabled. Confirm the Recent section stays first, respects clipping and scrolling, and leaves normal category and free-slot behavior intact.
- Collapse and expand the section. Confirm the heading, count, and clear action remain visible and the rest of the inventory reflows. Change the source or search and confirm the count updates with the matches.
- Hover over a green item, leave it, scroll it out and back into view, and switch layouts. Confirm that standard hover takes priority, green returns on mouse leave, the glow stays with the matching item, and normal item interactions work.
- Clear one HQ item through Ctrl+right-click while an NQ variant and another item are also recent. Confirm only the matching HQ variant returns to its usual category, including all its stacks. Verify its glow and `new` result are cleared.
- With several inventory sources shown, press **Clear recent** in Inventory. Verify it clears regular bags, including entries hidden by search, and leaves Retainer and Saddlebag marks in place. In the Saddlebag window, verify the button affects normal and premium storage only.
- Consume or remove the last recent item in one bag while a different bag still contains marked items. Verify Recent Items disappears from that bag's section and navigation in all layouts, leaving the usual scroll and category layout. The other bag still shows Recent Items.
- Clear the current bag's last visible Recent Item while Recent Items is selected. Confirm the view returns to **All** with the filter intact and a later acquisition restores the category.
- Turn off **Show Recent Items category** while items are marked. Confirm the items appear in their usual categories and the `new` filter and green glow still reflect the marks.

## Scope

The first pass covers category membership, top placement, collapsible presentation, count, item glow, and the window and item clear actions. The existing detection rules, session lifetime, and displayed quantities continue to apply.
