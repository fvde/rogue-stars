using System.IO;
using RogueStars.Client.World.Terrain;
using UnityEditor;
using UnityEngine;

namespace RogueStars.Client.Editor
{
    /// <summary>
    /// Bakes the 3D run board's planet surfaces (<see cref="PlanetSurfaceGen"/>) into Resources assets at build time (BuildAndroid
    /// runs it before every build; the files are git-ignored). The game only loads them.
    /// </summary>
    public static class PlanetSurfaceBake
    {
        public const string Dir = "Assets/Art/Resources/Art/Planet";

        [MenuItem("Rogue Stars/Bake planet surfaces")]
        public static void BakeAll()
        {
            Directory.CreateDirectory(Dir);
            foreach (var spec in PlanetSurfaceSpec.All)
            {
                var r = PlanetSurfaceGen.Generate(spec);
                var mesh = PlanetSurfaceGen.ToMesh(r, "surface_" + spec.Biome);
                MeshUtility.SetMeshCompression(mesh, ModelImporterMeshCompression.Medium);
                MeshUtility.Optimize(mesh);
                string path = Dir + "/surface_" + spec.Biome + ".asset";
                AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(mesh, path);
                Debug.Log("[PlanetSurfaceBake] " + path + " (" + r.Vertices.Length + " vertices)");
            }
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
