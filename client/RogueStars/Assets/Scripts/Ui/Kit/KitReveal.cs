using System;
using RogueStars.Rules.Core;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.UiKit
{
    /// <summary>
    /// The shared reveal (asset plan 2026-11-29 top 10 #2; docs/design/ui-kit-v3.md "Reveal"): kit v3's 04 reward staging. A
    /// <see cref="Stage"/> is a <c>pedestal_&lt;tier&gt;</c> with <c>aura_&lt;tier&gt;</c> behind and a slot on top (a reward icon,
    /// a crate); a <see cref="Crate"/> stands a <c>crate_&lt;tier&gt;_closed</c> on one and opens it (<c>crate_&lt;tier&gt;_open</c>,
    /// <c>burst_*</c>, <c>claim_effect</c>, and <c>stars</c> + <c>confetti</c> for a big moment); <see cref="Celebrate"/> is the
    /// burst / stars / confetti alone (victory). Motion only with the existing tweens (<see cref="UiSpin"/>, <see cref="UiPulse"/>,
    /// <see cref="UiBob"/>, <see cref="UiTween"/>, <see cref="UiSequence"/>), none in edit mode.
    /// </summary>
    public static class KitReveal
    {
        /// <summary>
        /// The rarity → kit 04 tier, from THE rarity table (<see cref="KitRarity"/>, by colour: game Common grey, Rare green, Epic
        /// blue, Legendary purple, Mythic red; kit common white, uncommon green, rare blue, epic purple, legendary gold, mythic
        /// pink-red): index = game rarity 0..4. Mythic, the hottest, takes the kit's mythic set; the kit's gold "legendary" set
        /// is Signature's.
        /// </summary>
        public static readonly string[] TierOfRarity = Array.ConvertAll(KitRarity.ByRarity, l => l.Reveal);

        /// <summary>The kit tier of a game rarity (clamped: below 0 = common, 4+ = mythic).</summary>
        public static string Tier(int rarity) => TierOfRarity[Mathf.Clamp(rarity, 0, TierOfRarity.Length - 1)];

        /// <summary>
        /// The rarity a reward is staged at: its own for items / parts; currencies by worth (Diamonds = Epic blue, Biomass = Rare
        /// green, the rest Common).
        /// </summary>
        public static int RarityOf(Reward r)
        {
            if (r == null) return 0;
            if (r.Kind != RewardKinds.Currency) return Mathf.Clamp(r.Rarity, 0, 4);
            return r.Id == Currencies.Diamonds ? 2 : r.Id == Currencies.Biomass ? 1 : 0;
        }

        public static string PedestalId(int rarity) => Kit3Art.Rewards + "pedestal_" + Tier(rarity);
        public static string AuraId(int rarity) => Kit3Art.Rewards + "aura_" + Tier(rarity);
        public static string CrateId(int rarity, bool open) => Kit3Art.Rewards + "crate_" + Tier(rarity) + (open ? "_open" : "_closed");
        /// <summary>The opening flash (<see cref="KitRarity"/>): blue up to Epic, purple for Legendary, gold for Mythic (04 has no red flash).</summary>
        public static string BurstId(int rarity) => KitRarity.Of(rarity).Burst;
        /// <summary>A crate this rare is a big moment (stars and confetti on open).</summary>
        public static bool IsBig(int rarity) => rarity >= 3;

        /// <summary>A staged slot: the root (named), the aura and pedestal images, and the slot rect content sits in.</summary>
        public sealed class Stage
        {
            public RectTransform Root, Slot;
            public Image Aura, Pedestal;
            public int Rarity;
        }

        /// <summary>
        /// A pedestal stage of <paramref name="rarity"/> in a <paramref name="w"/> × <paramref name="w"/>·1.2 rect (pivot centre, placed
        /// by the caller): the aura (slow spin, breathing) behind the slot, the pedestal at the bottom, the slot above its disc.
        /// </summary>
        public static Stage Pedestal(Transform parent, int rarity, float w, string name = "Stage")
        {
            var root = Ui.Rect(parent, name);
            root.sizeDelta = new Vector2(w, w * 1.2f);
            var st = new Stage { Root = root, Rarity = rarity };
            // a soft round glow in the tier's colour (owner, 2026-12-01: the aura art's glow was cut off at its image edges and
            // left a ragged box behind the featured item); breathing, no spin
            var glow = World.ScreenArt.Glow();
            if (glow != null)
            {
                var art = Ui.Rect(root, "Aura");
                art.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                Place(art, 0.5f, 0.58f, 1.15f, 1.15f / 1.2f);
                var img = art.gameObject.AddComponent<Image>();
                img.sprite = glow; img.raycastTarget = false; img.preserveAspect = true;
                var c = Color.Lerp(Theme.RarityColor((Rarity)Mathf.Clamp(rarity, 0, 4)), Color.white, 0.3f); // light enough to read on the dark panels
                img.color = new Color(c.r, c.g, c.b, 0.9f);
                st.Aura = img;
                if (Application.isPlaying) UiPulse.On(st.Aura, 0.05f, 2.4f, 0.75f);
            }
            // the stand: a soft shadow and a pool of the tier's light on the ground (owner, 2026-12-01: the pedestal art's beam
            // and edges were dirty)
            var shadowSprite = World.ScreenArt.Glow();
            if (shadowSprite != null)
            {
                var shade = Ui.Rect(root, "PedestalShadow");
                shade.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                Place(shade, 0.5f, 0.15f, 1.0f, 0.36f / 1.2f);
                var si = shade.gameObject.AddComponent<Image>();
                si.sprite = shadowSprite; si.raycastTarget = false; si.color = new Color(0, 0, 0, 0.55f);
                var pool = Ui.Rect(root, "Pedestal");
                pool.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                Place(pool, 0.5f, 0.17f, 0.9f, 0.32f / 1.2f);
                var pi = pool.gameObject.AddComponent<Image>();
                var pc = Color.Lerp(Theme.RarityColor((Rarity)Mathf.Clamp(rarity, 0, 4)), Color.white, 0.35f);
                pi.sprite = shadowSprite; pi.raycastTarget = false; pi.color = new Color(pc.r, pc.g, pc.b, 1f);
                st.Pedestal = pi;
            }
            st.Slot = Ui.Rect(root, "Slot");
            Place(st.Slot, 0.5f, 0.6f, 0.62f, 0.52f / 1.2f);
            return st;
        }

        /// <summary>A crate on its stage; <see cref="Open"/> plays the opening (a second call skips to its end).</summary>
        public sealed class CrateStage
        {
            public Stage Stage;
            public Image Crate;
            public bool Opened, Done;
            private RectTransform _fx;

            /// <summary>
            /// Open: the crate pops and swaps to its open art, the burst flashes behind it, <c>claim_effect</c> rises; a big
            /// moment adds stars and confetti. <paramref name="instant"/> (skip) lands on the end state at once; then
            /// <paramref name="done"/> runs. A call while opening skips the rest.
            /// </summary>
            public void Open(bool instant = false, Action done = null)
            {
                if (Done) return;
                if (Opened) { Finish(); return; }
                Opened = true;
                _done = done;
                var root = Stage.Root;
                _fx = Ui.Rect(root, "OpenFx");
                Ui.Stretch(_fx);
                _fx.SetSiblingIndex(Stage.Pedestal != null ? Stage.Pedestal.transform.GetSiblingIndex() + 1 : 0);
                // clean effects (owner, 2026-12-01): a flash of the tier's light behind the crate, sparkles; a big one adds confetti
                Image burst = null;
                var glowSprite = World.ScreenArt.Glow();
                if (glowSprite != null)
                {
                    var g = Ui.Rect(_fx, "Burst");
                    g.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                    Place(g, 0.5f, 0.6f, 1.5f, 1.5f / 1.2f);
                    burst = g.gameObject.AddComponent<Image>();
                    burst.sprite = glowSprite; burst.raycastTarget = false;
                    var tc = Theme.RarityColor((Rarity)Mathf.Clamp(Stage.Rarity, 0, 4));
                    burst.color = new Color(Mathf.Lerp(tc.r, 1, 0.35f), Mathf.Lerp(tc.g, 1, 0.35f), Mathf.Lerp(tc.b, 1, 0.35f), 0.95f);
                }
                Crate.transform.SetAsLastSibling();
                if (instant || !Application.isPlaying) { Finish(); return; }
                if (burst != null) { UiTween.PopIn(burst, 0.25f); UiPulse.On(burst, 0.06f, 1.6f, 0.75f); }
                float w = root.rect.width > 0 ? root.rect.width : root.sizeDelta.x;
                UiParticles.Sparkles(_fx, w * 0.35f, Color.white, IsBig(Stage.Rarity) ? 16 : 8);
                if (IsBig(Stage.Rarity)) UiParticles.Confetti(_fx, w * 1.4f, 70);
                var crate = Crate.rectTransform;
                var seq = UiSequence.On(root.gameObject);
                seq.Then(0.3f, k => crate.localScale = Vector3.one * (1 + 0.22f * Mathf.Sin(k * Mathf.PI) + 0.04f * Mathf.Sin(k * 40)),
                    () => { crate.localScale = Vector3.one; Swap(); });
                seq.Then(0.45f, k => { }, Finish);
            }

            private Action _done;

            private void Swap() => Kit3Art.Apply(Crate, Kit3Art.Get(CrateId(Stage.Rarity, true)) ?? Crate.sprite);

            private void Finish()
            {
                if (Done) return;
                Done = true;
                UiTweens.FinishAll(Stage.Root.gameObject);
                Crate.rectTransform.localScale = Vector3.one;
                Swap();
                var d = _done;
                _done = null;
                d?.Invoke();
            }
        }

        /// <summary>A closed crate of <paramref name="rarity"/> on its stage (<see cref="Pedestal"/>), bobbing gently; named <paramref name="name"/>.</summary>
        public static CrateStage Crate(Transform parent, int rarity, float w, string name = "CrateStage")
        {
            var st = Pedestal(parent, rarity, w, name);
            var crate = Piece(st.Root, CrateId(rarity, false), "Chest", 0.5f, 0.52f, 0.8f, 0.62f / 1.2f);
            if (crate != null && Application.isPlaying) UiBob.On(crate.rectTransform, w * 0.012f, 1.8f);
            return new CrateStage { Stage = st, Crate = crate };
        }

        /// <summary>
        /// A celebration behind a hero element (victory crown): <c>burst_gold</c> turning slowly, <c>stars</c> and <c>confetti</c>
        /// over it, in a <paramref name="w"/> × <paramref name="h"/> rect named "Celebrate".
        /// </summary>
        public static RectTransform Celebrate(Transform parent, float w, float h, string name = "Celebrate")
        {
            // clean effects (owner, 2026-12-01: the painted burst / stars / confetti had dirty edges): a soft gold glow that
            // breathes, real confetti shot up and falling, and sparkles drifting up
            var root = Ui.Rect(parent, name);
            root.sizeDelta = new Vector2(w, h);
            var glowSprite = World.ScreenArt.Glow();
            if (glowSprite != null)
            {
                var glow = Ui.Rect(root, "Burst");
                glow.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                Place(glow, 0.5f, 0.5f, 1.1f, 1.1f * w / h);
                var img = glow.gameObject.AddComponent<Image>();
                img.sprite = glowSprite; img.raycastTarget = false; img.preserveAspect = true;
                img.color = new Color(1f, 0.86f, 0.45f, 1f);
                if (Application.isPlaying) { UiPulse.On(img, 0.06f, 2f, 0.7f); UiTween.PopIn(img, 0.4f); }
            }
            if (Application.isPlaying)
            {
                UiParticles.Confetti(root, w);
                UiParticles.Sparkles(root, w * 0.32f, new Color(1f, 0.9f, 0.55f, 1f), 8);
            }
            return root;
        }

        /// <summary>A one-shot effect (e.g. <c>upgrade_effect</c> on a doubled tile): pops in over <paramref name="parent"/> and fades out.</summary>
        public static Image Flash(Transform parent, string id, float scale = 1.3f, string name = "Flash")
        {
            // a clean flash (owner, 2026-12-01: the painted claim / upgrade effects had dirty edges): a soft glow that pops and
            // fades, gold for a claim, green for an upgrade, white otherwise, with a few sparkles
            if (!Application.isPlaying || parent == null) return null;
            var glow = World.ScreenArt.Glow();
            if (glow == null) return null;
            var rt = Ui.Rect(parent, name);
            rt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            Place(rt, 0.5f, 0.5f, scale, scale);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = glow; img.raycastTarget = false; img.preserveAspect = true;
            bool claim = id != null && id.Contains("claim"), upgrade = id != null && (id.Contains("upgrade") || id.Contains("levelup"));
            img.color = claim ? new Color(1f, 0.85f, 0.4f, 0.9f) : upgrade ? new Color(0.55f, 1f, 0.55f, 0.9f) : new Color(1, 1, 1, 0.85f);
            UiTween.PopIn(img, 0.2f);
            UiTween.FadeOut(img, 0.9f);
            var pr = parent as RectTransform;
            float w = pr != null && pr.rect.width > 0 ? Mathf.Min(pr.rect.width, pr.rect.height > 0 ? pr.rect.height : pr.rect.width) : 200;
            UiParticles.Sparkles(rt, w * 0.35f, img.color, 30, 0.4f);
            return img;
        }

        /// <summary>
        /// A whole kit v3 piece as a child image: centre at (<paramref name="cx"/>, <paramref name="cy"/>) and size
        /// (<paramref name="sw"/>, <paramref name="sh"/>) as fractions of the parent rect, aspect kept; null while not imported.
        /// </summary>
        private static Image Piece(Transform parent, string id, string name, float cx, float cy, float sw, float sh)
        {
            var s = Kit3Art.Get(id);
            if (s == null) return null;
            var rt = Ui.Rect(parent, name);
            // an overlay: a parent with a layout group must not make room for it (owner, 2026-12-01: claiming the daily gift
            // briefly grew its card)
            rt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            Place(rt, cx, cy, sw, sh);
            var img = rt.gameObject.AddComponent<Image>();
            Kit3Art.Apply(img, s);
            img.raycastTarget = false;
            return img;
        }

        private static void Place(RectTransform rt, float cx, float cy, float sw, float sh)
        {
            rt.anchorMin = new Vector2(cx - sw / 2, cy - sh / 2);
            rt.anchorMax = new Vector2(cx + sw / 2, cy + sh / 2);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
        }
    }
}
