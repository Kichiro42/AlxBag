# AlxBag

A categorized inventory view for **XIVLauncher / Dalamud**. This version targets Windows x64, **Dalamud API 15**, and .NET 10.

AlxBag displays items in one categorized bag. Custom categories, search rules, and favorites control the presentation. Categorization changes the AlxBag view only; it never moves items between actual in-game slots.

## Features

- Live inventory overview with optional armory, equipped gear, and loaded Chocobo Saddlebag sources.
- Persistent free and occupied slot counts, independent of search filters and categories.
- Empty slot fields grouped by storage source; filtered items are not counted as free slots.
- Automatic categories based on game data, including gear, materials, consumables, materia, and dyes.
- Grid or list view, adjustable icon size, and sorting by name, quantity, or item level.
- Stacked items grouped with total quantity and original slot information. HQ/NQ, gear, and collectibles remain separate where required.
- Favorites, manual category assignment, custom categories, and search rules.
- Search by name and category, with quality, source, and item-level filters.
- New-item markers, resettable from the UI or with `/alxbag clearnew`.
- Optional automatic opening alongside the normal inventory window.

## Preview

AlxBag supports multiple layouts for both the normal inventory and Retainer windows.

### Normal inventory

<table>
  <tr>
    <td align="center"><strong>Grid mini</strong><br><img src="assets/inventory-grid-mini.png" alt="AlxBag inventory Grid mini" width="85%"></td>
    <td align="center"><strong>List</strong><br><img src="assets/inventory-list.png" alt="AlxBag inventory List" width="85%"></td>
  </tr>
</table>

### Compact view

<table>
  <tr>
    <td align="center"><strong>Grid mini</strong><br><img src="assets/compact-grid-mini.png" alt="AlxBag compact Grid mini" width="85%"></td>
    <td align="center"><strong>Grid</strong><br><img src="assets/compact-list.png" alt="AlxBag compact List" width="85%"></td>
  </tr>
</table>

### Retainer window

<table>
  <tr>
    <td align="center"><strong>Grid mini</strong><br><img src="assets/retainer-grid-mini.png" alt="AlxBag Retainer Grid mini" width="85%"></td>
    <td align="center"><strong>List mini</strong><br><img src="assets/retainer-list-mini.png" alt="AlxBag Retainer List mini" width="85%"></td>
  </tr>
  <tr>
    <td align="center"><strong>Grid</strong><br><img src="assets/retainer-list.png" alt="AlxBag Retainer List" width="85%"></td>
    <td></td>
  </tr>
</table>

## Build locally

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and an up-to-date XIVLauncher/Dalamud installation. A .NET runtime alone is not sufficient to compile the project.

The [Dalamud SDK](https://github.com/goatcorp/Dalamud.NET.Sdk) locates libraries under `%APPDATA%\XIVLauncher\addon\Hooks\dev`. Set `DALAMUD_HOME` or pass `-DalamudHome` to use another location.

Run this from the project directory in PowerShell:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\build.ps1
```

The script prefers an SDK under `.tools\dotnet`, otherwise it uses `dotnet` from `PATH`. It does not install software. The execution-policy override applies only to this PowerShell process.

The script runs the core tests, builds the plugin, and creates:

| File | Purpose |
| --- | --- |
| `artifacts\AlxBag\AlxBag.dll` | Load locally in Dalamud |
| `artifacts\AlxBag\AlxBag.Core.dll` | Plugin dependency |
| `artifacts\AlxBag\AlxBag.json` | Generated plugin manifest |
| `artifacts\latest.zip` | Distributable plugin package |

Dalamud-provided libraries are not bundled. The GitHub workflow builds the same package and stores it as a workflow artifact; it does not publish a release.

## Install in XIVLauncher / Dalamud

### Install through the AlxBag custom repository

AlxBag can be installed through Dalamud's custom plugin repository system:

1. Open `/xlsettings` in game.
2. Open the **Experimental** tab.
3. Add this repository URL under **Custom Plugin Repositories**:

   `https://raw.githubusercontent.com/Kichiro42/AlxBag/main/pluginmaster.json`

4. Save the settings and install **AlxBag** from the plugin installer.

The repository must be publicly accessible for Dalamud to download the manifest and release package.

### Local development install

1. Start FFXIV through XIVLauncher with Dalamud enabled.
2. Open `/xlsettings` and add the full path to `artifacts\AlxBag\AlxBag.dll` under **Experimental → Dev Plugin Locations**.
3. Save the settings and enable AlxBag under `/xlplugins` in the development plugins list.
4. Keep the DLL and the other package files in the same directory.
5. Open the inventory with `/alxbag`.

The **Enabled** checkbox next to a development path only enables DLL discovery. AlxBag must also be enabled in the plugin installer. If `/alxbag` is unknown, open `/xlplugins`, find **AlxBag**, and enable it.

See the [Dalamud documentation for loading custom plugins](https://dalamud.dev/faq/getting-started/) for details. After a Dalamud API change, the plugin must be adapted and rebuilt for the new version.

## Commands and controls

| Command | Action |
| --- | --- |
| `/alxbag` | Open or close the window |
| `/alxbag config` | Open settings and custom categories |
| `/alxbag refresh` | Reload inventory data |
| `/alxbag clearnew` | Clear new-item markers |
| `/alxbag help` | Show quick help |
| `/alxbag dragdebug` | Log visible inventory slots and game ordering to `/xllog` |
| `/alxbag hq ilvl:>=600` | Open the window with a search query |

Right-click opens the native FFXIV context menu, double-click uses a usable item, normal drag starts a native game drag, Ctrl+right-click edits favorites and categories, and Ctrl+drag assigns an item type to a sidebar category.

Multiple search terms are combined with **AND**. Use quotes for phrases and prefix a term with `-` to exclude it. Search names follow the language of your FFXIV game data.

| Query | Meaning |
| --- | --- |
| `hq`, `nq` | High or normal quality |
| `favorite` | Marked as a favorite |
| `new` | Marked as new |
| `collectable`, `-collectable` | Include or exclude collectibles |
| `id:5333` | Exact item ID |
| `ilvl:>=600`, `ilvl:<700` | Compare item level |
| `name:"Sought Name"` | Partial item-name match |
| `category:materials` | Automatic or game-data category |
| `source:bags`, `source:armory`, `source:equipped`, `source:saddlebag` | Inventory source |

## Plugin repository distribution

The normal Dalamud installer requires a publicly reachable ZIP and a separately hosted JSON repository file. AlxBag provides this repository metadata in [`pluginmaster.json`](pluginmaster.json).

1. Publish `artifacts\latest.zip` as a release asset or on an HTTPS host.
2. Generate the repository file using the direct download URL:

```powershell
$releaseUrl = Read-Host 'Direct HTTPS download URL for latest.zip'
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\New-PluginRepository.ps1 -ReleaseZipUrl $releaseUrl -Version '0.1.7.0'
```

3. Publish `artifacts\repo.json` over HTTPS as well.
4. Add the public JSON URL under `/xlsettings → Experimental → Custom Plugin Repositories`, then install AlxBag through `/xlplugins`.

See the [Dalamud manifest and packaging documentation](https://github.com/goatcorp/DalamudPackager). This plugin is prepared for personal testing and a third-party repository; official repository submission is outside this project.

## Limitations and testing

This is an early implementation. A successful build and passing core tests do not replace testing in a live FFXIV session. The manual test plan is in [docs/IN_GAME_TESTS.md](docs/IN_GAME_TESTS.md).

The plugin reads locally available inventory data. The four normal bags are supported; currency, crystal, and key-item containers are excluded. Saddlebag sources must have been loaded by the game. There is no persistent inventory database for retainers or logged-out characters.

The original FFXIV inventory and Retainer bag windows remain open and visible. AlxBag can be positioned over them as an organized overlay. Retainer items can be inspected and managed through the right-click context menu, but direct drag-and-drop, left-click use, and double-click actions from the AlxBag Retainer window are intentionally not supported; use the original Retainer window for those actions.

User preferences are stored through Dalamud's plugin configuration. Automatic categories use category IDs from game data; unknown categories fall back to **Other**.

License: [MIT](LICENSE).

## Disclaimer

AlxBag is an unofficial, fan-made plugin for **FINAL FANTASY XIV**. It is not affiliated with, endorsed, sponsored, or approved by Square Enix, XIVLauncher, or Dalamud.

AlxBag is distributed through a third-party Dalamud custom repository. Support is provided by the AlxBag project; the Dalamud team does not provide support or security review for this plugin.

FINAL FANTASY XIV and related names are trademarks of Square Enix Holdings Co., Ltd. Screenshots may contain FINAL FANTASY XIV game assets owned by Square Enix.

This project was developed with substantial assistance from AI tools. The code is reviewed, maintained, and tested by the project maintainer.
