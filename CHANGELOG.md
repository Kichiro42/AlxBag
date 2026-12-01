# SphereBag Changelog

## 2.1.2.0 - 2026-12-01

- Refreshed the SphereBag branding with the icy sphere emblem, frost details and translucent veil motif.
- Updated the inventory and coffee support visuals with a cohesive hand-painted material style and softer highlights.

## 2.1.1.0 - 2026-12-01

- Updated the SphereBag Settings subtitle to identify the Inventory, Retainer, and Saddlebag windows.

## 2.1.0.0 - 2026-12-01

- Added a Recent Items section with a green highlight, a clear button for each inventory window, and an action to clear individual items.
- Added separate window and item layout controls for Inventory, Retainer, and Saddlebag in General settings.
- Kept the main Inventory open when switching from the Saddlebag to a Retainer.

## 2.0.0.1 - 2026-11-30

- Renamed the plugin and GitHub project to SphereBag. Use `/spherebag` and `/spherebag config`.
- SphereBag has its own Dalamud plugin ID, settings, and window positions. Disable or uninstall the previous plugin before installing SphereBag.

## 2.0.0.0 - 2026-11-30

- Rebuilt Inventory, Retainer, Saddlebag, and Settings with native game components.
- Added independent views and sorting, configurable window replacement, and a currency browser and footer.

## 1.0.1.0 - 2026-11-28

- Fixed Dalamud package version metadata and reduced the plugin icon to a supported resolution.

## 1.0.0.0 - 2026-11-28

- First stable release of SphereBag.
- Added independent profiles, Retainer inventory views, multiple layouts and native inventory interactions.
- Included the SphereBag icon in the distributable plugin package.
- Refined Retainer window detection and documented native window behavior.

## 0.1.12.1 - 2026-11-28

- Added the SphereBag icon to the Dalamud plugin browser and About page.
- Added a visible Ko-fi support link to the project documentation.

## 0.1.12.0 - 2026-11-28

- Added Retainer inventory window and Retainer category support.
- Added Grid, Grid mini, List and List mini layouts.
- Added category assignment through Ctrl + Right-click.
- Added resizable category sidebars and improved inventory organization.
- Added Ko-fi support link and project information.
- Added isolated profiles for layout, categories, rules, favorites, pinned/recent items and Retainer settings.
- Added the SphereBag project icon to the About page and Dalamud plugin manifest.

## 0.1.11.0 - 2026-11-28

- Added pinned and recent item categories.
- Improved category ordering, English UI and display controls.

## Changelog maintenance

Every future user-visible change must add an entry to CHANGELOG.md and src/SphereBag/ProjectInfo.cs before a release is built.

Use four-part versions in the project, GitHub release tag, package manifest, and Dalamud catalog. Increase the major number for incompatible changes, the minor number for compatible features, and the patch number for fixes. Use zero for the fourth part in ordinary releases.

For example, build `2.1.0.0`, tag it `v2.1.0.0`, and publish it as **SphereBag v2.1.0.0**. When the package is available, set `AssemblyVersion` in `pluginmaster.json` to `2.1.0.0` and point both download URLs to that tag's `latest.zip`.
