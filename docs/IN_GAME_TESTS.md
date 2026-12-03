# In-game FFXIV tests

Use this checklist after building and after FFXIV or Dalamud updates. It documents required manual tests and does not claim that the tests have already been completed in-game.

## Loading and lifecycle

- [ ] `SphereBag.dll`, `SphereBag.Core.dll`, and `SphereBag.json` are in the same plugin directory.
- [ ] Enable the plugin through the development plugin path; `/xllog` shows no SphereBag load errors.
- [ ] `/spherebag`, `/spherebag config`, and `/spherebag help` work.
- [ ] With the previous installation disabled, SphereBag starts with a fresh Default profile. Change a setting and move a window, then reload and verify that SphereBag restores its own settings and positions.
- [ ] Disable and re-enable the plugin while its window is open; there are no duplicate windows or commands.
- [ ] Log out and into another character; no items from the previous character remain visible.
- [ ] Zone changes and loading screens produce no errors or phantom items.

## Inventory and presentation

- [ ] Compare normal bags with the game inventory: quantity, HQ/NQ, and original slots match.
- [ ] Capacity shows free and occupied/total slots correctly and is unaffected by search, categories, or grouping.
- [ ] The **Free slots** section shows exactly the available empty slots for each source.
- [ ] Move an item in the game inventory; the overview updates.
- [ ] Split and recombine a stack; the total remains correct.
- [ ] HQ and NQ stacks of the same item remain separate.
- [ ] Gear and collectibles with the same item ID remain separate.
- [ ] Enable armory and equipped-gear sources individually and compare them with the game.
- [ ] Open saddlebags, enable them as a source, and compare the available data and quantities.
- [ ] Change icon size, grid/list view, sorting, and collapsed categories; settings survive a reload.
- [ ] Enable automatic opening and verify that SphereBag follows the game inventory while a manually opened window remains independent.

## Categories and search

- [ ] Favorite an item and verify it appears under **Favorites** unless a custom assignment takes precedence.
- [ ] Assign an item to a custom category; the assignment survives a reload.
- [ ] Drag an item onto a sidebar category while holding Ctrl; the assignment survives a reload.
- [ ] Create a custom category with `hq category:materials` and verify matching items.
- [ ] In **Categories**, use the Settings scrollbar to reach the custom and built-in categories and the dropdown below them. Create two custom categories whose rules match the same item and move them with the buttons beside their names. Verify that the higher category wins, the dropdown selection stays selected, and the order survives a reload. Assign the item manually and verify that the assignment takes precedence.
- [ ] Enable **Use separate Retainer categories** and move a matching category in the **Retainer** tab. Verify that only the Retainer rule order changes. Disable the option and check that the editor is hidden and the Retainer uses the main category order. Enable it again and verify that the separate order is restored.
- [ ] Verify `hq`, `nq`, `favorite`, `id:`, `ilvl:>=`, `source:`, and `-collectable` individually.
- [ ] Enter an invalid or incomplete query; no exception appears in the log.
- [ ] Receive a new item; the new marker appears.

## Native window search and selectors

- [ ] In `/spherebag native`, search by item name and verify the native slots update while typing.
- [ ] Verify native search operators such as `hq`, `nq`, `favorite`, `id:`, `ilvl:>=`, `category:`, `source:`, and `-collectable`.
- [ ] In the inventory source dropdown, select Bags and Armoury together. Verify items from both appear. Switch between Main and Compact and confirm the same sources are checked. Deselect Armoury in Compact and verify that Main now shows only Bags.
- [ ] In Main, check that **Key Items & Crystals** is immediately to the right of the source dropdown. In Compact, check that the category dropdown sits between them and that selecting a category leaves the selected sources in place.
- [ ] Select an individual category and **All categories**; verify results and category labels update.
- [x] Click a category heading to fold and unfold it.
- [ ] Verify that the item count stays visible, nearby categories move up, and the profile remembers the state after reopening the window.
- [ ] In **All categories**, collapse and expand a tall category. Every category should stay in its original column.
- [ ] Click the gear in the native window and verify that the SphereBag settings open.
- [ ] Change the sort order to **Quantity** and toggle **Ascending** or **Descending**. Verify the item order inside a category and check that it persists after reopening.
- [ ] Select **Grid** in the native toolbar; verify the Free slots category appears with valid native drop targets.
- [ ] Select **Grid mini**; verify free slots disappear while occupied item categories, search, sorting, tooltips, context actions, and drag/drop remain functional.
- [ ] Close and reopen the native window; verify the selected Grid mode persists for the active profile.
- [ ] Use the **Compact** / **Main view** button; verify MainView shows a fixed Categories sidebar and CompactView restores the full-width item viewport.
- [ ] In MainView select **All**, an individual category, and **Free slots** in the sidebar; verify the item viewport follows the selection.
- [ ] Switch back and forth repeatedly; search text, selected source, selected category, collapsed categories, native item interactions, and the window lifecycle remain valid.
- [ ] Resize the native window from its edge/corner to minimum, default, wide/short, and narrow/tall sizes; sidebar text stays inside the sidebar and never intercepts item slots.
- [ ] During and after resize, category columns, icon wrapping, scrollbar range, clipping, hover targets, tooltips, and drag/drop continue to match the visible items.
- [ ] Close and reopen the native window; verify its last completed width and height persist for the active profile.
- [ ] Select **Free slots** for Bags; verify only empty bag slots appear and they remain valid drop targets.
- [ ] Select Armoury or Equipped in the main window; verify items render but remain non-interactive while their native integrations are disabled. Retainer and Saddlebag are tested separately below.
- [ ] Search for a term with no matches, clear it, and confirm items return without reopening the window.
- [ ] Scroll slowly through the complete native inventory; categories and item rows return without gaps, flicker, or stale icons.
- [ ] Scroll rapidly from top to bottom and back; the scrollbar range and category positions remain stable.

## Key items and crystals

- [ ] Open **Key Items & Crystals** from both Main and Compact in the inventory. Compare the key item icons and all 18 elemental shard, crystal and cluster counts with the game's **Key Items & Crystals** tab, including any zero counts. With gaps between occupied slots in the game, confirm SphereBag shows all held key items before the empty slots.
- [ ] With gaps in the original key item slots, select, hover and right-click a displayed key item. Check that the highlight, tooltip and game menu refer to that item. Double-click a usable key item and verify it performs the same action as the game's **Use** command. Drag a hotbar-compatible key item to a hotbar and verify that the intended item is assigned.
- [ ] Hover and right-click a crystal with a nonzero balance in the player and retainer views. Compare the item details and menu with FFXIV. Drag a player crystal to a supported target and verify that the correct crystal type is picked up.
- [ ] Drag a crystal onto the matching crystal in the other inventory in both directions. Check that the native amount dialog opens, that Cancel preserves both balances and that OK moves only the chosen quantity.
- [ ] Open **Crystals** on a retainer with different quantities from the player. Compare the counts with the game's retainer window. Switch to a second retainer and check that the displayed quantities belong to the newly summoned retainer.
- [ ] Change a crystal quantity while the page is open and verify the corresponding count updates. Resize to the smallest supported window and check that all key items and all six rows of counts remain reachable.
- [ ] Go back to regular items in each window and verify that the previous item layout, search and category selection are restored.

## Native interaction and packaging

Use `/spherebag dragdebug` to log the game's inventory grid and sorter state to `/xllog` when diagnosing drag behavior. `/spherebag native` is an alias for `/spherebag`.

- Confirmed in game by the user (2026-11-28): occupied-slot moves work; discard can be canceled or confirmed and the confirmation appears inside the native inventory window (accepted for now); the view refreshes after a successful move.
- The game may reorder bags immediately after a drop. The exact final slot and visual swap are outside the acceptance criteria for this stage.
- Pressing Escape may close the window. Keeping the window open is optional.
- With the current build from KamiToolKit revision `ff7332e3`, the user confirmed native hotbar drops, transfers from the actual retainer UI, and canceling discard confirmation.
- Check off remaining cases only after each exact case has been observed in game.
- [ ] In `/spherebag native`, compare every occupied bag slot's item, HQ state, and quantity with the live bag inventory.
- [ ] When testing scrolling, drop onto a visible slot near the bottom and check that the item and quantity are correct after sorting.
- [ ] After scrolling several screens, right-click, hover, and drag a newly visible item; context menu, tooltip, and hotbar drop still target that exact item.
- [ ] With the real retainer inventory open, select **Retainer** and compare all occupied items and the free-slot count with the game UI.
- [ ] Open the real Retainer inventory and verify both **SphereBag Native Inventory** and **SphereBag Native Retainer** open side by side.
- [ ] Close the Retainer session; verify the Retainer window closes and an automatically opened Bag window closes, while a previously manual Bag window remains open.
- [ ] Repeat opening and closing the real Retainer inventory at least three times; both native addons finalize and reopen without a crash, duplicate window, or stale item.
- [ ] Compare Retainer opening speed with the native game window; both SphereBag native windows should begin opening directly from `PostSetup`, without the previous polling delay.
- [ ] Open the real Chocobo Saddlebag; verify **SphereBag Native Inventory** and **SphereBag Native Saddlebag** open promptly side by side.
- [ ] In the native Saddlebag source selector, compare **All saddlebags**, **Saddlebag**, and **Premium Saddlebag** contents and free-slot counts with the game UI.
- [ ] Drag a Bag item to an empty normal Saddlebag slot and back, then repeat with Premium Saddlebag when available.
- [ ] Drag between occupied Bag and Saddlebag slots; verify the intended physical items move after game sorting.
- [ ] Right-click and hover a native Saddlebag item; verify context menu and tooltip identify the exact item.
- [ ] Close and reopen the real Saddlebag at least three times; both native addons finalize and reopen without a crash, duplicate window, or stale item.
- [ ] Open the normal game inventory in each configured layout (`Inventory`, `InventoryLarge`, or `InventoryExpansion`) and verify the native Bag opens immediately.
- [ ] Close the normal game inventory and verify an automatically opened native Bag closes with it.
- [ ] Open the native Bag manually before opening and closing the normal inventory; verify the manual native Bag remains open.
- [ ] Open and close the Character window and verify no dedicated SphereBag Equipped window appears while the feature is disabled.
- [ ] Open the real Armoury Chest and verify that no dedicated SphereBag Armoury window opens while the feature is disabled.
- [ ] Drag a bag item onto an empty native Retainer slot, then drag that Retainer item back onto an empty native Bags slot.
- [ ] Drag between occupied Bag and Retainer slots and verify the game moves or swaps the intended physical items after sorting.
- [ ] Right-click and hover a native Retainer item; verify the context menu and tooltip refer to that exact item.
- [ ] Close the real Retainer UI; Retainer items disappear on refresh and stale native Retainer slots no longer accept or start drags.
- [x] Scroll items above the visible grid, then move the window by its title bar. Clipped slots no longer catch that drag.
- [x] After scrolling, search and filter controls still receive clicks.
- [x] Release an item outside the native window; verify the game's discard confirmation appears.
- [x] Cancel that discard confirmation; verify the item remains in its original slot.
- [x] Confirm that discard; verify the item is removed and the native view refreshes.
- [ ] Start a drag while the game is sorting inventory; verify SphereBag rejects stale slot mapping safely, then retry after sorting completes.
- [ ] Move or split the source item in the game inventory just before dropping from the native window; verify stale source/target snapshots cause a safe no-op and refresh.
- [x] Drag an item from the native window to a free hotbar slot using the working KamiToolKit revision.
- [x] After a successful move, verify the native view refreshes and the item appears in its new category/slot.
- [x] Drag an item from the actual retainer window into a bag slot in SphereBag.
- [x] Right-click an occupied bag slot in `/spherebag native` and verify that the game context menu opens.
- [x] With the game inventory closed, choose **Use** on a consumable and verify the stack decreases by one.
- [ ] Right-click a free slot and verify that the menu stays closed.
- [x] Hover an occupied bag slot and verify that the tooltip describes the displayed item.
- [ ] Compare the tooltip for an HQ and an NQ stack of the same item. Hover a free slot and verify that no tooltip appears.
- [ ] Use Ctrl+right-click to edit favorites and categories without opening the game menu.
- [ ] In the original SphereBag window, double-click a usable item from the bags and verify that exactly one is used.
- [ ] Drag NQ and HQ items to an unlocked hotbar with the original inventory open.
- [ ] Cancel a drag outside a hotbar or with Escape; no item moves or is used.
- [ ] Attempt a hotbar drag with the original inventory closed; a clear message appears and input is restored.
- [ ] Log out or disable the plugin during a menu or drag operation; no input lock remains.
- [ ] Extract `artifacts/latest.zip` into a separate directory and load that build as a development plugin.
- [ ] Verify the ZIP and repository JSON URLs independently in a browser, then test installation through the custom repository.

When reporting a failure, include the exact action, FFXIV/Dalamud version, and relevant SphereBag lines from `/xllog`.
