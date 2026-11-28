namespace AlxBag;

internal static class ProjectInfo
{
    public const string Name = "AlxBag";
    public const string Author = "AlxBag contributors";
    public const string Publisher = "Kichiro42";
    public const string Version = "1.0.1.0";
    public const string GitHubUrl = "https://github.com/Kichiro42/AlxBag";
    public const string KoFiUrl = "https://ko-fi.com/kichiro42";

    public static readonly (string Version, string Date, string[] Changes)[] Changelog =
    [
        ("1.0.1.0", "2026-11-28", [
            "Fixed Dalamud package version metadata and reduced the plugin icon to a supported resolution.",
        ]),
        ("1.0.0.0", "2026-11-28", [
            "First stable release of AlxBag.",
            "Added independent profiles, Retainer inventory views, multiple layouts and native inventory interactions.",
            "Included the AlxBag icon in the distributable plugin package.",
            "Refined Retainer window detection and documented native window behavior.",
        ]),
        ("0.1.12.1", "2026-11-28", [
            "Added the AlxBag icon to the Dalamud plugin browser and About page.",
            "Added a visible Ko-fi support link to the project documentation.",
        ]),
        ("0.1.12.0", "2026-11-28", [
            "Added Retainer inventory window and Retainer category support.",
            "Added Grid, Grid mini, List and List mini layouts.",
            "Added category assignment through Ctrl + Right-click.",
            "Added resizable category sidebars and improved inventory organization.",
            "Added Ko-fi support link and project information.",
            "Added isolated profiles for layout, categories, rules, favorites, pinned/recent items and Retainer settings.",
            "Added the AlxBag project icon to the About page and Dalamud plugin manifest.",
        ]),
        ("0.1.11.0", "2026-11-28", [
            "Added pinned and recent item categories.",
            "Improved category ordering, English UI and display controls.",
        ]),
    ];
}
