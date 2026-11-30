using RogueStars.Client.UiKit;
using RogueStars.WormRig;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.World.Anim
{
    /// <summary>
    /// The rigged worm (Assets/WormRig, Unity 2D Animation) standing in for the worm's sprite in the UI: a RawImage child of
    /// the sprite's <see cref="Image"/> shows a RenderTexture drawn by a camera of its own, which looks at a rig instance on
    /// layer <see cref="Layer"/> far away from everything else. The rig gets the art's footprint: as tall as the drawn
    /// worm (antenna tips to feet) with its feet on the art's ground line; the view around it leaves room for jumps and
    /// lunges. The Image stays (layout, flips by its scale, tweens, the mount seated on it) but does not draw. The rig
    /// faces right and the worm art left: the view is mirrored so both face the same way under the same flips.
    /// The camera and the rig run only while the RawImage is active; reduced animation shows the plain sprite.
    /// </summary>
    public sealed class UiWormRig : MonoBehaviour
    {
        /// <summary>Render layer of the rig stages (29 = City, 30 = board).</summary>
        public const int Layer = 28;
        /// <summary>The worm art (Art/Hero, 512 canvas): its feet sit this far above the canvas bottom, it is this tall.</summary>
        public const float ArtFoot = 16f / 512, ArtHeight = 480f / 512;
        /// <summary>The rig's height (antenna tips to the ground point) in rig units: worm_rig.json, 1136 px at 400 px/unit.</summary>
        public const float RigHeight = 1136f / 400;
        /// <summary>The view around the rig's ground point, in rig units: lunges and arms sideways, the big jump upwards.</summary>
        public static readonly Rect View = new Rect(-2.5f, -0.35f, 5.0f, 5.75f);
        /// <summary>Largest side of the render target (pixels).</summary>
        public const int MaxTexture = 1024;

        static GameObject _prefab;
        static bool _prefabTried;
        static Material _material;
        static int _stages;
        static readonly Vector3[] Corners = new Vector3[4];

        private Image _source;
        private RawImage _raw;
        private GameObject _stage;
        private Camera _cam;
        private RenderTexture _rt;
        private bool _static;
        private Vector2 _laidOut;

        public WormRigActor Actor { get; private set; }
        /// <summary>The rig instance (tests).</summary>
        public GameObject Rig => Actor != null ? Actor.gameObject : null;
        public RawImage Raw => _raw;
        /// <summary>The render target (null while nothing renders: edit mode, -nographics).</summary>
        public RenderTexture Target => _rt;

        /// <summary>
        /// The rig draws its plain sprite only when the player (or Auto on a weak device) picked Reduced animation. The code
        /// animation's master switch (AnimSettings.Enabled, off: owner 2026-11-26) does not hold the rig back: the owner asked
        /// for the rigged worm in the game (2026-11-30).
        /// </summary>
        public static bool Reduced => AnimSettings.Enabled && AnimSettings.Reduced;

        /// <summary>Whether the rig can be shown: its prefab is in the build (Resources "WormRig/Worm").</summary>
        public static bool Available
        {
            get
            {
                if (!_prefabTried) { _prefabTried = true; _prefab = Resources.Load<GameObject>("WormRig/Worm"); }
                return _prefab != null;
            }
        }

        /// <summary>
        /// Whether the worm of hero <paramref name="heroId"/> shows as the rig: the base worm does, and so does a hero whose
        /// costume is fitted onto the rig (<see cref="WormHeroSkin"/>, Resources WormRig/Heroes). A hero skin without one keeps
        /// its static sprite and the code animation.
        /// </summary>
        public static bool ShowsRig(string heroId) =>
            Available && (ArtCatalog.HeroSkin(heroId) == null || WormHeroSkin.Load(heroId) != null);

        /// <summary>
        /// Shows the rig in place of <paramref name="img"/>'s worm sprite, in hero <paramref name="heroId"/>'s costume when
        /// it has one. Returns null when there is no rig (the caller keeps its sprite and code animation).
        /// </summary>
        public static UiWormRig Attach(Image img, string heroId = null)
        {
            if (img == null || !Available) return null;
            var existing = img.GetComponentInChildren<UiWormRig>(true);
            if (existing != null) return existing;
            var go = new GameObject("WormRig", typeof(RectTransform)) { layer = img.gameObject.layer };
            var rt = (RectTransform)go.transform;
            rt.SetParent(img.rectTransform, false);
            var raw = go.AddComponent<RawImage>();
            raw.raycastTarget = false;
            raw.material = Material;
            var c = go.AddComponent<UiWormRig>();
            c._source = img;
            c._raw = raw;
            c.BuildStage(WormHeroSkin.Load(heroId));
            c.Layout();
            c.Resize();
            c.ApplyStatic(Reduced);
            return c;
        }

        static Material Material
        {
            get
            {
                if (_material != null) return _material;
                var shader = Resources.Load<Shader>("WormRig/UiPremultiplied");
                if (shader == null) return null;
                return _material = new Material(shader) { name = "WormRigUi" };
            }
        }

        private void BuildStage(WormHeroSkin costume)
        {
            int n = _stages++;
            _stage = new GameObject("WormRigStage") { layer = Layer };
            _stage.transform.position = new Vector3(-20000 - (n % 16) * 40, -20000, 0);
            var worm = Instantiate(_prefab, _stage.transform, false);
            worm.name = "Worm";
            if (costume != null) costume.Apply(worm);
            Actor = worm.GetComponent<WormRigActor>() ?? worm.AddComponent<WormRigActor>();
            Actor.SetLayer(Layer);
            var camGo = new GameObject("WormRigCamera") { layer = Layer };
            camGo.transform.SetParent(_stage.transform, false);
            camGo.transform.localPosition = new Vector3(View.center.x, View.center.y, -20);
            _cam = camGo.AddComponent<Camera>();
            _cam.orthographic = true;
            _cam.orthographicSize = View.height / 2;
            _cam.aspect = View.width / View.height;
            _cam.cullingMask = 1 << Layer;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0, 0, 0, 0);
            _cam.nearClipPlane = 0.1f;
            _cam.farClipPlane = 60;
            _cam.depth = -60;
            _cam.allowHDR = false;
            _cam.allowMSAA = false;
            _cam.useOcclusionCulling = false;
            // renders only in play mode on a real graphics device (edit-mode tests and -nographics runs draw nothing)
            _cam.enabled = Application.isPlaying && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
        }

        /// <summary>Places the view over the drawn sprite: the rig's feet on the art's ground line, as tall as the art's worm.</summary>
        private void Layout()
        {
            var rect = _source.rectTransform.rect;
            _laidOut = rect.size;
            float w = rect.width, h = rect.height;
            Sprite s = _source.sprite;
            if (_source.preserveAspect && s != null && w > 0 && h > 0)
            {
                float aspect = s.rect.width / Mathf.Max(1, s.rect.height);
                if (w / h > aspect) w = h * aspect; else h = w / aspect;
            }
            float bottom = rect.yMin + (rect.height - h) / 2; // a preserved aspect draws centred in the rect
            float unit = h * ArtHeight / RigHeight; // UI px per rig unit
            var rt = (RectTransform)transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f - View.center.x / View.width, 0); // the pivot sits on the rig's ground point
            rt.sizeDelta = new Vector2(View.width * unit, View.height * unit);
            float groundY = bottom + h * ArtFoot;
            rt.anchoredPosition = new Vector2(0, groundY - rect.center.y + View.yMin * unit);
            rt.localScale = new Vector3(-1, 1, 1); // the rig faces right, the art left
        }

        /// <summary>The render target follows the view's size on screen (pixels), capped at <see cref="MaxTexture"/>.</summary>
        private void Resize()
        {
            if (_cam == null || !_cam.enabled) return;
            ((RectTransform)transform).GetWorldCorners(Corners);
            var root = _raw.canvas != null ? _raw.canvas.rootCanvas : null;
            Camera eye = root != null && root.renderMode != RenderMode.ScreenSpaceOverlay ? root.worldCamera : null;
            Vector2 p0 = RectTransformUtility.WorldToScreenPoint(eye, Corners[0]), p1 = RectTransformUtility.WorldToScreenPoint(eye, Corners[1]),
                p3 = RectTransformUtility.WorldToScreenPoint(eye, Corners[3]);
            int w = Mathf.RoundToInt((p3 - p0).magnitude), h = Mathf.RoundToInt((p1 - p0).magnitude);
            float fit = Mathf.Min(1, MaxTexture / (float)Mathf.Max(1, Mathf.Max(w, h)));
            w = Mathf.Clamp(Mathf.RoundToInt(w * fit), 32, MaxTexture);
            h = Mathf.Clamp(Mathf.RoundToInt(h * fit), 32, MaxTexture);
            if (_rt != null && Mathf.Abs(_rt.width - w) < 8 && Mathf.Abs(_rt.height - h) < 8) return;
            Release();
            _rt = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32) { name = "WormRigRT", antiAliasing = 1 };
            _rt.Create();
            _cam.targetTexture = _rt;
            _raw.texture = _rt;
        }

        private void Release()
        {
            if (_rt == null) return;
            if (_cam != null) _cam.targetTexture = null;
            _rt.Release();
            Kill(_rt);
            _rt = null;
        }

        private void ApplyStatic(bool on)
        {
            _static = on;
            if (_source != null) _source.enabled = on;
            if (_raw != null) _raw.enabled = !on;
            if (_stage != null) _stage.SetActive(!on && isActiveAndEnabled);
        }

        private void OnEnable()
        {
            if (_stage != null) _stage.SetActive(!_static);
            if (_source != null) _source.enabled = _static;
        }

        private void OnDisable()
        {
            if (_stage != null) _stage.SetActive(false);
        }

        private void LateUpdate()
        {
            if (_source == null) return;
            if (Reduced != _static) ApplyStatic(Reduced);
            if (_static) return;
            if (_source.rectTransform.rect.size != _laidOut) Layout();
            Resize();
        }

        private void OnDestroy()
        {
            Release();
            if (_stage != null) Kill(_stage);
            _stage = null;
        }

        private static void Kill(Object o)
        {
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }

        /// <summary>Plays a clip (see <see cref="WormRigActor.Play"/>).</summary>
        public void Play(WormClip clip, float startTime = 0, float delay = 0) => Actor?.Play(clip, startTime, delay);
    }
}
