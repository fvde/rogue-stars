using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using RogueStars.Client.UiKit;
using RogueStars.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace RogueStars.Client.Editor
{
    /// <summary>
    /// Modular controls V2 (docs/design/ui-modular-controls.md): builds every generated asset, deterministic and re-runnable
    /// (existing assets are updated in place, GUIDs kept):
    /// <list type="number">
    /// <item>copies the package's 8 mask PNGs, 31 ordinary sprites and themes / manifest / legacy_mapping JSON from
    /// <c>~/AI/assets-incoming/modular_v2</c> (env <c>ROGUESTARS_MODULAR_V2</c>) to <c>Assets/Ui/Modular</c> (only changed bytes;
    /// the art is never edited; <see cref="ModularImportSettings"/> applies the package's import settings and 9-slice borders);</item>
    /// <item>the TMP font assets (Paytone One, Fredoka; dynamic SDF) and their Outlined / Dim presets in <c>Resources/Fonts/TMP</c>;</item>
    /// <item>24 shared ButtonMask materials (6 themes × 2 shapes × 2 states, colours from themes.json) and 12 <see cref="RSButtonSkin"/>s;</item>
    /// <item>the control prefabs and the <see cref="RSControlTheme"/> (Resources).</item>
    /// </list>
    /// Batch: <c>-executeMethod RogueStars.Client.Editor.ModularControlsSetup.ImportTmpEssentials</c> once (TMP Essential
    /// Resources), then <c>…ModularControlsSetup.Build</c>.
    /// </summary>
    public static class ModularControlsSetup
    {
        public const string Root = "Assets/Ui/Modular";
        public const string MasksDir = Root + "/Masks", SpritesDir = Root + "/Sprites", DataDir = Root + "/Data", MaterialsDir = Root + "/Materials",
            SkinsDir = Root + "/Skins", PrefabsDir = Root + "/Prefabs", ResourcesDir = Root + "/Resources", ShaderPath = Root + "/Shaders/RSButtonMask.shader";
        public const string TmpDir = "Assets/Resources/Fonts/TMP";
        public static readonly string[] Themes = { "blue", "green", "gold", "purple", "red", "gray" };
        public static readonly string[] Shapes = { "rect", "round" };
        public static readonly string[] States = { "normal", "pressed" };

        /// <summary>The additive tile / bar package (modular_tiles_bars): its own folders, so its track / fill never clash with V2's.</summary>
        public const string TilesRoot = Root + "/TilesBars";
        public const string TilesMasksDir = TilesRoot + "/Masks", TilesSpritesDir = TilesRoot + "/Sprites", TilesDataDir = TilesRoot + "/Data";
        /// <summary>Tile themes in <see cref="RSTile"/> order, fill themes in <see cref="RSFill"/> order (themes.json keys).</summary>
        public static readonly string[] TileThemes = { "common", "rare", "epic", "legendary", "mythic", "neutral" };
        public static readonly string[] FillThemes = { "health", "shield", "rage", "season", "xp" };

        public static string TilesSourceRoot => Environment.GetEnvironmentVariable("ROGUESTARS_MODULAR_TILES")
                                                ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AI/assets-incoming/modular_tiles_bars");

        public static string TileMaterialPath(string theme) => MaterialsDir + "/RSTile_" + theme + ".mat";
        public static string TileSkinPath(string theme) => SkinsDir + "/RSSkin_tile_" + theme + ".asset";
        public static string BarMaterialPath(string piece) => MaterialsDir + "/RSBar_" + piece + ".mat";
        public static string TilesMaskPath(string geometry, char ab) => TilesMasksDir + "/" + geometry + "_mask_" + ab + ".png";

        public static string SourceRoot => Environment.GetEnvironmentVariable("ROGUESTARS_MODULAR_V2")
                                           ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AI/assets-incoming/modular_v2");

        public static string MaterialPath(string theme, string shape, string state) => MaterialsDir + "/RSButton_" + theme + "_" + shape + "_" + state + ".mat";
        public static string SkinPath(string theme, string shape) => SkinsDir + "/RSSkin_" + theme + "_" + shape + ".asset";
        public static string MaskPath(string shape, string state, char ab) => MasksDir + "/base_" + shape + "_" + state + "_mask_" + ab + ".png";

        // ---- TMP essentials ----------------------------------------------------------------------------------------------

        [MenuItem("Tools/UI/Import TMP Essentials")]
        public static void ImportTmpEssentials()
        {
            if (File.Exists("Assets/TextMesh Pro/Resources/TMP Settings.asset")) { Debug.Log("[modular] TMP essentials present"); return; }
            var pkg = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(TMP_Text).Assembly);
            var path = Path.Combine(pkg.resolvedPath, "Package Resources", "TMP Essential Resources.unitypackage");
            AssetDatabase.ImportPackage(path, false);
            Debug.Log("[modular] importing " + path);
        }

        /// <summary>Batch (without -quit): the package import finishes on a later editor tick, then the editor exits.</summary>
        public static void ImportTmpEssentialsCli()
        {
            if (File.Exists("Assets/TextMesh Pro/Resources/TMP Settings.asset")) { EditorApplication.Exit(0); return; }
            AssetDatabase.importPackageCompleted += _ => { AssetDatabase.Refresh(); Debug.Log("[modular] TMP essentials imported"); EditorApplication.Exit(0); };
            AssetDatabase.importPackageFailed += (_, e) => { Debug.LogError("[modular] TMP import failed: " + e); EditorApplication.Exit(1); };
            ImportTmpEssentials();
        }

        // ---- build -------------------------------------------------------------------------------------------------------

        [MenuItem("Tools/UI/Build Modular Controls")]
        public static void Build()
        {
            CopySources();
            CopyTilesSources();
            BuildFonts();
            BuildMaterialsAndSkins();
            BuildTileAndBarMaterials();
            BuildPrefabs();
            AssetDatabase.SaveAssets();
            Debug.Log("[modular] build done");
        }

        /// <summary>Copy the package files that changed (bytes), then import them with the package's settings.</summary>
        public static void CopySources()
        {
            var src = SourceRoot;
            if (!Directory.Exists(src)) { Debug.LogWarning("[modular] no package at " + src + ": using the committed copies"); return; }
            int written = 0;
            written += CopyDir(Path.Combine(src, "Runtime", "Masks"), MasksDir, "*.png");
            written += CopyDir(Path.Combine(src, "Runtime", "Sprites"), SpritesDir, "*.png");
            Directory.CreateDirectory(DataDir);
            foreach (var f in new[] { "themes.json", "manifest.json", "legacy_mapping.json" }) written += CopyFile(Path.Combine(src, f), Path.Combine(DataDir, f));
            AssetDatabase.Refresh();
            Debug.Log("[modular] copied " + written + " changed files");
        }

        /// <summary>The tile / bar package: 10 masks, 5 ordinary (fallback / reference) sprites, themes / manifest / migration / QA JSON.</summary>
        public static void CopyTilesSources()
        {
            var src = TilesSourceRoot;
            if (!Directory.Exists(src)) { Debug.LogWarning("[modular] no tiles package at " + src + ": using the committed copies"); return; }
            int written = 0;
            written += CopyDir(Path.Combine(src, "Runtime", "Masks"), TilesMasksDir, "*.png");
            written += CopyDir(Path.Combine(src, "Runtime", "Sprites"), TilesSpritesDir, "*.png");
            Directory.CreateDirectory(TilesDataDir);
            foreach (var f in new[] { "themes.json", "manifest.json", "migration.json", "QA.json" }) written += CopyFile(Path.Combine(src, f), Path.Combine(TilesDataDir, f));
            AssetDatabase.Refresh();
            Debug.Log("[modular] tiles: copied " + written + " changed files");
        }

        private static int CopyDir(string from, string to, string pattern)
        {
            Directory.CreateDirectory(to);
            int n = 0;
            foreach (var f in Directory.GetFiles(from, pattern).OrderBy(x => x, StringComparer.Ordinal)) n += CopyFile(f, Path.Combine(to, Path.GetFileName(f)));
            return n;
        }

        private static int CopyFile(string from, string to)
        {
            if (!File.Exists(from)) return 0;
            var bytes = File.ReadAllBytes(from);
            if (File.Exists(to) && File.ReadAllBytes(to).SequenceEqual(bytes)) return 0;
            File.WriteAllBytes(to, bytes);
            return 1;
        }

        // ---- fonts -------------------------------------------------------------------------------------------------------

        /// <summary>The characters baked into the dynamic atlases up front (ASCII + the symbols the UI uses); the rest is added on demand.</summary>
        public static readonly string Prebaked = " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~"
            + Range(0x00A0, 0x00FF) + Range(0x2010, 0x2027) + Range(0x2030, 0x203A) + "−€™№";

        private static string Range(int from, int to) { var sb = new System.Text.StringBuilder(); for (int c = from; c <= to; c++) sb.Append((char)c); return sb.ToString(); }

        public static void BuildFonts()
        {
            Directory.CreateDirectory(TmpDir);
            var display = Font("Assets/Resources/Fonts/PaytoneOne-Regular.ttf", KitLabel.DisplayFont);
            var body = Font("Assets/Resources/Fonts/Fredoka-Regular.ttf", KitLabel.BodyFont);
            // the glyphs Paytone One / Fredoka lack (★ ☆ ✓ ✕ → ⚒ …: the legacy Text took them from the OS font) come from DejaVu Sans
            var symbols = Font("Assets/Resources/Fonts/DejaVuSans.ttf", KitLabel.SymbolFont, SymbolsPrebaked);
            if (display != null && body != null && symbols != null)
            {
                Fallbacks(display, body, symbols);
                Fallbacks(body, symbols);
            }
            foreach (var (fa, isDisplay) in new[] { (display, true), (body, false) })
            {
                if (fa == null) continue;
                Preset(fa, KitLabel.PresetName(isDisplay, KitLabelStyle.Outlined), new Color(1, 1, 1, 1), KitV2.Ink);
                Preset(fa, KitLabel.PresetName(isDisplay, KitLabelStyle.Dim), new Color(0.72f, 0.74f, 0.80f, 1), new Color(KitV2.Ink.r, KitV2.Ink.g, KitV2.Ink.b, 0.6f));
            }
        }

        /// <summary>The symbols the UI strings use that the kit fonts lack, baked into the fallback up front.</summary>
        public const string SymbolsPrebaked = "★☆✓✔✕✖✗⚒☾☀◐↶⟳▦⌫✥▣○●◆◇▲▼►◄→←↑↓⇄≥≤∞»«›‹·×−…—–♥♦♣♠⚡✦✧";

        private static void Fallbacks(TMP_FontAsset fa, params TMP_FontAsset[] chain)
        {
            var list = chain.ToList();
            if (fa.fallbackFontAssetTable != null && fa.fallbackFontAssetTable.SequenceEqual(list)) return;
            fa.fallbackFontAssetTable = list;
            EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
        }

        private static TMP_FontAsset Font(string ttfPath, string name, string prebaked = null)
        {
            prebaked = prebaked ?? Prebaked;
            var ttf = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
            if (ttf == null) { Debug.LogError("[modular] missing font " + ttfPath); return null; }
            var path = TmpDir + "/" + name + ".asset";
            var fa = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (fa == null)
            {
                fa = TMP_FontAsset.CreateFontAsset(ttf, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, false);
                fa.name = name;
                AssetDatabase.CreateAsset(fa, path);
                fa.atlasTextures[0].name = name + " Atlas";
                AssetDatabase.AddObjectToAsset(fa.atlasTextures[0], fa);
                fa.material.name = name + " Material";
                AssetDatabase.AddObjectToAsset(fa.material, fa);
            }
            // static atlases (owner, 2026-11-29: the dynamic ones grew by ~100k lines whenever the editor rendered text, dirtying
            // the repo): every character the UI uses is baked here, nothing is added at runtime. Extra pages instead of a full atlas.
            fa.atlasPopulationMode = AtlasPopulationMode.Dynamic; // to add the set
            fa.isMultiAtlasTexturesEnabled = true;
            if (!fa.TryAddCharacters(prebaked, out var missing) && !string.IsNullOrEmpty(missing))
                Debug.Log("[modular] " + name + " has no glyph for: " + missing + " (the fallback chain covers them)");
            fa.atlasPopulationMode = AtlasPopulationMode.Static;
            EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
            return fa;
        }

        /// <summary>A preset material of <paramref name="fa"/>: the font's SDF material with the thin navy outline grown outward.</summary>
        private static void Preset(TMP_FontAsset fa, string name, Color face, Color outline)
        {
            var path = TmpDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(fa.material); AssetDatabase.CreateAsset(m, path); }
            else m.CopyPropertiesFromMaterial(fa.material);
            m.shader = fa.material.shader;
            m.name = name;
            m.SetTexture(ShaderUtilities.ID_MainTex, fa.atlasTexture);
            m.EnableKeyword("OUTLINE_ON");
            m.SetColor(ShaderUtilities.ID_FaceColor, face);
            m.SetColor(ShaderUtilities.ID_OutlineColor, outline);
            m.SetFloat(ShaderUtilities.ID_OutlineWidth, OutlineWidth);
            m.SetFloat(ShaderUtilities.ID_FaceDilate, OutlineWidth); // the outline sits outside the glyph, like Ui.Outlined
            ShaderUtilities.UpdateShaderRatios(m); // what TMP writes on first use: stored now, so a rebuild changes nothing
            EditorUtility.SetDirty(m);
        }

        /// <summary>SDF outline width of the Outlined / Dim presets (≈ 2 px at a 40 px caption, Ui.OutlineWidth).</summary>
        public const float OutlineWidth = 0.22f;

        // ---- materials and skins -----------------------------------------------------------------------------------------

        public static void BuildMaterialsAndSkins()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (shader == null) throw new InvalidOperationException("missing " + ShaderPath);
            var themes = JObject.Parse(File.ReadAllText(Path.Combine(DataDir, "themes.json")));
            Directory.CreateDirectory(MaterialsDir);
            Directory.CreateDirectory(SkinsDir);
            foreach (var theme in Themes)
            foreach (var shape in Shapes)
            {
                var skin = AssetDatabase.LoadAssetAtPath<RSButtonSkin>(SkinPath(theme, shape));
                if (skin == null) { skin = ScriptableObject.CreateInstance<RSButtonSkin>(); AssetDatabase.CreateAsset(skin, SkinPath(theme, shape)); }
                foreach (var state in States)
                {
                    var path = MaterialPath(theme, shape, state);
                    var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
                    m.shader = shader;
                    m.SetTexture("_MaskB", AssetDatabase.LoadAssetAtPath<Texture2D>(MaskPath(shape, state, 'b')));
                    var pal = (JObject)themes[theme][shape + "_" + state];
                    foreach (var (prop, key) in new[] { ("_Outline", "outline"), ("_Rim", "rim"), ("_Upper", "upper"), ("_Side", "side"), ("_Lower", "lower"), ("_Face", "face"), ("_Highlight", "highlight") })
                    {
                        if (!ColorUtility.TryParseHtmlString((string)pal[key], out var c)) throw new InvalidOperationException(theme + " " + key);
                        m.SetColor(prop, c);
                    }
                    EditorUtility.SetDirty(m);
                    var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(MaskPath(shape, state, 'a'));
                    if (state == "normal") { skin.normal = sprite; skin.normalMaterial = m; }
                    else { skin.pressed = sprite; skin.pressedMaterial = m; }
                }
                EditorUtility.SetDirty(skin);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// The tile / bar materials (shared; palettes from the package's themes.json): 6 tiles (universal tile mask B), the
        /// standard / season frame, the track and 5 fills; the 6 tile skins (normal = pressed: the package has no pressed state).
        /// </summary>
        public static void BuildTileAndBarMaterials()
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (shader == null) throw new InvalidOperationException("missing " + ShaderPath);
            var themesPath = Path.Combine(TilesDataDir, "themes.json");
            if (!File.Exists(themesPath)) { Debug.LogWarning("[modular] no tiles themes.json: tiles / bars skipped"); return; }
            var themes = JObject.Parse(File.ReadAllText(themesPath));
            Directory.CreateDirectory(MaterialsDir);
            Directory.CreateDirectory(SkinsDir);
            foreach (var theme in TileThemes)
            {
                var m = MaskMaterial(shader, TileMaterialPath(theme), "universal_tile", (JObject)themes[theme]);
                var skin = AssetDatabase.LoadAssetAtPath<RSButtonSkin>(TileSkinPath(theme));
                if (skin == null) { skin = ScriptableObject.CreateInstance<RSButtonSkin>(); AssetDatabase.CreateAsset(skin, TileSkinPath(theme)); }
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(TilesMaskPath("universal_tile", 'a'));
                skin.normal = skin.pressed = sprite;
                skin.normalMaterial = skin.pressedMaterial = m;
                EditorUtility.SetDirty(skin);
            }
            MaskMaterial(shader, BarMaterialPath("standard_frame"), "standard_frame", (JObject)themes["standard_frame"]);
            MaskMaterial(shader, BarMaterialPath("season_frame"), "season_frame", (JObject)themes["season_frame"]);
            MaskMaterial(shader, BarMaterialPath("track"), "track", (JObject)themes["track"]);
            foreach (var f in FillThemes) MaskMaterial(shader, BarMaterialPath("fill_" + f), "fill", (JObject)themes[f]);
            AssetDatabase.SaveAssets();
        }

        private static Material MaskMaterial(Shader shader, string path, string geometry, JObject pal)
        {
            if (pal == null) throw new InvalidOperationException("themes.json: no palette for " + path);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            m.SetTexture("_MaskB", AssetDatabase.LoadAssetAtPath<Texture2D>(TilesMaskPath(geometry, 'b')));
            foreach (var (prop, key) in new[] { ("_Outline", "outline"), ("_Rim", "rim"), ("_Upper", "upper"), ("_Side", "side"), ("_Lower", "lower"), ("_Face", "face"), ("_Highlight", "highlight") })
            {
                if (!ColorUtility.TryParseHtmlString((string)pal[key], out var c)) throw new InvalidOperationException(path + " " + key);
                m.SetColor(prop, c);
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---- prefabs -----------------------------------------------------------------------------------------------------

        private static RSButtonSkin Skin(string theme, string shape) => AssetDatabase.LoadAssetAtPath<RSButtonSkin>(SkinPath(theme, shape));
        private static Sprite Sprite(string name) => AssetDatabase.LoadAssetAtPath<Sprite>(SpritesDir + "/" + name + ".png");
        private static Material TextPreset(bool display, KitLabelStyle s) =>
            s == KitLabelStyle.Plain ? AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TmpDir + "/" + (display ? KitLabel.DisplayFont : KitLabel.BodyFont) + ".asset").material
                : AssetDatabase.LoadAssetAtPath<Material>(TmpDir + "/" + KitLabel.PresetName(display, s) + ".mat");
        private static TMP_FontAsset TextFont(bool display) => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(TmpDir + "/" + (display ? KitLabel.DisplayFont : KitLabel.BodyFont) + ".asset");

        public static void BuildPrefabs()
        {
            Directory.CreateDirectory(PrefabsDir);
            Directory.CreateDirectory(ResourcesDir);
            var rect = Save(ButtonRect(), "RSButton_Rect").GetComponent<RSButtonState>();
            var round = Save(ButtonRound(), "RSButton_Round").GetComponent<RSButtonState>();
            var theme = AssetDatabase.LoadAssetAtPath<RSControlTheme>(ResourcesDir + "/" + RSControlTheme.ResourcePath + ".asset");
            if (theme == null) { theme = ScriptableObject.CreateInstance<RSControlTheme>(); AssetDatabase.CreateAsset(theme, ResourcesDir + "/" + RSControlTheme.ResourcePath + ".asset"); }
            theme.rect = Themes.Select(t => Skin(t, "rect")).ToArray();
            theme.round = Themes.Select(t => Skin(t, "round")).ToArray();
            theme.selectionRect = Sprite("selection_rect");
            theme.selectionRound = Sprite("selection_round");
            theme.track = Sprite("track");
            theme.fill = Sprite("fill");
            theme.field = Sprite("field");
            theme.divider = Sprite("divider_time");
            theme.symbols = Directory.GetFiles(SpritesDir, "symbol_*.png").OrderBy(x => x, StringComparer.Ordinal)
                .Select(p => AssetDatabase.LoadAssetAtPath<Sprite>(p.Replace('\\', '/'))).ToArray();
            theme.rectButton = rect;
            theme.roundButton = round;
            theme.toggle = Save(ToggleRow("RSToggle", ToggleKind.Switch), "RSToggle").GetComponent<RSToggleState>();
            theme.checkbox = Save(ToggleRow("RSCheckbox", ToggleKind.Checkbox), "RSCheckbox").GetComponent<RSToggleState>();
            theme.radio = Save(ToggleRow("RSRadio", ToggleKind.Radio), "RSRadio").GetComponent<RSToggleState>();
            theme.slider = Save(Slider(), "RSSlider").GetComponent<RSSliderState>();
            theme.dropdown = Save(Dropdown(), "RSDropdown").GetComponent<RSDropdownState>();
            theme.quantity = Save(Quantity(rect), "RSQuantity").GetComponent<RSQuantity>();
            theme.pagination = Save(Pagination(round), "RSPagination").GetComponent<RSPagination>();
            theme.textField = Save(Field(), "RSField").GetComponent<TMP_InputField>();
            if (File.Exists(TilesMaskPath("universal_tile", 'a')))
            {
                theme.tileMask = AssetDatabase.LoadAssetAtPath<Sprite>(TilesMaskPath("universal_tile", 'a'));
                theme.tiles = TileThemes.Select(t => AssetDatabase.LoadAssetAtPath<RSButtonSkin>(TileSkinPath(t))).ToArray();
                theme.frameMask = AssetDatabase.LoadAssetAtPath<Sprite>(TilesMaskPath("standard_frame", 'a'));
                theme.seasonFrameMask = AssetDatabase.LoadAssetAtPath<Sprite>(TilesMaskPath("season_frame", 'a'));
                theme.trackMask = AssetDatabase.LoadAssetAtPath<Sprite>(TilesMaskPath("track", 'a'));
                theme.fillMask = AssetDatabase.LoadAssetAtPath<Sprite>(TilesMaskPath("fill", 'a'));
                theme.frameMaterial = AssetDatabase.LoadAssetAtPath<Material>(BarMaterialPath("standard_frame"));
                theme.seasonFrameMaterial = AssetDatabase.LoadAssetAtPath<Material>(BarMaterialPath("season_frame"));
                theme.trackMaterial = AssetDatabase.LoadAssetAtPath<Material>(BarMaterialPath("track"));
                theme.fills = FillThemes.Select(f => AssetDatabase.LoadAssetAtPath<Material>(BarMaterialPath("fill_" + f))).ToArray();
                theme.bar = Save(Bar("RSBar", false), "RSBar").GetComponent<RSBar>();
                theme.seasonBar = Save(Bar("RSSeasonBar", true), "RSSeasonBar").GetComponent<RSBar>();
                theme.tile = Save(TileButton(), "RSTile").GetComponent<RSButtonState>();
            }
            EditorUtility.SetDirty(theme);
            AssetDatabase.SaveAssets();
        }

        private static GameObject Save(GameObject go, string name)
        {
            go.SetActive(true);
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, PrefabsDir + "/" + name + ".prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }

        private static RectTransform Node(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            var rt = (RectTransform)go.transform;
            if (parent != null) rt.SetParent(parent, false);
            else go.SetActive(false); // roots are built inactive, wired, then activated
            return rt;
        }

        private static RectTransform Stretch(RectTransform rt, float l = 0, float b = 0, float r = 0, float t = 0)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(l, b); rt.offsetMax = new Vector2(-r, -t);
            return rt;
        }

        private static RectTransform Place(RectTransform rt, Vector2 anchor, Vector2 size, Vector2 pos)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            return rt;
        }

        private static Image Img(RectTransform rt, Sprite sprite, bool sliced, bool raycast = false)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            img.preserveAspect = !sliced;
            img.raycastTarget = raycast;
            if (sliced) rt.gameObject.AddComponent<RSSliceFit>();
            return img;
        }

        /// <summary>A modular base on <paramref name="rt"/>: the skin's normal mask A + shared material, the view, the selection overlay.</summary>
        private static RSButtonSkinView Base(RectTransform rt, string theme, string shape, bool raycast)
        {
            var skin = Skin(theme, shape);
            var img = Img(rt, skin.normal, shape == "rect", raycast);
            img.material = skin.normalMaterial;
            var view = rt.gameObject.AddComponent<RSButtonSkinView>();
            view.skin = skin;
            view.disabledSkin = Skin("gray", shape);
            var sel = Img(Stretch(Node(rt, "Selection")), Sprite(shape == "rect" ? "selection_rect" : "selection_round"), shape == "rect");
            sel.enabled = false;
            view.selectionOverlay = sel;
            return view;
        }

        private static TextMeshProUGUI Text(RectTransform rt, string text, float size, bool display, KitLabelStyle style, TextAlignmentOptions align)
        {
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = TextFont(display);
            t.fontSharedMaterial = TextPreset(display, style);
            t.fontSize = size;
            t.color = Color.white;
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            t.text = text;
            return t;
        }

        private static void Presets(RSControlState s)
        {
            s.labelMaterial = TextPreset(true, KitLabelStyle.Outlined);
            s.labelDimMaterial = TextPreset(true, KitLabelStyle.Dim);
        }

        private static GameObject ButtonRect() => Button("RSButton_Rect", "rect", new Vector2(360, 100));
        private static GameObject ButtonRound() => Button("RSButton_Round", "round", new Vector2(120, 120));

        private static GameObject Button(string name, string shape, Vector2 size)
        {
            var root = Node(null, name);
            root.sizeDelta = size;
            var view = Base(root, "blue", shape, true);
            var b = root.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.targetGraphic = view.Image;
            var sym = Img(Place(Node(root, "Symbol"), new Vector2(0.5f, 0.5f), new Vector2(size.y * 0.65f, size.y * 0.65f), Vector2.zero), null, false);
            sym.enabled = false;
            var label = Text(Stretch(Node(root, "Label"), 16, size.y * 0.06f, 16, 0), "", 40, true, KitLabelStyle.Outlined, TextAlignmentOptions.Center);
            var st = root.gameObject.AddComponent<RSButtonState>();
            SetTarget(st, b);
            st.view = view; st.label = label; st.symbol = sym; st.lockSprite = Sprite("symbol_lock");
            Presets(st);
            return root.gameObject;
        }

        private static void SetTarget(RSControlState s, Selectable target)
        {
            var so = new SerializedObject(s);
            so.FindProperty("target").objectReferenceValue = target;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private enum ToggleKind { Switch, Checkbox, Radio }

        /// <summary>A settings row: the outlined label on the left, the switch / box on the right; the whole row is the Toggle.</summary>
        private static GameObject ToggleRow(string name, ToggleKind kind)
        {
            var root = Node(null, name);
            root.sizeDelta = new Vector2(600, 100);
            var hit = root.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            var toggle = root.gameObject.AddComponent<Toggle>();
            toggle.transition = Selectable.Transition.None;
            toggle.targetGraphic = hit;
            toggle.isOn = false;
            float w = kind == ToggleKind.Switch ? 150 : 72, h = kind == ToggleKind.Switch ? 74 : 72;
            var label = Text(Stretch(Node(root, "Label"), 8, 0, w + 24, 0), "", 40, true, KitLabelStyle.Outlined, TextAlignmentOptions.MidlineLeft);
            var sw = Place(Node(root, "Switch"), new Vector2(1, 0.5f), new Vector2(w, h), new Vector2(-8, 0));
            var st = root.gameObject.AddComponent<RSToggleState>();
            SetTarget(st, toggle);
            RSButtonSkinView box;
            if (kind == ToggleKind.Switch)
            {
                var track = Node(sw, "Track");
                track.anchorMin = new Vector2(0, 0.5f); track.anchorMax = new Vector2(1, 0.5f);
                track.offsetMin = new Vector2(4, -24); track.offsetMax = new Vector2(-4, 24);
                Img(track, Sprite("track"), true);
                var knob = Place(Node(sw, "Knob"), new Vector2(0, 0.5f), new Vector2(h, h), Vector2.zero);
                box = Base(knob, "gray", "round", false);
                st.slide = true; st.knobInset = 0;
                st.onSkin = Skin("blue", "round"); st.offSkin = Skin("gray", "round");
                st.markSprite = Sprite("symbol_check");
            }
            else
            {
                string shape = kind == ToggleKind.Checkbox ? "rect" : "round";
                box = Base(Stretch(Node(sw, "Box")), "gray", shape, false);
                st.onSkin = Skin("blue", shape); st.offSkin = Skin("gray", shape);
                st.markSprite = Sprite(kind == ToggleKind.Checkbox ? "symbol_check" : "symbol_dot");
            }
            var mark = Img(Place(Node(box.transform, "Mark"), new Vector2(0.5f, 0.5f), new Vector2(h * (kind == ToggleKind.Radio ? 0.5f : 0.62f), h * (kind == ToggleKind.Radio ? 0.5f : 0.62f)), Vector2.zero), null, false);
            mark.enabled = false;
            st.box = box; st.mark = mark; st.lockSprite = Sprite("symbol_lock"); st.label = label;
            Presets(st);
            return root.gameObject;
        }

        private static GameObject Slider()
        {
            var root = Node(null, "RSSlider");
            root.sizeDelta = new Vector2(600, 74);
            var bg = Node(root, "Background");
            bg.anchorMin = new Vector2(0, 0.5f); bg.anchorMax = new Vector2(1, 0.5f);
            bg.offsetMin = new Vector2(0, -24); bg.offsetMax = new Vector2(0, 24);
            Img(bg, Sprite("track"), true);
            var fillArea = Node(root, "Fill Area");
            fillArea.anchorMin = new Vector2(0, 0.5f); fillArea.anchorMax = new Vector2(1, 0.5f);
            fillArea.offsetMin = new Vector2(0, -24); fillArea.offsetMax = new Vector2(0, 24);
            var fill = Stretch(Node(fillArea, "Fill"));
            var fillImg = Img(fill, Sprite("fill"), true);
            var area = Stretch(Node(root, "Handle Slide Area"), 37, 0, 37, 0);
            var handle = Node(area, "Handle");
            handle.sizeDelta = new Vector2(74, 0);
            var view = Base(handle, "blue", "round", true);
            var s = root.gameObject.AddComponent<Slider>();
            s.transition = Selectable.Transition.None;
            s.fillRect = fill; s.handleRect = handle; s.targetGraphic = view.Image;
            s.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            s.minValue = 0; s.maxValue = 1; s.value = 0.5f;
            var st = root.gameObject.AddComponent<RSSliderState>();
            SetTarget(st, s);
            st.handle = view; st.fill = fillImg;
            return root.gameObject;
        }

        private static GameObject Dropdown()
        {
            var root = Node(null, "RSDropdown");
            root.sizeDelta = new Vector2(520, 100);
            var view = Base(root, "blue", "rect", true);
            var caption = Text(Stretch(Node(root, "Label"), 28, 6, 90, 0), "", 36, true, KitLabelStyle.Outlined, TextAlignmentOptions.MidlineLeft);
            var arrow = Img(Place(Node(root, "Arrow"), new Vector2(1, 0.5f), new Vector2(52, 52), new Vector2(-24, 2)), Sprite("symbol_down"), false);

            // the native template: field-sprite frame, ScrollRect, reusable rows (rect base + check + label)
            var template = Node(root, "Template");
            template.anchorMin = new Vector2(0, 0); template.anchorMax = new Vector2(1, 0); template.pivot = new Vector2(0.5f, 1);
            template.sizeDelta = new Vector2(0, 340); template.anchoredPosition = new Vector2(0, -6);
            var frame = Img(template, Sprite("field"), true, true);
            Object.DestroyImmediate(template.GetComponent<RSSliceFit>());
            frame.pixelsPerUnitMultiplier = 1.5f; // a tall panel: fixed scale, not fit-to-height
            var scroll = template.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false; scroll.movementType = ScrollRect.MovementType.Clamped;
            var viewport = Stretch(Node(template, "Viewport"), 14, 14, 14, 14);
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Node(viewport, "Content");
            content.anchorMin = new Vector2(0, 1); content.anchorMax = new Vector2(1, 1); content.pivot = new Vector2(0.5f, 1);
            content.sizeDelta = new Vector2(0, 92); content.anchoredPosition = Vector2.zero;
            scroll.viewport = viewport; scroll.content = content;
            var item = Node(content, "Item");
            item.anchorMin = new Vector2(0, 0.5f); item.anchorMax = new Vector2(1, 0.5f); item.sizeDelta = new Vector2(0, 84);
            var itemToggle = item.gameObject.AddComponent<Toggle>();
            itemToggle.transition = Selectable.Transition.None;
            var bg = Stretch(Node(item, "Item Background"), 0, 4, 0, 4);
            var bgView = Base(bg, "blue", "rect", true);
            itemToggle.targetGraphic = bgView.Image;
            var check = Img(Place(Node(bg, "Item Checkmark"), new Vector2(1, 0.5f), new Vector2(44, 44), new Vector2(-20, 0)), null, false);
            check.enabled = false;
            var itemLabel = Text(Stretch(Node(item, "Item Label"), 28, 4, 80, 4), "Option", 32, true, KitLabelStyle.Outlined, TextAlignmentOptions.MidlineLeft);
            var ist = item.gameObject.AddComponent<RSToggleState>();
            SetTarget(ist, itemToggle);
            ist.box = bgView; ist.onSkin = Skin("blue", "rect"); ist.offSkin = Skin("blue", "rect");
            ist.mark = check; ist.markSprite = Sprite("symbol_check"); ist.lockSprite = Sprite("symbol_lock"); ist.label = itemLabel;
            Presets(ist);
            template.gameObject.SetActive(false);

            var dd = root.gameObject.AddComponent<TMP_Dropdown>();
            dd.transition = Selectable.Transition.None;
            dd.targetGraphic = view.Image;
            dd.template = template; dd.captionText = caption; dd.itemText = itemLabel;
            var st = root.gameObject.AddComponent<RSDropdownState>();
            SetTarget(st, dd);
            st.view = view; st.arrow = arrow; st.downSprite = Sprite("symbol_down"); st.upSprite = Sprite("symbol_up");
            Presets(st);
            return root.gameObject;
        }

        private static GameObject Quantity(RSButtonState rectPrefab)
        {
            var root = Node(null, "RSQuantity");
            root.sizeDelta = new Vector2(440, 100);
            var hl = root.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 12; hl.childAlignment = TextAnchor.MiddleCenter;
            hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = false;
            RSButtonState Step(string n, string symbol)
            {
                var b = (GameObject)PrefabUtility.InstantiatePrefab(rectPrefab.gameObject, root);
                b.name = n;
                var le = b.AddComponent<LayoutElement>();
                le.preferredWidth = le.preferredHeight = 100;
                var st = b.GetComponent<RSButtonState>();
                st.symbol.sprite = Sprite(symbol);
                st.symbol.enabled = true;
                return st;
            }
            var minus = Step("Minus", "symbol_minus");
            var field = Node(root, "Field");
            Img(field, Sprite("field"), true);
            var fle = field.gameObject.AddComponent<LayoutElement>();
            fle.preferredHeight = 100; fle.flexibleWidth = 1; fle.minWidth = 140;
            var value = Text(Stretch(Node(field, "Value"), 8, 4, 8, 0), "1", 44, true, KitLabelStyle.Outlined, TextAlignmentOptions.Center);
            var plus = Step("Plus", "symbol_plus");
            var q = root.gameObject.AddComponent<RSQuantity>();
            q.minus = minus; q.plus = plus; q.valueText = value;
            return root.gameObject;
        }

        private static GameObject Pagination(RSButtonState roundPrefab)
        {
            var root = Node(null, "RSPagination");
            root.sizeDelta = new Vector2(400, 48);
            var hl = root.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 16; hl.childAlignment = TextAnchor.MiddleCenter;
            hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = false;
            var p = root.gameObject.AddComponent<RSPagination>();
            p.dot = roundPrefab; p.pageSkin = Skin("gray", "round"); p.selectedSkin = Skin("blue", "round"); p.dotSize = 44;
            return root.gameObject;
        }

        private static Image MaskImage(RectTransform rt, Sprite mask, Material m, bool sliced)
        {
            var img = Img(rt, mask, sliced);
            img.material = m;
            return img;
        }

        /// <summary>
        /// A bar (<see cref="RSBar"/>): the root is the frame's visible box; "Art" extends the sources' 12 / 104 transparent
        /// padding above and below; inside it track, "Area" (the fill aperture: "Secondary" shield behind "Value"), frame;
        /// "Label" (outlined TMP over the aperture). Fill and track 9-slices keep the artwork's proportions (<see cref="RSSliceFit"/>).
        /// </summary>
        private static GameObject Bar(string name, bool season)
        {
            var root = Node(null, name);
            root.sizeDelta = new Vector2(600, 52);
            var art = Node(root, "Art");
            float pad = RSBar.FramePad / RSBar.FrameVisible;
            art.anchorMin = new Vector2(0, -pad); art.anchorMax = new Vector2(1, 1 + pad);
            art.offsetMin = art.offsetMax = Vector2.zero;
            var track = MaskImage(Stretch(Node(art, "Track")), AssetDatabase.LoadAssetAtPath<Sprite>(TilesMaskPath("track", 'a')), AssetDatabase.LoadAssetAtPath<Material>(BarMaterialPath("track")), true);
            var area = Stretch(Node(art, "Area"));
            RSBarFill Value(string n, string fillTheme)
            {
                var v = Node(area, n);
                v.anchorMin = Vector2.zero; v.anchorMax = new Vector2(1, 1); v.pivot = new Vector2(0, 0.5f);
                v.offsetMin = v.offsetMax = Vector2.zero;
                var f = MaskImage(Node(v, "Fill"), AssetDatabase.LoadAssetAtPath<Sprite>(TilesMaskPath("fill", 'a')), AssetDatabase.LoadAssetAtPath<Material>(BarMaterialPath("fill_" + fillTheme)), true);
                var bf = v.gameObject.AddComponent<RSBarFill>();
                bf.fill = f;
                return bf;
            }
            var secondary = Value("Secondary", "shield");
            secondary.gameObject.SetActive(false);
            var value = Value("Value", season ? "season" : "health");
            var frameGeo = season ? "season_frame" : "standard_frame";
            var frame = MaskImage(Stretch(Node(art, "Frame")), AssetDatabase.LoadAssetAtPath<Sprite>(TilesMaskPath(frameGeo, 'a')), AssetDatabase.LoadAssetAtPath<Material>(BarMaterialPath(frameGeo)), true);
            var label = Text(Stretch(Node(root, "Label"), 12, 0, 12, 0), "", 30, true, KitLabelStyle.Outlined, TextAlignmentOptions.Center);
            var bar = root.gameObject.AddComponent<RSBar>();
            bar.art = art; bar.area = area; bar.track = track; bar.frame = frame; bar.value = value; bar.secondary = secondary; bar.label = label;
            return root.gameObject;
        }

        /// <summary>A tile button (<c>RSTile</c>): the universal tile (fixed square, the skin view), the V2 selection overlay, an icon slot, a label.</summary>
        private static GameObject TileButton()
        {
            var root = Node(null, "RSTile");
            root.sizeDelta = new Vector2(180, 180);
            var skin = AssetDatabase.LoadAssetAtPath<RSButtonSkin>(TileSkinPath("common"));
            var img = Img(root, skin.normal, false, true);
            img.material = skin.normalMaterial;
            var view = root.gameObject.AddComponent<RSButtonSkinView>();
            view.skin = skin;
            view.disabledSkin = AssetDatabase.LoadAssetAtPath<RSButtonSkin>(TileSkinPath("neutral"));
            var sel = Img(Stretch(Node(root, "Selection")), Sprite("selection_rect"), true);
            sel.enabled = false;
            view.selectionOverlay = sel;
            var b = root.gameObject.AddComponent<Button>();
            b.transition = Selectable.Transition.None;
            b.targetGraphic = img;
            var icon = Img(Stretch(Node(root, "Symbol"), 30, 30, 30, 30), null, false);
            icon.enabled = false;
            var label = Text(Place(Node(root, "Label"), new Vector2(0.5f, 0), new Vector2(160, 44), new Vector2(0, 14)), "", 30, true, KitLabelStyle.Outlined, TextAlignmentOptions.Center);
            var st = root.gameObject.AddComponent<RSButtonState>();
            SetTarget(st, b);
            st.view = view; st.label = label; st.symbol = icon; st.lockSprite = Sprite("symbol_lock");
            Presets(st);
            return root.gameObject;
        }

        private static GameObject Field()
        {
            var root = Node(null, "RSField");
            root.sizeDelta = new Vector2(600, 100);
            var img = Img(root, Sprite("field"), true, true);
            var area = Stretch(Node(root, "Text Area"), 28, 6, 28, 6);
            area.gameObject.AddComponent<RectMask2D>();
            var ph = Text(Stretch(Node(area, "Placeholder")), "", 32, false, KitLabelStyle.Plain, TextAlignmentOptions.MidlineLeft);
            ph.fontStyle = FontStyles.Italic;
            ph.color = new Color(1, 1, 1, 0.45f);
            var text = Text(Stretch(Node(area, "Text")), "", 32, false, KitLabelStyle.Plain, TextAlignmentOptions.MidlineLeft);
            var input = root.gameObject.AddComponent<TMP_InputField>();
            input.transition = Selectable.Transition.None;
            input.targetGraphic = img;
            input.textViewport = area; input.textComponent = text; input.placeholder = ph;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.richText = false;
            return root.gameObject;
        }
    }

    /// <summary>
    /// Import settings of the modular controls (INSTRUCTIONS.md "Contents and import"): mask A = Sprite, sRGB off, alpha from
    /// input, alpha-is-transparency off; mask B = Default texture, sRGB off; ordinary sprites = Sprite, sRGB on, alpha is
    /// transparency. All: Single, Full Rect, PPU 100, uncompressed RGBA32, no mip maps, clamp, bilinear, NPOT none, max 2048, the
    /// manifest's 9-slice border (L, B, R, T). Not atlased (the masks must not be; project sprite packing is off).
    /// </summary>
    public sealed class ModularImportSettings : AssetPostprocessor
    {
        private static Dictionary<string, Vector4> _borders;

        public static Vector4 Border(string name)
        {
            if (_borders == null)
            {
                _borders = new Dictionary<string, Vector4>();
                var path = Path.Combine(ModularControlsSetup.DataDir, "manifest.json");
                if (File.Exists(path))
                    foreach (var kv in JObject.Parse(File.ReadAllText(path)))
                    {
                        var b = (JArray)kv.Value["border_lbrt"];
                        _borders[kv.Key] = new Vector4((float)b[0], (float)b[1], (float)b[2], (float)b[3]);
                    }
            }
            return _borders.TryGetValue(name, out var v) ? v : Vector4.zero;
        }

        public static bool IsMask(string path) => path.StartsWith(ModularControlsSetup.MasksDir + "/") || path.StartsWith(ModularControlsSetup.TilesMasksDir + "/");
        public static bool IsSprite(string path) => path.StartsWith(ModularControlsSetup.SpritesDir + "/") || path.StartsWith(ModularControlsSetup.TilesSpritesDir + "/");
        public static bool IsTiles(string path) => path.StartsWith(ModularControlsSetup.TilesRoot + "/");

        /// <summary>
        /// Borders of the tile / bar package (INSTRUCTIONS.md; its manifest says 160, the instructions say 96 and win): frames and
        /// the track 96 px left / right, the fill 30 px left / right, the tile none (a fixed square).
        /// </summary>
        public static Vector4 TilesBorder(string name)
        {
            if (name.StartsWith("fill")) return new Vector4(30, 0, 30, 0);
            if (name.StartsWith("standard_frame") || name.StartsWith("season_frame") || name.StartsWith("track")) return new Vector4(96, 0, 96, 0);
            return Vector4.zero;
        }

        private void OnPreprocessTexture()
        {
            bool mask = IsMask(assetPath), sprite = IsSprite(assetPath);
            if (!mask && !sprite) return;
            _borders = null; // re-read the manifest (it is copied before the textures)
            var ti = (TextureImporter)assetImporter;
            string name = Path.GetFileNameWithoutExtension(assetPath);
            bool maskB = mask && name.EndsWith("_mask_b");
            ti.textureType = maskB ? TextureImporterType.Default : TextureImporterType.Sprite;
            ti.spriteImportMode = maskB ? SpriteImportMode.None : SpriteImportMode.Single;
            ti.sRGBTexture = !mask;
            ti.alphaSource = TextureImporterAlphaSource.FromInput;
            ti.alphaIsTransparency = !mask;
            ti.mipmapEnabled = false;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.maxTextureSize = 2048;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.isReadable = false;
            var s = new TextureImporterSettings();
            ti.ReadTextureSettings(s);
            s.spriteMeshType = SpriteMeshType.FullRect;
            s.spriteAlignment = (int)SpriteAlignment.Center;
            s.spritePixelsPerUnit = 100;
            s.spriteBorder = IsTiles(assetPath) ? TilesBorder(name) : Border(name);
            s.spriteGenerateFallbackPhysicsShape = false;
            ti.SetTextureSettings(s);
            foreach (var platform in new[] { "Android", "iPhone", "Standalone" })
            {
                var ps = ti.GetPlatformTextureSettings(platform);
                ps.overridden = true;
                ps.format = TextureImporterFormat.RGBA32;
                ps.maxTextureSize = 2048;
                ps.textureCompression = TextureImporterCompression.Uncompressed;
                ti.SetPlatformTextureSettings(ps);
            }
        }
    }
}
