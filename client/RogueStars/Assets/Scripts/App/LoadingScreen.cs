using System;
using RogueStars.Client.UiKit;
using RogueStars.Client.World;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.App
{
    /// <summary>
    /// The art slots of the loading screen (docs/design/loading.md): <c>Resources/Art/Ui/Loading/&lt;id&gt;.png</c>. A dropped-in
    /// file replaces the placeholder 1:1, no code change.
    /// </summary>
    public static class LoadingArt
    {
        public const string Folder = "Art/Ui/Loading/";
        /// <summary>
        /// Full-screen loading illustration (portrait, covers the screen at its own aspect: a tall phone crops its sides).
        /// Placeholder: the calm home sky. The same folder holds the battle key art (<c>keyart_battle_landscape</c> /
        /// <c>_portrait</c>), not shown in game yet.
        /// </summary>
        public const string BackgroundId = "loading_bg";
        /// <summary>The logo in the upper third: the approved worm + "ROGUE STARS" wordmark (owner 2026-11-30).</summary>
        public const string LogoId = "logo";
        /// <summary>
        /// The logo art carries the "ROGUE STARS" wordmark itself. False (an emblem without text): the title stays set in code
        /// under the emblem. Flip to true when the approved logo includes the wordmark.
        /// </summary>
        public static readonly bool LogoIncludesTitle = true;

        /// <summary>Tests: replaces the Resources lookup (id → sprite or null).</summary>
        public static Func<string, Sprite> Override;

        public static Sprite Get(string id)
        {
            if (Override != null) return Override(id);
            var s = Resources.Load<Sprite>(Folder + id);
            UiKit.ArtUsage.Record(Folder + id, s);
            return s;
        }
    }

    /// <summary>
    /// The first thing the app draws (its own overlay canvas above everything): the loading illustration, the logo in the upper
    /// third, a progress bar (kit <c>hp_frame</c> + <c>hp_rage_yellow</c>) and a rotating gameplay tip in the bottom band. It
    /// stays until the boot flow is ready (<see cref="ReadyWhen"/>: the service connected — content, auth, session/state sync —
    /// or failed, whose error modal then shows under it), at least <see cref="MinSeconds"/> so it never flashes, at most
    /// <see cref="MaxWaitSeconds"/> so a hanging login never blocks the app, then fades into the home screen.
    /// </summary>
    public sealed class LoadingScreen : MonoBehaviour
    {
        /// <summary>The dark navy of the splash, the icon background and the loading base (the kit's ink).</summary>
        public static Color Navy => KitV2.Ink;
        public const float MinSeconds = 1f;
        public const float MaxWaitSeconds = 30f;
        public const float FadeSeconds = 0.35f;
        public const float TipSeconds = 4f;
        public const int SortingOrder = 1000;
        /// <summary>Screen height fraction of the bar / tip block's centre (the bottom band) and the top of the navy shade under it.</summary>
        public const float BarBlockY = 0.09f, BottomShadeTop = 0.28f;

        /// <summary>Short gameplay tips (round numbers; owner rules: no decimals).</summary>
        public static readonly string[] Tips =
        {
            "A Rite's Offering trades one skill for a weaker boss: up to 20% less ATK or HP.",
            "Portal weather: one synergy deals 25% more there, another 25% or even 50% less.",
            "From level 3 every run starts with a signature pick. Build around it!",
            "Campfires: Rest heals 35% HP, Train levels up a skill of your choice.",
            "Each run has two minibosses. Beat one for a Mythic choice.",
            "Every biome pays double of its resource on a won run.",
            "The boss awakens a little with every roll. Get strong before it wakes!",
            "Shops offer 3 skills. Skills you own come back as level-ups.",
        };

        /// <summary>The overlay on screen (null once it has faded out).</summary>
        public static LoadingScreen Current { get; private set; }

        /// <summary>Readiness of the boot flow; null = not attached yet (keeps waiting, up to <see cref="MaxWaitSeconds"/>).</summary>
        public Func<bool> ReadyWhen;
        /// <summary>Tests / screenshots: drive <see cref="Tick"/> by hand (Update does nothing).</summary>
        public bool ManualTick;

        public RectTransform Root { get; private set; }
        public Image Backdrop { get; private set; }
        public Image Logo { get; private set; }
        public RectTransform Title { get; private set; }
        public UiBar Bar { get; private set; }
        public TMP_Text Tip { get; private set; }
        public int TipIndex { get; private set; }
        public float Elapsed { get; private set; }
        public float Progress { get; private set; }
        public bool IsReady { get; private set; }
        public bool IsDismissing { get; private set; }
        public bool IsDone { get; private set; }

        private CanvasGroup _group;
        private float _readyAt = -1, _fade, _tipClock;

        /// <summary>Its own overlay canvas (portrait 1080×1920 like the app's, sorted above it) with the loading screen.</summary>
        public static LoadingScreen ShowOverlay()
        {
            var go = new GameObject("LoadingCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)) { layer = 5 };
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = SortingOrder;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            var screen = Create((RectTransform)go.transform);
            Current = screen;
            return screen;
        }

        /// <summary>Build the loading screen stretched over <paramref name="parent"/> (the component lives on its root).</summary>
        public static LoadingScreen Create(RectTransform parent)
        {
            var root = Ui.Stretch(Ui.Rect(parent, "LoadingScreen"));
            var screen = root.gameObject.AddComponent<LoadingScreen>();
            screen.Build(root);
            return screen;
        }

        /// <summary>Wait for the app's boot flow: its service connected, or failed (the error modal is already up under the overlay).</summary>
        public void Attach(ClientApp app)
        {
            ReadyWhen = () => app.ConnectionStatus != "idle" && app.ConnectionStatus != "connecting";
            SetStage(0.3f);
        }

        private float _stage = 0.1f;

        /// <summary>Raise the bar's floor (a boot step finished).</summary>
        public void SetStage(float value) => _stage = Mathf.Max(_stage, Mathf.Clamp01(value));

        private void Build(RectTransform root)
        {
            Root = root;
            _group = root.gameObject.AddComponent<CanvasGroup>();
            // navy base: nothing of the app shows through, and taps during loading go nowhere
            var bg = root.gameObject.AddComponent<Image>();
            bg.color = Navy; bg.raycastTarget = true;
            var clip = Ui.Stretch(Ui.Rect(root, "BackdropClip"));
            clip.gameObject.AddComponent<RectMask2D>();

            // the illustration, else the calm home sky (graded like the home's, with its vignette)
            var art = LoadingArt.Get(LoadingArt.BackgroundId);
            Backdrop = Ui.Panel(clip, Color.white, "Backdrop");
            Backdrop.raycastTarget = false;
            Backdrop.sprite = art ?? ScreenArt.Sky(ArtCatalog.SkyDay, 1);
            Ui.Stretch(Backdrop.rectTransform);
            if (Backdrop.sprite != null && Backdrop.sprite.rect.height > 0)
            {
                var fit = Backdrop.gameObject.AddComponent<AspectRatioFitter>();
                fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                fit.aspectRatio = Backdrop.sprite.rect.width / Backdrop.sprite.rect.height;
            }
            if (art == null && HubBackdrop.Enabled) { HubBackdrop.Grade(Backdrop); HubBackdrop.Overlay(clip); }
            // a soft navy shade over the bottom band: the bar and the tip read on any illustration
            var shade = Ui.Panel(clip, Color.white, "BottomShade");
            shade.raycastTarget = false;
            shade.rectTransform.anchorMin = Vector2.zero; shade.rectTransform.anchorMax = new Vector2(1, BottomShadeTop);
            shade.rectTransform.offsetMin = shade.rectTransform.offsetMax = Vector2.zero;
            shade.gameObject.AddComponent<KitGradient>().Set(new Color(Navy.r, Navy.g, Navy.b, 0), new Color(Navy.r, Navy.g, Navy.b, 0.75f));

            // the logo (upper third)
            var top = Block(root, "LogoBlock", 0.72f, 640);
            var logo = LoadingArt.Get(LoadingArt.LogoId);
            float titleY = 150;
            if (logo != null)
            {
                Logo = KitV2.Icon(top, logo, 90, LoadingArt.LogoIncludesTitle ? 70 : 0, 900, LoadingArt.LogoIncludesTitle ? 500 : 400, "Logo");
                titleY = 410;
            }
            if (logo == null || !LoadingArt.LogoIncludesTitle)
            {
                Title = KitV2.Place(top, "Title", 0, titleY, 1080, logo != null ? 230 : 340);
                float big = logo != null ? 110 : 170;
                KitV2.Text(Title, "ROGUE", 0, 0, 1080, big * 0.95f, big, Color.white, TextAnchor.MiddleCenter, "TitleTop");
                KitV2.Text(Title, "STARS", 0, big * 0.95f, 1080, big * 0.95f, big, KitV2.Yellow.top, TextAnchor.MiddleCenter, "TitleBottom");
            }

            // the progress bar and the tip (the bottom band, owner 2026-11-28: under the illustration's subject)
            var low = Block(root, "BarBlock", BarBlockY, 300);
            var holder = KitV2.Place(low, "ProgressBar", 150, 20, 780, 66);
            var fill = KitV2.Bar(holder, "hp_rage_yellow", KitV2.RageYellow, 24, 9, 9, 16);
            Bar = new UiBar(fill, null);
            Tip = KitV2.Text(low, "", 90, 120, 900, 150, 40, Color.white, TextAnchor.UpperCenter, "Tip");
            Tip.textWrappingMode = TextWrappingModes.Normal;
            Tip.lineSpacing = 0f;
            TipIndex = Mathf.Abs(Environment.TickCount) % Tips.Length;
            Tip.text = Tips[TipIndex];
            Progress = 0;
            Bar.Set(0.02f);
        }

        /// <summary>A 1080-wide design block of <paramref name="height"/> board px centred at <paramref name="anchorY"/> of the screen, scaled to the width.</summary>
        private static RectTransform Block(RectTransform root, string name, float anchorY, float height)
        {
            var wrap = Ui.Stretch(Ui.Rect(root, name));
            var design = Ui.Rect(wrap, "Design");
            design.anchorMin = design.anchorMax = new Vector2(0.5f, anchorY);
            design.pivot = new Vector2(0.5f, 0.5f);
            design.anchoredPosition = Vector2.zero;
            design.sizeDelta = new Vector2(KitV2.DesignWidth, height);
            var fit = wrap.gameObject.AddComponent<KitDesignFit>();
            fit.Target = design; fit.DesignHeight = height;
            fit.Apply();
            return design;
        }

        private void Update()
        {
            if (!ManualTick) Tick(Time.unscaledDeltaTime);
        }

        /// <summary>Advance the bar, the tips, readiness and the fade by <paramref name="dt"/> seconds.</summary>
        public void Tick(float dt)
        {
            if (IsDone) return;
            Elapsed += dt;
            if (!IsReady && ((ReadyWhen != null && ReadyWhen()) || Elapsed >= MaxWaitSeconds)) { IsReady = true; _readyAt = Elapsed; }

            // honest-ish progress: the boot steps' floor, creeping toward 90% while waiting, full once ready
            float target = IsReady ? 1f : Mathf.Max(_stage, _stage + (0.9f - _stage) * (1f - Mathf.Exp(-Elapsed / 4f)));
            Progress = Mathf.MoveTowards(Progress, target, dt * (IsReady ? 2.5f : 1f));
            Bar.Set(Mathf.Max(0.02f, Progress));

            _tipClock += dt;
            if (_tipClock >= TipSeconds) { _tipClock = 0; NextTip(); }
            float tipAlpha = Mathf.Clamp01(Mathf.Min(_tipClock, TipSeconds - _tipClock) / 0.25f);
            var c = Tip.color; Tip.color = new Color(c.r, c.g, c.b, tipAlpha);

            if (!IsDismissing && IsReady && Elapsed >= MinSeconds && Progress >= 0.999f) IsDismissing = true;
            if (!IsDismissing) return;
            _fade += dt;
            _group.alpha = 1f - Mathf.Clamp01(_fade / FadeSeconds);
            _group.blocksRaycasts = false;
            if (_fade < FadeSeconds) return;
            IsDone = true;
            if (Current == this) Current = null;
            var canvas = GetComponentInParent<Canvas>();
            var go = canvas != null && canvas.gameObject.name == "LoadingCanvas" ? canvas.gameObject : gameObject;
            if (Application.isPlaying) Destroy(go); else DestroyImmediate(go);
        }

        /// <summary>Show the next tip.</summary>
        public void NextTip()
        {
            TipIndex = (TipIndex + 1) % Tips.Length;
            Tip.text = Tips[TipIndex];
        }

        /// <summary>Show tip <paramref name="index"/> fully (screenshots).</summary>
        public void ShowTip(int index)
        {
            TipIndex = ((index % Tips.Length) + Tips.Length) % Tips.Length;
            Tip.text = Tips[TipIndex];
            _tipClock = TipSeconds / 2;
            var c = Tip.color; Tip.color = new Color(c.r, c.g, c.b, 1);
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }
    }
}
