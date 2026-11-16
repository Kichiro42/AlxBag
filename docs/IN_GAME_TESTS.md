# In-game FFXIV tests

Use this checklist after building and after FFXIV or Dalamud updates. It documents required manual tests and does not claim that the tests have already been completed in-game.

## Loading and lifecycle

- [ ] `AlxBag.dll`, `AlxBag.Core.dll`, and `AlxBag.json` are in the same plugin directory.
- [ ] Enable the plugin through the development plugin path; `/xllog` shows no AlxBag load errors.
- [ ] `/alxbag`, `/alxbag config`, and `/alxbag help` work.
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
- [ ] Enable automatic opening and verify that AlxBag follows the game inventory while a manually opened window remains independent.

## Categories and search

- [ ] Favorite an item and verify it appears under **Favorites** unless a custom assignment takes precedence.
- [ ] Assign an item to a custom category; the assignment survives a reload.
- [ ] Drag an item onto a sidebar category while holding Ctrl; the assignment survives a reload.
- [ ] Create a custom category with `hq category:materials` and verify matching items.
- [ ] Create two matching rules; the first rule wins and manual assignments take precedence.
- [ ] Verify `hq`, `nq`, `favorite`, `id:`, `ilvl:>=`, `source:`, and `-collectable` individually.
- [ ] Enter an invalid or incomplete query; no exception appears in the log.
- [ ] Receive a new item; the new marker appears. `/alxbag clearnew` removes it.

## Native interaction and packaging

- [ ] Right-click an item and use the native context menu while AlxBag remains visible.
- [ ] Use Ctrl+right-click to edit favorites and categories without opening the game menu.
- [ ] Double-click a usable item from the bags; exactly one item is used.
- [ ] Drag NQ and HQ items to an unlocked hotbar with the original inventory open.
- [ ] Cancel a drag outside a hotbar or with Escape; no item moves or is used.
- [ ] Attempt a hotbar drag with the original inventory closed; a clear message appears and input is restored.
- [ ] Log out or disable the plugin during a menu or drag operation; no input lock remains.
- [ ] Extract `artifacts/latest.zip` into a separate directory and load that build as a development plugin.
- [ ] Verify the ZIP and repository JSON URLs independently in a browser, then test installation through the custom repository.

When reporting a failure, include the exact action, FFXIV/Dalamud version, and relevant AlxBag lines from `/xllog`.
