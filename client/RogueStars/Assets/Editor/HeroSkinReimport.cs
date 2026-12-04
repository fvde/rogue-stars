using UnityEditor;

namespace RogueStars.Client.Editor
{
    /// <summary>Re-runs the import settings of the hero skins (their pivots follow ArtImportSettings.ContactSource). Batch: -executeMethod RogueStars.Client.Editor.HeroSkinReimport.Run</summary>
    public static class HeroSkinReimport
    {
        public static void Run()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Art/Resources/Art/Hero" }))
                AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(guid), ImportAssetOptions.ForceUpdate);
            AssetDatabase.SaveAssets();
        }
    }
}
