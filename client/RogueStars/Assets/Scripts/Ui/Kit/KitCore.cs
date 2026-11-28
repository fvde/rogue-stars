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
            if (Cache.TryGetValue(piece, out var s) && (s != null || !Application.isPlaying)) return s;
            s = Resources.Load<Sprite>(Folder + piece);
            Cache[piece] = s;
            return s;
        }

        public static void ClearCache() { Cache.Clear(); OpaqueCache.Clear(); }

        /// <summary>
        /// The kit id of the stamina icon: the one switch for the approved blue lightning bolt (until it is imported, nothing
        /// loads and <see cref="KitV2.StaminaIcon"/> draws the code bolt).
        /// </summary>
        public const string StaminaIcon = "icon_stamina";

        /// <summary>
        /// The normalised bar icons (tools/art/bar_icons.py, picks "bar-icons/…"): one 128 px canvas each, centred by visual mass
        /// at the same visual size, drawn whole in the bar slot and never trimmed. Mirrors the importer's KitImportRules.BarIcons
        /// (plus the stamina bolt once approved).
        /// </summary>
        public static readonly HashSet<string> BarIcons = new HashSet<string>
        {
            "icon_hp", "icon_exp", "icon_run_coin", "icon_diamond", "icon_ore", "icon_gear_cores", "icon_arena_medals", "icon_guild_marks",
            "icon_schematics", "icon_crates", "icon_star_sigils", "icon_awaken_cores", "icon_fuel", StaminaIcon,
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

        /// <summary>The opaque bounds of <paramref name="s"/> in its texture rect's pixels (empty when unknown).</summary>
        public static Rect OpaqueRect(Sprite s)
        {
            var tex = s.texture;
            var tr = s.textureRect;
            int w = Mathf.RoundToInt(tr.width), h = Mathf.RoundToInt(tr.height);
            if (tex == null || w < 2 || h < 2) return Rect.zero;
            Color32[] px;
            if (tex.isReadable && tex is Texture2D t2) px = Array32(t2.GetPixels(Mathf.RoundToInt(tr.x), Mathf.RoundToInt(tr.y), w, h));
            else
            {
                if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return Rect.zero;
                var rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
                var prev = RenderTexture.active;
                Graphics.Blit(tex, rt);
                RenderTexture.active = rt;
                var read = new Texture2D(w, h, TextureFormat.RGBA32, false);
                read.ReadPixels(new Rect(tr.x, tr.y, w, h), 0, 0);
                read.Apply(false);
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                px = read.GetPixels32();
                Object.DestroyImmediate(read);
            }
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
