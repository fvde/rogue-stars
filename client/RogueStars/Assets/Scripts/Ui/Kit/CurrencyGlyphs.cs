using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore;

namespace RogueStars.Client.UiKit
{
    /// <summary>
    /// The currency icons as inline text sprites (owner playtest 2026-12-02: "1000 Biomass" → the Biomass icon and the number):
    /// at start every kit currency icon (<see cref="KitV2.CurrencyIconIds"/>) is drawn into one sheet and registered as the TMP
    /// sprite asset "RSCur", so any label can show <c>&lt;sprite="RSCur" name="ore"&gt;</c>. Needs a GPU: without one (batch
    /// tests with -nographics) it stays off and <see cref="Tag"/> returns null (the text keeps the currency's name).
    /// </summary>
    public static class CurrencyGlyphs
    {
        public const string AssetName = "RSCur";
        private const int Cell = 128, Cols = 8;
        private static TMP_SpriteAsset _asset;
        private static bool _tried;
        private static readonly HashSet<string> Names = new HashSet<string>();

        public static bool Ready => _asset != null;

        /// <summary>The inline tag of a currency's icon, or null when the sheet is off or the currency has no kit icon.</summary>
        public static string Tag(string currency)
        {
            if (currency == null) return null;
            Ensure();
            return _asset != null && Names.Contains(currency) ? "<sprite=\"" + AssetName + "\" name=\"" + currency + "\">" : null;
        }

        /// <summary>Builds and registers the sheet once (needs graphics).</summary>
        public static void Ensure()
        {
            if (_tried) return;
            _tried = true;
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return;
            // our own material with TMP's sprite shader, in Resources so player builds keep the shader
            var baseMat = Resources.Load<Material>("Ui/CurrencyGlyphs");
            if (baseMat == null || baseMat.shader == null || !baseMat.shader.isSupported) return;
            var icons = new List<(string id, Sprite sprite)>();
            foreach (var kv in KitV2.CurrencyIconIds)
            {
                var sp = KitV2.CurrencyIcon(kv.Key);
                if (sp != null) icons.Add((kv.Key, sp));
            }
            if (icons.Count == 0) return;
            int rows = (icons.Count + Cols - 1) / Cols, w = Cols * Cell, h = rows * Cell;
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            GL.Clear(true, true, new Color(0, 0, 0, 0));
            GL.PushMatrix();
            GL.LoadPixelMatrix(0, w, h, 0);
            for (int i = 0; i < icons.Count; i++)
            {
                var sp = icons[i].sprite;
                var tr = sp.textureRect;
                var uv = new Rect(tr.x / sp.texture.width, tr.y / sp.texture.height, tr.width / sp.texture.width, tr.height / sp.texture.height);
                // fit the icon into its cell, keeping its aspect
                float k = Mathf.Min((Cell - 4) / tr.width, (Cell - 4) / tr.height);
                float dw = tr.width * k, dh = tr.height * k;
                float x = (i % Cols) * Cell + (Cell - dw) / 2, y = (i / Cols) * Cell + (Cell - dh) / 2;
                Graphics.DrawTexture(new Rect(x, y, dw, dh), sp.texture, uv, 0, 0, 0, 0);
            }
            GL.PopMatrix();
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = AssetName, filterMode = FilterMode.Bilinear };
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply(false, true);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);

            var asset = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
            asset.name = AssetName;
            // a current-format asset: without the version TMP "upgrades" it from the legacy sprite list (null) and throws
            typeof(TMP_Asset).GetField("m_Version", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)?.SetValue(asset, "1.1.0");
            asset.spriteSheet = tex;
            var mat = new Material(baseMat) { mainTexture = tex };
            asset.material = mat;
            for (int i = 0; i < icons.Count; i++)
            {
                // the sheet's rows count from the bottom in texture space
                int col = i % Cols, row = rows - 1 - i / Cols;
                var glyph = new TMP_SpriteGlyph((uint)i, new GlyphMetrics(Cell, Cell, 0, Cell * 0.82f, Cell), new GlyphRect(col * Cell, row * Cell, Cell, Cell), 1f, 0);
                asset.spriteGlyphTable.Add(glyph);
                asset.spriteCharacterTable.Add(new TMP_SpriteCharacter(0xFFFE, asset, glyph) { name = icons[i].id });
                Names.Add(icons[i].id);
            }
            asset.UpdateLookupTables();
            MaterialReferenceManager.AddSpriteAsset(asset);
            _asset = asset;
        }
    }
}
