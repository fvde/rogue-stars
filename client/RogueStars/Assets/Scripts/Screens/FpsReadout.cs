using TMPro;
using UnityEngine;

namespace RogueStars.Client.Screens
{
    /// <summary>
    /// The in-run frames-per-second readout (owner 2026-12-03: a switch in the run's settings; on, the current fps shows at the
    /// top right under the settings icon). Averaged over half a second; the switch is remembered on the device.
    /// </summary>
    public sealed class FpsReadout : MonoBehaviour
    {
        public const string PrefKey = "show_fps";

        public static bool On
        {
            get { try { return PlayerPrefs.GetInt(PrefKey, 0) == 1; } catch { return false; } }
            set { PlayerPrefs.SetInt(PrefKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public TMP_Text Label;
        private float _time;
        private int _frames;

        private void Update()
        {
            _time += Time.unscaledDeltaTime;
            _frames++;
            if (_time < 0.5f || Label == null) return;
            int fps = Mathf.RoundToInt(_frames / _time);
            Label.text = fps + " FPS";
            Label.color = fps >= 50 ? new Color(0.55f, 1f, 0.55f) : fps >= 30 ? new Color(1f, 0.85f, 0.35f) : new Color(1f, 0.4f, 0.35f);
            _time = 0; _frames = 0;
        }
    }
}
