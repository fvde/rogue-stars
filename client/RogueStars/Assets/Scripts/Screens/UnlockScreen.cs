using System.Collections.Generic;
using RogueStars.Client.App;
using RogueStars.Client.UiKit;
using RogueStars.Client.World;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using RogueStars.UI;

namespace RogueStars.Client.Screens
{
    /// <summary>
    /// The unlock moment (GDD §16; owner, 2026-12-01): the worm banner with the feature's one sentence over a panel that explains
    /// it (its description, the unlock gift) with one button: "Check it out" claims the celebration (FeatureCelebrate for every
    /// member) and opens the feature, "Got it" (run content: nothing to open) claims it and closes. Android back dismisses it for
    /// good (Q7): the celebration is claimed (counts as seen, the gifts are granted), the feature is not opened.
    /// </summary>
    public sealed class UnlockScreen : UiScreen
    {
        private readonly List<string> _ids;
        private bool _claiming;

        public UnlockScreen(List<string> featureIds) { _ids = featureIds; }

        public IReadOnlyList<string> FeatureIds => _ids;
        /// <summary>True when the button opens the feature ("Check it out"); false = "Got it" (nothing to open: run content).</summary>
        public bool CanOpen { get; private set; }
        public override string Title => "New unlock";
        public override float HeaderHeight => 0;
        public override bool ShowBack => false;
        public override bool ShowsNav => false; // the unlock moment takes the whole screen
        /// <summary>The moment's one button.</summary>
        public Button Action { get; private set; }

        private FeatureDef Primary => Content.Feature(_ids[0]);

        protected override void Build(RectTransform body) => BuildBanner(body);

        /// <summary>
        /// The unlock moment (owner, 2026-12-01): one banner — the worm banner with the feature's one sentence ("Unlocked a second
        /// dice"), the unlock gift under it — and one button: "Check it out" opens the feature, "Got it" (run content: nothing to
        /// open) just closes. Both claim the celebration.
        /// </summary>
        private void BuildBanner(RectTransform body)
        {
            var def = Primary;
            // on the whole screen, not in the (scrolling, content-sized) body
            var old = Root.Find("UnlockBanner");
            if (old != null) Ui.DestroyGo(old.gameObject); // a rebuild replaces it
            var stage = Ui.Rect(Root, "UnlockBanner");
            Ui.Stretch(stage);

            const float w = 960, bh = 96, font = 40;
            float h = KitRun.Height(KitRun.LevelUp, w);
            // one unit (owner, 2026-12-01): the banner, its small confirm button clipped onto the bottom-right rim, an animated glow
            var unit = Ui.Rect(stage, "Unit");
            unit.anchorMin = unit.anchorMax = unit.pivot = new Vector2(0.5f, 0.5f);
            unit.sizeDelta = new Vector2(w, h);
            unit.anchoredPosition = new Vector2(0, 360); // the banner over its explanation panel

            var glow = Ui.Panel(unit, new Color(0.7f, 0.35f, 1f, 0.9f), "Glow");
            glow.sprite = ScreenArt.Glow(); glow.raycastTarget = false;
            var grt = glow.rectTransform;
            grt.anchorMin = grt.anchorMax = new Vector2(0.5f, 0.5f);
            grt.sizeDelta = new Vector2(w * 1.5f, h * 2.6f);
            UiPulse.On(glow, 0.1f, 1.8f, 0.35f);
            var core = Ui.Panel(unit, new Color(0.4f, 0.9f, 1f, 0.6f), "GlowCore");
            core.sprite = ScreenArt.Glow(); core.raycastTarget = false;
            var crt = core.rectTransform;
            crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f);
            crt.sizeDelta = new Vector2(w * 1.1f, h * 1.5f);
            UiPulse.On(core, 0.14f, 1.1f, 0.3f);

            var holder = Ui.Rect(unit, "Banner");
            Ui.Stretch(holder);
            var img = holder.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            var line = KitLabel.Label(holder, def?.BannerLine ?? "", 64, Color.white, TextAlignmentOptions.Center, true, KitLabelStyle.Outlined, "UnlockLine", false);
            if (!KitRun.Banner(img, KitRun.LevelUp, line, 34))
            {
                img.color = HubKit.Cyan; // the art is missing: a plain plate
                Ui.Stretch(line.rectTransform, 40, 20, 40, 20);
            }

            UiTween.PopIn(unit, 0.25f);

            // the explanation panel under the banner (owner playtest 2026-12-01: a title alone is not enough): what the
            // feature does, the unlock gift, and the button at its foot
            var panel = Ui.Rect(stage, "UnlockPanel");
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.pivot = new Vector2(0.5f, 1);
            panel.sizeDelta = new Vector2(920, 0);
            panel.anchoredPosition = new Vector2(0, 360 - h / 2 + 10);
            var pimg = panel.gameObject.AddComponent<Image>();
            pimg.raycastTarget = false;
            if (!Kit3Art.Apply(pimg, Kit3Art.Get(Kit3Art.Panels + "modal_standard"))) { UiShapes.Round(pimg, 36); pimg.color = new Color(0.1f, 0.08f, 0.22f, 0.96f); }
            var col = panel.gameObject.AddComponent<VerticalLayoutGroup>();
            col.padding = new RectOffset(70, 70, 64, 56);
            col.spacing = 26;
            col.childControlWidth = col.childControlHeight = true;
            col.childForceExpandWidth = true; col.childForceExpandHeight = false;
            panel.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var about = Ui.Label(panel, def?.Description ?? "", 36, Color.white, TextAnchor.MiddleCenter, "UnlockText");
            about.textWrappingMode = TextWrappingModes.Normal;

            var rewards = new List<Reward>();
            foreach (var id in _ids)
            {
                var f = Content.Feature(id);
                if (f == null) continue;
                rewards.AddRange(f.UnlockRewards);
                rewards.AddRange(f.UnlockGrants);
                rewards.AddRange(RewardGate.ReleasedAt(State, id)); // what was kept for this feature until now (GDD §13)
            }
            if (rewards.Count > 0)
            {
                var row = Ui.Row(panel, 70, 16, null, 0, "Rewards");
                row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
                foreach (var chip in Fmt.RewardChips(rewards, Content))
                    HubKit.Chip(row, chip, HubKit.Ink, HubKit.Card, -1, 64, "Reward");
            }

            var entry = HubLayout.UnlockAction(_ids[0]);
            CanOpen = def != null && !def.RunContent && ScreenCatalog.Find(entry.ScreenId) != null;
            var foot = Ui.Row(panel, bh, 0, null, 0, "Foot");
            foot.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            Action = ConfirmButton(foot, CanOpen ? "Check it out" : "Got it", bh, font);
            if (CanOpen) Action.onClick.AddListener(Claim); else Action.onClick.AddListener(Dismiss);
            UiTween.PopIn(panel, 0.3f);
        }

        /// <summary>
        /// The unlock's button: the kit v3 bevelled gold button (the banner's chamfered steel and gold trims), sized to its
        /// caption, at the foot of the explanation panel; its caption is smaller than the banner's sentence.
        /// </summary>
        private static Button ConfirmButton(Transform parent, string label, float height, float font)
        {
            var rt = Ui.Rect(parent, "UnlockAction");
            var img = rt.gameObject.AddComponent<Image>();
            var face = Kit3Art.Get(Kit3Art.Controls + "button_rect_gold_normal");
            if (face == null || !Kit3Art.Apply(img, face)) img.color = HubKit.Gold;
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var pressed = Kit3Art.Get(Kit3Art.Controls + "button_rect_gold_pressed");
            if (pressed != null)
            {
                b.transition = Selectable.Transition.SpriteSwap;
                var ss = b.spriteState; ss.pressedSprite = pressed; b.spriteState = ss;
            }
            b.onClick.AddListener(() => Ui.LastPressed = b);
            var cap = KitLabel.Label(rt, label, font, Color.white, TextAlignmentOptions.Center, true, KitLabelStyle.Outlined, "Label", false);
            Ui.Stretch(cap.rectTransform);
            float width = Mathf.Max(height * 2.2f, cap.GetPreferredValues(label).x + height * 0.9f); // the caption plus the bevelled ends
            Ui.Size(rt, width, height, 0, 0);
            return b;
        }

        /// <summary>Claim every pending member of the group (unlock gifts), then open the feature in place of this screen.</summary>
        public void Claim() => ClaimAll(true);

        /// <summary>
        /// "Got it" / back (Q7): the moment counts as seen — every pending member is claimed (gifts granted) — and the screen
        /// closes without opening the feature.
        /// </summary>
        public void Dismiss() => ClaimAll(false);

        public override bool HandleSystemBack() { Dismiss(); return true; }

        private void ClaimAll(bool open)
        {
            if (_claiming) return;
            _claiming = true;
            var pending = new List<string>();
            foreach (var id in _ids) if (!State.Onboarding.Celebrated.Contains(id) && State.Onboarding.Unlocked.ContainsKey(id)) pending.Add(id);
            ClaimNext(pending, 0, open);
        }

        private void ClaimNext(List<string> pending, int i, bool open)
        {
            if (i >= pending.Count) { if (open) Open(); else Close(); return; }
            Run(new FeatureCelebrate { FeatureId = pending[i] }, r =>
            {
                if (r != null && r.Ok) ClaimNext(pending, i + 1, open);
                else _claiming = false;
            });
        }

        private void Close()
        {
            if (App.Router.Current == this) App.Router.Pop();
        }

        private void Open()
        {
            if (App.Router.Current != this) return;
            var target = ScreenCatalog.Find(HubLayout.UnlockAction(_ids[0]).ScreenId);
            if (target != null) App.Router.Replace(target.Create());
            else App.Router.Pop();
        }
    }
}
