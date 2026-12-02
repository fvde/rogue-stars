using System.Collections.Generic;
using RogueStars.Client.App;
using RogueStars.Client.UiKit;
using RogueStars.Client.World;
using RogueStars.Rules.Core;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Screens
{
    /// <summary>
    /// The portal chamber of the Shop's pulls (owner's sketch 05, 2026-12-01; <see cref="RevealOptions.Chamber"/>): one
    /// animation for Aliens, Parts and Blueprints. Ready (the dark portal ring, the red button on its pedestal) → activation
    /// (the worm's hand smacks the button: it lights up, the screen shakes) → escalation (the portal opens grey and climbs
    /// green, blue, purple, red up to the best pulled rarity: every step longer, bigger, brighter and spinning faster, with a
    /// shockwave, the chamber lit in its colour, lightning from Legendary on) → release (a flash, the items pour out of the
    /// portal into the grid, the best last) → rewards (tap an item for its tooltip; Pull ×1 / ×10 again or OK).
    /// </summary>
    public sealed partial class PullRevealPlayer
    {
        public const string ArtPath = "Art/Pulls/";
        private static readonly string[] PortalArt = { "portal_common", "portal_rare", "portal_epic", "portal_legendary", "portal_mythic" };
        /// <summary>Each portal swirl's centre on its 480 px canvas (fraction, y down; measured on the art's opaque box).</summary>
        private static readonly Vector2[] PortalCentre =
        {
            new Vector2(0.501f, 0.527f), new Vector2(0.5f, 0.526f), new Vector2(0.499f, 0.518f), new Vector2(0.499f, 0.504f), new Vector2(0.492f, 0.484f),
        };

        /// <summary>Seconds each escalation step lasts (Common … Mythic): every step a little longer (owner: the longer, the better).</summary>
        public static float StepDuration(int tier) => 1.2f + 0.35f * tier; // owner, 2026-12-01: about twice as long, each step longer

        /// <summary>The whole escalation for a best rarity (Common 1.2 s … Mythic 9.5 s).</summary>
        public static float EscalationDuration(Rarity best)
        {
            float d = 0;
            for (int i = 0; i <= (int)best; i++) d += StepDuration(i);
            return d;
        }

        /// <summary>Real time since the reveal started (the portal spin and the pulses run on it).</summary>
        public float Clock { get; private set; }
        /// <summary>The escalation step on screen (-1 before the portal opens).</summary>
        public int PortalTier { get; private set; } = -1;

        private RectTransform _chamber, _portalStack, _bolts, _hand, _impact, _sparkleRoot;
        private Image _button, _halo, _light, _dimChamber, _shock;
        private readonly Image[] _portals = new Image[5];
        private Sprite _buttonUp, _buttonDown;
        private float _cw, _spin, _lastSpinClock, _boltClock;
        private Vector2 _handFrom, _handAt;

        private void BuildChamber(RectTransform root)
        {
            var size = root.rect.size;
            if (size.x <= 1 || size.y <= 1) size = new Vector2(1080, 2400);
            var art = ArtCatalog.Load(ArtPath + "chamber");
            float aspect = art != null ? art.rect.width / art.rect.height : 0.5625f;
            _cw = Mathf.Max(size.x, size.y * aspect);
            _chamber = Ui.Rect(root, "Chamber");
            _chamber.anchorMin = _chamber.anchorMax = new Vector2(0.5f, 0.5f);
            _chamber.sizeDelta = new Vector2(_cw, _cw / aspect);
            var bg = _chamber.gameObject.AddComponent<Image>();
            bg.sprite = art; bg.raycastTarget = false;
            if (art == null) bg.color = new Color(0.16f, 0.1f, 0.3f);

            // the room's light in the portal's colour
            _light = Ui.Panel(_chamber, new Color(1, 1, 1, 0), "ChamberLight");
            _light.raycastTarget = false;
            Ui.Stretch(_light.rectTransform);

            // the portal in the ring: the ring's empty disc is centred 0.502 across and 0.455 down the art, 0.57 of its width
            // across (measured on the art); a glow behind it and a shockwave ring
            var at = new Vector2(0.502f, 1 - 0.455f);
            float pw = _cw * 0.6f;
            _halo = Piece(_chamber, ScreenArt.Glow() ?? UiShapes.Circle, at, new Vector2(pw * 1.5f, pw * 1.5f), "PortalHalo");
            _halo.color = new Color(1, 1, 1, 0);
            _portalStack = Ui.Rect(_chamber, "PortalStack");
            _portalStack.anchorMin = _portalStack.anchorMax = at;
            _portalStack.sizeDelta = new Vector2(pw, pw);
            for (int i = 0; i < 5; i++)
            {
                _portals[i] = Ui.Panel(_portalStack, new Color(1, 1, 1, 0), "Portal:" + (Rarity)i);
                _portals[i].sprite = ArtCatalog.Load(ArtPath + PortalArt[i]);
                _portals[i].raycastTarget = false; _portals[i].preserveAspect = true;
                Ui.Stretch(_portals[i].rectTransform);
                // each swirl's own centre sits a little off its canvas centre: shift it so every colour spins on the ring's centre
                var c = PortalCentre[i];
                _portals[i].rectTransform.anchoredPosition = new Vector2((0.5f - c.x) * pw, (c.y - 0.5f) * pw);
            }
            _bolts = Ui.Rect(_portalStack, "Bolts");
            Ui.Stretch(_bolts);
            _shock = Piece(_chamber, UiShapes.Ring(2), at, new Vector2(pw, pw), "Shockwave");
            _shock.color = new Color(1, 1, 1, 0);
            _sparkleRoot = Ui.Rect(_chamber, "PortalSparkles");
            _sparkleRoot.anchorMin = _sparkleRoot.anchorMax = at;

            // the red button on its stone pedestal in the foreground, and the worm's hand that smacks it
            _buttonUp = ArtCatalog.Load(ArtPath + "button_up");
            _buttonDown = ArtCatalog.Load(ArtPath + "button_down");
            float bw = _cw * 0.46f;
            _button = Piece(_chamber, _buttonUp, new Vector2(0.5f, 0.19f), new Vector2(bw, bw * 480f / 620), "Button");
            _button.preserveAspect = true;
            var press = new Vector2(0, 0.19f * _cw / aspect + bw * 0.12f) - new Vector2(0, _cw / aspect / 2); // the button's top, from the centre
            // owner, 2026-12-01: the hand comes from the bottom: the arm rises out of the bottom edge right of the button, the hand
            // arcs over and slaps down on it
            _handAt = press + new Vector2(_cw * 0.13f, -_cw * 0.05f); // the sprite's middle: the hand at its tip lands on the button
            _handFrom = _handAt + new Vector2(_cw * 0.25f, -_cw * 0.7f);
            var handArt = ArtCatalog.Load("Art/Story/Parts/worm_arm_r");
            var hand = Piece(_chamber, handArt, new Vector2(0.5f, 0.5f), new Vector2(_cw * 0.5f, _cw * 0.5f * (handArt != null ? handArt.rect.height / handArt.rect.width : 0.7f)), "Hand");
            _hand = hand.rectTransform;
            _hand.localRotation = Quaternion.Euler(0, 0, 155); // the arm reaches up from below-right, the hand over the button
            _hand.anchoredPosition = _handFrom;
            _hand.gameObject.SetActive(false);
            var impactArt = ArtCatalog.Load("Art/Story/Parts/impact");
            var impact = Piece(_chamber, impactArt, new Vector2(0.5f, 0.5f), new Vector2(bw * 0.9f, bw * 0.9f), "Smack");
            impact.preserveAspect = true;
            _impact = impact.rectTransform;
            _impact.anchoredPosition = press + new Vector2(0, bw * 0.05f);
            _impact.gameObject.SetActive(false);

            // darkens the room once the items are out, so the cards read
            _dimChamber = Ui.Panel(_chamber, new Color(0.03f, 0.02f, 0.07f, 0), "ChamberDim");
            _dimChamber.raycastTarget = false;
            Ui.Stretch(_dimChamber.rectTransform);
        }

        private static Image Piece(RectTransform parent, Sprite sprite, Vector2 anchor, Vector2 size, string name)
        {
            var img = Ui.Panel(parent, Color.white, name);
            img.sprite = sprite; img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.sizeDelta = size;
            return img;
        }

        private void Shake(float amount) =>
            _chamber.anchoredPosition = amount <= 0 ? Vector2.zero
                : new Vector2(Mathf.PerlinNoise(Clock * 28, 1.3f) - 0.5f, Mathf.PerlinNoise(Clock * 28, 7.1f) - 0.5f) * 2 * amount;

        /// <summary>Spins the portal at <paramref name="degPerSec"/> (the angle carries over between the steps).</summary>
        private void Spin(float degPerSec)
        {
            _spin += (Clock - _lastSpinClock) * degPerSec;
            _lastSpinClock = Clock;
            _portalStack.localRotation = Quaternion.Euler(0, 0, -_spin);
        }

        private static float PortalScale(int tier) => tier < 0 ? 0.2f : 0.72f + 0.08f * tier;
        private static float SpinSpeed(int tier) => 50 + 70 * tier;

        private void PlayChamber()
        {
            var best = (int)PullReveal.Best(_items);
            bool single = _items.Count == 1;
            foreach (var c in _cards) c.gameObject.SetActive(false);
            _hint.gameObject.SetActive(true);
            _lastSpinClock = Clock;

            // 1 ready: the still room
            Phase = "ready";
            Then(0.45f, null);

            // 2 activation: the hand comes down on the button — SMACK — it lights up red, the room shakes
            Then(0.0001f, null, () => { Phase = "activate"; _hand.gameObject.SetActive(true); });
            Then(0.2f, k => _hand.anchoredPosition = Vector2.Lerp(_handFrom, _handAt, k * k), () =>
            {
                _button.sprite = _buttonDown;
                _impact.gameObject.SetActive(true);
            });
            Then(0.5f, k =>
            {
                float e = 1 - (1 - k) * (1 - k);
                // the hand stays pressed a beat, then lifts away
                float lift = Mathf.Clamp01((k - 0.4f) / 0.6f);
                _hand.anchoredPosition = Vector2.Lerp(_handAt, _handFrom, lift * lift);
                _impact.localScale = Vector3.one * (0.6f + 0.6f * e);
                var im = _impact.GetComponent<Image>(); im.color = new Color(1, 1, 1, 1 - k);
                _button.rectTransform.localScale = new Vector3(1 + 0.05f * (1 - k), 1 - 0.07f * (1 - k), 1);
                Shake(16 * (1 - k));
            }, () => { _hand.gameObject.SetActive(false); _impact.gameObject.SetActive(false); _button.rectTransform.localScale = Vector3.one; Shake(0); });

            // 3 escalation: grey, then each rarity up to the best, each step bigger, brighter, faster and longer
            for (int i = 0; i <= best; i++)
            {
                int tier = i;
                Then(0.0001f, null, () => EnterTier(tier));
                Then(StepDuration(tier), k => TierUpdate(tier, k));
            }
            // the overcharge: the portal swells, the room trembles, then a flash and the items come out
            Then(0.45f, k =>
            {
                Spin(SpinSpeed(best) * (1 + 2 * k));
                float s = PortalScale(best) * (1 + 0.3f * k * k);
                _portalStack.localScale = Vector3.one * s;
                var c = Theme.RarityColor((Rarity)best);
                _halo.color = new Color(c.r, c.g, c.b, Mathf.Min(1, 0.6f + 0.1f * best + 0.3f * k));
                _halo.rectTransform.localScale = Vector3.one * (s * (1.3f + 0.15f * best) * (1 + 0.4f * k));
                Shake((6 + 5 * best) * k);
            });
            Then(0.0001f, null, () =>
            {
                Phase = "release";
                Flash(Mathf.Min(0.95f, 0.45f + 0.12f * best));
                Shake(0);
                Shockwave(Theme.RarityColor((Rarity)best), 2.2f);
                LayoutRebuilder.ForceRebuildLayoutImmediate(_grid);
            });
            Then(0.35f, k =>
            {
                Spin(SpinSpeed(best));
                _dimChamber.color = new Color(0.03f, 0.02f, 0.07f, 0.6f * k);
                _portalStack.localScale = Vector3.one * Mathf.Lerp(PortalScale(best) * 1.3f, PortalScale(best), k);
                _halo.color = new Color(_halo.color.r, _halo.color.g, _halo.color.b, Mathf.Lerp(_halo.color.a, 0.45f, k));
            });

            // 4 release: the items pour out of the portal into the grid, lowest rarity first, the best last (a held one after a beat)
            var order = PullReveal.FlipOrder(_items);
            for (int n = 0; n < order.Count; n++)
            {
                int idx = order[n];
                bool last = n == order.Count - 1;
                if (last && PullReveal.Held(_items[idx].Tier) && order.Count > 1) Then(_items[idx].Tier >= Rarity.Mythic ? 0.6f : 0.35f, k => Spin(SpinSpeed(best) * 2), () => Phase = "hold");
                Then(single ? 0.15f : 0.09f, k => Spin(SpinSpeed(best)), () => Pour(idx));
            }
            Then(0.6f, k => Spin(SpinSpeed(best)), Finish);
        }

        private void EnterTier(int tier)
        {
            Phase = "escalate:" + (Rarity)tier;
            PortalTier = tier;
            var c = Theme.RarityColor((Rarity)tier);
            Shockwave(c, 1.4f + 0.2f * tier);
            if (_sparkleRoot != null)
            {
                Ui.Clear(_sparkleRoot);
                UiParticles.Sparkles(_sparkleRoot, _cw * (0.26f + 0.03f * tier), Color.Lerp(c, Color.white, 0.35f), 6 + 6 * tier);
            }
            if (tier < 3) Ui.Clear(_bolts);
        }

        private void TierUpdate(int tier, float k)
        {
            var c = Theme.RarityColor((Rarity)tier);
            Spin(SpinSpeed(tier) * (1 + 1.5f * (1 - Mathf.Clamp01(k / 0.3f)))); // a spin kick on every step
            // crossfade from the last colour, grow with an overshoot, then pulse — harder the higher it goes
            float fade = Mathf.Clamp01(k / 0.25f);
            for (int i = 0; i < 5; i++)
                _portals[i].color = new Color(1, 1, 1, i == tier ? fade : i == tier - 1 ? 1 - fade : 0);
            float grow = Mathf.Clamp01(k / 0.4f);
            float back = 1 + 2.2f * (grow - 1) * (grow - 1) * (grow - 1) + 1.2f * (grow - 1) * (grow - 1); // OutBack
            float s = Mathf.LerpUnclamped(PortalScale(tier - 1), PortalScale(tier), back);
            float pulse = 1 + (0.03f + 0.012f * tier) * Mathf.Sin(Clock * (7 + 2 * tier));
            _portalStack.localScale = Vector3.one * s * pulse;
            // the glow behind it and the room's light: brighter per step, breathing with the pulse
            float a = (0.3f + 0.13f * tier) * (0.85f + 0.15f * Mathf.Sin(Clock * (7 + 2 * tier)));
            _halo.color = new Color(c.r, c.g, c.b, Mathf.Clamp01(a));
            _halo.rectTransform.localScale = Vector3.one * s * (1.15f + 0.15f * tier) * pulse;
            _light.color = new Color(c.r, c.g, c.b, (0.05f + 0.05f * tier) * (0.8f + 0.2f * Mathf.Sin(Clock * 5)));
            // a jolt on every step, then a rumble that grows with the rarity
            Shake((8 + 6 * tier) * (1 - Mathf.Clamp01(k / 0.3f)) + (tier >= 3 ? 2 + 3 * (tier - 2) : tier * 0.8f));
            if (tier >= 3) Lightning(c, tier == 4 ? 6 : 3);
        }

        /// <summary>A ring that bursts out of the portal in <paramref name="c"/>.</summary>
        private void Shockwave(Color c, float reach)
        {
            if (_shock == null) return;
            var go = _shock.gameObject;
            UiTweens.Play(go, "shock", 0.55f, k =>
            {
                if (_shock == null) return;
                float e = 1 - (1 - k) * (1 - k);
                _shock.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.5f, reach, e);
                _shock.color = new Color(Mathf.Lerp(1, c.r, 0.35f), Mathf.Lerp(1, c.g, 0.35f), Mathf.Lerp(1, c.b, 0.35f), (1 - k) * (1 - k));
            });
            if (!Application.isPlaying) _shock.color = new Color(c.r, c.g, c.b, 0);
        }

        /// <summary>Crackling bolts around the portal (Legendary and Mythic): redrawn at random every few frames.</summary>
        private void Lightning(Color c, int n)
        {
            if (Clock - _boltClock < 0.07f) return;
            _boltClock = Clock;
            Ui.Clear(_bolts);
            var rng = new System.Random((int)(Clock * 1000));
            float r = _portalStack.sizeDelta.x * 0.42f;
            for (int b = 0; b < n; b++)
            {
                float ang = (float)rng.NextDouble() * Mathf.PI * 2;
                var p = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;
                float dir = ang * Mathf.Rad2Deg + (float)(rng.NextDouble() * 70 - 35);
                for (int seg = 0; seg < 3; seg++)
                {
                    float len = r * (0.18f + 0.12f * (float)rng.NextDouble());
                    var line = Ui.Panel(_bolts, Color.Lerp(c, Color.white, 0.7f), "Bolt");
                    line.raycastTarget = false;
                    var rt = line.rectTransform;
                    rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                    rt.pivot = new Vector2(0, 0.5f);
                    rt.sizeDelta = new Vector2(len, 5 - seg);
                    rt.anchoredPosition = p;
                    rt.localRotation = Quaternion.Euler(0, 0, dir);
                    p += new Vector2(Mathf.Cos(dir * Mathf.Deg2Rad), Mathf.Sin(dir * Mathf.Deg2Rad)) * len;
                    dir += (float)(rng.NextDouble() * 80 - 40);
                }
            }
        }

        /// <summary>One item flies out of the portal to its place in the grid, face up.</summary>
        private void Pour(int i)
        {
            if (i == BestIndex && _hero != null) { HeroOut(); return; }
            Flip(i, false);
            var card = _cards[i];
            card.gameObject.SetActive(true);
            card.localScale = Vector3.one;
            var front = card.Find("Front");
            var tier = _items[i].Tier;
            if (tier >= Rarity.Epic) Sparks(card, Theme.RarityColor(tier), tier >= Rarity.Mythic ? 14 : tier >= Rarity.Legendary ? 9 : 5);
            if (tier >= Rarity.Mythic) Flash(0.6f);
            var order = PullReveal.FlipOrder(_items);
            if (order.Count > 0 && order[order.Count - 1] == i) Banner();
            if (front == null || _portalStack == null) return;
            Vector3 from = card.InverseTransformPoint(_portalStack.position);
            front.localPosition = from;
            front.localScale = Vector3.one * 0.2f;
            if (!Application.isPlaying) { front.localPosition = Vector3.zero; front.localScale = Vector3.one; return; }
            UiTweens.Play(front.gameObject, "pour", 0.45f, k =>
            {
                if (front == null) return;
                float e = 1 - (1 - k) * (1 - k) * (1 - k);
                front.localPosition = Vector3.Lerp(from, Vector3.zero, e) + Vector3.up * 140 * Mathf.Sin(Mathf.PI * k);
                float g = Mathf.Clamp01(k);
                float back = 1 + 2.7f * (g - 1) * (g - 1) * (g - 1) + 1.7f * (g - 1) * (g - 1);
                front.localScale = Vector3.one * Mathf.LerpUnclamped(0.2f, 1, back);
                front.localRotation = Quaternion.Euler(0, 0, 25 * (1 - e) * (i % 2 == 0 ? 1 : -1));
            }, () => { if (front != null) { front.localPosition = Vector3.zero; front.localScale = Vector3.one; front.localRotation = Quaternion.identity; } });
        }

        /// <summary>The end state of the chamber: no hand, the button lit, the portal open at the best rarity, the room dimmed.</summary>
        private void ChamberFinish()
        {
            if (_chamber == null) return;
            int best = (int)PullReveal.Best(_items);
            PortalTier = best;
            _chamber.anchoredPosition = Vector2.zero;
            if (_hand != null) _hand.gameObject.SetActive(false);
            if (_impact != null) _impact.gameObject.SetActive(false);
            _button.sprite = _buttonDown;
            _button.rectTransform.localScale = Vector3.one;
            for (int i = 0; i < 5; i++) _portals[i].color = new Color(1, 1, 1, i == best ? 1 : 0);
            _portalStack.localScale = Vector3.one * PortalScale(best);
            var c = Theme.RarityColor((Rarity)best);
            _halo.color = new Color(c.r, c.g, c.b, 0.45f);
            _halo.rectTransform.localScale = Vector3.one * PortalScale(best) * (1.15f + 0.15f * best);
            _light.color = new Color(c.r, c.g, c.b, 0.05f + 0.05f * best);
            _dimChamber.color = new Color(0.03f, 0.02f, 0.07f, 0.6f);
            Ui.Clear(_bolts);
            if (_hero != null)
            {
                _hero.gameObject.SetActive(true);
                UiTweens.FinishAll(_hero.gameObject);
                _hero.localScale = Vector3.one;
                if (BestIndex >= 0 && BestIndex < _cards.Count) _cards[BestIndex].gameObject.SetActive(false);
            }
            foreach (var card in _cards)
            {
                var front = card.Find("Front");
                if (front == null) continue;
                UiTweens.FinishAll(front.gameObject);
                front.localPosition = Vector3.zero; front.localScale = Vector3.one; front.localRotation = Quaternion.identity;
            }
        }

        // ---- the best item, big in front of the portal --------------------------------------------------------------------

        private RectTransform _hero, _heroArt;
        private Image _heroGlow;

        /// <summary>The best pulled item (the only one of a single pull): its card stays out of the grid.</summary>
        public int BestIndex { get; private set; } = -1;

        /// <summary>
        /// The rarest pulled item (or the only one) stands big right in front of the portal (owner, 2026-12-01): just its art and
        /// its name, no box, in a glow of its rarity's colour; the other items go into the grid below. Named "Hero".
        /// </summary>
        private void BuildHero(RectTransform root)
        {
            var order = PullReveal.FlipOrder(_items);
            if (order.Count == 0 || _chamber == null) return;
            BestIndex = order[order.Count - 1];
            var it = _items[BestIndex];
            var c = Theme.RarityColor(it.Tier);
            _hero = Ui.Rect(_chamber, "Hero");
            _hero.anchorMin = _hero.anchorMax = _portalStack.anchorMin;
            _hero.sizeDelta = new Vector2(560, 640);
            _hero.anchoredPosition = new Vector2(0, 10);
            _heroGlow = Ui.Panel(_hero, new Color(c.r, c.g, c.b, 0.9f), "HeroGlow");
            _heroGlow.sprite = ScreenArt.Glow() ?? UiShapes.Circle; _heroGlow.raycastTarget = false;
            var grt = _heroGlow.rectTransform;
            grt.anchorMin = grt.anchorMax = new Vector2(0.5f, 0.5f);
            grt.sizeDelta = new Vector2(820, 820);
            grt.anchoredPosition = new Vector2(0, 40);
            UiPulse.On(_heroGlow, 0.08f, 1.6f, 0.6f);
            _heroArt = Ui.Rect(_hero, "HeroArt");
            _heroArt.anchorMin = _heroArt.anchorMax = new Vector2(0.5f, 0.5f);
            _heroArt.sizeDelta = new Vector2(470, 470);
            _heroArt.anchoredPosition = new Vector2(0, 50);
            if (it.Art != null) it.Art(_heroArt);
            var name = SummonKit.Chunky(_hero, it.Name ?? "", 56, Color.white, TextAnchor.MiddleCenter, "HeroName");
            name.enableAutoSizing = true; name.fontSizeMin = 30; name.fontSizeMax = 56;
            SummonKit.Place(name, new Vector2(0.5f, 0), new Vector2(0, 10), new Vector2(620, 80));
            _hero.gameObject.SetActive(false);
        }

        /// <summary>The best item bursts out of the portal: it pops up big in front of it, with a flash and sparks.</summary>
        private void HeroOut()
        {
            var tier = _items[BestIndex].Tier;
            _hero.gameObject.SetActive(true);
            Shockwave(Theme.RarityColor(tier), 2.6f);
            if (tier >= Rarity.Legendary) Flash(tier >= Rarity.Mythic ? 0.7f : 0.45f);
            var order = PullReveal.FlipOrder(_items);
            if (order.Count > 0 && order[order.Count - 1] == BestIndex) Banner();
            FlipLog.Add(BestIndex);
            if (!Application.isPlaying) { _hero.localScale = Vector3.one; return; }
            var go = _hero.gameObject;
            _hero.localScale = Vector3.one * 0.1f;
            UiTweens.Play(go, "hero", 0.55f, k =>
            {
                if (_hero == null) return;
                float g = Mathf.Clamp01(k);
                float back = 1 + 2.7f * (g - 1) * (g - 1) * (g - 1) + 1.7f * (g - 1) * (g - 1);
                _hero.localScale = Vector3.one * Mathf.LerpUnclamped(0.1f, 1, back);
            }, () => { if (_hero != null) _hero.localScale = Vector3.one; });
        }

        // ---- the end buttons: OK · 1 × (icon) · 10 × (icon) ---------------------------------------------------------------

        /// <summary>
        /// One row of buttons, each exactly as wide as its content (owner, 2026-12-01): OK, then "1 ×" and "10 ×" with the
        /// currency's icon. Named "Close" and the actions' names ("Again:1", "Again:10").
        /// </summary>
        private void ChamberButtons()
        {
            _end = Ui.Rect(_root, "Buttons");
            SummonKit.Place(_end, new Vector2(0.5f, 0), new Vector2(0, 120), new Vector2(1000, 112));
            var row = _end.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 24; row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlWidth = row.childControlHeight = true; row.childForceExpandWidth = row.childForceExpandHeight = false;
            var modal = _modal;
            if (!string.IsNullOrEmpty(_o.Info))
            {
                // the line over the buttons (a summon's Luck and the exchange currency it brought)
                var info = SummonKit.Chunky(_root, _o.Info, 30, Color.white, TextAnchor.MiddleCenter, _o.InfoName);
                info.richText = true;
                SummonKit.Place(info, new Vector2(0.5f, 0), new Vector2(0, 250), new Vector2(1000, 56));
            }
            FitButton(_end, _o.CloseCaption, null, SummonKit.Plum, true, "Close", () => modal.Close());
            foreach (var a in _o.Again)
            {
                var act = a;
                if (act.Plain) { FitButton(_end, act.Caption, act.Icon, act.Face, act.Can, act.Name, () => { modal.Close(); act.OnClick?.Invoke(); }); continue; }
                FitButton(_end, (act.Short ?? act.Caption) + (act.Short != null ? " ×" : ""), act.Short != null ? act.Icon : null, act.Face, act.Can, act.Name,
                    () => { modal.Close(); act.OnClick?.Invoke(); });
            }
        }

        private const float ButtonH = 112, ButtonFont = 46, ButtonIcon = 60, ButtonPad = 44, MinButtonPad = 14;

        /// <summary>The chamber's end button, as wide as its caption and icon (the Shop's pull buttons use the same).</summary>
        /// <param name="maxWidth">The room it has (0 = any): a caption that would make it wider shrinks its text to fit (owner 2026-12-02).</param>
        public static Button FitButton(Transform parent, string caption, string icon, Color face, bool can, string name, System.Action onClick, float maxWidth = 0)
        {
            var b = Ui.Button(parent, "", onClick, face, -1, ButtonH, can, 30);
            b.name = name;
            var faceRt = b.targetGraphic.rectTransform;
            var content = Ui.Row(faceRt, ButtonH, 12, null, 0, "Content");
            Ui.Stretch(content);
            var hl = content.GetComponent<HorizontalLayoutGroup>();
            hl.childAlignment = TextAnchor.MiddleCenter; hl.childForceExpandWidth = false; hl.childControlWidth = true;
            var ink = can ? Theme.TextOn(face) : new Color(Theme.Text.r, Theme.Text.g, Theme.Text.b, UiButtonLook.DisabledTextAlpha);
            var t = Ui.Display(content, caption, (int)ButtonFont, ink, TextAnchor.MiddleCenter, "Caption");
            t.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
            float w = t.GetPreferredValues(caption).x;
            float iconW = icon != null ? 12 + ButtonIcon : 0, pad = ButtonPad;
            if (maxWidth > 0 && w + iconW + 2 * pad > maxWidth)
            {
                // too wide for its room: first the side padding gives way, then the text shrinks (never under 24)
                pad = Mathf.Max(MinButtonPad, (maxWidth - w - iconW) / 2);
                if (w + iconW + 2 * pad > maxWidth)
                {
                    t.fontSize = Mathf.Max(24, ButtonFont * (maxWidth - iconW - 2 * pad) / Mathf.Max(1, w));
                    w = t.GetPreferredValues(caption).x;
                }
            }
            Ui.Size(t, w, ButtonH, 0, 0);
            if (icon != null)
            {
                // a currency id: its kit icon (the owner's icons, like the bar); else a summon icon id ("ad")
                var img = SummonKit.Img(content, KitV2.CurrencyIconIds.ContainsKey(icon) ? KitV2.CurrencyIcon(icon) : SummonArt.Icon(icon), "Icon");
                Ui.Size(img, ButtonIcon, ButtonIcon, 0);
                w += 12 + ButtonIcon;
            }
            Ui.Size((RectTransform)b.transform, w + 2 * pad, ButtonH, 0, 0);
            return b;
        }

        // ---- rewards: a tap on an item shows its tooltip ---------------------------------------------------------------

        private RectTransform _tip;

        /// <summary>Every card answers a tap with its tooltip (name, rarity and kind, what it is) once the reveal is over.</summary>
        private void Tooltips()
        {
            if (_hero != null && _hero.GetComponent<Button>() == null)
            {
                var hit = _hero.gameObject.AddComponent<Image>();
                hit.color = new Color(1, 1, 1, 0);
                var hb = _hero.gameObject.AddComponent<Button>();
                hb.transition = Selectable.Transition.None;
                hb.targetGraphic = hit;
                hb.onClick.AddListener(() => ShowTip(BestIndex));
            }
            for (int i = 0; i < _cards.Count; i++)
            {
                int idx = i;
                var card = _cards[i];
                if (card.GetComponent<Button>() != null) continue;
                var hit = card.gameObject.AddComponent<Image>();
                hit.color = new Color(1, 1, 1, 0);
                var b = card.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.targetGraphic = hit;
                b.onClick.AddListener(() => ShowTip(idx));
            }
        }

        /// <summary>The item's tooltip over its card ("Tip:" + index); a tap anywhere closes it.</summary>
        public void ShowTip(int i)
        {
            HideTip();
            if (i < 0 || i >= _items.Count) return;
            var it = _items[i];
            var layer = Ui.Panel(_root, new Color(0, 0, 0, 0.001f), "Tip:" + i);
            Ui.Stretch(layer.rectTransform);
            var close = layer.gameObject.AddComponent<Button>();
            close.transition = Selectable.Transition.None;
            UiPress.Exclude(close);
            close.onClick.AddListener(HideTip);
            _tip = layer.rectTransform;
            // what it does, panel by panel (owner playtest 2026-12-02: no rarity line, no "+50 shards")
            var app = AppBootstrap.Current;
            var sections = ItemInfo.Of(it.Kind, it.Id, app?.Session?.Content, app?.Session?.State);
            if (sections.Count == 0 && !string.IsNullOrEmpty(it.Info)) sections.Add(new InfoSection("What it does", it.Info));
            if (sections.Count == 0 && it.Kind == "chance") sections.Add(new InfoSection(it.Note ?? "Chance", "Gives " + (it.Amount ?? "").TrimStart('×') + " " + it.Name + ": spend them in the Shop's Portal."));
            var box = KitV2.InfoTooltip(layer.rectTransform, it.Name, Theme.RarityColor(it.Tier), sections, string.IsNullOrEmpty(it.Note) || it.Kind == "chance" ? null : it.Note, 680);
            LayoutRebuilder.ForceRebuildLayoutImmediate(box); // the box fits its text before it is placed
            var card = i == BestIndex && _hero != null ? _heroArt : _cards[i];
            Vector2 at = layer.rectTransform.InverseTransformPoint(card.position);
            float half = layer.rectTransform.rect.width / 2 - 350;
            // above the card, but never past the top of the screen (owner playtest 2026-12-02: a tall one ran off it)
            float topLimit = layer.rectTransform.rect.height / 2 - 40 - box.rect.height;
            box.anchoredPosition = new Vector2(Mathf.Clamp(at.x, -half, half), Mathf.Min(at.y + card.rect.height / 2 + 24, topLimit));
        }

        public void HideTip()
        {
            if (_tip != null) Ui.DestroyGo(_tip.gameObject);
            _tip = null;
        }
    }
}
