namespace SphereBag;

internal static class ProjectInfo
{
    public const string Name = "SphereBag";
    // KamiToolKit keys saved window positions by native addon name.
    public const string NativeAddonPrefix = "SphereBagNative";
    public const string Author = "SphereBag contributors";
    public const string Publisher = "Kichiro42";
    public static string Version => typeof(ProjectInfo).Assembly.GetName().Version?.ToString() ?? "unknown";
    public const string GitHubUrl = "https://github.com/Kichiro42/SphereBag";
    public const string KoFiUrl = "https://ko-fi.com/kichiro42";

    public static readonly (string Version, string Date, string[] Changes)[] Changelog =
    [
        ("2.2.0.0", "2026-12-03", [
            "Added Key Items & Crystals to SphereBag Inventory and a dedicated Crystals view to SphereBag Retainer.",
            "Added item tooltips, context menus and drag-and-drop interactions to the new views, including crystal transfers with a quantity prompt.",
            "Added editable rules for built-in categories and separate rule priority controls for every category.",
            "Added manual assignment lists with per-item removal and a dedicated Retainer assignment menu when separate categories are enabled.",
            "Fixed rule evaluation after a blank first rule and made the last category reachable in the settings dropdown.",
        ]),
        ("2.1.2.0", "2026-12-01", [
            "Refreshed the SphereBag branding with the icy sphere emblem, frost details and translucent veil motif.",
            "Updated the inventory and coffee support visuals with a cohesive hand-painted material style and softer highlights.",
        ]),
        ("2.1.1.0", "2026-12-01", [
            "Updated the SphereBag Settings subtitle to identify the Inventory, Retainer, and Saddlebag windows.",
        ]),
        ("2.1.0.0", "2026-12-01", [
            "Added a Recent Items section with a green highlight and controls to clear a bag or an individual item.",
            "Added separate window and item layout controls for Inventory, Retainer, and Saddlebag in General settings.",
            "Kept the main Inventory open when switching from the Saddlebag to a Retainer.",
        ]),
        ("2.0.0.1", "2026-11-30", [
            "Completed the switch to SphereBag with a new Dalamud plugin ID and separate settings.",
            "Open Inventory with /spherebag and Settings with /spherebag config.",
        ]),
        ("2.0.0.0", "2026-11-30", [
            "Rebuilt Inventory, Retainer, Saddlebag, and Settings with native game components.",
            "Added independent views and sorting, configurable window replacement, and a currency browser and footer.",
        ]),
        ("1.0.1.0", "2026-11-28", [
            "Fixed Dalamud package version metadata and reduced the plugin icon to a supported resolution.",
        ]),
        ("1.0.0.0", "2026-11-28", [
            "First stable release of SphereBag.",
            "Added independent profiles, Retainer inventory views, multiple layouts and native inventory interactions.",
            "Included the SphereBag icon in the distributable plugin package.",
            "Refined Retainer window detection and documented native window behavior.",
        ]),
        ("0.1.12.1", "2026-11-28", [
            "Added the SphereBag icon to the Dalamud plugin browser and About page.",
            "Added a visible Ko-fi support link to the project documentation.",
        ]),
        ("0.1.12.0", "2026-11-28", [
            "Added Retainer inventory window and Retainer category support.",
            "Added Grid, Grid mini, List and List mini layouts.",
            "Added category assignment through Ctrl + Right-click.",
            "Added resizable category sidebars and improved inventory organization.",
            "Added Ko-fi support link and project information.",
            "Added isolated profiles for layout, categories, rules, favorites, recent items and Retainer settings.",
            "Added the SphereBag project icon to the About page and Dalamud plugin manifest.",
        ]),
        ("0.1.11.0", "2026-11-28", [
            "Added recent item categories.",
            "Improved category ordering, English UI and display controls.",
        ]),
    ];
}
