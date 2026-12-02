using System;
using System.Collections.Generic;
using RogueStars.Client.App;
using RogueStars.Client.UiKit;
using RogueStars.Client.World;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Screens
{
    /// <summary>One featured item of a <see cref="PullBanner"/>: its art, what it is (tooltip) and its tier (the pedestal).</summary>
    public sealed class PullBannerItem
    {
        public string Kind, Id, Name;
        public Rarity Tier = Rarity.Mythic;
        public Sprite Art;
    }

    /// <summary>One pull button: "1 ×" / "10 ×" with the pull currency, FREE (a free or ad pull), or the Diamond price.</summary>
    public sealed class PullBannerButton
    {
        public string Caption, Icon, Name;
        public Color Face;
        public bool Can, Free;
        /// <summary>Free ad interactions left: shown on the badge instead of the "!".</summary>
        public int Count;
        public Action OnClick;
    }

    /// <summary>What a <see cref="PullBanner"/> shows.</summary>
    public sealed class PullBannerSpec
    {
        public string Title;
        /// <summary>The live "… left" line; null = none (the standard pool).</summary>
        public Func<string> TimeLeft;
        public Action OnInfo;
        public string InfoName = "PullInfo", TitleName = "BannerName", TimeName = "EndsIn";
        /// <summary>1–3 featured items (the first is the main prize); none = the pool's crate.</summary>
        public List<PullBannerItem> Items = new List<PullBannerItem>();
        /// <summary>Optional line under the stage (what you own of the prize).</summary>
        public string Note;
        public string NoteName = "Owned";
        /// <summary>Optional progress bar (Luck): fill 0..1 and its label; null label = none.</summary>
        public float ProgressFill;
        public string ProgressLabel, ProgressName = "LuckRow";
        public List<PullBannerButton> Buttons = new List<PullBannerButton>();
        /// <summary>Optional footer under the buttons (Skip animation).</summary>
        public Action<RectTransform> Footer;
    }

    /// <summary>
    /// THE pull banner (owner 2026-12-02: one shared component for the Shop's pulls and the hero / mount events): the card frame,
    /// the title, time left and "?", 1–3 featured items on their tier's pedestals (the main prize in the middle, a tap: its
    /// tooltip; no names), an optional line and progress bar, the pull buttons (1× / 10× with the pull resource, a free / ad pull,
    /// the Diamond price), an optional footer.
    /// </summary>
    public static class PullBanner
    {
        /// <summary>The title's top under the card's top edge (board px).</summary>
        public const float TitleTop = 86;

        public static RectTransform Build(Transform parent, ClientApp app, PullBannerSpec spec, float w, float h, string name)
        {
            var card = Ui.Rect(parent, name);
            card.sizeDelta = new Vector2(w, h);
            var le = card.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = le.minWidth = w; le.preferredHeight = le.minHeight = h;
            var frame = card.gameObject.AddComponent<Image>();
            frame.raycastTarget = true; // drags on the card scroll a strip of banners
            if (!Kit3Art.Apply(frame, Kit3Art.Get(Kit3Art.Panels + "modal_reward"))) frame.color = Theme.PanelAlt;

            var title = KitLabel.Label(card, spec.Title ?? "", 44, Color.white, TextAlignmentOptions.Center, true, KitLabelStyle.Outlined, spec.TitleName, false);
            // the title and the "?" sit lower, clear of the frame's top border (owner 2026-12-02), centred on one line
            At(title.rectTransform, 0.5f, 1, 0, -TitleTop, w - 180, 58);
            KitLabel.Fit(title, 26);
            if (spec.TimeLeft != null)
            {
                var ends = KitLabel.Label(card, spec.TimeLeft(), 26, Theme.Cream, TextAlignmentOptions.Center, false, KitLabelStyle.Outlined, spec.TimeName, false);
                At(ends.rectTransform, 0.5f, 1, 0, -(TitleTop + 54), w - 200, 34);
                BannerLive.On(ends, spec.TimeLeft);
            }
            if (spec.OnInfo != null)
            {
                var help = KitV2.HelpButton(card, spec.OnInfo, 72);
                help.name = spec.InfoName;
                At((RectTransform)help.transform, 1, 1, -74, -(TitleTop + 29 - 36), 72, 72); // centred on the title's line
            }

            // from the bottom: footer, buttons, progress, note, then the stage up to the title
            float y = spec.Footer != null ? 70 : 46; // the buttons clear of the frame's bottom border (owner 2026-12-02)
            if (spec.Footer != null)
            {
                var foot = Ui.Rect(card, "Footer");
                At(foot, 0.5f, 0, 0, 22, w - 40, 44);
                spec.Footer(foot);
            }
            var row = Ui.Rect(card, "PullButtons");
            At(row, 0.5f, 0, 0, y, w - 40, 112);
            var rl = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            rl.spacing = 24; rl.childAlignment = TextAnchor.MiddleCenter;
            rl.childControlWidth = rl.childControlHeight = true; rl.childForceExpandWidth = rl.childForceExpandHeight = false;
            foreach (var b in spec.Buttons)
            {
                var btn = PullRevealPlayer.FitButton(row, b.Caption, b.Icon, b.Face, b.Can, b.Name, b.OnClick);
                if (b.Free) Kit.NotifyDot(btn.transform, count: b.Count); // the red marker: "!" for something free, the count of free ad uses
            }
            y += 126;
            if (spec.ProgressLabel != null)
            {
                var pr = Ui.Rect(card, spec.ProgressName);
                At(pr, 0.5f, 0, 0, y, Mathf.Min(520, w - 80), 52);
                var bar = Kit.ProgressPill(pr, Mathf.Clamp01(spec.ProgressFill), Theme.Gold, spec.ProgressLabel, 44);
                Ui.Stretch(bar.Holder);
                y += 66;
            }
            if (spec.Note != null)
            {
                var note = KitLabel.Label(card, spec.Note, 26, Theme.Hex(0xE8DAFF), TextAlignmentOptions.Center, false, KitLabelStyle.Outlined, spec.NoteName, false);
                At(note.rectTransform, 0.5f, 0, 0, y, w - 60, 34);
                y += 44;
            }
            float room = h - (TitleTop + 96) - y; // up to the time-left line
            // a single featured item (heroes, mounts) fills the stage; with side items the main one leaves them room
            float main = spec.Items.Count == 1 ? Mathf.Min(520, room / 1.15f, w * 0.72f) : Mathf.Min(330, room / 1.2f, w * 0.5f);
            if (spec.Items.Count == 0)
            {
                var crate = KitReveal.Crate(card, (int)Rarity.Epic, main, "FeaturedStage");
                At(crate.Stage.Root, 0.5f, 0, 0, y, main, main * 1.2f);
            }
            else
            {
                float side = main * 0.58f;
                for (int i = 1; i < spec.Items.Count && i <= 2; i++) Stage(card, app, spec.Items[i], i == 1 ? 0.2f : 0.8f, side, y + main * 0.1f, "FeaturedSide" + i);
                Stage(card, app, spec.Items[0], 0.5f, main, y, "FeaturedStage");
            }
            return card;
        }

        /// <summary>A featured item on its tier's pedestal and aura, the art bobbing above the disc; a tap: its tooltip (no name).</summary>
        private static void Stage(RectTransform card, ClientApp app, PullBannerItem it, float x, float w, float bottom, string name)
        {
            var st = KitReveal.Pedestal(card, (int)it.Tier, w, name);
            st.Root.anchorMin = st.Root.anchorMax = new Vector2(x, 0);
            st.Root.pivot = new Vector2(0.5f, 0);
            st.Root.anchoredPosition = new Vector2(0, bottom);
            var art = SummonKit.Img(st.Root, it.Art, "FeaturedSprite");
            float a = w * 0.8f;
            SummonKit.Place(art, new Vector2(0.5f, 0), new Vector2(0, w * 0.34f), new Vector2(a, a));
            if (Application.isPlaying) UiBob.On(art.rectTransform, w * 0.02f, 2.4f);
            if (app != null) ItemTip.Tappable(art.rectTransform, () => app.ModalLayer, it.Kind, it.Id, it.Name, it.Tier, () => app.Session.Content, () => app.Session.State);
        }

        private static void At(RectTransform rt, float ax, float ay, float x, float y, float w, float h)
        {
            var le = rt.GetComponent<LayoutElement>();
            if (le != null) le.ignoreLayout = true;
            rt.anchorMin = rt.anchorMax = new Vector2(ax, ay);
            rt.pivot = new Vector2(0.5f, ay);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }
    }

    /// <summary>A label that re-reads its text once a second (a banner's time left).</summary>
    public sealed class BannerLive : MonoBehaviour
    {
        private TMP_Text _t;
        private Func<string> _f;
        private float _next;

        public static void On(TMP_Text t, Func<string> f)
        {
            var l = t.gameObject.AddComponent<BannerLive>();
            l._t = t; l._f = f;
        }

        private void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 1f;
            string v = _f();
            if (_t.text != v) _t.text = v;
        }
    }
}
