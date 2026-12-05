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
        private static readonly string[] Tabs = { "Daily", "Weekly", "Achieve", "Login", "Week 1" };
        private int _tab;

        private static readonly string[] RibbonTitles = { "Daily Quests", "Weekly Quests", "Achievements", "Daily Login", "Week 1" };

        public override string Title => RibbonTitles[_tab]; // the open tab's name ("Daily Quests", "Weekly Quests" …)
        /// <summary>No text header (owner 2026-12-02): the page's banner names it.</summary>
        public override float HeaderHeight => 0;
        protected override string ActiveMainTab => null; // the nav stays (the tab the player came from)
        private RectTransform _rail;

        private bool AnyClaimable(QuestKind kind)
        {
            foreach (var q in QuestSystem.Visible(State, Content, kind, Now)) if (QuestSystem.CanClaim(State, Content, q, Now)) return true;
            return false;
        }

        protected override void Build(RectTransform body)
        {
            // the tabs as the side rail (owner playtest 2026-12-02), a red "!" where something can be claimed
            var icons = new[] { SideTabs.Icon("icon_quests", "chest"), SideTabs.Icon("icon_quests_weekly", "clock"), SideTabs.Icon("icon_achievements", "trophy"),
                SideTabs.Icon("icon_login", "gift"), SideTabs.Icon("icon_newbie", "rocket") };
            var dots = new[]
            {
                AnyClaimable(QuestKind.Daily), AnyClaimable(QuestKind.Weekly), AnyClaimable(QuestKind.Achievement),
                QuestSystem.CanClaimLogin(State, Content, Now), QuestSystem.NewPlayerEventOpen(State, Content, Now) && (AnyClaimable(QuestKind.NewPlayer)
                    || Content.PointChests.Exists(c => c.Track == PointTrack.NewPlayer && QuestSystem.ChestClaimable(State, Content, c, Now))),
            };
            var tabs = new List<SideTabs.Tab>();
            for (int i = 0; i < Tabs.Length; i++) tabs.Add(new SideTabs.Tab(i.ToString(), Tabs[i], icons[i], dots[i]));
            _rail = SideTabs.Build(Root, body, tabs, _tab.ToString(), id => { _tab = int.Parse(id); Rebuild(); }, _rail);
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
            int dayShown = 0;
            foreach (var quest in list)
            {
                var q = quest;
                // Week 1: grouped by the day each quest unlocks (owner 2026-12-05: "Day 1 - Day 7")
                if (kind == QuestKind.NewPlayer && q.Day != dayShown) { dayShown = q.Day; DayHeader(body, q.Day, true); }
                bool claimed = q.Every == 0 && State.Quests.Claimed.Contains(q.Id);
                long progress = QuestSystem.Progress(State, q);
                bool can = !claimed && QuestSystem.CanClaim(State, Content, q, Now);
                // daily and weekly quests pay points only (the bar's chests are the reward): the points sit under the quest's icon
                string line = q.Points > 0 ? "+" + q.Points + " pts" : Fmt.Rewards(q.Rewards, Content, State, Now);
                if (q.Every > 0) line += "   ·   next at " + QuestSystem.NextMilestone(State, q);
                bool badge = q.Points > 0 && q.Every == 0;
                QuestRow.Build(body, "Quest:" + q.Id, left =>
                {
                    var hex = KitMeta.Hex(left, QuestIcon(q), 76, null, "QuestIcon");
                    hex.anchorMin = hex.anchorMax = new Vector2(0.5f, 0.5f); hex.anchoredPosition = new Vector2(0, badge ? 16 : 0);
                    if (claimed) foreach (var im in hex.GetComponentsInChildren<Image>()) im.color = new Color(0.62f, 0.62f, 0.7f, 1);
                    // achievements: the tier medal of the milestones claimed so far (bronze → silver → gold → purple → diamond)
                    if (q.Every > 0) KitShop.Corner(hex, KitMeta.MedalForClaims(QuestSystem.Claimed(State, q)), 48, new Vector2(1, 0), new Vector2(-4, 6), "TierMedal");
                    if (badge)
                    {
                        // the points on the icon's foot (compact row, owner 2026-12-04)
                        var pts = KitLabel.Label(left, line, 26, claimed ? Theme.TextDim : Theme.Gold, TMPro.TextAlignmentOptions.Center, true, KitLabelStyle.Outlined, "Reward:" + q.Id, false);
                        var prt = pts.rectTransform;
                        prt.anchorMin = new Vector2(0, 0); prt.anchorMax = new Vector2(1, 0); prt.pivot = new Vector2(0.5f, 0);
                        prt.sizeDelta = new Vector2(20, 28); prt.anchoredPosition = new Vector2(0, 8); // inside the card
                    }
                }, q.Name, progress, q.Target, badge ? null : line, claimed, can, "Claim", () => ClaimQuest(q), can, "Claim:" + q.Id, "Reward:" + q.Id);
            }
        }

        /// <summary>
        /// Claims a quest: its rewards (achievements, new-player quests) play the shared reveal when they earn it (Q4: a Legendary
        /// or Mythic item); every claim lights <c>04 claim_effect</c> on its row.
        /// </summary>
        public void ClaimQuest(QuestDef q)
        {
            Run(new QuestClaim { QuestId = q.Id }, r =>
            {
                if (r == null || !r.Ok) return;
                ClaimFlash("Quest:" + q.Id);
                RewardSheet.Show(App, q.Name, r);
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

        /// <summary>The chests' reach state: grey until the points reach the threshold, gold while unclaimed, opened once claimed.</summary>
        public enum ChestState { Locked, Ready, Claimed }

        public static ChestState StateOf(long points, long threshold, bool claimed) => claimed ? ChestState.Claimed : points >= threshold ? ChestState.Ready : ChestState.Locked;

        /// <summary>Fill of the points bar: points over the top chest's threshold, clamped to 0..1.</summary>
        public static float FillRatio(long points, long top) => top <= 0 ? 0 : Mathf.Clamp01((float)points / top);

        /// <summary>Where a chest sits along the bar (0..1): proportional to its threshold, so the top chest ends the bar.</summary>
        public static float ChestRatio(long threshold, long top) => top <= 0 ? 0 : Mathf.Clamp01((float)threshold / top);

        private const float BarHeight = 40, ChestSize = 88, BarInset = 64; // smaller chests (owner 2026-12-02; were 120)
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
                    else Modal(track + " chest · " + c.Points + " points", b => ChestContents(b, c), new[] { new ModalButton("Close", null) });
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

        /// <summary>
        /// What a chest holds as the shared reward tiles (owner playtest 2026-12-03): its rewards; the random pull currencies as one
        /// tile per currency they can be (a dim line says how many, at random); "of every type" as that many of each.
        /// </summary>
        public void ChestContents(RectTransform b, PointChestDef c)
        {
            var list = QuestSystem.ChestRewards(State, Content, c);
            var types = QuestSystem.UnlockedTokenTypes(State, Content);
            if (c.TokensEachType > 0) foreach (var cur in types) list.Add(new Reward { Kind = RewardKinds.Currency, Id = cur, Amount = c.TokensEachType });
            var row = RewardTiles.Row(b, list, Content, State, Now, 150, "ChestRewards");
            row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            if (c.RandomTokens > 0)
            {
                Ui.Label(b, "+" + c.RandomTokens + " at random, one of:", Theme.FontSmall, Theme.TextDim, TextAnchor.MiddleCenter, "RandomLabel");
                var rnd = new List<Reward>();
                foreach (var cur in types) rnd.Add(new Reward { Kind = RewardKinds.Currency, Id = cur, Amount = 1 });
                var rr = RewardTiles.Row(b, rnd, Content, State, Now, 120, "RandomTokens");
                rr.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            }
        }

        /// <summary>What a chest holds, as text (the random pull currencies are named by their rule).</summary>
        public string ChestText(PointChestDef c)
        {
            string text = Fmt.Rewards(QuestSystem.ChestRewards(State, Content, c), Content, State, Now);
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
            Run(new QuestClaimChest { Track = track, Points = c.Points }, r =>
            {
                if (r != null && r.Ok) RewardSheet.Show(App, track + " chest", r); // exactly what it held, random tickets included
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
            // no aura behind a ready chest (owner 2026-12-02: "a weird halo"): it bobs and carries the red "!"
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
            int small = System.Math.Min(6, cycle.Count - 1);
            // the days fit the page beside the rail (owner 2026-12-02: the calendar ran past the edge)
            float width = ContentWidth(body), cellW = Mathf.Floor((width - 2 * 18) / 3);
            var grid = Ui.Grid(body, new Vector2(cellW, cellW * 1.1f), 3, 18);
            _loginTile = Mathf.Min(190, cellW * 0.62f);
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
                float stageW = Mathf.Min(320, width * 0.38f);
                stage.sizeDelta = new Vector2(stageW, stageW * 0.94f); stage.anchoredPosition = new Vector2(width * 0.05f, 0);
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
                float textX = width * 0.05f + stageW + 30;
                t.rectTransform.offsetMin = new Vector2(textX, 0); t.rectTransform.offsetMax = new Vector2(-40, -50);
                // the day's rewards as tiles under its title (owner playtest 2026-12-02: no reward text)
                var tiles = RewardTiles.Row(big, cycle[i], Content, State, Now, 110, "DayRewards", taken ? "claimed" : today && canClaim ? "ready" : "open");
                tiles.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                tiles.anchorMin = new Vector2(0, 0); tiles.anchorMax = new Vector2(1, 0.55f);
                tiles.offsetMin = new Vector2(textX, 50); tiles.offsetMax = new Vector2(-40, 0);
                if (today && canClaim)
                {
                    KitV2.Badge(big, "Todo");
                    int day = i; var rewards = cycle[i];
                    TapToClaim(big, () => ClaimLogin(day, rewards));
                    foreach (Transform tl in tiles) TapToClaim((RectTransform)tl, () => ClaimLogin(day, rewards));
                }
            }
            Kit.Button(body, canClaim ? "Claim today's reward" : "Come back tomorrow", () => ClaimLogin(next, cycle.Count > next ? cycle[next] : null), KitButtonColor.Positive, -1, Theme.ButtonHeight, canClaim);
        }

        /// <summary>The page's content width: the body beside the rail, minus its paddings.</summary>
        private float ContentWidth(RectTransform body)
        {
            var vl = body.GetComponent<VerticalLayoutGroup>();
            float pads = vl != null ? vl.padding.left + vl.padding.right : ShopRail.Inset + 24;
            return Mathf.Max(560, BodyFrame.rect.width - pads);
        }

        private float _loginTile = 160;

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
                bool claimable = today && canClaim;
                var tile = RewardTiles.Tile(holder, first, Content, _loginTile, taken ? "claimed" : claimable ? "ready" : "open");
                tile.anchorMin = tile.anchorMax = new Vector2(0.5f, 0.5f); tile.pivot = new Vector2(0.5f, 0.5f); tile.anchoredPosition = Vector2.zero;
                if (claimable) TapToClaim(tile, () => ClaimLogin(i, rewards));
            }
            if (today && canClaim) { KitV2.Badge(cell, "Todo"); TapToClaim(cell, () => ClaimLogin(i, rewards)); }
        }

        /// <summary>
        /// A claimable reward tile / day answers a tap with its claim (owner 2026-12-02: the daily tiles are tapped to get their
        /// rewards, not only the page's button); its tooltip gives way to the claim.
        /// </summary>
        private static void TapToClaim(RectTransform rt, System.Action claim)
        {
            if (rt.TryGetComponent<Button>(out var b)) { b.onClick.RemoveAllListeners(); b.onClick.AddListener(() => claim()); return; }
            KitV2.Tap(rt, claim); // keeps its name (the claim flash finds the day by it)
        }

        /// <summary>Claims today's login reward: <c>claim_effect</c> on its day, the shared reveal when the rewards earn it (Q4).</summary>
        private void ClaimLogin(int day, List<Reward> rewards)
        {
            Run(new LoginClaim(), r =>
            {
                if (r == null || !r.Ok) return;
                ClaimFlash("Day" + (day + 1));
                RewardSheet.Show(App, "Day " + (day + 1), r);
            });
        }

        /// <summary>
        /// Week 1 (owner 2026-12-04): its questline's points fill a reward snake like the hero event's (RewardSnake); a tile bound to
        /// a feature not unlocked yet (the Mythic blueprint before the City) waits, "Lv N" under it. Then the open quests.
        /// </summary>
        private void NewPlayer(RectTransform body)
        {
            if (!QuestSystem.NewPlayerEventOpen(State, Content, Now)) { Note(body, "Week 1 has ended."); return; }
            int today = QuestSystem.NewPlayerDay(State, Content, Now);
            long points = State.Quests.NewPlayerPoints;
            var tiles = new List<PointChestDef>();
            foreach (var c in Content.PointChests) if (c.Track == PointTrack.NewPlayer) tiles.Add(c);
            Kit.Ribbon(body, "Week 1 · day " + Mathf.Min(today, Content.Retention.NewPlayerEventDays) + " · " + points + " / " + (tiles.Count > 0 ? tiles[tiles.Count - 1].Points : 0) + " points").name = "Week1Ribbon";
            var steps = new List<RewardSnake.Step>();
            foreach (var c in tiles)
            {
                bool locked = c.Feature != null && !Features.IsUnlocked(State, Content, c.Feature);
                var f = locked ? Content.Feature(c.Feature) : null;
                steps.Add(new RewardSnake.Step
                {
                    At = c.Points, Reward = QuestSystem.ChestRewards(State, Content, c)[0], // the player's own rolled item (its tooltip)
                    Claimed = State.Quests.ChestsClaimed.Contains(QuestSystem.ChestKey(c)),
                    Ready = QuestSystem.ChestClaimable(State, Content, c, Now),
                    Locked = locked,
                    Label = locked && f != null ? c.Points + " · Lv " + Features.UnlockLevel(f)
                        : c.Points + (c.Rewards[0].Id != RewardWildcard.Any ? "" : c.Rewards[0].Rarity == (int)Rarity.Mythic ? " · Mythic" : c.Rewards[0].Rarity == (int)Rarity.Legendary ? " · Legend" : ""),
                });
            }
            float w = ContentWidth(body);
            RewardSnake.Build(body, w, Content, steps, points, i =>
            {
                var chest = tiles[i];
                Run(new QuestClaimChest { Track = PointTrack.NewPlayer, Points = chest.Points }, r =>
                {
                    if (r == null || !r.Ok) return;
                    RewardSheet.Show(App, "Week 1 · " + chest.Points + " points", r);
                });
            }, "Week1Snake");
            KitMeta.TitleBanner(body, Kit3Art.Banners + "banner_chapter", "Week 1 quests", 640, "NewPlayerQuests", 40);
            QuestList(body, QuestKind.NewPlayer);
            // the days still to come: their heading, when they open
            for (int d = Mathf.Max(1, today + 1); d <= Content.Retention.NewPlayerEventDays; d++)
                DayHeader(body, d, false, d - today == 1 ? "unlocks tomorrow" : "unlocks in " + (d - today) + " days");
        }

        /// <summary>A Week 1 day's heading over its quests ("Day 3"), dim with when it opens for a day still to come.</summary>
        private static void DayHeader(RectTransform body, int day, bool open, string note = null)
        {
            var t = KitLabel.Label(body, "Day " + day + (note != null ? "  ·  " + note : ""), 34, open ? Theme.Gold : Theme.TextDim,
                TMPro.TextAlignmentOptions.MidlineLeft, true, KitLabelStyle.Outlined, "Week1Day:" + day);
            var le = t.gameObject.GetComponent<LayoutElement>() ?? t.gameObject.AddComponent<LayoutElement>();
            le.minHeight = 52;
        }
    }
}
