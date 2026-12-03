using RogueStars.Client.World;
using UnityEditor;
using UnityEngine;

namespace RogueStars.Client.Editor
{
    /// <summary>
    /// Every texture dropped under <c>Assets/Art/</c> (generated board backgrounds, tile sprites, the hero) imports as a
    /// single UI sprite without mip maps, full-rect mesh, alpha as transparency: no manual import settings when an asset is
    /// added next to a line in <c>ArtCatalog</c>.
    /// </summary>
    public sealed class ArtImportSettings : AssetPostprocessor
    {
        public const string ArtRoot = "Assets/Art/";
        public const string WormRigRoot = "Assets/WormRig/";

        private void OnPreprocessTexture()
        {
            if (assetPath.StartsWith(WormRigRoot)) { AndroidAstc((TextureImporter)assetImporter, false); return; } // the rig keeps its own settings, ASTC on Android
            if (!assetPath.StartsWith(ArtRoot)) return;
            var ti = (TextureImporter)assetImporter;
            if (AppIconImport.Handles(assetPath)) { AppIconImport.Configure(ti); return; } // launcher icons: plain textures
            if (Lava3D(ti)) return;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.maxTextureSize = assetPath.Contains("/Art/Slice/Battle/battle_") && !assetPath.EndsWith("battle_meadow.png") ? 4096 : 2048; // the 1080 × 2400 layout backgrounds at full size
            var s = new TextureImporterSettings();
            ti.ReadTextureSettings(s);
            s.spriteMeshType = SpriteMeshType.FullRect;
            s.spriteAlignment = (int)SpriteAlignment.Center;
            s.spritePixelsPerUnit = 100;
            // art that stands on the board: the pivot is its ground contact (footprint centre over the lowest solid row,
            // transparent padding ignored), so the board seats it on its tile / slot / ground spot (SpriteContact)
            if (IsStanding(assetPath))
            {
                var c = ContactOfFile(assetPath, out int w, out int h);
                if (c.Valid)
                {
                    s.spriteAlignment = (int)SpriteAlignment.Custom;
                    s.spritePivot = SpriteContact.Pivot01(c, w, h);
                }
            }
            // City buildings stand on an iso foundation plate: the pivot is the plate's bottom-face centre (SpriteContact.FindPlate),
            // so CityWorld seats the plate on the building's footprint
            if (IsBuilding(assetPath))
            {
                var c = PlateOfFile(assetPath, out int w, out int h);
                if (c.Valid)
                {
                    s.spriteAlignment = (int)SpriteAlignment.Custom;
                    s.spritePivot = SpriteContact.Pivot01(c, w, h);
                }
            }
            // UI kit v2 (KitImportRules): 9-slice borders from the kit table scaled to the file's size, bilinear, high-quality
            // compression (no blocky ASTC 6x6 halos on the navy outlines); icons downscaled to 256 (drawn at ≤ 160 px, no mips)
            var kitId = KitImportRules.IdOf(assetPath);
            if (kitId != null)
            {
                ti.GetSourceTextureWidthAndHeight(out int kw, out int kh);
                s.spriteBorder = KitImportRules.Border(kitId, kw, kh);
                s.filterMode = FilterMode.Bilinear;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.maxTextureSize = KitImportRules.IsIcon(kitId) ? 256 : 2048;
            }
            // UI kit v3 (Kit3ImportRules): the measured 9-slice border of the piece, bilinear, high-quality compression; the small
            // pieces (UI icons, markers, medals) capped at 256 and mip-mapped below, the rest at their file size (never upscaled)
            var kit3Id = Kit3ImportRules.IdOf(assetPath);
            if (kit3Id != null)
            {
                ti.GetSourceTextureWidthAndHeight(out int k3w, out int k3h);
                s.spriteBorder = Kit3ImportRules.Border(kit3Id, k3w, k3h);
                s.filterMode = FilterMode.Bilinear;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.maxTextureSize = Kit3ImportRules.IsSmall(kit3Id) ? 256 : 2048; // room for the high-res files that replace these at the same path
            }
            // small icons (owner, 2026-11-28: highlights and fine detail turned into noise at phone size): mip maps with a
            // Kaiser filter + trilinear sampling, so a 256 px icon drawn at 48–90 px is averaged down instead of point-picking
            // bright specks (sizes keep their caps: a big centrepiece like the tombstone stays sharp)
            if (IsSmallIcon(assetPath, kitId))
            {
                ti.mipmapEnabled = true;
                ti.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
                ti.borderMipmap = false;
                s.filterMode = FilterMode.Trilinear;
                s.mipmapEnabled = true;
            }
            ti.SetTextureSettings(s);
            // parts v2 item icons (PartsImportRules; ~450 px trimmed crops drawn at ≤ ~200 px in tiles): capped at 256 like the small kit icons
            if (assetPath.Contains("/Art/Parts/")) ti.maxTextureSize = 256;
            // trimmed props / NPCs / markers / buildings (≤ 768 px sources): capped at 1024, compressed (ASTC on Android) like the rest
            if ((assetPath.Contains("/Art/Run/") || assetPath.Contains("/Art/Slice/Markers/") || assetPath.Contains("/Art/Slice/SetPieces/") || IsBuilding(assetPath)))
            {
                ti.maxTextureSize = 1024;
                ti.textureCompression = TextureImporterCompression.Compressed;
            }
            // slice textures are sampled by the code-drawn tile faces (IsoArt.Top), and tile across the ground
            if (assetPath.Contains("/Art/Slice/Textures/")) { ti.isReadable = true; ti.wrapMode = TextureWrapMode.Repeat; }
            // Android: ASTC, which compresses any size. Unity's default (ETC2) only compresses sizes that are multiples of 4 and
            // stored every other texture uncompressed: 861 MB of textures in the 2026-12-01 build. 4x4 blocks (8 bits a pixel)
            // keep the outlines of UI, icons and characters crisp; the big full-screen pictures take 6x6 (3.6 bits a pixel)
            // small icons are drawn at ≤ ~200 px (skills up to ~300 in their detail sheet): no need for 1024 px files in the build
            if (assetPath.Contains("/Art/Skills/")) ti.maxTextureSize = Mathf.Min(ti.maxTextureSize, 512);
            else if (IsSmallIcon(assetPath, kitId) && !IsCentrepiece(assetPath)) ti.maxTextureSize = Mathf.Min(ti.maxTextureSize, 256);
            AndroidAstc(ti, IsBigPicture(assetPath));
        }

        /// <summary>
        /// The 3D lava level's pack (<c>Art/Lava3D</c>, owner 2026-12-03): the <c>tex_*</c> ground textures repeat (mip-mapped, the
        /// terrain shader tiles them), the <c>fx_*</c> particle textures plain and small, the sky a big picture; every other piece
        /// (props, flora, critters, decals) a mip-mapped sprite (seen small at a distance), standing art pivoted on its ground contact.
        /// </summary>
        private bool Lava3D(TextureImporter ti)
        {
            if (!System.Text.RegularExpressions.Regex.IsMatch(assetPath, "/Art/[A-Za-z]+3D/")) return false; // every biome's 3D pack (Lava3D, ToxicSwamp3D, …)
            string id = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            if (id.StartsWith("tex_") || id.StartsWith("fx_"))
            {
                ti.textureType = TextureImporterType.Default;
                ti.mipmapEnabled = true;
                ti.alphaIsTransparency = id.StartsWith("fx_");
                ti.wrapMode = id.StartsWith("tex_") ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                ti.filterMode = FilterMode.Trilinear;
                ti.anisoLevel = id.StartsWith("tex_") ? 4 : 1;
                ti.maxTextureSize = id.StartsWith("tex_") ? 1024 : 256;
                AndroidAstc(ti, id.StartsWith("tex_"));
                return true;
            }
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true;
            bool sky = id.StartsWith("sky_");
            ti.mipmapEnabled = !sky;
            ti.maxTextureSize = sky ? 2048 : 512;
            var s = new TextureImporterSettings();
            ti.ReadTextureSettings(s);
            s.spriteMeshType = SpriteMeshType.FullRect;
            s.spriteAlignment = (int)SpriteAlignment.Center;
            s.spritePixelsPerUnit = 100;
            s.filterMode = sky ? FilterMode.Bilinear : FilterMode.Trilinear;
            s.mipmapEnabled = !sky;
            bool flat = id.StartsWith("decal_") || id.StartsWith("bonus_pool") || id == "bonus_crater";
            if (!sky && !flat)
            {
                var c = ContactOfFile(assetPath, out int w, out int h);
                if (c.Valid) { s.spriteAlignment = (int)SpriteAlignment.Custom; s.spritePivot = SpriteContact.Pivot01(c, w, h); }
            }
            ti.SetTextureSettings(s);
            AndroidAstc(ti, sky);
            return true;
        }

        private static void AndroidAstc(TextureImporter ti, bool big)
        {
            var android = ti.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = ti.maxTextureSize;
            android.format = big ? TextureImporterFormat.ASTC_6x6 : TextureImporterFormat.ASTC_4x4;
            ti.SetPlatformTextureSettings(android);
        }

        /// <summary>Icons that are also drawn big (the revive's tombstone): they keep their size.</summary>
        public static bool IsCentrepiece(string path) => path.EndsWith("/Run/Icons/tombstone.png");

        /// <summary>Full-screen pictures (skies, loading art, biome backgrounds, the story's ground): ASTC 6x6 on Android.</summary>
        public static bool IsBigPicture(string path) =>
            path.Contains("/Art/Hub/Scene/") || path.Contains("/Art/Ui/Loading/") || path.EndsWith("/background.png")
            || path.Contains("/Art/Slice/Battle/battle_") || path.EndsWith("/Story/Crash/ground.png") || path.EndsWith("/Story/Parts/closeup.png")
            || path.EndsWith("/Story/Biomass/kitchen.png") || path.EndsWith("/Story/Biomass/divine_sky.png")
            || path.EndsWith("/Story/Aliens/stump_overhead.png") || path.EndsWith("/Story/Aliens/stump_side.png") || path.EndsWith("/Story/Aliens/squad.png")
            || path.EndsWith("/Story/City/valley.png") || path.EndsWith("/Art/Pulls/chamber.png");

        /// <summary>Bumped when the import rules change (Unity reimports the art): 2 = ground-contact pivots of standing art (3: footprint x over the lower quarter; 4: the hero worm stands too; 5: mip-mapped small icons; the Lava3D pack imports by its own rule).</summary>
        public override uint GetVersion() => 10; // 8: ASTC on Android; 9: icon caps, the worm rig too

        /// <summary>Reimports the standing board art (after a change of the contact rules; batch: -executeMethod).</summary>
        [MenuItem("Tools/Art/Reimport Standing Art (contact pivots)")]
        public static void ReimportStanding()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Art/Resources/Art/Slice", "Assets/Art/Resources/Art/Hero" }))
            {
                var p = AssetDatabase.GUIDToAssetPath(guid);
                if (IsStanding(p)) AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>Board art that stands on the ground: tile markers, set pieces, scatter props and the hero worm (the board token).</summary>
        public static bool IsStanding(string path) =>
            path.Contains("/Art/Slice/Markers/") || path.Contains("/Art/Slice/SetPieces/") || path.Contains("/Art/Slice/Scatter/") || path.Contains("/Art/Hero/");

        /// <summary>
        /// Icons drawn small (≤ ~200 px at 1080 width): skills, statuses, hub / run / summon icons, HUD icons, part art and the
        /// UI kit icons (bar icons included). They get mip maps so fine highlights average out instead of aliasing.
        /// </summary>
        public static bool IsSmallIcon(string path, string kitId = null) =>
            (kitId != null && KitImportRules.IsIcon(kitId))
            || Kit3ImportRules.IsSmall(Kit3ImportRules.IdOf(path))
            || path.Contains("/Art/Skills/") || path.Contains("/Art/Status/") || path.Contains("/Art/Hub/Icons/")
            || path.Contains("/Art/Run/Icons/") || path.Contains("/Art/Summon/Icons/") || path.Contains("/Art/Slice/Hud/")
            || path.Contains("/Art/Parts/");

        /// <summary>City building art (one per blueprint, standing on its foundation plate).</summary>
        public static bool IsBuilding(string path) => path.Contains("/Art/City/Buildings/");

        /// <summary>The foundation plate of a building PNG (read from disk): its bottom-face centre and width.</summary>
        public static ContactInfo PlateOfFile(string path, out int w, out int h)
        {
            w = h = 0;
            try
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!tex.LoadImage(System.IO.File.ReadAllBytes(path))) { Object.DestroyImmediate(tex); return default; }
                w = tex.width; h = tex.height;
                var c = SpriteContact.FindPlate(tex.GetPixels32(), w, h);
                Object.DestroyImmediate(tex);
                return c;
            }
            catch (System.IO.IOException) { return default; }
        }

        /// <summary>
        /// The ground contact of a source PNG (read from disk, so the compressed import does not matter). A hero skin
        /// (<c>Art/Hero/Skins/</c>) stands where the base worm stands: same canvas, same body, its cape / pets / glow must not
        /// lift or shift it, so its contact is the base worm's (<see cref="ContactSource"/>).
        /// </summary>
        public static ContactInfo ContactOfFile(string path, out int w, out int h)
        {
            w = h = 0;
            path = ContactSource(path);
            try
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!tex.LoadImage(System.IO.File.ReadAllBytes(path))) { Object.DestroyImmediate(tex); return default; }
                w = tex.width; h = tex.height;
                var c = SpriteContact.Find(tex.GetPixels32(), w, h);
                Object.DestroyImmediate(tex);
                return c;
            }
            catch (System.IO.IOException) { return default; }
        }

        /// <summary>The file whose ground contact <paramref name="path"/> uses: a hero skin → the base worm (<c>Art/Hero/hero_worm.png</c>), else itself.</summary>
        public static string ContactSource(string path)
        {
            const string skins = "/Art/Hero/Skins/";
            int i = path == null ? -1 : path.IndexOf(skins, System.StringComparison.Ordinal);
            return i < 0 ? path : path.Substring(0, i) + "/Art/Hero/hero_worm.png";
        }
    }
}
