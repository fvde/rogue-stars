using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RogueStars.Client.Editor
{
    /// <summary>
    /// The owner's delivery of 2026-12-02 (<c>~/AI/assets-incoming/owner_2026-12-02/</c>, env <c>ROGUESTARS_OWNER_ART</c> overrides the
    /// root), part of every <see cref="ArtImporter.Import"/> run; the source files are never changed:
    /// <list type="bullet">
    /// <item><c>bosses/*.png</c>: every boss sprite (the ten campaign bosses, replacing the old "bosses/*" picks, and nine new ones the
    /// invasions use) → <c>Art/Enemies</c>, square, untrimmed like their peers;</item>
    /// <item><c>icons/*.png</c>: the side-rail tab icons → <c>Art/Ui/Kit</c>, trimmed like the kit icons;</item>
    /// <item><c>skill_icons/*.png</c>: run skill icons (Pain Fuel) → <c>Art/Skills</c>, trimmed like the skill icons.</item>
    /// </list>
    /// </summary>
    public static class OwnerArtImportRules
    {
        public static string DefaultRoot => Environment.GetEnvironmentVariable("ROGUESTARS_OWNER_ART")
                                            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AI/assets-incoming/owner_2026-12-02");

        private static readonly (string folder, string dest, bool trim)[] Folders =
        {
            ("bosses", "Art/Enemies/", false),
            ("icons", "Art/Ui/Kit/", true),
            ("skill_icons", "Art/Skills/", true),
            ("battle", "Art/Slice/Battle/", false), // the layout battle backgrounds (1080 × 2400, full frame; BattleLayouts)
        };

        public static List<ArtImportItem> Plan(string root, Func<string, IEnumerable<string>> files)
        {
            var items = new List<ArtImportItem>();
            foreach (var (folder, dest, trim) in Folders)
                foreach (var f in files(Path.Combine(root, folder)).Where(f => f.EndsWith(".png", StringComparison.OrdinalIgnoreCase)).OrderBy(f => f, StringComparer.Ordinal))
                {
                    var id = Path.GetFileNameWithoutExtension(f);
                    items.Add(new ArtImportItem { Kind = ArtKind.Slice, Id = "owner/" + folder + "/" + id, Source = f, Dest = dest + id + ".png", Trim = trim });
                }
            return items;
        }
    }
}
