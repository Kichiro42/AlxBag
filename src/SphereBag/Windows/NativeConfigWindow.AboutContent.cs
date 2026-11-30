using System.Numerics;
using Dalamud.Interface.Textures;
using Dalamud.Utility;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Nodes;

namespace SphereBag.Windows;

internal sealed unsafe partial class NativeConfigWindow
{
    private sealed class AboutContent
    {
        private readonly ConfigPage page;
        private readonly ImGuiImageNode? icon;
        private readonly List<(TextNode Node, float BottomSpacing)> changelogLines = [];
        private ISharedImmediateTexture? iconTexture;

        public AboutContent(ConfigPage page)
        {
            this.page = page;
            var content = page.Content;
            var textX = 4f;
            var iconPath = Path.Combine(Plugin.PluginInterface.AssemblyLocation.DirectoryName ?? string.Empty,
                "spherebag-icon.png");
            if (File.Exists(iconPath))
            {
                icon = new ImGuiImageNode
                {
                    Position = new Vector2(4, 4),
                    Size = new Vector2(120),
                    FitTexture = true,
                    IsVisible = false,
                };
                icon.AttachNode(content);
                iconTexture = Plugin.Textures.GetFromFile(iconPath);
                textX = 142;
            }

            var title = AddLabel(content, ProjectInfo.Name, 2);
            title.X = textX;
            title.Height = 26;
            title.FontSize = 18;
            AddLabel(content, "A categorized inventory and Retainer view for Final Fantasy XIV Dalamud.", 32).X = textX;
            AddLabel(content, $"Version: {ProjectInfo.Version}", 56).X = textX;
            AddLabel(content, $"Developed by: {ProjectInfo.Author}", 78).X = textX;
            AddLabel(content, $"Published by: {ProjectInfo.Publisher}", 100).X = textX;

            AddButton(content, new Vector2(textX, 130), new Vector2(170, 28), "GitHub repository",
                () => Util.OpenLink(ProjectInfo.GitHubUrl));
            AddButton(content, new Vector2(textX + 182, 130), new Vector2(100, 28), "Ko-fi",
                () => Util.OpenLink(ProjectInfo.KoFiUrl));

            AddHeading(content, "Changelog", 178);
            foreach (var release in ProjectInfo.Changelog)
            {
                var version = AddLabel(content, $"{release.Version} · {release.Date}", 0);
                version.FontSize = 16;
                changelogLines.Add((version, 4));

                for (var i = 0; i < release.Changes.Length; i++)
                {
                    var change = AddLabel(content, $"• {release.Changes[i]}", 0);
                    change.X = 16;
                    change.TextFlags = TextFlags.MultiLine | TextFlags.WordWrap;
                    changelogLines.Add((change, i + 1 == release.Changes.Length ? 12 : 0));
                }
            }
        }

        public void ApplyLayout()
        {
            var y = 210f;
            foreach (var (node, bottomSpacing) in changelogLines)
            {
                node.Y = y;
                var width = Math.Max(1, page.Content.Width - node.X - 4);
                if (node.Width != width) node.Width = width;
                var height = Math.Max(20, node.GetTextDrawSize(considerScale: false).Y + 4);
                if (node.Height != height) node.Height = height;
                y += height + bottomSpacing;
            }
            if (page.Scroller.ContentHeight != y) page.Scroller.ContentHeight = y;
        }

        public void Update()
        {
            if (iconTexture is null || icon is null || !page.Scroller.IsVisible) return;
            // Only touch the native image while this addon still owns it.
            if (iconTexture.TryGetWrap(out var wrap, out var error))
            {
                iconTexture = null;
                icon.LoadTexture(wrap.CreateWrapSharingLowLevelResource());
                icon.TextureSize = wrap.Size;
                icon.IsVisible = true;
            }
            else if (error is not null)
            {
                iconTexture = null;
                Plugin.Log.Debug("SphereBag could not load the About icon ({Reason}).", error.Message);
            }
        }
    }
}
