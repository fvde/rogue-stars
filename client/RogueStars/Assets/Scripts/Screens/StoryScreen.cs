using System;
using System.Collections.Generic;
using RogueStars.Client.App;
using RogueStars.Client.UiKit;
using RogueStars.Client.World;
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
    public sealed class StoryScreen : UiScreen
    {
        public const string SeenKey = "story_crash_seen";
        public const string ArtPath = "Art/Story/Crash/";

        /// <summary>The story was played (or skipped) on this device.</summary>
        public static bool Seen
        {
            get => PlayerPrefs.GetInt(SeenKey, 0) == 1;
            set { PlayerPrefs.SetInt(SeenKey, value ? 1 : 0); PlayerPrefs.Save(); }
        }

        /// <summary>A player who has not started a run yet sees it on first launch.</summary>
        public static bool ForNewPlayer(RogueStars.Rules.Core.GameState s) =>
            s != null && !(s.Counters.TryGetValue("runs_started", out var n) && n > 0);

        /// <summary>Seconds per scene.</summary>
        public static readonly float[] Durations = { 3.2f, 3.0f, 3.0f, 3.2f, 3.4f, 4.4f };
        public static int SceneCount => Durations.Length;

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
            float d = Durations[Scene];
            if (_ring != null) _ring.fillAmount = Mathf.Clamp01(1 - _t / d);
            if (_t >= d) { if (Scene < SceneCount - 1) StartScene(Scene + 1); else End(); }
        }

        /// <summary>A tap: the next scene at once; after the end, Continue.</summary>
        public void Tap()
        {
            if (Scene < 0) return;
            if (Ended) { Close(); return; }
            if (Scene < SceneCount - 1) StartScene(Scene + 1); else End();
        }

        public void Replay()
        {
            Ended = false;
            if (_replay != null) _replay.gameObject.SetActive(false);
            if (_ring != null) _ring.transform.parent.gameObject.SetActive(true);
            if (_skipLabel != null) _skipLabel.text = "Skip";
            if (_skipState != null) { _skipState.SetSkin(RSControls.Theme.Skin(RSColor.Purple, RSShape.Rect)); _skipState.Refresh(); }
            StartScene(0);
        }

        public void Close()
        {
            Seen = true;
            if (App?.Router?.Current == this) App.Router.Pop();
        }

        private void End()
        {
            Ended = true;
            if (_ring != null) _ring.transform.parent.gameObject.SetActive(false);
            if (_replay != null) _replay.gameObject.SetActive(true);
            if (_skipLabel != null) _skipLabel.text = "Continue";
            if (_skipState != null) { _skipState.SetSkin(RSControls.Theme.Skin(RSColor.Green, RSShape.Rect)); _skipState.Refresh(); }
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
                _skipState = RSControls.Button(_ui, "Skip", Close, RSColor.Purple, 300 * _k, 112 * _k, true, null, 46 * _k, "Skip");
                skip = _skipState.Button;
            }
            else skip = Ui.Button(_ui, "Skip", Close, Theme.Accent);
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

        // ---- helpers -----------------------------------------------------------------------------------------------------

        private void On(Action<float> update) => _updates.Add(update);

        private static float Seg(float t, float a, float b) => Mathf.Clamp01((t - a) / Mathf.Max(0.0001f, b - a));

        private static float Noise(float t, int seed) => (Mathf.PerlinNoise(t, seed * 17.3f) - 0.5f) * 2;

        private RectTransform Add(string art, float x, float y, float w) => Piece(ArtCatalog.Load(ArtPath + art), x, y, w, art);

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
