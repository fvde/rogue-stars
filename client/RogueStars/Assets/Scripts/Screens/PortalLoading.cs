using RogueStars.Client.UiKit;
using RogueStars.Client.World.Anim;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Screens
{
    /// <summary>
    /// The wait while a run's planet ground is made (owner 2026-12-04: "a 1-2 second lag before the map pops in"): a spinning portal
    /// with the worm falling into it, over the whole screen; it stays at least <see cref="MinShown"/>, fades out once the ground is
    /// laid, and gives up after <see cref="GiveUp"/> so it can never hang.
    /// </summary>
    public sealed class PortalLoading : MonoBehaviour
    {
        // owner 2026-12-05: the worm and portal visible as long as it takes, at least a second (every run start shows it)
        public const float MinShown = 1f, GiveUp = 8f, Fade = 0.3f, FallPeriod = 1.3f;
        private RectTransform _portal, _worm;
        private CanvasGroup _group;
        private float _age, _fadeAt = -1;
        private bool _started;

        public bool Done => _fadeAt >= 0;

        /// <summary>Still covering the screen (not dismissed, or not faded out yet): decisions wait (the signature pick comes after it).</summary>
        public bool Covering => _fadeAt < 0 || _age < _fadeAt + Fade;

        public static PortalLoading Show(RectTransform parent, string heroId)
        {
            var rt = Ui.Rect(parent, "PortalLoading");
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.SetAsLastSibling();
            var bg = rt.gameObject.AddComponent<Image>();
            bg.color = new Color(0.05f, 0.04f, 0.12f, 1);
            bg.raycastTarget = true; // the board is not ready: taps wait too
            var pl = rt.gameObject.AddComponent<PortalLoading>();
            pl._group = rt.gameObject.AddComponent<CanvasGroup>();
            var portal = Ui.Rect(rt, "Portal");
            portal.anchorMin = portal.anchorMax = new Vector2(0.5f, 0.45f); portal.sizeDelta = new Vector2(620, 620);
            var pimg = portal.gameObject.AddComponent<Image>();
            pimg.sprite = Resources.Load<Sprite>("Art/Pulls/portal_epic");
            pimg.preserveAspect = true; pimg.raycastTarget = false;
            pl._portal = portal;
            var w = Ui.Rect(rt, "Worm");
            w.anchorMin = w.anchorMax = new Vector2(0.5f, 0.45f); w.sizeDelta = new Vector2(260, 260);
            var wimg = w.gameObject.AddComponent<Image>();
            // the rigged worm in the hero's costume (as in battle and on the board); a skin without a rig costume keeps its sprite
            wimg.sprite = ArtCatalog.Hero(heroId); wimg.preserveAspect = true; wimg.raycastTarget = false;
            if (UiWormRig.ShowsRig(heroId)) UiWormRig.Attach(wimg, heroId);
            pl._worm = w;
            return pl;
        }

        /// <summary>The ground is laid (or never will be): fades out once it has shown long enough.</summary>
        public void Dismiss() { if (_fadeAt < 0) _fadeAt = Mathf.Max(_age, MinShown); }

        private void Update()
        {
            // on screen time only: the first frame (the run's board being built) and long hitches do not count towards MinShown
            float dt = _started ? Mathf.Min(Time.unscaledDeltaTime, 0.1f) : 0;
            _started = true;
            _age += dt;
            if (_age > GiveUp) Dismiss();
            // the portal turns and breathes
            _portal.localRotation = Quaternion.Euler(0, 0, -_age * 90);
            _portal.localScale = Vector3.one * (1 + 0.04f * Mathf.Sin(_age * 3.1f));
            // the worm drops in from above, spinning and shrinking into the portal's eye, again and again
            float k = Mathf.Repeat(_age, FallPeriod) / FallPeriod, e = k * k;
            _worm.anchoredPosition = new Vector2(0, Mathf.Lerp(700, 0, e));
            _worm.localRotation = Quaternion.Euler(0, 0, k * 540);
            _worm.localScale = Vector3.one * Mathf.Lerp(1.1f, 0.05f, Mathf.Clamp01((k - 0.45f) / 0.55f));
            if (_fadeAt >= 0 && _age >= _fadeAt)
            {
                _group.alpha = 1 - Mathf.Clamp01((_age - _fadeAt) / Fade);
                if (_group.alpha <= 0) Destroy(gameObject);
            }
        }
    }
}
