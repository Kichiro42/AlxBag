# SphereBag

![SphereBag](assets/spherebag-sphere-emblem-v6.png)

SphereBag is a native, categorized inventory for **Final Fantasy XIV** on XIVLauncher / Dalamud. The current development build targets Windows x64, Dalamud API 15 and .NET 10.

Open the inventory with `/spherebag` and settings with `/spherebag config`. This README describes the development build. The custom repository installs the published version listed in [pluginmaster.json](pluginmaster.json).

Version 2.0.0.1 uses the SphereBag plugin ID. Disable or uninstall the previous plugin before installing SphereBag. SphereBag starts with its own settings and window positions. The custom repository URL still works.

## Inventory, Retainer and Saddlebag

- **Three windows.** The main inventory can show bags, Armoury Chest, equipped gear and loaded storage sources. Dedicated Retainer and Saddlebag windows provide their own views. The Saddlebag window can show normal and Premium storage together or individually.
- **Independent views.** Each window saves its own sort field, Asc/Desc direction, item layout and Main/Compact selection per profile. Main view has a category sidebar. Compact view uses dropdowns for navigation. Both support Grid, Icon grid, List and Icon list.
- **Categories and search.** Rename or disable automatic categories, create custom categories with search rules, and organize items with favorites and manual assignments. Retainers can use separate categories and rules. Recent Items is a category and can also be searched with `new`.
- **Native item controls.** Use the game's context menu, drag supported items to a hotbar or between supported slots, and see occupied slots and free slots in separate scroll areas.
- **Window behavior.** Configure automatic opening and whether each corresponding FFXIV window is hidden. SphereBag remembers window positions and saves sizes per profile.

## Currency footer

In **Settings → Currency**, open **Browse currencies** to search for currencies and add or remove them. Use **Selected** to change their order. The main inventory shows them in that order and wraps the list at narrower widths. Amounts, caps and weekly progress are shown where available. Retainer and Saddlebag display their own slot counts.

## Layout examples

The collage shows Main and Compact layouts, currency settings, Retainer and Saddlebag. In the first panel, **Recent Items** appears above the regular categories in Main view with the List layout. The newly acquired item glows green, and the **Clear recent** button clears the markings for the Inventory window. The older screenshots show the previous window titles.

![SphereBag collage showing a green Recent Items glow and Clear recent in Main List, plus other inventory layouts, currency settings, Retainer and Saddlebag](assets/spherebag-inventory-views-collage.jpg)

| View | What it shows |
| --- | --- |
| Main + Grid | Category sidebar and multiple columns with item names and details |
| Main + Icon grid | Category sidebar and multiple columns with item icons |
| Compact + Icon grid | Dropdown navigation and multiple columns with item icons |
| Compact + Icon list | Dropdown navigation and one column of categories with wrapping icon rows |
| Main + List | Category sidebar and one column of detailed item rows |

Full-size screenshots include [Main List with Recent Items](assets/inventory-main-list-recent-items.png), [Main Grid](assets/inventory-main-grid.png), [Main Icon grid](assets/inventory-main-icon-grid.png), [Compact Icon grid](assets/inventory-compact-icon-grid.png), [Compact Icon list](assets/inventory-compact-icon-list.png), [Currency Settings and Main List](assets/currency-settings-and-inventory-main-list.png), and [Retainer and Saddlebag](assets/retainer-compact-and-saddlebag-main-icon-grid.png).

## Build locally

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and an up-to-date XIVLauncher/Dalamud installation. A .NET runtime alone is not sufficient to compile the project.

The [Dalamud SDK](https://github.com/goatcorp/Dalamud.NET.Sdk) locates libraries under `%APPDATA%\XIVLauncher\addon\Hooks\dev`. Set `DALAMUD_HOME` or pass `-DalamudHome` to use another location.

Run this from the project directory in PowerShell:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\build.ps1
```

The script prefers an SDK under `.tools\dotnet`, otherwise it uses `dotnet` from `PATH`. It does not install software. The execution-policy override applies only to this PowerShell process.

The script downloads and verifies the pinned KamiToolKit source on the first build. It runs the core tests, builds the plugin, and creates:

| File | Purpose |
| --- | --- |
| `artifacts\SphereBag\SphereBag.dll` | Load locally in Dalamud |
| `artifacts\SphereBag\SphereBag.Core.dll` | Plugin dependency |
| `artifacts\SphereBag\SphereBag.json` | Generated plugin manifest |
| `artifacts\latest.zip` | Distributable plugin package |

Dalamud supplies its platform libraries. The build workflow stores its package as an artifact, and the separate release workflow publishes the package for a release tag.

Open the project folder in VS Code to load `SphereBag.slnx`. The workspace uses the standalone C# project system. If the Problems tab reports missing `SphereBag.Core` types while the solution builds, reload the workspace so the editor can reopen the solution with that setting.

## Install in XIVLauncher / Dalamud

### Install through the SphereBag custom repository

SphereBag can be installed through Dalamud's custom plugin repository system:

1. Open `/xlsettings` in game.
2. Open the **Experimental** tab.
3. Add this repository URL under **Custom Plugin Repositories**:

   `https://raw.githubusercontent.com/Kichiro42/SphereBag/main/pluginmaster.json`

4. Save the settings and install **SphereBag** from the plugin installer.

The repository must be publicly accessible for Dalamud to download the manifest and release package.

### Local development install

1. Start FFXIV through XIVLauncher with Dalamud enabled.
2. Open `/xlsettings` and add the full path to `artifacts\SphereBag\SphereBag.dll` under **Experimental → Dev Plugin Locations**. Remove the previous development location if it is still configured.
3. Save the settings and enable SphereBag under `/xlplugins` in the development plugins list.
4. Keep the DLL and the other package files in the same directory.
5. Open the inventory with `/spherebag`.

The **Enabled** checkbox next to a development path only enables DLL discovery. SphereBag must also be enabled in the plugin installer. If `/spherebag` is unknown, open `/xlplugins`, find **SphereBag**, and enable it.

See the [Dalamud documentation for loading custom plugins](https://dalamud.dev/faq/getting-started/) for details. After a Dalamud API change, the plugin must be adapted and rebuilt for the new version.

## Commands and controls

| Command | Action |
| --- | --- |
| `/spherebag` | Open or close the native inventory |
| `/spherebag config` | Open settings and custom categories |
| `/spherebag native-retainer` | Toggle the Retainer view during a Retainer inventory session |
| `/spherebag native-saddlebag` | Toggle the Saddlebag view during a Saddlebag session |
| `/spherebag refresh` | Reload inventory data |
| `/spherebag help` | Show quick help |
| `/spherebag dragdebug` | Log visible inventory slots and game ordering to `/xllog` |
| `/spherebag native` | Alias for `/spherebag` |
| `/spherebag hq ilvl:>=600` | Open the native inventory and apply the search query |

Right-click opens the native FFXIV context menu, double-click uses a usable item, normal drag starts a native game drag, and Ctrl+right-click edits favorites and categories.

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
| `source:bags`, `source:armory`, `source:equipped`, `source:saddlebag`, `source:premium`, `source:retainer` | Inventory source |

## Plugin repository distribution

To publish an official SphereBag release and update its Dalamud custom catalog, follow the [SphereBag release guide](docs/RELEASING.md).

To host a separate custom repository, publish the package and repository JSON at public HTTPS URLs.

1. Publish `artifacts\latest.zip` as a release asset or on an HTTPS host.
2. Generate the repository file using the direct download URL:

```powershell
$releaseUrl = Read-Host 'Direct HTTPS download URL for latest.zip'
$releaseVersion = Read-Host 'Version from the packaged SphereBag manifest'
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\New-PluginRepository.ps1 -ReleaseZipUrl $releaseUrl -Version $releaseVersion
```

3. Publish `artifacts\repo.json` over HTTPS as well.
4. Add the public JSON URL under `/xlsettings → Experimental → Custom Plugin Repositories`, then install SphereBag through `/xlplugins`.

See the [Dalamud manifest and packaging documentation](https://github.com/goatcorp/DalamudPackager). This plugin is prepared for personal testing and a third-party repository; official repository submission is outside this project.

## Limitations and testing

SphereBag reads live inventory data. Retainer and Saddlebag contents are available once the game has loaded them. Currencies are displayed in the footer. Currency, crystal and key-item containers are outside the categorized item view.

Use the [in-game test plan](docs/IN_GAME_TESTS.md) to verify UI behavior, item transfers and hotbar drops in FFXIV.

User preferences are stored through Dalamud's plugin configuration. Automatic categories use category IDs from game data; unknown categories fall back to **Other**.

SphereBag source code is Copyright (c) SphereBag contributors and is licensed under the [GNU Affero General Public License v3.0 only](LICENSE). The source repository and each matching release tag provide SphereBag's corresponding source and build scripts. SphereBag runs locally as a Dalamud plugin.

Earlier releases published under MIT remain available under their original license. See the [MIT license text with the current project name](LICENSE-MIT) and the [original notice from release v1.0.1.0](https://github.com/Kichiro42/SphereBag/blob/v1.0.1.0/LICENSE).

The bundled KamiToolKit revision is licensed under MIT. See the [third-party notices](THIRD-PARTY-NOTICES.md).

## Acknowledgements

SphereBag’s native inventory design was inspired by AetherBags by Zeffuro and contributors. Its native UI is built with KamiToolKit by MidoriKami. [AetherBags](https://github.com/Zeffuro/AetherBags) · [KamiToolKit](https://github.com/MidoriKami/KamiToolKit)

Ellesmere's standalone bags addon for World of Warcraft helped inspire SphereBag's categorie section. [EllesmereUI: Standalone Bags](https://www.curseforge.com/wow/addons/eui-bags)

## Disclaimer

SphereBag is an unofficial, fan-made plugin for **FINAL FANTASY XIV**. It is not affiliated with, endorsed, sponsored, or approved by Square Enix, XIVLauncher, or Dalamud.

SphereBag is distributed through a third-party Dalamud custom repository. Support is provided by the SphereBag project through [GitHub Issues](https://github.com/Kichiro42/SphereBag/issues); the Dalamud team does not provide support or security review for this plugin. This project was created with the assistance of AI tools.

FINAL FANTASY XIV and related names are trademarks of Square Enix Holdings Co., Ltd. Screenshots may contain FINAL FANTASY XIV game assets owned by Square Enix.

[![SphereBag package downloads](https://img.shields.io/github/downloads/Kichiro42/SphereBag/latest.zip?displayAssetName=false)](https://github.com/Kichiro42/SphereBag/releases)