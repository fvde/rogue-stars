using System.IO;
using RogueStars.Client.World.Terrain;
using UnityEditor;
using UnityEngine;

namespace RogueStars.Client.Editor
{
    /// <summary>
    /// Bakes the 3D run board's shared ground pieces into Resources at build time (BuildAndroid runs it before every build; the
    /// files are git-ignored): the terrain's detail texture. The ground itself is made per map when a board opens (PlanetSurfaceGen).
    /// </summary>
    public static class PlanetSurfaceBake
    {
        public const string Dir = "Assets/Art/Resources/Art/Planet";

        [MenuItem("Rogue Stars/Bake planet surfaces")]
        public static void BakeAll()
        {
            Directory.CreateDirectory(Dir);
            BakeDetail();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        /// <summary>The grey tiling detail texture the terrain shader multiplies (PlanetSurfaceGen.Detail).</summary>
        private static void BakeDetail()
        {
            var tex = PlanetSurfaceGen.Detail();
            string path = Dir + "/surface_detail.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(tex, path);
        }
    }
}
