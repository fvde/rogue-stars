using System;
using System.Collections.Generic;
using RogueStars.Client.App;
using RogueStars.Client.UiKit;
using RogueStars.Client.World;
using RogueStars.Rules.Systems;
using RogueStars.UI;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Screens
{
    /// <summary>
    /// The story of how the worm came to the planet (owner, 2026-12-01): six short scenes, full screen, told only with
    /// movement and pictures (no speech bubbles, no captions). Every piece is a separate transparent sprite
    /// (<c>Art/Story/Crash</c>) moved by code, so no scene stands still: the worm sips juice in its pod, the alarm goes off,
    /// a portal swallows the pod, it burns into the planet, crashes, and the worm climbs out — and has no arms.
    /// A faint ring empties while a scene plays; a tap goes to the next scene at once; Skip leaves. After the last scene the
    /// ring turns into a replay button and Skip into Continue. Shown once on a new player's first launch, and from Settings.
    /// </summary>
    /// <summary>The stories the player can play: the crash (first launch) and the parts discovery (the Parts unlock).</summary>
    public enum StoryKind { Crash, Parts, Biomass }

    public sealed class StoryScreen : UiScreen
    {
        public const string SeenKey = "story_crash_seen";
        public const string ArtPath = "Art/Story/Crash/";
        public const string PartsArtPath = "Art/Story/Parts/";
        public const string BiomassArtPath = "Art/Story/Biomass/";

        /// <summary>The Biomass story's closing panel (owner, 2026-12-01).</summary>
        public const string BiomassTitle = "Worm Levels Unlocked", BiomassAction = "Feed Worm";

        /// <summary>The parts discovery's closing panel: the title and the call to action (owner, 2026-12-01).</summary>
        public const string PartsTitle = "Worm Parts Unlocked", PartsAction = "Get 10 Parts";

        public StoryScreen() : this(StoryKind.Crash) { }

        /// <summary>A story; the parts discovery claims <paramref name="unlockGroup"/> (the pending unlock moment it stands in for).</summary>
        public StoryScreen(StoryKind kind, List<string> unlockGroup = null) { Kind = kind; _group = unlockGroup ?? new List<string>(); }

        public StoryKind Kind { get; }
        private readonly List<string> _group;
        private bool _claiming;

        /// <summary>The story was played (or skipped) on this device.</summary>
        public static bool Seen
        {
            get => PlayerPrefs.GetInt(SeenKey, 0) == 1;
            set { PlayerPrefs.SetInt(SeenKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        /// <summary>A player who has not started a run yet sees it on first launch.</summary>
        public static bool ForNewPlayer(RogueStars.Rules.Core.GameState s) =>
            s != null && !(s.Counters.TryGetValue("runs_started", out var n) && n > 0);

        /// <summary>Seconds per scene: the crash story, the parts discovery.</summary>
        public static readonly float[] Durations = { 3.2f, 3.0f, 3.0f, 3.2f, 3.4f, 4.4f };
        public static readonly float[] PartsDurations = { 3.0f, 3.6f, 3.0f };
        public static readonly float[] BiomassDurations = { 3.4f, 3.0f, 3.6f };
        public static int SceneCount => Durations.Length;

        /// <summary>This story's scene lengths.</summary>
        public float[] SceneDurations => Kind == StoryKind.Parts ? PartsDurations : Kind == StoryKind.Biomass ? BiomassDurations : Durations;
        /// <summary>A story that ends on an unlock's title and button (parts, biomass); the crash story ends on Continue.</summary>
        public bool IsUnlock => Kind != StoryKind.Crash;
        private string StoryArtPath => Kind == StoryKind.Parts ? PartsArtPath : Kind == StoryKind.Biomass ? BiomassArtPath : ArtPath;
        public int Scenes => SceneDurations.Length;
        /// <summary>The parts discovery's "Get 10 Parts" (null before its closing panel).</summary>
        public Button ActionButton { get; private set; }

        public override string Title => "Story";
        public override float HeaderHeight => 0;
        public override bool ShowBack => false;
        public override bool CoversResourceBar => true;
        public override bool AutoRebuild => false;

        public int Scene { get; private set; } = -1;
        public bool Ended { get; private set; }
        public float SceneTime => _t;
        /// <summary>Showcases step the story themselves (frame-exact stills).</summary>
        public bool Paused { get; set; }

        private RectTransform _stage, _layer, _ui;
        private Image _ring;
        private Button _replay;
        private TMPro.TMP_Text _skipLabel;
        private RSButtonState _skipState;
        private float _t, _k, _H;
        private readonly List<Action<float>> _updates = new List<Action<float>>();
        private System.Random _rng = new System.Random(7);

        protected override void Build(RectTransform body)
        {
            if (_stage != null) Ui.DestroyGo(_stage.gameObject);
            _stage = Ui.Rect(Root, "Story");
            Ui.Stretch(_stage);
            _stage.SetAsLastSibling();
            var black = Ui.Panel(_stage, Color.black, "Backdrop");
            Ui.Stretch(black.rectTransform);
            var tap = black.gameObject.AddComponent<Button>();
            tap.transition = Selectable.Transition.None;
            tap.onClick.AddListener(Tap);
            _layer = Ui.Rect(_stage, "Scene");
            Ui.Stretch(_layer);
            _ui = Ui.Rect(_stage, "Controls");
            Ui.Stretch(_ui);
            _k = 0; // the scene starts once the stage has its size (Frame)
            Scene = -1; Ended = false;
        }

        public override bool HandleSystemBack() { Close(); return true; }

        public override void Frame(float dt)
        {
            if (_stage == null) return;
            if (_k <= 0)
            {
                var r = _stage.rect;
                if (r.width <= 0 || r.height <= 0) return;
                _k = r.width / 1080f;
                _H = r.height / _k;
                BuildControls();
                StartScene(0);
                return;
            }
            if (!Paused) Step(Mathf.Min(dt, 0.1f));
        }

        /// <summary>Advances the story (tests drive it directly).</summary>
        public void Step(float dt)
        {
            if (Scene < 0) return;
            _t += dt;
            foreach (var u in _updates) u(_t);
            if (Ended) return;
            float d = SceneDurations[Scene];
            if (_ring != null) _ring.fillAmount = Mathf.Clamp01(1 - _t / d);
            if (_t >= d) { if (Scene < Scenes - 1) StartScene(Scene + 1); else End(); }
        }

        /// <summary>A tap: the next scene at once; after the end, Continue.</summary>
        public void Tap()
        {
            if (Scene < 0) return;
            if (Ended) { if (!IsUnlock) Close(); return; } // an unlock story ends on its button
            if (Scene < Scenes - 1) StartScene(Scene + 1); else End();
        }

        public void Replay()
        {
            Ended = false;
            if (_replay != null) _replay.gameObject.SetActive(false);
            if (_ring != null) _ring.transform.parent.gameObject.SetActive(true);
            if (_skipLabel != null) _skipLabel.text = "Skip";
            if (_skipState != null) { _skipState.SetSkin(RSControls.Theme.Skin(RSColor.Purple, RSShape.Rect)); _skipState.Refresh(); _skipState.gameObject.SetActive(true); }
            if (_end != null) { Ui.DestroyGo(_end.gameObject); _end = null; ActionButton = null; }
            StartScene(0);
        }

        /// <summary>
        /// Leaves the story: the crash story counts as seen; the parts discovery claims its unlock first (like SKIP on the unlock
        /// moment it stands in for: the gifts are granted, the moment never comes back).
        /// </summary>
        public void Close()
        {
            if (IsUnlock) { Claim(() => { if (App?.Router?.Current == this) App.Router.Pop(); }); return; }
            Seen = true;
            if (App?.Router?.Current == this) App.Router.Pop();
        }

        /// <summary>Skip: the crash story leaves; the parts discovery jumps to its closing panel (the button is the way on).</summary>
        public void Skip()
        {
            if (IsUnlock && !Ended) { if (Scene != Scenes - 1) StartScene(Scenes - 1); End(); return; }
            Close();
        }

        /// <summary>The closing panel's button: the parts discovery's pull, the Biomass story's "Feed Worm" (the worm screen).</summary>
        public void Act()
        {
            if (Kind == StoryKind.Parts) { GetParts(); return; }
            Claim(() =>
            {
                if (App?.Router?.Current != this) return;
                var target = ScreenCatalog.Find(HubLayout.UnlockAction(Features.WormLevel).ScreenId);
                if (target != null) App.Router.Replace(target.Create()); else App.Router.Pop();
            });
        }

        /// <summary>"Get 10 Parts": claim the unlock, open the Shop on the part pulls and start the free 10× pull.</summary>
        public void GetParts()
        {
            Claim(() =>
            {
                if (App?.Router?.Current != this) return;
                App.Router.Replace(new ShopScreen(RogueStars.Rules.Content.GachaType.Part) { AutoFreePull = true });
            });
        }

        private void Claim(Action then)
        {
            if (_claiming) return;
            _claiming = true;
            var pending = new List<string>();
            foreach (var id in _group)
                if (State != null && !State.Onboarding.Celebrated.Contains(id) && State.Onboarding.Unlocked.ContainsKey(id)) pending.Add(id);
            ClaimNext(pending, 0, then);
        }

        private void ClaimNext(List<string> pending, int i, Action then)
        {
            if (i >= pending.Count) { _claiming = false; then(); return; }
            Run(new RogueStars.Rules.Systems.FeatureCelebrate { FeatureId = pending[i] }, r =>
            {
                if (r != null && r.Ok) ClaimNext(pending, i + 1, then);
                else _claiming = false;
            });
        }

        private RectTransform _end;

        private void End()
        {
            Ended = true;
            if (IsUnlock) UnlockEnd();
            if (_ring != null) _ring.transform.parent.gameObject.SetActive(false);
            if (_replay != null) _replay.gameObject.SetActive(true);
            if (IsUnlock) { if (_skipState != null) _skipState.gameObject.SetActive(false); return; }
            if (_skipLabel != null) _skipLabel.text = "Continue";
            if (_skipState != null) { _skipState.SetSkin(RSControls.Theme.Skin(RSColor.Green, RSShape.Rect)); _skipState.Refresh(); }
        }

        /// <summary>The parts discovery's closing panel (over the last scene): the big title pops in, shortly after the button.</summary>
        private void UnlockEnd()
        {
            string titleText = Kind == StoryKind.Biomass ? BiomassTitle : PartsTitle, actionText = Kind == StoryKind.Biomass ? BiomassAction : PartsAction;
            _end = Ui.Rect(_ui, "PartsEnd");
            Ui.Stretch(_end);
            _end.SetAsFirstSibling();
            var title = KitLabel.Label(_end, titleText, 112 * _k, Color.white, TMPro.TextAlignmentOptions.Center, true, KitLabelStyle.Outlined, "PartsTitle", false);
            var trt = title.rectTransform;
            trt.anchorMin = trt.anchorMax = new Vector2(0.5f, 0.5f);
            trt.sizeDelta = new Vector2(960, 280) * _k;
            trt.anchoredPosition = new Vector2(0, _H * 0.24f) * _k;
            title.textWrappingMode = TMPro.TextWrappingModes.Normal;
            Button b = RSControls.Available
                ? RSControls.Button(_end, actionText, Act, RSColor.Green, 640 * _k, 160 * _k, true, null, 64 * _k, "GetParts").Button
                : Ui.Button(_end, actionText, Act, Theme.Good);
            var brt = (RectTransform)b.transform;
            brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(0.5f, 0.5f);
            brt.sizeDelta = new Vector2(640, 160) * _k;
            brt.anchoredPosition = new Vector2(0, _H * 0.24f - 260) * _k;
            var le = b.GetComponent<LayoutElement>(); if (le != null) le.ignoreLayout = true;
            ActionButton = b;
            float t0 = _t;
            _updates.Add(t =>
            {
                float e = t - t0;
                float ts = Ease.OutBack(Seg(e, 0, 0.45f));
                trt.localScale = Vector3.one * ts;
                trt.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(e * 2) * 1.5f);
                float bs = Ease.OutBack(Seg(e, 0.6f, 1.0f));
                brt.localScale = Vector3.one * bs * (1 + 0.03f * Mathf.Sin(e * 5) * Seg(e, 1.0f, 1.2f)); // a gentle pulse once it is in
                b.interactable = bs > 0.9f;
            });
        }

        // ---- controls ----------------------------------------------------------------------------------------------------

        private void BuildControls()
        {
            Ui.Clear(_ui);
            // Skip (top right): the kit's modular button, purple, the word only; it turns into a green Continue
            // once the story has ended
            Button skip;
            if (RSControls.Available)
            {
                _skipState = RSControls.Button(_ui, "Skip", Skip, RSColor.Purple, 300 * _k, 112 * _k, true, null, 46 * _k, "Skip");
                skip = _skipState.Button;
            }
            else skip = Ui.Button(_ui, "Skip", Skip, Theme.Accent);
            var srt = (RectTransform)skip.transform;
            srt.anchorMin = srt.anchorMax = srt.pivot = new Vector2(1, 1);
            srt.sizeDelta = new Vector2(300 * _k, 112 * _k);
            srt.anchoredPosition = new Vector2(-40 * _k, -80 * _k);
            var le = skip.GetComponent<LayoutElement>(); if (le != null) le.ignoreLayout = true;
            _skipLabel = skip.GetComponentInChildren<TMPro.TMP_Text>();

            // the time left in the scene: a faint ring that empties
            var holder = Ui.Rect(_ui, "Timer");
            holder.anchorMin = holder.anchorMax = new Vector2(0.5f, 0);
            holder.sizeDelta = new Vector2(96 * _k, 96 * _k);
            holder.anchoredPosition = new Vector2(0, 150 * _k);
            var track = Ui.Panel(holder, new Color(1, 1, 1, 0.12f), "Track");
            track.sprite = Ring(); track.raycastTarget = false;
            Ui.Stretch(track.rectTransform);
            _ring = Ui.Panel(holder, new Color(1, 1, 1, 0.45f), "Ring");
            _ring.sprite = Ring(); _ring.raycastTarget = false;
            _ring.type = Image.Type.Filled; _ring.fillMethod = Image.FillMethod.Radial360;
            _ring.fillOrigin = (int)Image.Origin360.Top; _ring.fillClockwise = false;
            Ui.Stretch(_ring.rectTransform);

            // replay, in the ring's place after the last scene
            _replay = RSControls.Available
                ? RSControls.RoundButton(_ui, "refresh", null, null, Replay, RSColor.Blue, 120 * _k, "Replay").Button
                : Ui.Button(_ui, "Replay", Replay, Theme.Accent);
            var rrt = (RectTransform)_replay.transform;
            rrt.anchorMin = rrt.anchorMax = rrt.pivot = new Vector2(0.5f, 0.5f);
            rrt.anchorMin = rrt.anchorMax = new Vector2(0.5f, 0);
            rrt.sizeDelta = new Vector2(120 * _k, 120 * _k);
            rrt.anchoredPosition = new Vector2(0, 150 * _k);
            var rle = _replay.GetComponent<LayoutElement>(); if (rle != null) rle.ignoreLayout = true;
            _replay.gameObject.SetActive(false);
        }

        private static Sprite _ringSprite;

        private static Sprite Ring()
        {
            if (_ringSprite != null) return _ringSprite;
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            float c = (n - 1) / 2f, ro = n / 2f - 1, ri = ro - n * 0.09f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    float a = Mathf.Clamp01(ro - d + 0.5f) * Mathf.Clamp01(d - ri + 0.5f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px);
            tex.Apply();
            _ringSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100);
            return _ringSprite;
        }

        // ---- scenes --------------------------------------------------------------------------------------------------------

        private void StartScene(int i)
        {
            Scene = i;
            _t = 0;
            _updates.Clear();
            Ui.Clear(_layer);
            _layer.anchoredPosition = Vector2.zero;
            _rng = new System.Random(7 + i);
            if (_ring != null) _ring.fillAmount = 1;
            if (Kind == StoryKind.Biomass)
            {
                switch (i)
                {
                    case 0: Morning(); break;
                    case 1: Breakfast(); break;
                    default: Ascension(); break;
                }
                foreach (var u in _updates) u(0);
                return;
            }
            if (Kind == StoryKind.Parts)
            {
                switch (i)
                {
                    case 0: Arrival(); break;
                    case 1: DoubleBonk(); break;
                    default: Amazement(); break;
                }
                foreach (var u in _updates) u(0);
                return;
            }
            switch (i)
            {
                case 0: Relaxed(); break;
                case 1: Warning(); break;
                case 2: PortalSpin(); break;
                case 3: Reentry(); break;
                case 4: Crash(); break;
                default: NoArms(); break;
            }
            foreach (var u in _updates) u(0);
        }

        // 1. On holiday in space: the pod drifts in, the worm sips its juice, an asteroid tumbles by far behind.
        private void Relaxed()
        {
            var sky = Sky();
            var rock = Add("asteroid", 420, 560, 130);
            var pod = Add("pod_relaxed", 0, -40, 800);
            Twinkles(520);
            On(t =>
            {
                Pan(sky, t, Durations[0]);
                Put(rock, Mathf.Lerp(460, -640, t / 3.4f), 560 - 120 * t / 3.4f, t * 35, 1);
                float inT = Ease.OutCubic(Seg(t, 0, 1.3f));
                float x = Mathf.Lerp(-1050, 0, inT);
                float y = -40 + Mathf.Sin(t * 2.1f) * 20;
                float sip = 1 - 0.03f * Mathf.Max(0, Mathf.Sin(t * 5.5f)); // little sips
                Put(pod, x, y, -Mathf.Sin(t * 1.4f) * 3, 1, 1, sip, -1); // facing right, where it flies (and where the portal will open)
            });
        }

        // 2. The alarm: red light, the pod shakes, the juice flies off, a portal opens ahead.
        private void Warning()
        {
            var sky = Sky();
            var portal = Add("portal", 290, 620, 560);
            var pod = Add("pod_warning", 0, -60, 800);
            var juice = Add("juice", 150, 160, 170);
            var red = Overlay(new Color(1f, 0.1f, 0.15f, 0));
            On(t =>
            {
                Pan(sky, t, Durations[1]);
                float open = Ease.OutBack(Seg(t, 0.35f, 1.6f));
                Put(portal, 290, 620, -t * 110, open * (1 + 0.05f * Mathf.Sin(t * 7)));
                float jolt = 1 + 0.08f * (1 - Seg(t, 0, 0.25f));
                float sx = Noise(t * 18, 1) * 16, sy = Noise(t * 18, 2) * 16;
                Put(pod, sx, -60 + sy, Noise(t * 14, 3) * 4, jolt, 1, 1, -1); // the scared worm stares at the portal (top right)
                float jt = t - 0.3f;
                if (jt < 0) Hide(juice);
                else Put(juice, 150 + 300 * jt, 160 + 980 * jt - 520 * jt * jt, -jt * 480, Mathf.Lerp(1, 0.35f, Seg(jt, 0.4f, 1.6f)), 1 - Seg(jt, 1.3f, 1.7f)); // off towards the portal
                red.color = new Color(1f, 0.1f, 0.15f, 0.2f * (0.5f + 0.5f * Mathf.Sin(t * 13)));
            });
        }

        // 3. Into the portal: it spins huge, the pod spirals in, shedding bolts, and is gone in a flash.
        private void PortalSpin()
        {
            var sky = Sky();
            var portal = Add("portal", 0, 220, 1000);
            var pod = Add("pod_spin", -300, -520, 760);
            var bolts = new[] { Add("nut_bolt", 0, 0, 120), Add("nut_bolt", 0, 0, 100), Add("nut_bolt", 0, 0, 110) };
            var flash = Overlay(new Color(1, 1, 1, 0));
            Vector2 podAt = Vector2.zero;
            On(t =>
            {
                Pan(sky, t, Durations[2]);
                Put(portal, 0, 220, -t * 230, 1 + 0.06f * Mathf.Sin(t * 6));
                float u = Ease.InQuad(Seg(t, 0, 2.5f));
                float a = 3.9f + u * 7.5f, rad = 640 * (1 - u);
                podAt = new Vector2(Mathf.Cos(a) * rad, 220 + Mathf.Sin(a) * rad * 0.75f);
                Put(pod, podAt.x, podAt.y, -u * 760, Mathf.Lerp(1, 0.08f, u));
                for (int i = 0; i < bolts.Length; i++)
                {
                    float bt = t - (0.4f + 0.45f * i);
                    if (bt < 0) { Hide(bolts[i]); continue; }
                    float dir = i % 2 == 0 ? 1 : -1;
                    Put(bolts[i], -260 + dir * (320 + 120 * i) * bt, -380 + 140 * i + (700 - 900 * bt) * bt, bt * 600 * dir, 1, 1 - Seg(bt, 0.8f, 1.2f));
                }
                flash.color = new Color(1, 1, 1, Seg(t, 2.45f, 2.95f));
            });
        }

        // 4. Re-entry: out of the white, the pod burns down towards the planet, smoke behind, a meteor alongside.
        private void Reentry()
        {
            var sky = Sky();
            var planet = Piece(ScreenArt.Planet(1), 260, -_H / 2 + 260, 1400, "Planet");
            var meteor = Add("meteor", 620, 760, 190);
            var puffs = new RectTransform[12];
            for (int i = 0; i < puffs.Length; i++) puffs[i] = Add("smoke", 0, 0, 200);
            var pod = Add("pod_reentry", -650, 900, 760);
            var rock = Add("asteroid", 760, 120, 230);
            var flash = Overlay(Color.white);
            Vector2 From = new Vector2(-640, 860), To = new Vector2(170, -260);
            On(t =>
            {
                Pan(sky, t, Durations[3]);
                float g = 1 + 0.14f * t / Durations[3];
                Put(planet, 260, -_H / 2 + 260, t * 4, g);
                Put(meteor, Mathf.Lerp(620, -260, t / 2.6f), Mathf.Lerp(760, 120, t / 2.6f), 0, 1, 1 - Seg(t, 2.2f, 2.6f));
                float u = Ease.InOutSine(Seg(t, 0, 3.0f));
                var p = Vector2.Lerp(From, To, u);
                Put(pod, p.x, p.y, Mathf.Sin(t * 22) * 2.5f, Mathf.Lerp(0.55f, 1.05f, u));
                for (int i = 0; i < puffs.Length; i++)
                {
                    float born = i * 0.22f, pt = t - born;
                    if (pt < 0 || pt > 1.4f) { Hide(puffs[i]); continue; }
                    float bu = Ease.InOutSine(Seg(born, 0, 3.0f));
                    var at = Vector2.Lerp(From, To, bu) + new Vector2(-190, 150) * Mathf.Lerp(0.55f, 1.05f, bu);
                    Put(puffs[i], at.x - 40 * pt, at.y + 60 * pt, pt * 30, Mathf.Lerp(0.5f, 1.4f, pt / 1.4f) * Mathf.Lerp(0.55f, 1.05f, bu), 0.75f * (1 - pt / 1.4f));
                }
                float rt = t - 1.4f;
                if (rt < 0) Hide(rock); else Put(rock, 760 - 900 * rt, 120 - 160 * rt, -rt * 90, 1);
                flash.color = new Color(1, 1, 1, 1 - Seg(t, 0, 0.4f));
            });
        }

        /// <summary>The ground strip: wider than the screen (a closer view), its crater (0.62 down the art) in the middle.</summary>
        private const float GroundW = 1500;
        private float GroundH => GroundW * 800 / 1086;
        private float GroundTop => -_H / 2 + GroundH;
        private float CraterY => GroundTop - 0.62f * GroundH;

        // 5. The crash: a boom in the crater, the screen shakes, the pod is stuck in the ground, smoking; the worm is dizzy,
        // a little bird circles its head.
        private void Crash()
        {
            var sky = Sky();
            var ground = Add("ground", 0, -_H / 2 + GroundH / 2, GroundW);
            var puffs = new[] { Add("smoke", -230, CraterY + 150, 230), Add("smoke", 250, CraterY + 170, 210), Add("smoke", -60, CraterY + 260, 200) };
            var pod = Add("pod_crash", 0, CraterY + 230, 860);
            var bird = Add("bird", 0, 0, 130);
            var boom = Add("explosion", 0, CraterY + 150, 760);
            var flash = Overlay(new Color(1, 0.95f, 0.8f, 0));
            On(t =>
            {
                Pan(sky, t, Durations[4]);
                float shake = 34 * (1 - Seg(t, 0.05f, 0.9f));
                _layer.anchoredPosition = new Vector2(Noise(t * 30, 4) * shake, Noise(t * 30, 5) * shake) * _k;
                Put(boom, 0, CraterY + 150, 0, Ease.OutCubic(Seg(t, 0, 0.25f)) * 1.25f, 1 - Seg(t, 0.3f, 0.75f));
                flash.color = new Color(1, 0.95f, 0.8f, 0.6f * (1 - Seg(t, 0, 0.3f)));
                float pop = Seg(t, 0.12f, 0.6f);
                if (t < 0.12f) Hide(pod);
                else Put(pod, 0, CraterY + 230 + 40 * Mathf.Sin(pop * Mathf.PI) * (1 - pop), Mathf.Sin(t * 2.6f) * 2, Mathf.Lerp(0.75f, 1, Ease.OutBack(pop)));
                for (int i = 0; i < puffs.Length; i++)
                {
                    float pt = Mathf.Repeat(t - 0.3f - i * 0.5f, 1.6f) / 1.6f;
                    if (t < 0.3f + i * 0.5f) { Hide(puffs[i]); continue; }
                    float bx = i == 0 ? -230 : i == 1 ? 250 : -60;
                    Put(puffs[i], bx + 30 * pt, CraterY + 150 + 300 * pt, 0, Mathf.Lerp(0.5f, 1.25f, pt), 0.8f * (1 - pt));
                }
                float bt = t - 0.7f;
                if (bt < 0) Hide(bird);
                else
                {
                    float a = bt * 3.4f;
                    float x = Mathf.Cos(a) * 300, y = CraterY + 680 + Mathf.Sin(a) * 55 + Mathf.Sin(bt * 12) * 8;
                    bird.localScale = Vector3.one;
                    Put(bird, x, y, 0, 1, 1, 1, Mathf.Sin(a) > 0 ? -1 : 1); // faces where it flies
                }
            });
        }

        // 6. The worm climbs out — and looks at its sides: no arms. A portal glows on the horizon; the worm turns to it and
        // hops, ready to go.
        private void NoArms()
        {
            var sky = Sky();
            var portal = Add("portal", 310, GroundTop - 150, 230);
            var ground = Add("ground", 0, -_H / 2 + GroundH / 2, GroundW);
            var canopy = Add("canopy", -350, CraterY + 10, 300);
            var puff = Add("smoke", 120, CraterY + 140, 190);
            var worm = Add("worm_no_arms", 0, CraterY + 280, 740);
            var glint = Ui.Rect(_layer, "PortalSparkles");
            glint.anchorMin = glint.anchorMax = new Vector2(0.5f, 0.5f);
            glint.anchoredPosition = new Vector2(310, GroundTop - 150) * _k;
            var glintGroup = glint.gameObject.AddComponent<CanvasGroup>();
            Sparkles(glint, 160, new Color(0.9f, 0.6f, 1f, 1f));
            On(t =>
            {
                Pan(sky, t, Durations[5]);
                float glow = Seg(t, 1.8f, 2.6f);
                Put(portal, 310, GroundTop - 150, -t * 80, (0.6f + 0.4f * glow) * (1 + 0.06f * Mathf.Sin(t * 5)), glow);
                glintGroup.alpha = glow;
                Put(canopy, -350, CraterY + 10, -16 + Mathf.Sin(t * 1.5f) * 1.5f, 1);
                float pt = Mathf.Repeat(t, 2.2f) / 2.2f;
                Put(puff, 120 + 20 * pt, CraterY + 140 + 220 * pt, 0, Mathf.Lerp(0.5f, 1.1f, pt), 0.6f * (1 - pt));
                // climbs out of the crater
                float up = Ease.OutBack(Seg(t, 0, 0.7f));
                float y = CraterY + 280 - 300 * (1 - up);
                // looks at one side, then the other (no arms!), then turns to the portal and hops
                float face = 1;
                if (t > 0.9f && t < 1.6f) face = -1;
                float tilt = t > 0.9f && t < 2.3f ? Mathf.Sin((t - 0.9f) * 9) * 4 : 0;
                float hop = t > 3.0f ? Mathf.Abs(Mathf.Sin((t - 3.0f) * 6)) * 60 * Mathf.Max(0, 1 - (t - 3.0f) / 1.4f) : 0;
                float lean = t > 2.6f ? -6 * Seg(t, 2.6f, 2.9f) : 0;
                float breathe = 1 + 0.02f * Mathf.Sin(t * 3);
                Put(worm, 0, y + hop, tilt + lean, Mathf.Lerp(0.6f, 1, up), Mathf.Clamp01(t / 0.2f), breathe, face);
            });
        }

        // ---- the Biomass story (owner's script, 2026-12-01) ---------------------------------------------------------------

        // the fridge: its closed art is 1086 px wide; the open art (1536 px) lines up with it at scale 1.235, its centre
        // 183 px left and 17 px up of the closed one's (measured on the side and base light strips)
        private const float FridgeW = 680;
        private float FridgeK => FridgeW / 1086f;
        private Vector2 FridgeAt => new Vector2(220, -_H / 2 + 400 + (1411 - 724) * FridgeK);
        private Vector2 OpenFridgeAt => FridgeAt + new Vector2(-183.3f, 16.7f) * FridgeK;
        private float OpenFridgeW => 1536 * 1.235f * FridgeK;
        private Vector2 SleepyAt => new Vector2(-300, -_H / 2 + 420);

        // 1. Morning: half asleep, the worm inches across the kitchen towards the fridge, head drooping, yawning.
        private void Morning()
        {
            var bg = Cover("kitchen", 1.12f);
            var fridge = Add("fridge_closed", FridgeAt.x, FridgeAt.y, FridgeW);
            var worm = Add("worm_sleepy", SleepyAt.x, SleepyAt.y, 840);
            On(t =>
            {
                bg.anchoredPosition = new Vector2(30 - 50 * Seg(t, 0, 3.4f), 0) * _k;
                Put(fridge, FridgeAt.x, FridgeAt.y, 0, 1);
                // an inchworm crawl: it stretches (moving on), then bunches up (resting), slowly, with a sleepy sway
                float phase = t * 1.8f;
                float stretch = Mathf.Max(0, Mathf.Sin(phase));
                float x = Mathf.Lerp(-900, SleepyAt.x, Ease.OutCubic(Seg(t, 0, 3.2f))) + 14 * stretch;
                Put(worm, x, SleepyAt.y + Mathf.Abs(Mathf.Sin(phase)) * 10, Mathf.Sin(t * 1.3f) * 4 - 2, 1, 1, 1 - 0.06f * stretch);
                worm.localScale = new Vector3(1 + 0.07f * stretch, 1 - 0.06f * stretch, 1);
            });
        }

        // 2. Breakfast: the fridge rattles, swings open and glows green — shelves full of shiny Biomass; the worm wakes up
        // with a jump.
        private void Breakfast()
        {
            var bg = Cover("kitchen", 1.12f);
            var glow = Glow(OpenFridgeAt + new Vector2(60, 40), 900, new Color(0.55f, 1f, 0.35f, 0));
            var closed = Add("fridge_closed", FridgeAt.x, FridgeAt.y, FridgeW);
            var open = Add("fridge_open", OpenFridgeAt.x, OpenFridgeAt.y, OpenFridgeW);
            var worm = Add("worm_sleepy", SleepyAt.x, SleepyAt.y, 840);
            var green = Ui.Rect(_layer, "BiomassSparkles");
            green.anchorMin = green.anchorMax = new Vector2(0.5f, 0.5f);
            green.anchoredPosition = (FridgeAt + new Vector2(-40, 60)) * _k;
            var greenGroup = green.gameObject.AddComponent<CanvasGroup>();
            UiParticles.Sparkles(green, 300 * _k, new Color(0.7f, 1f, 0.5f, 1f), 12);
            On(t =>
            {
                bg.anchoredPosition = new Vector2(-20, 0) * _k;
                const float openAt = 0.55f;
                if (t < openAt)
                {
                    Hide(open);
                    float r = Seg(t, 0.15f, openAt);
                    Put(closed, FridgeAt.x + Mathf.Sin(t * 60) * 6 * r, FridgeAt.y, Mathf.Sin(t * 45) * 1.5f * r, 1);
                }
                else
                {
                    Hide(closed);
                    float pop = Seg(t, openAt, openAt + 0.3f);
                    Put(open, OpenFridgeAt.x, OpenFridgeAt.y, 0, 1 + 0.06f * Mathf.Sin(Mathf.PI * pop));
                }
                float g = Seg(t, openAt, openAt + 0.4f);
                glow.color = new Color(0.55f, 1f, 0.35f, 0.75f * g * (0.85f + 0.15f * Mathf.Sin(t * 5)));
                greenGroup.alpha = g;
                // woken up: two eager hops towards the fridge
                float w = Seg(t, openAt + 0.15f, openAt + 1.4f);
                float hop = Mathf.Abs(Mathf.Sin(w * Mathf.PI * 2)) * 70 * (w > 0 && w < 1 ? 1 : 0);
                Put(worm, SleepyAt.x - 30 * Mathf.Sin(Mathf.PI * w), SleepyAt.y + hop, -6 * Mathf.Sin(w * Mathf.PI * 2), 1 + 0.05f * Mathf.Sin(Mathf.PI * w));
            });
        }

        // 3. Ascension: in a flash the worm is in the golden sky, rising, growing, flexing — a muscular deity hovering in
        // divine light.
        private void Ascension()
        {
            var bg = Cover("divine_sky", 1.15f);
            var halo = Glow(new Vector2(0, 80), 1500, new Color(1f, 0.85f, 0.4f, 0));
            var worm = Add("worm_god", 0, 60, 1080);
            var gold = Ui.Rect(_layer, "GoldSparkles");
            gold.anchorMin = gold.anchorMax = new Vector2(0.5f, 0.5f);
            gold.anchoredPosition = new Vector2(0, 80) * _k;
            UiParticles.Sparkles(gold, 460 * _k, new Color(1f, 0.85f, 0.45f, 1f), 14);
            var flash = Overlay(Color.white);
            On(t =>
            {
                bg.localScale = Vector3.one * (1 + 0.06f * Seg(t, 0, 4.5f));
                float rise = Ease.OutBack(Seg(t, 0.1f, 1.4f));
                float y = Mathf.Lerp(-_H / 2 - 300, 60, rise) + Mathf.Sin(t * 2.2f) * 22 * Seg(t, 1.2f, 1.6f);
                // flexes: two quick swells with a little shake
                float flex = 0.07f * (Bump2(t, 1.9f) + Bump2(t, 2.7f));
                float grow = Mathf.Lerp(0.6f, 1.05f, Ease.OutCubic(Seg(t, 0.1f, 1.6f)));
                Put(worm, Noise(t * 25, 9) * 10 * (Bump2(t, 1.9f) + Bump2(t, 2.7f)), y, 0, grow * (1 + flex));
                halo.color = new Color(1f, 0.85f, 0.4f, 0.85f * Seg(t, 0.4f, 1.2f) * (0.85f + 0.15f * Mathf.Sin(t * 3)));
                halo.rectTransform.localScale = Vector3.one * (1 + 0.08f * Mathf.Sin(t * 2) + flex);
                flash.color = new Color(1, 1, 1, 1 - Seg(t, 0, 0.45f));
            });
        }

        private static float Bump2(float t, float at) => Mathf.Max(0, 1 - Mathf.Abs(t - at) / 0.25f);

        /// <summary>A soft round glow (ScreenArt.Glow) at (x, y), <paramref name="size"/> wide, tinted.</summary>
        private Image Glow(Vector2 at, float size, Color c)
        {
            var img = Ui.Panel(_layer, c, "Glow");
            img.sprite = ScreenArt.Glow(); img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size) * _k;
            rt.anchoredPosition = at * _k;
            return img;
        }

        // ---- the parts discovery (owner's script, 2026-12-01) ----------------------------------------------------------

        private Vector2 PortalAt => new Vector2(250, GroundTop + 420);
        private Vector2 WormAt => new Vector2(-90, CraterY + 230);
        private const float WormW = 660;

        // 1. Arrival: the portal opens in the sky and spits the worm out; it tumbles through the air and lands with a puff.
        private void Arrival()
        {
            var sky = Sky();
            var portal = Add("Crash/portal", PortalAt.x, PortalAt.y, 440);
            var ground = Add("Crash/ground", 0, -_H / 2 + GroundH / 2, GroundW);
            var puff = Add("air_puff", PortalAt.x - 120, PortalAt.y - 60, 300);
            var streaks = Add("speed_streaks", 0, 0, 300);
            var worm = Add("worm_spat", WormAt.x, WormAt.y, WormW);
            var dust = Add("dust", WormAt.x + 10, CraterY + 70, 560);
            var arcs = Add("bounce_arcs", WormAt.x, CraterY + 470, 400);
            On(t =>
            {
                Pan(sky, t, PartsDurations[0]);
                float open = Ease.OutBack(Seg(t, 0, 0.45f));
                Put(portal, PortalAt.x, PortalAt.y, -t * 120, open * (1 + 0.05f * Mathf.Sin(t * 6)));
                // spat out: a puff at the mouth, then the tumble along an arc down to the crater
                float pt = t - 0.45f;
                if (pt < 0 || pt > 0.8f) Hide(puff); else Put(puff, PortalAt.x - 120 - 160 * pt, PortalAt.y - 60, 0, 0.6f + pt, 1 - pt / 0.8f, 1, -1);
                float u = Seg(t, 0.45f, 1.35f);
                if (t < 0.45f) { Hide(worm); Hide(streaks); }
                else
                {
                    var p = Vector2.Lerp(PortalAt, WormAt, u) + new Vector2(0, 260 * Mathf.Sin(Mathf.PI * u) * (1 - u));
                    float land = Seg(t, 1.35f, 1.7f);
                    float squash = t < 1.35f ? 1 : 1 - 0.18f * Mathf.Sin(Mathf.PI * land);
                    float hop = t < 1.35f ? 0 : 50 * Mathf.Abs(Mathf.Sin(Mathf.PI * Seg(t, 1.6f, 2.1f))) * (1 - Seg(t, 1.6f, 2.1f));
                    Put(worm, p.x, p.y + hop, u < 1 ? -540 * u : 0, Mathf.Lerp(0.3f, 1, Ease.OutCubic(u)), 1, squash);
                    if (u < 1) { var d = (WormAt - PortalAt).normalized; Put(streaks, p.x + 170, p.y + 90, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg + 180, 0.8f, 0.9f); }
                    else Hide(streaks);
                }
                if (t < 1.35f) { Hide(dust); Hide(arcs); }
                else
                {
                    float dt = t - 1.35f;
                    Put(dust, WormAt.x + 10, CraterY + 70, 0, Ease.OutCubic(Seg(dt, 0, 0.25f)) * (1 + 0.2f * dt), 1 - Seg(dt, 0.5f, 1.2f));
                    Put(arcs, WormAt.x, CraterY + 470 + 40 * dt, 0, 1, 1 - Seg(dt, 0.4f, 0.9f));
                }
            });
        }

        // 2. Double bonk: two worm arms (the rig's own arm and hand) shoot out of the portal one after the other and bonk the
        // worm on the head; it scrunches its eyes shut, sees stars and wobbles; the arms bounce off onto the ground.
        private void DoubleBonk()
        {
            var sky = Sky();
            var portal = Add("Crash/portal", PortalAt.x, PortalAt.y, 440);
            var ground = Add("Crash/ground", 0, -_H / 2 + GroundH / 2, GroundW);
            var calm = Add("worm_spat", WormAt.x, WormAt.y, WormW);
            var bonked = Add("worm_bonk", WormAt.x, WormAt.y, WormW);
            var wobble = Add("wobble_arcs", WormAt.x, WormAt.y + 40, 620);
            var arms = new[] { Add("worm_arm_l", 0, 0, 420), Add("worm_arm_r", 0, 0, 420) };
            var streaks = new[] { Add("speed_streaks", 0, 0, 260), Add("speed_streaks", 0, 0, 260) };
            var hits = new[] { Add("impact", 0, 0, 300), Add("impact", 0, 0, 300) };
            var stars = Add("dizzy_stars", WormAt.x + 30, WormAt.y + 330, 340);
            var head = WormAt + new Vector2(40, 210);
            float[] fly = { 0.35f, 1.55f };
            Vector2[] rest = { new Vector2(-370, CraterY - 110), new Vector2(330, CraterY + 10) };
            On(t =>
            {
                Pan(sky, t, PartsDurations[1]);
                Put(portal, PortalAt.x, PortalAt.y, -t * 120, 1 + 0.05f * Mathf.Sin(t * 6) + 0.12f * (Bump(t, fly[0]) + Bump(t, fly[1])));
                bool bonk = t >= fly[0] + 0.5f;
                float shake = 0;
                for (int i = 0; i < 2; i++)
                {
                    float hitAt = fly[i] + 0.5f, a = t - fly[i];
                    if (a < 0) { Hide(arms[i]); Hide(streaks[i]); Hide(hits[i]); continue; }
                    if (t < hitAt)
                    {
                        float u = Ease.InQuad(Seg(t, fly[i], hitAt));
                        var p = Vector2.Lerp(PortalAt, head, u) + new Vector2(0, 120 * Mathf.Sin(Mathf.PI * u));
                        Put(arms[i], p.x, p.y, (i == 0 ? -1 : 1) * 900 * u, Mathf.Lerp(0.4f, 1, u));
                        var d = (head - PortalAt).normalized;
                        Put(streaks[i], p.x + 150, p.y + 80, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg + 180, 0.7f, 0.85f);
                        Hide(hits[i]);
                    }
                    else
                    {
                        Hide(streaks[i]);
                        float b = Seg(t, hitAt, hitAt + 0.6f);
                        var p = Vector2.Lerp(head, rest[i], Ease.OutCubic(b)) + new Vector2(0, 220 * Mathf.Sin(Mathf.PI * b));
                        Put(arms[i], p.x, p.y, (i == 0 ? -1 : 1) * (900 + 400 * b) % 360 * (1 - b) + (i == 0 ? -20 : 15) * b, 1);
                        float h = t - hitAt;
                        Put(hits[i], head.x + (i == 0 ? -40 : 40), head.y + 40, 0, Ease.OutBack(Seg(h, 0, 0.15f)) * 1.1f, 1 - Seg(h, 0.25f, 0.5f));
                        shake += 18 * (1 - Seg(h, 0, 0.35f));
                    }
                }
                _layer.anchoredPosition = new Vector2(Noise(t * 30, 6) * shake, Noise(t * 30, 7) * shake) * _k;
                if (bonk) { Hide(calm); Put(bonked, WormAt.x, WormAt.y, Mathf.Sin(t * 9) * 4 * Seg(t, 0.9f, 1.1f), 1, 1, 1 - 0.06f * Bump(t, fly[0] + 0.5f) - 0.06f * Bump(t, fly[1] + 0.5f)); }
                else { Hide(bonked); Put(calm, WormAt.x, WormAt.y, Mathf.Sin(t * 2) * 2, 1); }
                float dz = Seg(t, fly[1] + 0.55f, fly[1] + 0.8f);
                if (dz <= 0) Hide(stars); else Put(stars, WormAt.x + 30 + Mathf.Sin(t * 4) * 20, WormAt.y + 330, Mathf.Sin(t * 3) * 10, dz);
                if (!bonk) Hide(wobble); else Put(wobble, WormAt.x, WormAt.y + 40, 0, 1 + 0.06f * Mathf.Sin(t * 14), 0.9f);
            });
        }

        private static float Bump(float t, float at) => Mathf.Max(0, 1 - Mathf.Abs(t - at) / 0.15f);

        // 3. Amazement (and the closing panel): an ultra close-up at ground level. The worm's head fills about half the
        // screen on the left (its body runs off the edge), the two new arms lie on the ground right in front of it; the eyes
        // sparkle. The background is larger than the screen and the camera drifts slowly towards the arms (the foreground a
        // little less: depth).
        private void Amazement()
        {
            var bg = Cover("closeup", 1.3f);
            var worm = Add("worm_amazed", -521, -40, 1450);
            var armL = Add("worm_arm_l", 250, -_H / 2 + 700, 560);
            var armR = Add("worm_arm_r", 300, -_H / 2 + 430, 560);
            var shine = new[] { Add("sparkles", 200, -_H / 2 + 860, 260), Add("sparkles", 420, -_H / 2 + 560, 220) };
            var glint = Ui.Rect(_layer, "ArmSparkles");
            glint.anchorMin = glint.anchorMax = new Vector2(0.5f, 0.5f);
            UiParticles.Sparkles(glint, 300 * _k, new Color(1f, 0.85f, 0.4f, 1f), 9);
            On(t =>
            {
                // the camera pans towards the arms (right and down): the scene moves left and up, the background most
                float u = Ease.InOutSine(Seg(t, 0, 5.5f));
                var far = new Vector2(-130, 90) * u;
                var near = new Vector2(-70, 45) * u;
                bg.anchoredPosition = far * _k;
                Put(armL, 250 + near.x, -_H / 2 + 700 + near.y + Mathf.Sin(t * 1.3f) * 3, -10, 1);
                Put(armR, 300 + near.x, -_H / 2 + 430 + near.y + Mathf.Sin(t * 1.5f + 1) * 3, 12, 1);
                for (int i = 0; i < shine.Length; i++)
                {
                    float k = 0.5f + 0.5f * Mathf.Sin(t * 3.2f + i * 2.1f);
                    Put(shine[i], (i == 0 ? 200 : 420) + near.x, (i == 0 ? -_H / 2 + 860 : -_H / 2 + 560) + near.y, t * 20, 0.7f + 0.4f * k, 0.4f + 0.6f * k);
                }
                glint.anchoredPosition = (new Vector2(300, -_H / 2 + 620) + near) * _k;
                // breathing in awe, a little shiver of excitement
                Put(worm, -521 + near.x * 0.8f + Noise(t * 6, 8) * 3, -40 + near.y * 0.8f, Mathf.Sin(t * 1.2f) * 1.2f, 1, 1, 1 + 0.012f * Mathf.Sin(t * 2.6f));
            });
        }

        /// <summary>Showcases: start at scene <paramref name="i"/>.</summary>
        public void JumpTo(int i) { if (i >= 0 && i < Scenes) StartScene(i); }

        /// <summary>A full-screen picture of this story (covers the screen, aspect kept).</summary>
        private RectTransform Cover(string art, float zoom = 1)
        {
            var sprite = ArtCatalog.Load(StoryArtPath + art);
            var img = Ui.Panel(_layer, Color.white, art);
            img.sprite = sprite; img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            float aspect = sprite != null ? sprite.rect.width / sprite.rect.height : 0.9f;
            float w = Mathf.Max(1080, _H * aspect) * zoom; // larger than the screen: room for a camera pan
            rt.sizeDelta = new Vector2(w, w / aspect) * _k;
            return rt;
        }

        // ---- helpers -----------------------------------------------------------------------------------------------------

        private void On(Action<float> update) => _updates.Add(update);

        private static float Seg(float t, float a, float b) => Mathf.Clamp01((t - a) / Mathf.Max(0.0001f, b - a));

        private static float Noise(float t, int seed) => (Mathf.PerlinNoise(t, seed * 17.3f) - 0.5f) * 2;

        /// <summary>A piece of this story's art ("Crash/ground" reaches into another story's folder).</summary>
        private RectTransform Add(string art, float x, float y, float w) =>
            Piece(ArtCatalog.Load(art.Contains("/") ? "Art/Story/" + art : StoryArtPath + art), x, y, w, art);

        private RectTransform Piece(Sprite sprite, float x, float y, float w, string name)
        {
            var img = Ui.Panel(_layer, Color.white, name);
            img.raycastTarget = false;
            img.sprite = sprite;
            img.preserveAspect = true;
            if (sprite == null) img.color = new Color(1, 1, 1, 0);
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            float aspect = sprite != null ? sprite.rect.height / sprite.rect.width : 1;
            rt.sizeDelta = new Vector2(w, w * aspect) * _k;
            rt.anchoredPosition = new Vector2(x, y) * _k;
            return rt;
        }

        /// <summary>Places a piece: centre (x, y) in design units, rotation, scale, alpha, a vertical squash and a facing (−1 flips).</summary>
        private void Put(RectTransform rt, float x, float y, float rot, float scale, float alpha = 1, float squash = 1, float face = 1)
        {
            if (rt == null) return;
            if (!rt.gameObject.activeSelf) rt.gameObject.SetActive(true);
            rt.anchoredPosition = new Vector2(x, y) * _k;
            rt.localRotation = Quaternion.Euler(0, 0, rot);
            rt.localScale = new Vector3(scale * face, scale * squash, 1);
            var img = rt.GetComponent<Image>();
            if (img != null && img.sprite != null) img.color = new Color(1, 1, 1, Mathf.Clamp01(alpha));
        }

        private static void Hide(RectTransform rt) { if (rt != null && rt.gameObject.activeSelf) rt.gameObject.SetActive(false); }

        /// <summary>The space sky (the home's night sky), covering the screen, drifting slowly.</summary>
        private RectTransform Sky()
        {
            var sprite = ScreenArt.Sky(ArtCatalog.SkyNight, 1);
            var img = Ui.Panel(_layer, Color.white, "Sky");
            img.sprite = sprite; img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            float aspect = sprite != null ? sprite.rect.width / sprite.rect.height : 0.45f;
            float w = Mathf.Max(1080, _H * aspect) * 1.12f;
            rt.sizeDelta = new Vector2(w, w / aspect) * _k;
            return rt;
        }

        private void Pan(RectTransform sky, float t, float d) =>
            sky.anchoredPosition = new Vector2(-20 + 40 * t / d, 30 - 60 * t / d) * _k;

        private Image Overlay(Color c)
        {
            var img = Ui.Panel(_layer, c, "Overlay");
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(-200, -200) * _k; rt.offsetMax = new Vector2(200, 200) * _k; // past the edges while it shakes
            return img;
        }

        private void Twinkles(float radius) => UiParticles.Sparkles(_layer, radius * _k, new Color(1, 1, 1, 0.8f), 5);

        private void Sparkles(RectTransform at, float radius, Color c) => UiParticles.Sparkles(at, radius * _k, c, 6);
    }

    /// <summary>Easing curves for the story (t in 0..1).</summary>
    internal static class Ease
    {
        public static float OutCubic(float t) { t = 1 - t; return 1 - t * t * t; }
        public static float InQuad(float t) => t * t;
        public static float InOutSine(float t) => 0.5f - 0.5f * Mathf.Cos(Mathf.PI * t);
        public static float OutBack(float t)
        {
            const float c = 1.70158f;
            t -= 1;
            return 1 + t * t * ((c + 1) * t + c);
        }
    }
}
