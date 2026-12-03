using System;
using RogueStars.Client.UiKit;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Screens
{
    /// <summary>
    /// The play speed: ONE setting for the run board and the battle playback (playtest 0.1.308), ONE button on the board shows
    /// it and a tap moves to the next one, ×0.5 → ×1 → ×2 → ×3 → ×0.5 (×3 only with the monthly pass).
    /// </summary>
    public static class PlaySpeed
    {
        public static readonly float[] Options = { 0.5f, 1f, 2f, 3f };
        public const float Slowest = 0.5f, Default = 1f, Fastest = 3f;

        /// <summary>PlayerPrefs key of the one speed setting (board movement and battle playback, playtest 0.1.308).</summary>
        public const string PrefKey = "rs.play_speed";
        private static float? _current;

        /// <summary>
        /// THE play speed (playtest 0.1.308: one toggle for board movement and battle playback), kept per device. The speed
        /// button on the board cycles it; battles play at it (×3 only with the monthly pass, see <see cref="Allowed"/>).
        /// </summary>
        public static float Current
        {
            get
            {
                if (_current == null)
                {
                    float stored = Default;
                    try { stored = PlayerPrefs.GetFloat(PrefKey, Default); } catch (Exception) { }
                    _current = Valid(stored, true);
                }
                return _current.Value;
            }
            set
            {
                float v = Valid(value, true);
                if (_current.HasValue && Mathf.Approximately(_current.Value, v)) return;
                _current = v;
                try { PlayerPrefs.SetFloat(PrefKey, _current.Value); PlayerPrefs.Save(); } catch (Exception) { }
            }
        }

        /// <summary>The speed in effect: <see cref="Current"/>, ×3 only when <paramref name="allowFastest"/> (the monthly pass).</summary>
        public static float Allowed(bool allowFastest) => Valid(Current, allowFastest);

        /// <summary>
        /// Paused (owner 2026-12-03): the speed button's last stop after the fastest speed, shown with the pause glyph; board
        /// animation, auto roll and battle playback stand still until the next tap (×0.5). Not kept between sessions.
        /// </summary>
        public static bool Paused { get; set; }

        /// <summary>One tap on the speed button: ×0.5 → ×1 → ×2 → ×3 (when allowed) → paused → ×0.5. Returns the speed (unchanged while paused).</summary>
        public static float Cycle(bool allowFastest)
        {
            if (Paused) { Paused = false; return Current = Slowest; }
            float now = Allowed(allowFastest), next = Next(now, allowFastest);
            if (next <= now) { Paused = true; return now; } // past the fastest: pause
            return Current = next;
        }

        /// <summary>The speed after <paramref name="current"/>; ×3 is skipped while <paramref name="allowFastest"/> is false.</summary>
        public static float Next(float current, bool allowFastest)
        {
            int i = Array.FindIndex(Options, o => Mathf.Approximately(o, current));
            if (i < 0) i = Array.IndexOf(Options, Default);
            for (int step = 1; step <= Options.Length; step++)
            {
                float candidate = Options[(i + step) % Options.Length];
                if (candidate >= Fastest && !allowFastest) continue;
                return candidate;
            }
            return Default;
        }

        /// <summary>A stored speed made valid: one of the options, ×3 only when allowed.</summary>
        public static float Valid(float speed, bool allowFastest)
        {
            if (Array.FindIndex(Options, o => Mathf.Approximately(o, speed)) < 0) return Default;
            return speed >= Fastest && !allowFastest ? 2f : speed;
        }

        /// <summary>"x0.5", "x1", "x2", "x3" (the chip shows the pause glyph instead while <see cref="Paused"/>).</summary>
        public static string Label(float speed) => speed < 1f ? "x" + speed.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) : "x" + Mathf.RoundToInt(speed);

        /// <summary>
        /// The speed button (name <c>SpeedChip</c>): the &gt;&gt; icon and the current speed (<c>SpeedText</c>), one tap = the next
        /// speed. Placed on the 1080-wide reference grid from the bottom (same look on the board and in battle).
        /// </summary>
        public static TMP_Text BuildChip(RectTransform parent, float s, float x, float y, float w, float h, Action onTap, float current)
        {
            var chip = Ui.Button(parent, "", () => onTap(), new Color32(0x3A, 0x2E, 0x58, 245), w * s, h * s, true, 20);
            chip.name = "SpeedChip";
            SliceKit.Place((RectTransform)chip.transform, s, x, y, w, h, true);
            UiShapes.Outline((RectTransform)chip.transform, SliceKit.PillEdge, 28 * s, 5);
            var icon = Ui.Panel(chip.transform, Color.white, "SpeedIcon");
            icon.sprite = World.HudArt.Icon("speed");
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0.27f, 0.5f);
            icon.rectTransform.sizeDelta = new Vector2(60 * s, 60 * s);
            icon.rectTransform.anchoredPosition = Vector2.zero;
            var text = SliceKit.Chunky(chip.transform, Label(current), (int)(46 * s), Color.white, TextAnchor.MiddleCenter, "SpeedText");
            text.rectTransform.anchorMin = text.rectTransform.anchorMax = new Vector2(0.68f, 0.5f);
            text.rectTransform.sizeDelta = new Vector2(120 * s, 60 * s);
            text.enableAutoSizing = true; text.fontSizeMin = 20; text.fontSizeMax = (int)(46 * s);
            // the standard pause glyph: two upright bars, centred, in place of the icon and the speed
            var glyph = Ui.Rect(chip.transform, "PauseGlyph");
            glyph.anchorMin = glyph.anchorMax = new Vector2(0.5f, 0.5f); glyph.sizeDelta = new Vector2(48 * s, 56 * s);
            foreach (float bx in new[] { -13f, 13f })
            {
                var bar = Ui.RoundPanel(glyph, Color.white, 5 * s, "Bar");
                bar.raycastTarget = false;
                bar.rectTransform.anchorMin = bar.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                bar.rectTransform.sizeDelta = new Vector2(16 * s, 56 * s);
                bar.rectTransform.anchoredPosition = new Vector2(bx * s, 0);
            }
            Show(text, current);
            return text;
        }

        /// <summary>The chip shows <paramref name="speed"/> ("x2"), or the pause glyph while <see cref="Paused"/>.</summary>
        public static void Show(TMP_Text text, float speed)
        {
            if (text == null) return;
            text.text = Label(speed);
            var chip = text.transform.parent;
            text.gameObject.SetActive(!Paused);
            var icon = chip.Find("SpeedIcon"); if (icon != null) icon.gameObject.SetActive(!Paused);
            var glyph = chip.Find("PauseGlyph"); if (glyph != null) glyph.gameObject.SetActive(Paused);
        }
    }
}
