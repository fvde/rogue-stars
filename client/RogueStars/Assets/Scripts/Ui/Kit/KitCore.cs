using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RogueStars.Client.UiKit
{
    /// <summary>
    /// Sprite slots of the UI kit. Every kit piece looks decent procedurally and, when a sprite named
    /// <c>Resources/Art/Ui/Kit/&lt;piece&gt;</c> exists, uses it instead (9-sliced when the sprite has borders). Kit sprites are
    /// authored white/grey and tintable: code tints them with the piece's colour, so one sprite serves every colour.
    /// Piece names, sizes and borders: docs/design/ui-kit.md.
    /// </summary>
    public static class KitArt
    {
        public const string Folder = "Art/Ui/Kit/";
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        /// <summary>The kit sprite of <paramref name="piece"/>, or null while no art exists.</summary>
        public static Sprite Get(string piece)
        {
            if (string.IsNullOrEmpty(piece)) return null;
            // kit v3 (KitTheme.V3): a v2 id with a v3 counterpart draws the v3 sprite (Kit3Art.V2Map)
            var v3 = Kit3Art.For(piece);
            if (v3 != null)
            {
                var s3 = Kit3Art.Get(v3);
                if (s3 != null) return s3;
            }
            if (Cache.TryGetValue(piece, out var s) && (s != null || !Application.isPlaying)) return s;
            s = Resources.Load<Sprite>(Folder + piece);
            Cache[piece] = s;
            return s;
        }

        public static void ClearCache() { Kit3Art.ClearCache(); Cache.Clear(); OpaqueCache.Clear(); WhiteCache.Clear(); SolidCache.Clear(); SlicedCache.Clear(); }

        /// <summary>
        /// The kit id of the stamina icon: the approved blue lightning bolt (bar icon, picks "bar-icons/icon_stamina"), the one
        /// id of every stamina icon in kit chrome (<see cref="KitV2.StaminaIcon"/>; the code bolt only when the file is missing).
        /// </summary>
        public const string StaminaIcon = "icon_stamina";

        /// <summary>
        /// The normalised bar icons (tools/art/bar_icons.py, picks "bar-icons/…"): one 128 px canvas each, centred by visual mass
        /// at the same visual size, drawn whole in the bar slot and never trimmed. Mirrors the importer's KitImportRules.BarIcons
        /// (the stamina bolt included).
        /// </summary>
        public static readonly HashSet<string> BarIcons = new HashSet<string>
        {
            "icon_hp", "icon_exp", "icon_run_coin", "icon_diamond", "icon_ore", "icon_gear_cores", "icon_arena_medals", "icon_guild_marks",
            "icon_schematics", "icon_crates", "icon_star_sigils", "icon_awaken_cores", "icon_fuel", StaminaIcon, "icon_power",
        };

        /// <summary>True for a sprite of the normalised bar icon set (the kit sprite loaded by its id).</summary>
        public static bool IsBarIcon(Sprite s) => s != null && BarIcons.Contains(s.name) && Get(s.name) == s;

        private static readonly Dictionary<Sprite, Sprite> OpaqueCache = new Dictionary<Sprite, Sprite>();

        /// <summary>
        /// <paramref name="s"/> cut to its opaque pixels (alpha at least 50 %), so an icon with uneven transparent padding sizes
        /// and centres like the others in a bar slot. Reads the texture back through the GPU (the art is not CPU-readable);
        /// without a graphics device, or when nothing is opaque, the sprite as it is. Cached per sprite.
        /// </summary>
        public static Sprite Opaque(Sprite s)
        {
            if (s == null) return null;
            if (OpaqueCache.TryGetValue(s, out var hit) && hit != null) return hit;
            var cut = s;
            try
            {
                var r = OpaqueRect(s);
                var tr = s.textureRect;
                if (r.width >= 2 && r.height >= 2 && (r.width < tr.width - 1 || r.height < tr.height - 1))
                {
                    cut = Sprite.Create(s.texture, new Rect(tr.x + r.x, tr.y + r.y, r.width, r.height), new Vector2(0.5f, 0.5f), s.pixelsPerUnit, 0, SpriteMeshType.FullRect);
                    cut.name = s.name + "_opaque";
                }
            }
            catch (System.Exception) { cut = s; }
            OpaqueCache[s] = cut;
            return cut;
        }

        private static readonly Dictionary<Sprite, float> SolidCache = new Dictionary<Sprite, float>();

        /// <summary>Alpha from which a pixel counts as the solid art (<see cref="SolidOffsetX"/>): faint ground shadows and glows stay out.</summary>
        public const byte SolidAlpha = 200;

        /// <summary>
        /// How far the solid art of <paramref name="s"/> (pixels of at least <see cref="SolidAlpha"/>) sits right of the sprite
        /// rect's centre, as a fraction of the rect's width. The worm tab icon's faint ground shadow reaches further right
        /// than the worm, so the worm sat left of its tile (owner, 2026-11-28: "the worm is not centered correctly");
        /// <see cref="KitV2.NavIcon"/> shifts the icon back by this much. 0 when the pixels cannot be read (no graphics device).
        /// Cached per sprite.
        /// </summary>
        public static float SolidOffsetX(Sprite s)
        {
            if (s == null) return 0;
            if (SolidCache.TryGetValue(s, out var hit)) return hit;
            float off = 0;
            try
            {
                var px = ReadPixels(s, RenderTextureReadWrite.Linear);
                var tr = s.textureRect;
                int w = Mathf.RoundToInt(tr.width), h = Mathf.RoundToInt(tr.height);
                if (px != null && w > 1 && h > 1)
                {
                    int x0 = w, x1 = -1;
                    for (int y = 0; y < h; y++)
                        for (int x = 0; x < w; x++)
                            if (px[y * w + x].a >= SolidAlpha)
                            {
                                if (x < x0) x0 = x;
                                if (x > x1) x1 = x;
                            }
                    if (x1 >= x0) off = (x0 + x1 + 1) / 2f / w - 0.5f;
                }
            }
            catch (System.Exception) { off = 0; }
            SolidCache[s] = off;
            return off;
        }

        private static readonly Dictionary<string, Sprite> SlicedCache = new Dictionary<string, Sprite>();

        /// <summary>
        /// The kit sprite of <paramref name="piece"/> with a 9-slice <paramref name="border"/> (left, bottom, right, top px) set
        /// in code, for art imported without one (<c>nav_tile_active</c>, drawn wider than its 190 px in the touching nav): the
        /// rounded corners and the rim keep their size, the face stretches. Null while no art exists. Cached per piece.
        /// </summary>
        public static Sprite Sliced(string piece, Vector4 border)
        {
            var s = Get(piece);
            if (s == null) return null;
            if (s.border.sqrMagnitude > 0) return s;
            string key = piece + border;
            if (SlicedCache.TryGetValue(key, out var hit) && hit != null) return hit;
            var cut = Sprite.Create(s.texture, s.textureRect, new Vector2(0.5f, 0.5f), s.pixelsPerUnit, 0, SpriteMeshType.FullRect, border);
            cut.name = s.name + "_sliced";
            SlicedCache[key] = cut;
            return cut;
        }

        /// <summary>The opaque bounds of <paramref name="s"/> in its texture rect's pixels (empty when unknown).</summary>
        public static Rect OpaqueRect(Sprite s)
        {
            var tex = s.texture;
            var tr = s.textureRect;
            int w = Mathf.RoundToInt(tr.width), h = Mathf.RoundToInt(tr.height);
            if (tex == null || w < 2 || h < 2) return Rect.zero;
            var px = ReadPixels(s, RenderTextureReadWrite.Linear);
            if (px == null) return Rect.zero;
            int x0 = w, y0 = h, x1 = -1, y1 = -1;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (px[y * w + x].a >= 128)
                    {
                        if (x < x0) x0 = x;
                        if (x > x1) x1 = x;
                        if (y < y0) y0 = y;
                        if (y > y1) y1 = y;
                    }
            return x1 < 0 ? Rect.zero : new Rect(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
        }

        /// <summary>
        /// The pixels of <paramref name="s"/>'s texture rect (row by row, y up): read directly when the texture is CPU-readable, else
        /// back through the GPU; null without a graphics device.
        /// </summary>
        private static Color32[] ReadPixels(Sprite s, RenderTextureReadWrite space)
        {
            var tex = s.texture;
            var tr = s.textureRect;
            int w = Mathf.RoundToInt(tr.width), h = Mathf.RoundToInt(tr.height);
            if (tex == null || w < 1 || h < 1) return null;
            if (tex.isReadable && tex is Texture2D t2) return Array32(t2.GetPixels(Mathf.RoundToInt(tr.x), Mathf.RoundToInt(tr.y), w, h));
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return null;
            var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, space);
            var prev = RenderTexture.active;
            Graphics.Blit(tex, rt);
            RenderTexture.active = rt;
            var read = new Texture2D(w, h, TextureFormat.RGBA32, false);
            read.ReadPixels(new Rect(tr.x, tr.y, w, h), 0, 0);
            read.Apply(false);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            var px = read.GetPixels32();
            Object.DestroyImmediate(read);
            return px;
        }

        private static readonly Dictionary<Sprite, Sprite> WhiteCache = new Dictionary<Sprite, Sprite>();

        /// <summary>
        /// A navy glyph (the kit's <c>slot_glyph_*</c> art) as a white glyph the caller can tint: the dark body turns white and
        /// its light detail lines turn navy (<see cref="WhitePixel"/>), alpha kept. Null when the pixels cannot be read (no
        /// graphics device): callers fall back to their code-drawn white glyph. Cached per sprite.
        /// </summary>
        public static Sprite White(Sprite s)
        {
            if (s == null) return null;
            if (WhiteCache.TryGetValue(s, out var hit) && hit != null) return hit;
            Sprite white = null;
            try
            {
                var px = ReadPixels(s, RenderTextureReadWrite.Default);
                if (px != null)
                {
                    int w = Mathf.RoundToInt(s.textureRect.width), h = Mathf.RoundToInt(s.textureRect.height);
                    for (int i = 0; i < px.Length; i++) px[i] = WhitePixel(px[i]);
                    var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = s.name + "_white", filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
                    tex.SetPixels32(px);
                    tex.Apply(true, true);
                    white = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), s.pixelsPerUnit, 0, SpriteMeshType.FullRect);
                    white.name = s.name + "_white";
                }
            }
            catch (System.Exception) { white = null; }
            if (white != null) WhiteCache[s] = white;
            return white;
        }

        /// <summary>
        /// One pixel of <see cref="White"/>: dark (navy body, luminance up to 0.35) → white, light (the white detail lines, from
        /// 0.75) → the kit navy, a blend between; alpha unchanged.
        /// </summary>
        public static Color32 WhitePixel(Color32 c)
        {
            float l = (0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b) / 255f;
            float t = Mathf.Clamp01((l - 0.35f) / 0.4f);
            var o = Color.Lerp(Color.white, new Color32(0x1D, 0x1B, 0x33, 255), t);
            return new Color32((byte)Mathf.RoundToInt(o.r * 255), (byte)Mathf.RoundToInt(o.g * 255), (byte)Mathf.RoundToInt(o.b * 255), c.a);
        }

        private static Color32[] Array32(Color[] c)
        {
            var o = new Color32[c.Length];
            for (int i = 0; i < c.Length; i++) o[i] = c[i];
            return o;
        }

        /// <summary>
        /// Skin <paramref name="img"/> with the kit sprite <paramref name="piece"/> when it exists (true), else make it the
        /// procedural rounded rectangle of <paramref name="radius"/> (false).
        /// </summary>
        public static bool Skin(Image img, string piece, float radius)
        {
            var s = Get(piece);
            if (s == null) { UiShapes.Round(img, radius); return false; }
            if (Kit3Art.Apply(img, s)) return true;
            img.sprite = s;
            img.type = s.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
            img.fillCenter = true;
            img.pixelsPerUnitMultiplier = 1;
            return true;
        }
    }

    /// <summary>Vertical colour gradient multiplied onto a graphic (the soft top-to-bottom shading of kit surfaces).</summary>
    public sealed class KitGradient : BaseMeshEffect
    {
        public Color Top = Color.white;
        public Color Bottom = new Color(0.8f, 0.8f, 0.8f, 1);

        public void Set(Color top, Color bottom)
        {
            Top = top; Bottom = bottom;
            if (graphic != null) graphic.SetVerticesDirty();
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0) return;
            var r = ((RectTransform)transform).rect;
            var v = new UIVertex();
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                float t = r.height > 0.01f ? Mathf.InverseLerp(r.yMin, r.yMax, v.position.y) : 1f;
                var g = Color.Lerp(Bottom, Top, t);
                var c = (Color)v.color;
                v.color = new Color(c.r * g.r, c.g * g.g, c.b * g.b, c.a * g.a);
                vh.SetUIVertex(v, i);
            }
        }
    }

    /// <summary>
    /// Keeps a one-line label on one line: shrinks the font (down to <see cref="MinSize"/>) until the text fits its rect's
    /// width. Fixes labels that wrapped mid-word in narrow chips and tabs ("Diamond/s"). With <see cref="Ellipsis"/> a text
    /// still too wide at the minimum size is cut and ends in "…" (long player names).
    /// </summary>
    public sealed class KitFit : UIBehaviour
    {
        public Text Text;
        public int MaxSize = 32, MinSize = 14;
        /// <summary>Cut a text that does not fit at <see cref="MinSize"/> and end it in "…".</summary>
        public bool Ellipsis { get => _ellipsis; set { _ellipsis = value; Apply(); } }
        private bool _ellipsis;
        private int _lastKey = -1;
        /// <summary>The full text (before the cut) and what was shown for it.</summary>
        private string _full, _shown;

        protected override void OnRectTransformDimensionsChange() => Apply();
        protected override void OnEnable() => Apply();

        public void Apply()
        {
            if (Text == null) return;
            float w = ((RectTransform)Text.transform).rect.width;
            if (w <= 1) return;
            if (_shown == null || Text.text != _shown) _full = Text.text; // set from outside: the new full text
            string full = _full ?? "";
            int key = Mathf.RoundToInt(w) * 1009 + full.GetHashCode() + (_ellipsis ? 7 : 0);
            if (key == _lastKey) return;
            _lastKey = key;
            Text.horizontalOverflow = HorizontalWrapMode.Overflow;
            var gen = Text.cachedTextGeneratorForLayout;
            float Width(string t, int size)
            {
                var settings = Text.GetGenerationSettings(Vector2.zero);
                settings.fontSize = size;
                settings.resizeTextForBestFit = false;
                settings.horizontalOverflow = HorizontalWrapMode.Overflow;
                return gen.GetPreferredWidth(t, settings) / Text.pixelsPerUnit;
            }
            for (int size = MaxSize; size >= MinSize; size--)
            {
                if (Width(full, size) <= w || size == MinSize) { Text.fontSize = size; break; }
            }
            string shown = full;
            if (_ellipsis && full.Length > 1 && Width(full, Text.fontSize) > w)
            {
                int n = full.Length - 1;
                while (n > 1 && Width(full.Substring(0, n).TrimEnd() + "…", Text.fontSize) > w) n--;
                shown = full.Substring(0, n).TrimEnd() + "…";
            }
            _shown = shown;
            if (Text.text != shown) Text.text = shown;
        }

        /// <summary>Attach to <paramref name="text"/> (its current size is the maximum).</summary>
        public static KitFit On(Text text, int minSize = 14)
        {
            var fit = text.GetComponent<KitFit>();
            if (fit == null) fit = text.gameObject.AddComponent<KitFit>();
            fit.Text = text; fit.MaxSize = text.fontSize; fit.MinSize = Mathf.Min(minSize, text.fontSize);
            return fit;
        }
    }
}
