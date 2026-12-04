using System.Collections.Generic;
using RogueStars.Client.App;
using RogueStars.Client.UiKit;
using RogueStars.Client.World;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using RogueStars.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Screens
{
    /// <summary>
    /// Run result (mockup 1, kit v3 showpieces): the dimmed arena, the crest (a gold crown with the shared reveal's burst, stars and
    /// confetti, or a cracked grey one), the title on <c>banner_victory</c> / <c>banner_defeat</c>, the score in <c>modal_reward</c> /
    /// <c>modal_standard</c> (level, "N Rolls", "You survived · longest journey: M Rolls", the level's three stars as <c>medal_gold</c>, missing
    /// ones dim), the trophy shelf (every reward on its <c>pedestal</c> + <c>aura</c> via <see cref="KitReveal"/>, identical rewards
    /// summed into one, <see cref="Aggregate"/>), the run's chips, double rewards (rewarded ad, the purple modular button), Continue
    /// (back to the portals) and the next level / try again (modular buttons).
    /// Rewards with a Legendary or Mythic item open the shared pull reveal over the screen once (Q4); others only the strip.
    /// </summary>
    public sealed class RunResultScreen : UiScreen
    {
        public override string Title => "Run result";
        public override float HeaderHeight => 0;
        public override bool CoversResourceBar => true;
        public override bool ShowBack => false;

        private static readonly Color Gold = new Color32(0xF6, 0xCC, 0x40, 255);
        private bool _revealed;
        /// <summary>The pull reveal this screen opened (null: the rewards had no Legendary / Mythic item).</summary>
        public UiModal Reveal { get; private set; }

        /// <summary>Reward tile size and gap on the strip (reference px); the row scrolls sideways when the tiles do not fit (#39).</summary>
        public const float RewardTileSize = 190, RewardTileGap = 20;
        /// <summary>The tiles' centre line, from the reward row's top (reference px).</summary>
        public const float RewardTileY = 124;

        private bool _doubleShown, _surgeShown;

        /// <summary>
        /// The reward strip's order (run UI glitches #39): the highest rarity first, ties in the summed order (pure; tested).
        /// </summary>
        public static List<Reward> ByRarity(List<Reward> rewards)
        {
            var list = new List<Reward>(rewards ?? new List<Reward>());
            var order = new Dictionary<Reward, int>();
            for (int i = 0; i < list.Count; i++) order[list[i]] = i;
            list.Sort((a, b) => a.Rarity != b.Rarity ? b.Rarity.CompareTo(a.Rarity) : order[a].CompareTo(order[b]));
            return list;
        }

        /// <summary>
        /// The reward strip's tiles: identical rewards (same kind, id and rarity) summed into one, in first-seen order
        /// (owner playtest 0.1.200: "30 Diamonds", not 10, 10, 10). Pure; tested.
        /// </summary>
        public static List<Reward> Aggregate(IEnumerable<Reward> rewards)
        {
            var list = new List<Reward>();
            var at = new Dictionary<string, int>();
            if (rewards == null) return list;
            foreach (var r in rewards)
            {
                if (r == null) continue;
                string key = r.Kind + "|" + r.Id + "|" + r.Rarity;
                if (at.TryGetValue(key, out int i)) list[i].Amount += r.Amount;
                else { at[key] = list.Count; list.Add(new Reward(r.Kind, r.Id, r.Amount, r.Rarity)); }
            }
            return list;
        }

        protected override void Build(RectTransform body)
        {
            var s0 = State.Run.LastSummary;
            if (s0 == null) { Note(body, "No run finished yet."); return; }
            var bl = body.GetComponent<VerticalLayoutGroup>();
            if (bl != null) { bl.padding = new RectOffset(0, 0, 0, 0); bl.spacing = 0; }
            float frameH = BodyFrame != null && BodyFrame.rect.height > 100 ? BodyFrame.rect.height : 1920;
            var holder = Ui.Rect(body, "ResultHolder");
            Ui.Size(holder, -1, frameH);
            Canvas.ForceUpdateCanvases();
            var sum = s0;
            bool won = sum.Won;
            var level = Content.RunLevel(sum.LevelId);
            var portal = level != null ? Content.Portal(level.PortalId) : null;

            // the dimmed arena behind everything
            var bgBox = SliceKit.Backdrop(holder, ArtCatalog.BattleBackground(null), frameH, "Backdrop");
            Ui.Stretch(bgBox.transform.parent as RectTransform);
            var dim = Ui.Panel(holder, won ? new Color(0.03f, 0.03f, 0.06f, 0.86f) : new Color(0.06f, 0.02f, 0.04f, 0.9f), "Dim");
            dim.raycastTarget = false;
            Ui.Stretch(dim.rectTransform);
            var frame = RunScenes.Frame(holder, out float s);

            // crest: on a victory the shared reveal's celebration (burst_gold, stars, confetti) behind the crown; a dim glow on a defeat
            if (won)
            {
                var party = KitReveal.Celebrate(frame, 900 * s, 540 * s, "Halo");
                RunScenes.At(party, s, 540, 330, 900, 540);
            }
            else
            {
                var halo = Ui.Panel(frame, new Color(0.6f, 0.6f, 0.75f, 0.25f), "Halo");
                halo.sprite = ScreenArt.Glow(); halo.raycastTarget = false;
                RunScenes.At(halo.rectTransform, s, 540, 330, 900, 700);
            }
            var crest = Ui.Panel(frame, Color.white, "Crest");
            crest.sprite = ScreenArt.Result(won ? "crown" : "crest_broken"); crest.preserveAspect = true; crest.raycastTarget = false;
            RunScenes.At(crest.rectTransform, s, 540, 320, 520, 380);
            if (won) UiBob.On(crest.rectTransform, 8 * s, 2f);

            // the title on kit v3's banner_victory / banner_defeat (the text sits in the banner's face)
            var rib = Ui.Panel(frame, Color.white, "Ribbon");
            rib.raycastTarget = false;
            bool kitBanner = Kit3Art.Apply(rib, Kit3Art.Get(Kit3Art.Banners + (won ? "banner_victory" : "banner_defeat")));
            if (!kitBanner) { rib.sprite = SliceCards.Ribbon(won ? (Color)new Color32(0xE4, 0x50, 0x64, 255) : new Color32(0x6A, 0x6E, 0x8A, 255)); rib.preserveAspect = true; }
            RunScenes.At(rib.rectTransform, s, 540, 660, 940, won ? 314 : 288);
            var banner = SliceKit.Chunky(rib.transform, won ? "VICTORY!" : "DEFEATED", (int)(104 * s), won ? Gold : (Color)new Color32(0xF2, 0xE6, 0xE8, 255), TextAnchor.MiddleCenter, "Banner");
            Ui.Stretch(banner.rectTransform, 170 * s, (won ? 104 : 84) * s, 170 * s, 36 * s);
            banner.enableAutoSizing = true; banner.fontSizeMax = banner.fontSize; banner.fontSizeMin = (int)(60 * s);
            UiTween.PopIn(rib, 0.35f);

            // the score in kit v3's reward frame (victory) / standard modal (defeat): level, rolls, longest journey, the stars as medals
            var score = Ui.Panel(frame, new Color32(0x20, 0x1C, 0x3C, 235), "ScoreFrame");
            score.raycastTarget = false;
            Kit3Art.Apply(score, Kit3Art.Get(Kit3Art.Panels + (won ? "modal_reward" : "modal_standard")));
            RunScenes.At(score.rectTransform, s, 540, 1072, 800, 480);
            string tag = level != null && level.Number > 0 ? "Level " + PortalsScreen.LevelNum(level.Number) : level?.Name ?? sum.LevelId;
            if (sum.Mode != RunMode.Normal) tag += " · " + sum.Mode;
            var tt = SliceKit.Chunky(frame, tag, (int)(44 * s), Gold, TextAnchor.MiddleCenter, "LevelTag");
            RunScenes.At(tt.rectTransform, s, 540, 960, 560, 56);
            tt.enableAutoSizing = true; tt.fontSizeMax = tt.fontSize; tt.fontSizeMin = (int)(24 * s);
            var rolls = SliceKit.Chunky(frame, sum.Rolls + " Rolls", (int)(108 * s), Color.white, TextAnchor.MiddleCenter, "Rolls");
            RunScenes.At(rolls.rectTransform, s, 540, 1036, 600, 120);
            int longest = System.Math.Max(sum.LongestRolls, sum.Rolls);
            var journey = SliceKit.Chunky(frame, "Longest journey: " + longest + " Rolls", (int)(40 * s), Gold, TextAnchor.MiddleCenter, "Longest");
            RunScenes.At(journey.rectTransform, s, 540, 1112, 660, 54);
            journey.enableAutoSizing = true; journey.fontSizeMax = journey.fontSize; journey.fontSizeMin = (int)(26 * s);
            if (level != null && sum.Mode != RunMode.Burrow)
            {
                var prog = RunSystem.Progress(State, Content, sum.LevelId);
                var medal = Kit3Art.Get(Kit3Art.Banners + "medal_gold");
                for (int i = 0; i < 3; i++)
                {
                    bool got = i < prog.Feats.Count && prog.Feats[i];
                    bool isNew = sum.NewFeats.Contains(i);
                    float size = i == 1 ? 92 : 78;
                    Graphic star;
                    if (medal != null)
                    {
                        var m = Ui.Panel(frame, Color.white, "StarGlyph");
                        Kit3Art.Apply(m, medal);
                        m.raycastTarget = false;
                        if (!got) m.color = new Color(0.32f, 0.3f, 0.42f, 0.85f); // missing = dim
                        star = m;
                    }
                    else star = SliceKit.Chunky(frame, "★", (int)(size * 0.8f * s), got ? Gold : new Color(0.35f, 0.3f, 0.4f, 1), TextAnchor.MiddleCenter, "StarGlyph");
                    RunScenes.At(star.rectTransform, s, 450 + i * 90, i == 1 ? 1184 : 1190, size, size);
                    if (isNew) UiTween.PopIn(star, 0.5f);
                }
            }

            // the trophy shelf: a soft band behind the reward pedestals
            var strip = Ui.Panel(holder, new Color(0.02f, 0.02f, 0.06f, 0.35f), "RewardStrip");
            strip.raycastTarget = false;
            var srt = strip.rectTransform;
            srt.anchorMin = new Vector2(0, 1); srt.anchorMax = new Vector2(1, 1); srt.pivot = new Vector2(0.5f, 1);
            srt.sizeDelta = new Vector2(0, 350 * s); srt.anchoredPosition = new Vector2(0, -1330 * s);
            frame.SetAsLastSibling();
            // what was granted and what was kept for later (its feature not unlocked yet: shown locked), the highest rarity first
            var granted = Aggregate(sum.Granted);
            var stashed = Aggregate(sum.Stashed);
            var all = new List<Reward>(granted);
            all.AddRange(stashed);
            var shown = ByRarity(all);
            if (shown.Count == 0)
            {
                var none = SliceKit.Chunky(frame, won ? "No rewards this time." : "Pending loot lost.", (int)(46 * s), new Color(1, 1, 1, 0.75f), TextAnchor.MiddleCenter, "NoRewards");
                RunScenes.At(none.rectTransform, s, 540, 1507, 900, 80);
            }
            // #39: every reward on one row that scrolls sideways (the highest rarity first); a row that fits is centred
            // #40: the Biomass surge and the doubling play on the tiles (count up, pop, a ×N badge) instead of a text line
            bool surge = sum.BiomassBonus && RewardGate.CurrencyHasUse(State, Content, Currencies.Biomass, Now);
            bool animateSurge = surge && !_surgeShown, animateDouble = sum.Doubled && !_doubleShown;
            _surgeShown |= surge; _doubleShown |= sum.Doubled;
            double surgeMult = Content.RunTuning.DailyBiomassBonusMult;
            var row = RewardRow(frame, s, shown.Count);
            float step = RewardTileSize + RewardTileGap;
            for (int i = 0; i < shown.Count; i++)
            {
                var r = shown[i];
                bool doubled = sum.Doubled && sum.Doublable.Exists(d => d.Kind == r.Kind && d.Id == r.Id);
                bool surged = surge && r.Kind == RewardKinds.Currency && r.Id == Currencies.Biomass;
                double mult = (doubled ? 2 : 1) * (surged ? surgeMult : 1);
                bool play = (animateDouble && doubled) || (animateSurge && surged);
                double from = play && mult > 1 ? r.Amount / (animateDouble && !animateSurge && surged ? 2 : mult) : r.Amount;
                bool later = stashed.Exists(x => ReferenceEquals(x, r));
                if (later) { RewardTile(row, s, 40 + RewardTileSize / 2 + i * step, RewardTileY, RewardTileSize, r); LockedLater(row, i); continue; }
                RewardTile(row, s, 40 + RewardTileSize / 2 + i * step, RewardTileY, RewardTileSize, r, mult, from, play ? 0.35f + 0.12f * i : -1);
            }
            if (!_revealed)
            {
                _revealed = true; // once per screen (rebuilds do not replay it)
                Reveal = PullReveal.ShowIfEarned(App.ModalLayer, ByRarity(granted), Content,
                    new RevealOptions { Title = won ? "Run rewards" : "Kept rewards", Name = "RunReveal", Skip = SummonEventScreen.SkipAnimation });
            }

            // no run stats (owner 2026-12-02: no level, skills, purchases …); the biome's reward chip stays (it is a reward)
            var chips = new List<KeyValuePair<string, string>>();
            bool biome = BiomeView.ResultReward(sum) != null; // [Ore icon] 340 with a "2×" tag (BiomeView.ResultPill)
            if (biome) chips.Add(new KeyValuePair<string, string>(null, "BiomeRewardChip"));
            float cw = chips.Count == 0 ? 0 : 1000f / chips.Count;
            for (int i = 0; i < chips.Count; i++)
            {
                var pill = SliceKit.Pill(frame, s, 40 + cw * (i + 0.5f), 1712, cw - 16, 64, SliceKit.PillDark, chips[i].Value);
                if (chips[i].Key == null) { BiomeView.ResultPill(pill.rectTransform, s, Content, sum); continue; }
                var t = SliceKit.Chunky(pill.transform, chips[i].Key, (int)(30 * s), Color.white, TextAnchor.MiddleCenter, "Text");
                Ui.Stretch(t.rectTransform, 8 * s, 0, 8 * s, 2 * s);
                t.textWrappingMode = TextWrappingModes.Normal; t.enableAutoSizing = true; t.fontSizeMax = t.fontSize; t.fontSizeMin = (int)(18 * s);
            }
            DoubleRewards(frame, s, sum);

            // Continue (back to the portals) and the next level / try again
            var cont = ResultButton(frame, s, "Continue", () => App.Router.Pop(), RSColor.Blue, new Color32(0x3E, 0x3A, 0x78, 255), 540, 1990, 460, 150, 72, "Button:Portals", "ContinueText");
            // no "Next: Level n" (owner 2026-12-02): Continue, or the same level again
            var target = level;
            if (target != null)
            {
                var mode = sum.Mode;
                string caption = won ? "Play again" : "Try again";
                ResultButton(frame, s, caption, () => SignaturePick.StartRun(App, new RunStart { PortalId = target.PortalId, LevelId = target.Id, Mode = mode }, r => { if (r.Ok) App.Router.Replace(new RunScreen()); }),
                    RSColor.Gold, new Color32(0xF2, 0x8A, 0x3A, 255), 540, 2150, 520, 100, 44, "Again", "AgainText");
            }
        }

        /// <summary>A modular button placed on the result frame (the legacy look when the modular assets are not built).</summary>
        private static Button ResultButton(RectTransform frame, float s, string text, System.Action onClick, RSColor color, Color legacy, float x, float y, float w, float h, int font, string name, string textName)
        {
            Button b;
            if (RSControls.Available) b = RSControls.Button(frame, text, onClick, color, w * s, h * s, true, null, font * s, name).Button;
            else
            {
                b = Ui.Button(frame, "", () => onClick(), legacy, w * s, h * s, true, 20);
                UiShapes.Outline((RectTransform)b.transform, SliceKit.Ink, Theme.RadiusButton, 6);
                var t = SliceKit.Chunky(b.transform, text, (int)(font * s), Color.white, TextAnchor.MiddleCenter, textName);
                Ui.Stretch(t.rectTransform, 0, 0, 0, 6 * s);
            }
            b.name = name;
            RunScenes.At((RectTransform)b.transform, s, x, y, w, h);
            return b;
        }

        /// <summary>
        /// The reward row (#39): a viewport over the strip (named "RewardScroll", RectMask2D + horizontal ScrollRect) and its
        /// content ("RewardRow", 340 reference px high, tiles placed from its top-left); centred when the tiles fit the width.
        /// </summary>
        private static RectTransform RewardRow(RectTransform frame, float s, int n)
        {
            var view = Ui.Rect(frame, "RewardScroll");
            RunScenes.At(view, s, 540, 1335 + 170, 1080, 340);
            view.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0);
            view.gameObject.AddComponent<RectMask2D>();
            var content = Ui.Rect(view, "RewardRow");
            float w = 80 + n * RewardTileSize + Mathf.Max(0, n - 1) * RewardTileGap;
            content.anchorMin = content.anchorMax = new Vector2(0, 1); content.pivot = new Vector2(0, 1);
            content.sizeDelta = new Vector2(w * s, 340 * s);
            content.anchoredPosition = new Vector2(Mathf.Max(0, (1080 - w) / 2) * s, 0);
            var scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = view; scroll.content = content; scroll.horizontal = w > 1080; scroll.vertical = false;
            if (w > 1080)
            {
                // more tiles to the right: a fade at the right edge says the row scrolls (owner 2026-12-03: 4 of 8 rewards seen)
                var hint = Ui.Rect(view, "RewardScrollHint");
                hint.anchorMin = new Vector2(1, 0); hint.anchorMax = new Vector2(1, 1); hint.pivot = new Vector2(1, 0.5f);
                hint.sizeDelta = new Vector2(110 * s, 0); hint.anchoredPosition = Vector2.zero;
                // the gradient art runs bottom → top: turned a quarter clockwise it runs left → right
                var fade = Ui.Panel(hint, Color.white, "Fade");
                fade.sprite = HudArt.Gradient(new Color32(0x14, 0x10, 0x22, 0), new Color32(0x14, 0x10, 0x22, 230));
                fade.raycastTarget = false;
                var frt = fade.rectTransform;
                frt.anchorMin = frt.anchorMax = new Vector2(0.5f, 0.5f); frt.pivot = new Vector2(0.5f, 0.5f);
                frt.sizeDelta = new Vector2(340 * s, 110 * s); frt.localRotation = Quaternion.Euler(0, 0, -90);
                // the arrow on the tiles' middle line (they stand RewardTileY from the row's top), not the row's
                var arrow = SliceKit.Chunky(hint, "›", (int)(90 * s), Color.white, TextAnchor.MiddleRight, "Arrow");
                var art = arrow.rectTransform;
                art.anchorMin = new Vector2(0, 1); art.anchorMax = new Vector2(1, 1); art.pivot = new Vector2(0.5f, 0.5f);
                art.sizeDelta = new Vector2(-14 * s, RewardTileSize * s); art.anchoredPosition = new Vector2(-7 * s, -RewardTileY * s);
                scroll.onValueChanged.AddListener(v => { if (hint != null) hint.gameObject.SetActive(v.x < 0.98f); });
            }
            scroll.movementType = ScrollRect.MovementType.Elastic; scroll.scrollSensitivity = 30;
            return content;
        }

        /// <summary>
        /// A reward on the trophy shelf (mockup 1, the shared <see cref="KitReveal.Pedestal"/>): the reward's mark on a
        /// <c>pedestal_&lt;tier&gt;</c> with its <c>aura</c> (tier: <see cref="KitReveal.RarityOf"/>), the amount ("x1250") on the
        /// pedestal's front, its name under it (two lines, ≥ 20 px at 1080: #42). <paramref name="mult"/> &gt; 1: a "×N" badge on
        /// <c>02 burst_red</c> (doubled, Biomass surge); with <paramref name="delay"/> ≥ 0 the amount counts up from
        /// <paramref name="from"/>, the tile pops when it lands and <c>upgrade_effect</c> flashes (#40).
        /// </summary>
        /// <summary>A reward kept for later (its feature not unlocked yet): the tile dimmed, a lock on it, "Unlocks later" under it.</summary>
        private void LockedLater(RectTransform row, int index)
        {
            var tile = (RectTransform)row.GetChild(row.childCount - 1);
            tile.name += ":Later";
            foreach (var g in tile.GetComponentsInChildren<Graphic>(true)) if (!(g is TMP_Text)) g.color = Color.Lerp(g.color, new Color(0.35f, 0.33f, 0.45f, g.color.a), 0.55f);
            var lockIcon = Ui.Panel(tile, Color.white, "LaterLock");
            lockIcon.sprite = KitV2.LockSprite(); lockIcon.preserveAspect = true; lockIcon.raycastTarget = false;
            var lrt = lockIcon.rectTransform;
            lrt.anchorMin = lrt.anchorMax = new Vector2(0.5f, 0.5f); lrt.sizeDelta = new Vector2(tile.rect.width * 0.42f, tile.rect.width * 0.42f);
            var cap = SliceKit.Chunky(tile, "Unlocks later", (int)(tile.rect.width * 0.13f), new Color32(0xFF, 0xE0, 0x8A, 255), TextAnchor.MiddleCenter, "LaterText");
            var crt = cap.rectTransform;
            crt.anchorMin = new Vector2(0, 0); crt.anchorMax = new Vector2(1, 0); crt.pivot = new Vector2(0.5f, 1);
            crt.sizeDelta = new Vector2(20, tile.rect.width * 0.18f); crt.anchoredPosition = new Vector2(0, -4);
        }

        private void RewardTile(RectTransform frame, float s, float x, float y, float size, Reward r, double mult = 1, double from = 0, float delay = -1)
        {
            // the one reward tile (owner playtest 2026-12-02: the same primitive wherever something is gained; a tap: its tooltip)
            var edge = RewardTiles.Tile(frame, r, Content, size * s);
            RunScenes.At(edge, s, x, y, size, size);
            var le = edge.GetComponent<LayoutElement>(); if (le != null) le.ignoreLayout = true;
            var at = edge.Find("Amount");
            var a = at != null ? at.GetComponent<TMP_Text>() : Kit.Title(edge, "", Mathf.RoundToInt(size * s * 0.24f), Color.white, TextAnchor.LowerRight, "Amount");
            if (mult <= 1.0001) return;
            // the multiplier badge on the tile's corner (the shop's red sticker burst)
            var badge = Ui.Panel(edge, new Color32(0xE0, 0x4A, 0x5A, 255), "MultBadge");
            badge.raycastTarget = false;
            Kit3Art.Apply(badge, Kit3Art.Get(Kit3Art.Shop + "burst_red"));
            var brt = badge.rectTransform;
            brt.anchorMin = brt.anchorMax = new Vector2(1, 1); brt.pivot = new Vector2(0.5f, 0.5f);
            brt.sizeDelta = new Vector2(72 * s, 72 * s); brt.anchoredPosition = new Vector2(-26 * s, -36 * s);
            var bt = SliceKit.Chunky(brt, "×" + Fmt.OneDecimal(mult), (int)(28 * s), Color.white, TextAnchor.MiddleCenter, "MultText");
            Ui.Stretch(bt.rectTransform, 0, 0, 0, 2 * s);
            if (delay < 0 || !Application.isPlaying) return;
            // count up from the amount before the multiplier, then the tile and the badge pop
            badge.gameObject.SetActive(false);
            double to = r.Amount;
            a.text = Fmt.Num(from);
            var tileRt = edge;
            var seq = UiSequence.On(edge.gameObject);
            seq.Wait(delay);
            seq.Call(() => { badge.gameObject.SetActive(true); UiTween.PopIn(badge, 0.25f); });
            seq.Then(0.8f, k =>
            {
                float e = 1 - (1 - k) * (1 - k);
                a.text = Fmt.Num(from + (to - from) * e);
                a.rectTransform.localScale = Vector3.one * (1 + 0.12f * Mathf.Sin(k * Mathf.PI * 6) * (1 - k));
            }, () =>
            {
                a.text = Fmt.Num(to);
                a.rectTransform.localScale = Vector3.one;
                KitReveal.Flash(edge, Kit3Art.Rewards + "upgrade_effect", 1.6f, "UpgradeFx");
                UiTweens.Play(tileRt.gameObject, "pop", 0.3f, k => tileRt.localScale = Vector3.one * (1 + 0.18f * Mathf.Sin(k * Mathf.PI)), () => tileRt.localScale = Vector3.one);
            });
        }

        /// <summary>Rewarded ad (instant with No Ads): the won run's rewards once more (<see cref="RunDoubleRewards"/>); the modular purple (ad) button.</summary>
        private void DoubleRewards(RectTransform frame, float s, RunSummary sum)
        {
            if (!sum.Won || sum.Doublable.Count == 0) return;
            if (sum.Doubled)
            {
                var d = SliceKit.Chunky(frame, "Rewards doubled!", (int)(50 * s), Theme.Good, TextAnchor.MiddleCenter, "Doubled");
                RunScenes.At(d.rectTransform, s, 540, 1830, 800, 70);
                return;
            }
            int left = ShopSystem.AdViewsLeft(State, Content, RunSystem.DoubleRewardsAdPlacement, Now);
            bool noAds = ShopSystem.HasNoAds(State, Content);
            string label = (noAds ? "Double these rewards" : "Watch ad: double rewards") + "  <size=" + (int)(28 * s) + ">(" + (left > 0 ? left + " left today" : "daily limit reached") + ")</size>";
            void Double()
            {
                if (noAds) { Run(new RunDoubleRewards()); return; }
                Session.Ads.Show(RunSystem.DoubleRewardsAdPlacement, ad =>
                {
                    if (ad.Ok) Run(new RunDoubleRewards { AdToken = ad.Value });
                    else Session.Error(Fmt.Humanize(ad.Error));
                });
            }
            Button b;
            if (RSControls.Available)
                b = RSControls.Button(frame, label, Double, RSColor.Purple, 780 * s, 112 * s, left > 0, null, 40 * s, "DoubleRewards", RSShape.Rect, Kit3Art.Get(Kit3Art.Shop + "badge_gift")).Button;
            else
            {
                b = Ui.Button(frame, "", Double, new Color32(0x1E, 0x18, 0x30, 230), 760 * s, 96 * s, left > 0, 20);
                var t = SliceKit.Chunky(b.transform, label, (int)(38 * s), Gold, TextAnchor.MiddleCenter, "DoubleText");
                Ui.Stretch(t.rectTransform, 12 * s, 0, 12 * s, 4 * s);
            }
            b.name = "DoubleRewards";
            RunScenes.At((RectTransform)b.transform, s, 540, 1830, 780, 112);
        }
    }
}
