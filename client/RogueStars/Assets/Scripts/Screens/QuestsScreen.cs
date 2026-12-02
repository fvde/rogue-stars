using System.Collections.Generic;
using RogueStars.Client.App;
using RogueStars.Client.UiKit;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Screens
{
    /// <summary>Daily / weekly quests with point chests, achievements, login calendar and the new-player event.</summary>
    public sealed class QuestsScreen : UiScreen
    {
        private static readonly string[] Tabs = { "Daily", "Weekly", "Achieve", "Login", "Newbie" };
        private int _tab;

        private static readonly string[] RibbonTitles = { "Daily Quests", "Weekly Quests", "Achievements", "Daily Login", "New Player" };

        public override string Title => "Daily Quests";

        /// <summary>The tab chips sit at the bottom (kit chip tabs in the footer, a "!" dot where something can be claimed).</summary>
        public override float FooterHeight => 124;

        private bool AnyClaimable(QuestKind kind)
        {
            foreach (var q in QuestSystem.Visible(State, Content, kind, Now)) if (QuestSystem.CanClaim(State, Content, q, Now)) return true;
            return false;
        }

        protected override void Build(RectTransform body)
        {
            if (Footer != null)
            {
                var dots = new List<bool>
                {
                    AnyClaimable(QuestKind.Daily), AnyClaimable(QuestKind.Weekly), AnyClaimable(QuestKind.Achievement),
                    QuestSystem.CanClaimLogin(State, Content, Now), QuestSystem.NewPlayerEventOpen(State, Content, Now) && AnyClaimable(QuestKind.NewPlayer),
                };
                Kit.TabChips(Footer, Tabs, _tab, i => { _tab = i; Rebuild(); }, 84, dots);
            }
            // mockup 5: the tab's title on 01 banner_chapter
            KitMeta.TitleBanner(body, Kit3Art.Banners + "banner_chapter", RibbonTitles[_tab], 760, "TitleBanner", 50);
            Kit.Button(body, "Claim all completed", () => Run(new QuestClaimAll()), KitButtonColor.Positive);
            switch (_tab)
            {
                case 0: Chests(body, PointTrack.Daily, State.Quests.DailyPoints); QuestList(body, QuestKind.Daily); break;
                case 1: Chests(body, PointTrack.Weekly, State.Quests.WeeklyPoints); QuestList(body, QuestKind.Weekly); break;
                case 2: QuestList(body, QuestKind.Achievement); break;
                case 3: Login(body); break;
                case 4: NewPlayer(body); break;
            }
        }

        /// <summary>
        /// The 03 icon of a quest by what it counts (mockup 5: you scan the list without reading): runs a rocket, battles and
        /// enemies the sword, arena the trophy, bosses and invasions the UFO, the shop, skills, aliens, buildings, worm levels,
        /// pulls; the rest a trophy (pure).
        /// </summary>
        public static string QuestIcon(QuestDef q)
        {
            switch (q?.CounterKey)
            {
                case "runs_completed": return KitMeta.Icon("rocket");
                case "run_battles_won": case "run_enemies_defeated": return KitMeta.Icon("attack");
                case "arena_fights": case "arena_wins": return KitMeta.Icon("trophy");
                case "run_bosses_killed": case "invasion_battles": case "invasion_top_contributor": return KitMeta.Icon("ufo");
                case "shop_items_bought": return KitMeta.Icon("shop");
                case "run_skills_drafted": return KitMeta.Icon("skills");
                case "stamina_spent": return KitMeta.Icon("energy");
                case "ads_watched": return KitMeta.Icon("ticket");
                case "login_days": return KitMeta.Icon("clock");
                case "daily_quests_claimed": return KitMeta.Icon("chest");
                case "breeds_collected": case "pulls_alien": return KitMeta.Icon("alien");
                case "city_building_upgrades": return KitMeta.Icon("upgrade");
                case "worm_level_max": return KitMeta.Icon("worm");
                case "pulls_part": return KitMeta.Icon("equip");
                case "pulls_blueprint": return KitMeta.Icon("key");
                case "run_minigames_played": return KitMeta.Icon("map");
                default: return KitMeta.Icon("trophy");
            }
        }

        private void QuestList(RectTransform body, QuestKind kind)
        {
            var list = QuestSystem.Visible(State, Content, kind, Now);
            if (list.Count == 0) Note(body, "No quests available.");
            foreach (var quest in list)
            {
                var q = quest;
                bool claimed = q.Every == 0 && State.Quests.Claimed.Contains(q.Id);
                long progress = QuestSystem.Progress(State, q);
                bool can = !claimed && QuestSystem.CanClaim(State, Content, q, Now);
                // mockup 5: the claimable row stands out in 05 frame_gold; the rest stay on the plain panel
                var card = Kit.Card(body, claimed ? KitTone.Well : KitTone.Raised, 16, 8, "Quest:" + q.Id);
                // one size in every state (owner playtest 2026-12-02: completing a quest resized its card): the gold frame's
                // padding on every card, a fixed-height row, the right column always 190 wide
                if (!(can && KitMeta.Skin(card, Kit3Art.Panels + "frame_gold", QuestPad)))
                {
                    var lg = card.GetComponent<HorizontalOrVerticalLayoutGroup>();
                    if (lg != null) lg.padding = new RectOffset((int)QuestPad.x, (int)QuestPad.z, (int)QuestPad.y, (int)QuestPad.w);
                }
                var row = Ui.Row(card, QuestRowHeight, 16, null, 0, "QuestRow");
                row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
                // daily and weekly quests pay points only (the bar's chests are the reward): the points sit under the quest's icon
                string line = q.Points > 0 ? "+" + q.Points + " pts" : Fmt.Rewards(q.Rewards, Content, State, Now);
                if (q.Every > 0) line += "   ·   next at " + QuestSystem.NextMilestone(State, q);
                bool badge = q.Points > 0 && q.Every == 0;
                var left = Ui.Column(row, 0, 0, null, "PointsBadge");
                left.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
                Ui.Size(left, 130, -1, 0);
                var hex = KitMeta.Hex(left, QuestIcon(q), 120, null, "QuestIcon");
                if (claimed) foreach (var im in hex.GetComponentsInChildren<Image>()) im.color = new Color(0.62f, 0.62f, 0.7f, 1);
                if (q.Every > 0)
                {
                    // achievements: the tier medal of the milestones claimed so far (bronze → silver → gold → purple → diamond)
                    KitShop.Corner(hex, KitMeta.MedalForClaims(QuestSystem.Claimed(State, q)), 58, new Vector2(1, 0), new Vector2(-6, 8), "TierMedal");
                }
                if (badge)
                {
                    var pts = KitLabel.Label(left, line, 28, claimed ? Theme.TextDim : Theme.Gold, TMPro.TextAlignmentOptions.Center, true, KitLabelStyle.Outlined, "Reward:" + q.Id, false);
                    Ui.Size(pts, 130, 36, 0, 0);
                }
                var mid = Ui.Column(row, 6, 0, null, "Mid");
                Ui.Size(mid, -1, -1, 1);
                Ui.Display(mid, q.Name, Theme.FontNormal, claimed ? Theme.TextDim : Theme.Text, TextAnchor.MiddleLeft, "QuestName");
                Kit.ProgressPill(mid, q.Target > 0 ? (float)progress / q.Target : 1, claimed ? Theme.Locked : Theme.Good, System.Math.Min(progress, q.Target) + " / " + q.Target, 34);
                if (!badge) Ui.Label(mid, line, Theme.FontSmall, Theme.TextDim, TextAnchor.MiddleLeft, "Reward:" + q.Id);
                if (claimed)
                {
                    var done = Ui.Rect(row, "Claimed");
                    Ui.Size(done, 190, 110, 0, 0);
                    if (KitMeta.Check(done, 84, new Vector2(0.5f, 0.5f), Vector2.zero).sprite == null)
                        Ui.Stretch(Kit.Title(done, "✓", 64, Theme.Good, TextAnchor.MiddleCenter, "Tick").rectTransform);
                }
                else
                {
                    // G4: a disabled Claim says why; the one red "!" sits only on a Claim that can be taken
                    var col = Ui.Column(row, 4, 0, null, "ClaimColumn");
                    col.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
                    Ui.Size(col, 190, 110, 0, 0);
                    var claim = Ui.Button(col, "Claim", () => ClaimQuest(q), can ? Theme.Good : Theme.Button, 190, 76, can);
                    claim.name = "Claim:" + q.Id;
                    // the reason under a disabled Claim, in a line that is always there (an empty one once it can be claimed)
                    var why = Ui.Label(col, can ? "" : progress < q.Target ? (q.Target - System.Math.Min(progress, q.Target)) + " to go" : "Not yet", 22, Theme.TextDim, TextAnchor.MiddleCenter, "DisabledReason");
                    Ui.Size(why, 190, 28, 0, 0);
                    if (can) KitV2.Badge((RectTransform)claim.transform, "Todo");
                }
            }
        }

        /// <summary>
        /// Claims a quest: its rewards (achievements, new-player quests) play the shared reveal when they earn it (Q4: a Legendary
        /// or Mythic item); every claim lights <c>04 claim_effect</c> on its row.
        /// </summary>
        public void ClaimQuest(QuestDef q)
        {
            var shown = RewardGate.Usable(State, Content, q.Rewards, Now);
            Run(new QuestClaim { QuestId = q.Id }, r =>
            {
                if (r == null || !r.Ok) return;
                ClaimFlash("Quest:" + q.Id);
                PullReveal.ShowIfEarned(App.ModalLayer, shown, Content, new RevealOptions { Title = q.Name, Name = "QuestReveal", Skip = SummonEventScreen.SkipAnimation });
            });
        }

        /// <summary>The claim moment on a (rebuilt) element of this screen: <c>04 claim_effect</c> rises over it.</summary>
        private void ClaimFlash(string name)
        {
            if (Root == null) return;
            foreach (var t in Root.GetComponentsInChildren<RectTransform>(true))
                if (t.name == name) { KitReveal.Flash(t, Kit3Art.Rewards + "claim_effect", 1.1f, "ClaimFlash"); return; }
        }

        /// <summary>Every quest card's padding (the gold frame's: left, top, right, bottom) and row height: one size in every state.</summary>
        private static readonly Vector4 QuestPad = new Vector4(44, 40, 44, 34);
        private const float QuestRowHeight = 160; // the icon (120) with its points line (36) under it

        /// <summary>The chests' reach state: grey until the points reach the threshold, gold while unclaimed, opened once claimed.</summary>
        public enum ChestState { Locked, Ready, Claimed }

        public static ChestState StateOf(long points, long threshold, bool claimed) => claimed ? ChestState.Claimed : points >= threshold ? ChestState.Ready : ChestState.Locked;

        /// <summary>Fill of the points bar: points over the top chest's threshold, clamped to 0..1.</summary>
        public static float FillRatio(long points, long top) => top <= 0 ? 0 : Mathf.Clamp01((float)points / top);

        /// <summary>Where a chest sits along the bar (0..1): proportional to its threshold, so the top chest ends the bar.</summary>
        public static float ChestRatio(long threshold, long top) => top <= 0 ? 0 : Mathf.Clamp01((float)threshold / top);

        private const float BarHeight = 40, ChestSize = 120, BarInset = 74;
        private readonly System.Collections.Generic.Dictionary<PointTrack, float> _shownFill = new System.Collections.Generic.Dictionary<PointTrack, float>();

        private void Chests(RectTransform body, PointTrack track, long points)
        {
            var chests = new System.Collections.Generic.List<PointChestDef>();
            foreach (var chest in Content.PointChests) if (chest.Track == track) chests.Add(chest);
            chests.Sort((a, b) => a.Points.CompareTo(b.Points));
            long top = chests.Count == 0 ? 0 : chests[chests.Count - 1].Points;
            var card = Kit.Card(body, KitTone.Raised, 24, 8, "PointsCard");
            var head = Ui.Display(card, points + "<size=30>  /  " + top + " " + track.ToString().ToLowerInvariant() + " points</size>", Theme.FontLarge, Theme.Gold, TextAnchor.MiddleLeft, "Points");
            head.richText = true;
            var region = Ui.Rect(card, "Chests");
            Ui.Size(region, height: 230, flexWidth: 1);
            var track_ = Ui.Rect(region, "Bar");
            track_.anchorMin = new Vector2(0, 1); track_.anchorMax = new Vector2(1, 1); track_.pivot = new Vector2(0.5f, 0.5f);
            track_.offsetMin = new Vector2(BarInset, -(96 + BarHeight / 2)); track_.offsetMax = new Vector2(-BarInset, -(96 - BarHeight / 2));
            float r = BarHeight / 2;
            var bg = track_.gameObject.AddComponent<UnityEngine.UI.Image>();
            bg.color = Theme.Track;
            Kit.Decorate(bg, r, "pill_track", false, 0.92f, 1.12f);
            bg.raycastTarget = false;
            var fill = Ui.Panel(track_, Theme.Good, "Fill");
            Kit.Decorate(fill, r, "pill_fill", false, 1.22f, 0.86f);
            fill.raycastTarget = false;
            var frt = fill.rectTransform;
            frt.anchorMin = Vector2.zero; frt.pivot = new Vector2(0, 0.5f);
            frt.offsetMin = frt.offsetMax = Vector2.zero;
            UiShapes.Outline(track_, Theme.TextDim, r, 5);
            float target = FillRatio(points, top);
            _shownFill.TryGetValue(track, out float from);
            _shownFill[track] = target;
            UiTweens.Play(track_.gameObject, "fill", 0.6f, t => // hosted on the bar: the fill hides itself at 0 and a hidden host never ticks
            {
                float v = Mathf.Lerp(from, target, 1 - (1 - t) * (1 - t));
                frt.anchorMax = new Vector2(v, 1);
                frt.offsetMax = Vector2.zero;
                fill.gameObject.SetActive(v > 0.001f);
            });
            for (int ci = 0; ci < chests.Count; ci++)
            {
                var c = chests[ci];
                bool claimed = State.Quests.ChestsClaimed.Contains(track + ":" + c.Points);
                var st = StateOf(points, c.Points, claimed);
                ChestOnBar(track_, ChestRatio(c.Points, top), c.Points, st, KitMeta.LadderTier(ci, chests.Count), () =>
                {
                    if (st == ChestState.Ready) OpenChest(track, c);
                    else Modal(track + " chest · " + c.Points + " points", b => Ui.Label(b, ChestText(c), Theme.FontNormal), new[] { new ModalButton("Close", null) });
                });
            }
            // the track's reset countdown (the daily points at the day reset, the weekly points at the week reset)
            var refresh = Ui.Label(card, "", Theme.FontSmall, Theme.TextDim, TextAnchor.MiddleCenter, "Refresh");
            Live(refresh, () =>
            {
                long next = track == PointTrack.Daily
                    ? RogueStars.Rules.Core.GameClock.DayStartMs(Content, RogueStars.Rules.Core.GameClock.DayIndex(Content, Now) + 1)
                    : RogueStars.Rules.Core.GameClock.WeekStartMs(Content, RogueStars.Rules.Core.GameClock.WeekIndex(Content, Now) + 1);
                return "Refresh in " + Fmt.Duration(System.Math.Max(0, next - Now));
            });
        }

        /// <summary>What a chest holds, as text (the random pull currencies are named by their rule).</summary>
        public string ChestText(PointChestDef c)
        {
            string text = Fmt.Rewards(c.Rewards, Content, State, Now);
            if (c.RandomTokens > 0) text += "\n+" + c.RandomTokens + " pull currencies, each a random Crate, Signal or Schematic you have unlocked";
            if (c.TokensEachType > 0) text += "\n+" + c.TokensEachType + " of every pull currency you have unlocked (Crates, Signals, Schematics)";
            return text;
        }

        /// <summary>
        /// Opens a point chest and shows its contents through the shared reveal (SG1: chests use the pull ceremony): the daily top chest's
        /// three random tickets flip out one by one (the rules store the draw in <c>QuestState.LastChestTokens</c>).
        /// </summary>
        public void OpenChest(PointTrack track, PointChestDef c)
        {
            var shown = RewardGate.Usable(State, Content, c.Rewards, Now);
            var types = QuestSystem.UnlockedTokenTypes(State, Content);
            Run(new QuestClaimChest { Track = track, Points = c.Points }, r =>
            {
                if (!r.Ok) return;
                var all = new System.Collections.Generic.List<Reward>(shown);
                foreach (var t in State.Quests.LastChestTokens) all.Add(Reward.Cur(t, 1));
                if (c.TokensEachType > 0) foreach (var t in types) all.Add(Reward.Cur(t, c.TokensEachType));
                PullReveal.Show(App.ModalLayer, PullReveal.FromRewards(all, Content), new RevealOptions { Title = track + " chest", Skip = SummonEventScreen.SkipAnimation });
            });
        }

        /// <summary>
        /// A crate milestone on the bar at <paramref name="ratio"/> (mockup 5: <c>04 crate_&lt;tier&gt;</c>, the tier climbing along
        /// the track): closed and slightly dim until reached; ready = its <c>aura</c> breathing behind it and the one red "!";
        /// taken = the open crate with <c>01 status_completed</c>. Its threshold under it.
        /// </summary>
        private static void ChestOnBar(RectTransform bar, float ratio, long pts, ChestState st, string tier, System.Action onClick)
        {
            bool ready = st == ChestState.Ready, claimed = st == ChestState.Claimed;
            var root = Ui.Rect(bar, "Chest:" + pts);
            root.anchorMin = root.anchorMax = new Vector2(ratio, 0.5f);
            root.pivot = new Vector2(0.5f, 0.5f);
            root.sizeDelta = new Vector2(ChestSize, ChestSize);
            root.anchoredPosition = Vector2.zero;
            if (ready)
            {
                var aura = KitShop.Piece(root, Kit3Art.Rewards + "aura_" + tier, "Aura");
                if (aura.sprite != null)
                {
                    Ui.Stretch(aura.rectTransform, -ChestSize * 0.3f, -ChestSize * 0.3f, -ChestSize * 0.3f, -ChestSize * 0.3f);
                    UiPulse.On(aura, 0.05f, 2.2f, 0.8f);
                }
            }
            var img = KitShop.Piece(root, KitMeta.CrateOfTier(tier, claimed), "Icon");
            Ui.Stretch(img.rectTransform);
            if (img.sprite == null)
            {
                img.sprite = World.SummonArt.Icon("chest"); img.preserveAspect = true;
                img.color = ready ? Theme.Gold : claimed ? new Color(0.55f, 0.5f, 0.45f, 0.75f) : new Color(0.62f, 0.62f, 0.66f, 1f);
            }
            else if (!ready && !claimed) img.color = new Color(0.78f, 0.78f, 0.85f, 1f);
            img.raycastTarget = true;
            if (ready && Application.isPlaying) UiBob.On(img.rectTransform, 4, 1.6f);
            if (claimed) KitMeta.Check(root, 54, new Vector2(1, 1), new Vector2(-14, -16), "Claimed");
            if (ready) KitV2.Badge(root, "Todo");
            var t = Ui.Display(root, pts.ToString(), Theme.FontSmall, ready ? Theme.Gold : Theme.TextDim, TextAnchor.MiddleCenter, "Points");
            t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0.5f, 0);
            t.rectTransform.sizeDelta = new Vector2(140, 44);
            t.rectTransform.anchoredPosition = new Vector2(0, -26);
            Kit.Legible(t);
            var b = root.gameObject.AddComponent<UnityEngine.UI.Button>();
            b.targetGraphic = img;
            b.onClick.AddListener(() => onClick());
        }

        /// <summary>
        /// The 7-day login calendar (mockup 5): days 1–6 as <c>02 product_frame</c> tiles with the reward's art (taken ones grey with
        /// <c>status_completed</c>, today in <c>05 slot_purple</c> with the one "!" when it can be claimed), day 7 the big one:
        /// <c>04 diamond_chest</c> on <c>pedestal_legendary</c> with its aura.
        /// </summary>
        private void Login(RectTransform body)
        {
            var cycle = Content.Retention.LoginCycle;
            bool canClaim = QuestSystem.CanClaimLogin(State, Content, Now);
            int next = cycle.Count == 0 ? 0 : State.Quests.LoginCycleIndex % cycle.Count;
            Note(body, "7-day cycle, no streak loss. Day " + (next + 1) + " is next.");
            int small = System.Math.Min(6, cycle.Count - 1);
            var grid = Ui.Grid(body, new Vector2(300, 330), 3, 18);
            for (int i = 0; i < small; i++) LoginDay(grid, i, cycle[i], i < next, i == next, canClaim);
            if (cycle.Count > small)
            {
                int i = cycle.Count - 1;
                var big = Ui.Rect(body, "Day" + (i + 1));
                Ui.Size(big, -1, 330, 1, 0);
                bool today = i == next, taken = i < next;
                var frame = KitShop.Piece(big, Kit3Art.Panels + (today ? "frame_gold" : "frame_blue"), "Frame");
                KitShop.Anchor(frame.rectTransform, 0, 0, 1, 1);
                if (frame.sprite == null) { frame.sprite = UiShapes.Fill; frame.color = Theme.PanelAlt; }
                var stage = Ui.Rect(big, "Stage");
                stage.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                stage.anchorMin = stage.anchorMax = new Vector2(0, 0.5f); stage.pivot = new Vector2(0, 0.5f);
                stage.sizeDelta = new Vector2(320, 300); stage.anchoredPosition = new Vector2(50, 0);
                var aura = KitShop.Piece(stage, Kit3Art.Rewards + "aura_legendary", "Aura");
                KitShop.Anchor(aura.rectTransform, -0.05f, 0.15f, 1.05f, 1.05f);
                if (Application.isPlaying && aura.sprite != null) UiPulse.On(aura, 0.04f, 2.4f, 0.75f);
                var ped = KitShop.Piece(stage, Kit3Art.Rewards + "pedestal_legendary", "Pedestal");
                KitShop.Anchor(ped.rectTransform, 0.05f, 0f, 0.95f, 0.42f);
                var chest = KitShop.Piece(stage, Kit3Art.Rewards + "diamond_chest", "DiamondChest");
                KitShop.Anchor(chest.rectTransform, 0.14f, 0.24f, 0.86f, 0.86f);
                if (taken) { chest.color = new Color(0.6f, 0.6f, 0.68f, 1); KitMeta.Check(stage, 80, new Vector2(0.85f, 0.8f), Vector2.zero); }
                var t = KitLabel.Label(big, "Day " + (i + 1), 46, today ? Theme.Gold : Color.white,
                    TMPro.TextAlignmentOptions.MidlineLeft, true, KitLabelStyle.Outlined, "Text");
                t.GetComponent<LayoutElement>().ignoreLayout = true;
                t.rectTransform.anchorMin = new Vector2(0, 0.55f); t.rectTransform.anchorMax = new Vector2(1, 1);
                t.rectTransform.offsetMin = new Vector2(400, 0); t.rectTransform.offsetMax = new Vector2(-60, -50);
                // the day's rewards as tiles under its title (owner playtest 2026-12-02: no reward text)
                var tiles = RewardTiles.Row(big, cycle[i], Content, State, Now, 110, "DayRewards", taken ? "claimed" : "open");
                tiles.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                tiles.anchorMin = new Vector2(0, 0); tiles.anchorMax = new Vector2(1, 0.55f);
                tiles.offsetMin = new Vector2(400, 50); tiles.offsetMax = new Vector2(-60, 0);
                if (today && canClaim) KitV2.Badge(big, "Todo");
            }
            Kit.Button(body, canClaim ? "Claim today's reward" : "Come back tomorrow", () => ClaimLogin(next, cycle.Count > next ? cycle[next] : null), KitButtonColor.Positive, -1, Theme.ButtonHeight, canClaim);
        }

        private void LoginDay(RectTransform grid, int i, List<Reward> rewards, bool taken, bool today, bool canClaim)
        {
            var cell = Ui.Rect(grid, "Day" + (i + 1));
            var frame = KitShop.Piece(cell, today ? Kit3Art.Panels + "slot_purple" : Kit3Art.Shop + (taken ? "product_frame_gray" : "product_frame_blue"), "Frame");
            KitShop.Anchor(frame.rectTransform, 0, 0, 1, 1);
            if (frame.sprite == null) { frame.sprite = UiShapes.Fill; frame.color = today ? Theme.Accent : Theme.PanelAlt; }
            var day = KitLabel.Label(cell, "Day " + (i + 1), 34, today ? Theme.Gold : Color.white, TMPro.TextAlignmentOptions.Center, true, KitLabelStyle.Outlined, "DayTitle", false);
            day.GetComponent<LayoutElement>().ignoreLayout = true;
            KitShop.Anchor(day.rectTransform, 0.06f, 0.78f, 0.94f, 0.95f);
            // the day's reward as its tile, the amount inside (owner playtest 2026-12-02: no reward text)
            var first = rewards != null && rewards.Count > 0 ? rewards[0] : null;
            if (first != null)
            {
                var holder = Ui.Rect(cell, "Icon");
                holder.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                KitShop.Anchor(holder, 0.14f, 0.08f, 0.86f, 0.74f);
                var tile = RewardTiles.Tile(holder, first, Content, 190, taken ? "claimed" : "open");
                tile.anchorMin = tile.anchorMax = new Vector2(0.5f, 0.5f); tile.pivot = new Vector2(0.5f, 0.5f); tile.anchoredPosition = Vector2.zero;
            }
            if (today && canClaim) KitV2.Badge(cell, "Todo");
        }

        /// <summary>Claims today's login reward: <c>claim_effect</c> on its day, the shared reveal when the rewards earn it (Q4).</summary>
        private void ClaimLogin(int day, List<Reward> rewards)
        {
            var shown = rewards != null ? RewardGate.Usable(State, Content, rewards, Now) : new List<Reward>();
            Run(new LoginClaim(), r =>
            {
                if (r == null || !r.Ok) return;
                ClaimFlash("Day" + (day + 1));
                PullReveal.ShowIfEarned(App.ModalLayer, shown, Content, new RevealOptions { Title = "Day " + (day + 1), Name = "LoginReveal", Skip = SummonEventScreen.SkipAnimation });
            });
        }

        private void NewPlayer(RectTransform body)
        {
            var days = Content.Retention.NewPlayerDays;
            if (!QuestSystem.NewPlayerEventOpen(State, Content, Now)) { Note(body, "The new-player event has ended."); return; }
            int today = QuestSystem.NewPlayerDay(State, Content, Now);
            Note(body, "Day " + today + " of the new-player event.");
            for (int d = 1; d <= days.Count; d++)
            {
                int day = d;
                bool claimed = State.Quests.NewPlayerDaysClaimed.Contains(day);
                bool can = !claimed && day <= today;
                // the same row as the quests: the reward's art in a hexagon, the claimable day in frame_gold with the one "!"
                var rowCard = Kit.Card(body, claimed ? KitTone.Well : KitTone.Raised, 12, 4, "NewPlayerDay" + day);
                if (can) KitMeta.Skin(rowCard, Kit3Art.Panels + "frame_gold", new Vector4(44, 36, 44, 30));
                rowCard.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
                var row = Ui.Row(rowCard, 110, 14);
                var hl = row.GetComponent<HorizontalLayoutGroup>();
                hl.childForceExpandWidth = false; hl.childForceExpandHeight = false; hl.childAlignment = TextAnchor.MiddleLeft;
                // the day, then its rewards as tiles (owner playtest 2026-12-02: no reward text)
                var lab = Kit.Title(row, "Day " + day, 34, claimed ? Theme.TextDim : Theme.Text, TextAnchor.MiddleLeft, "DayTitle");
                Ui.Size(lab, 110, 100, 0);
                var tiles = RewardTiles.Row(row, days[day - 1], Content, State, Now, 100, "DayRewards", claimed ? "claimed" : day > today ? "locked" : "open");
                Ui.Size(tiles, -1, 100, 1);
                if (claimed)
                {
                    var done = Ui.Rect(row, "Claimed");
                    Ui.Size(done, 220, 96, 0, 0);
                    KitMeta.Check(done, 84, new Vector2(0.5f, 0.5f), Vector2.zero);
                    continue;
                }
                var b = Kit.Button(row, day <= today ? "Claim" : "Locked", () => ClaimNewPlayerDay(day), day > today ? KitButtonColor.Secondary : KitButtonColor.Positive, 220, 76, can);
                if (can) KitV2.Badge((RectTransform)b.transform, "Todo");
            }
            KitMeta.TitleBanner(body, Kit3Art.Banners + "banner_chapter", "New-player quests", 640, "NewPlayerQuests", 40);
            QuestList(body, QuestKind.NewPlayer);
        }

        private void ClaimNewPlayerDay(int day)
        {
            var days = Content.Retention.NewPlayerDays;
            var shown = RewardGate.Usable(State, Content, days[day - 1], Now);
            Run(new NewPlayerClaim { Day = day }, r =>
            {
                if (r == null || !r.Ok) return;
                ClaimFlash("NewPlayerDay" + day);
                PullReveal.ShowIfEarned(App.ModalLayer, shown, Content, new RevealOptions { Title = "Day " + day, Name = "NewPlayerReveal", Skip = SummonEventScreen.SkipAnimation });
            });
        }
    }
}
