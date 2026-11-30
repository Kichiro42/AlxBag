# Third-party notices

## KamiToolKit

SphereBag builds KamiToolKit from upstream commit `ff7332e3ca9b396fb6bc8efca069505a31820731`, which is licensed under the MIT License. Copyright (c) 2024 MidoriKami. The build script downloads and verifies the archived source for this commit.

- Upstream source: https://github.com/MidoriKami/KamiToolKit/tree/ff7332e3ca9b396fb6bc8efca069505a31820731
- License text: https://github.com/MidoriKami/KamiToolKit/blob/ff7332e3ca9b396fb6bc8efca069505a31820731/LICENSE
- The release archive includes the upstream license as `KamiToolKit-LICENSE`.

SphereBag's own source code is licensed under AGPL-3.0-only. The bundled KamiToolKit library retains its MIT license and copyright notice.

## SixLabors.ImageSharp 3.1.12

The pinned KamiToolKit revision references ImageSharp 3.1.12. The release archive includes the package's Six Labors Split License as `ImageSharp-LICENSE`. The [ImageSharp 3.1.12 source](https://github.com/SixLabors/ImageSharp/tree/v3.1.12) and [NuGet package](https://www.nuget.org/packages/SixLabors.ImageSharp/3.1.12) are available upstream.

## Native inventory implementation reference

The inventory sorter-to-payload mapping and native item-move flow in SphereBag are based on behavior studied in Zeffuro's reference inventory plugin at commit `368bd4677b16594d9d4624efc8269ada7408d4f5`. That reference source is licensed under AGPL-3.0. The AGPL license text is included in `LICENSE`. [Upstream source](https://github.com/Zeffuro/%41etherBags/tree/368bd4677b16594d9d4624efc8269ada7408d4f5)

- `NativeInventoryWindow.cs` contains two Armoury ID mappings with the same entries as the upstream `InventoryTypeExtensions.cs`.
- `NativeInventoryFooter.cs` uses the same slot-counter alignment, font, text flags and color settings as the upstream `AddonRetainerWindow.cs`.
