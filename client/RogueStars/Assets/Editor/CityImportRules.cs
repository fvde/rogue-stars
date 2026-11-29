using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace RogueStars.Client.Editor
{
    /// <summary>
    /// The owner's clean City art (2026-11-29): <c>~/AI/assets-incoming/buildings-clean/bp_&lt;id&gt;.png</c> (env
    /// <c>ROGUESTARS_BUILDINGS_CLEAN</c> overrides the root), one per blueprint id plus the plaza (<c>bp_city_plaza</c>, 3×3 with
    /// the fireplace) → <c>Assets/Art/Resources/Art/City/Buildings/&lt;id&gt;.png</c> (<c>ArtCatalog.Building</c>,
    /// <c>CityArt.Plaza</c>), part of every <see cref="ArtImporter.Import"/> run (it replaces the old "buildings/*"
    /// slice picks). Each file is trimmed to its opaque pixels; the import then sets its pivot on the foundation plate
    /// (<see cref="ArtImportSettings.IsBuilding"/>). The source files are never changed.
    /// </summary>
    public static class CityImportRules
    {
        public const string DestFolder = "Art/City/Buildings/";

        public static string DefaultRoot => Environment.GetEnvironmentVariable("ROGUESTARS_BUILDINGS_CLEAN")
                                            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AI/assets-incoming/buildings-clean");

        /// <summary>The import plan: one trimmed item per <c>&lt;root&gt;/bp_*.png</c>.</summary>
        public static List<ArtImportItem> Plan(string root, Func<string, IEnumerable<string>> files) =>
            files(root)
                .Where(f => Path.GetFileName(f).StartsWith("bp_", StringComparison.Ordinal) && f.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                .Select(f =>
                {
                    var id = Path.GetFileNameWithoutExtension(f);
                    return new ArtImportItem { Kind = ArtKind.Slice, Id = "buildings/" + id, Source = f, Dest = DestFolder + id + ".png", Trim = true };
                })
                .ToList();
    }
}
