using System.Collections.Generic;
using RogueStars.Client.App;
using RogueStars.Client.Services;
using RogueStars.Client.UiKit;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using UnityEngine;

namespace RogueStars.Client.Screens
{
    /// <summary>
    /// Async PvP: league, points, tickets, opponents and the weekly group leaderboard. Online the server resolves
    /// fights; offline LocalGameService fights local bots (power comparison until the Run BattleSimulator lands). Kit v3 (asset
    /// plan, Arena): the league on <c>01 banner_boss</c> with its <c>rank_*</c> shield, opponent / leaderboard rows on kit frames, the top
    /// three with <c>medal_gold / silver / bronze</c> (rebuilt, the kit's <c>leaderboard_rows</c> bakes digits), medals priced with the
    /// <c>medal_purple</c> coin, the fight result on <c>banner_victory / defeat</c>.
    /// </summary>
    public sealed class ArenaScreen : UiScreen
    {
        private int _tab;
        private RectTransform _rail;
        private List<ArenaOpponent> _opponents;
        private ArenaLeaderboard _board;
        private string _error;
        private bool _fighting;

        public override string Title => "Arena";
        /// <summary>No text header: the league banner names the page.</summary>
        public override float HeaderHeight => 0;
        /// <summary>The board nav along the bottom (shared by every main tab).</summary>

        public override void OnShow() => Load();

        private void Load()
        {
            if (!Session.IsReady) return;
            Session.Service.ArenaOpponents(r => { _opponents = r.Ok ? r.Value : null; _error = r.Ok ? null : r.Error; Rebuild(); });
            Session.Service.ArenaLeaderboard(r => { _board = r.Ok ? r.Value : null; if (!r.Ok) _error = r.Error; Rebuild(); });
        }

        protected override void Build(RectTransform body)
        {
            var a = State.Arena;
            var leagues = Content.Arena.Leagues;
            string league = a.League >= 0 && a.League < leagues.Count ? leagues[a.League].Name : "League " + a.League;
            KitMeta.TitleBanner(body, KitRun.Boss, league, Mathf.Min(900, ContentWidth(body)), "LeagueBanner", 50);
            // the league's numbers on the shared stats sheet (owner 2026-12-02: the old card overlapped and ran out of its frame)
            var stats = new List<StatsRow>
            {
                StatsSheet.Row(KitMeta.Icon("trophy"), "Points", a.Points + "", "best " + a.BestPoints, "Stat:Points"),
                StatsSheet.Row(KitMeta.Icon("attack"), "This week", a.WeekWins + " W / " + a.WeekLosses + " L", null, "Stat:Week"),
            };
            StatsSheet.Build(body, league, stats, name: "LeagueInfo", valueWidth: 260);

            // the tabs as the side rail (owner playtest 2026-12-02)
            var tabs = new List<SideTabs.Tab>
            {
                new SideTabs.Tab("0", "Fight", SideTabs.Icon("icon_arena", "attack")),
                new SideTabs.Tab("1", "Ranking", SideTabs.Icon("icon_leaderboard", "leaderboard")),
                new SideTabs.Tab("2", "Medals", SideTabs.Icon("icon_arena_medals", "shop")),
                new SideTabs.Tab("3", "Rewards", SideTabs.Icon("icon_rewards", "gift")), // its own tab (owner 2026-12-03)
            };
            _rail = SideTabs.Build(Root, body, tabs, _tab.ToString(), id => { _tab = int.Parse(id); Rebuild(); }, _rail);
            if (_tab == 2) { MedalShop(body); return; }
            if (_error != null) Ui.Label(body, Fmt.Humanize(_error), Theme.FontSmall, Theme.Bad);
            if (_tab == 3) { WeeklyRewards(body); return; }
            if (_tab == 0) Opponents(body); else Board(body);
            Ui.Button(body, "Refresh", Load);
        }

        private void Opponents(RectTransform body)
        {
            if (_opponents == null) { Note(body, "Loading…"); return; }
            if (_opponents.Count == 0) Note(body, "No opponents found yet.");
            bool tickets = State.Wallet.Get(Currencies.ArenaTickets) > 0;
            foreach (var o in _opponents)
            {
                var opp = o;
                var row = Ui.Row(body, 132, 14, Theme.Panel, 12);
                row.name = "Opponent:" + opp.PlayerId;
                KitMeta.Skin(row, Kit3Art.Panels + "frame_blue", new Vector4(34, 20, 30, 20));
                row.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
                Avatar(row, opp.PlayerId, 86);
                Ui.Label(row, Fmt.PlayerName(opp.DisplayName) + "\n<size=22>" + opp.Points + " pts · power " + Fmt.Num(opp.Power) + "</size>", Theme.FontNormal);
                Ui.Button(row, "Fight", () => Fight(opp), Theme.ValenceColor(Valence.Enemy), 200, 80, tickets && !_fighting);
            }
        }

        private void Fight(ArenaOpponent opp)
        {
            _fighting = true;
            Session.Service.ArenaFight(opp.PlayerId, r =>
            {
                _fighting = false;
                if (!r.Ok) { Session.Error(Fmt.Humanize(r.Error)); Rebuild(); return; }
                var o = r.Value;
                void Result() => Modal(o.Won ? "Victory!" : "Defeat", b =>
                {
                    KitMeta.TitleBanner(b, o.Won ? KitRun.Success : KitRun.NoLuck, o.Won ? "VICTORY" : "DEFEAT", 620, "ResultBanner", 44);
                    Ui.Label(b, "vs " + Fmt.PlayerName(o.Opponent?.DisplayName ?? opp.DisplayName), Theme.FontNormal, Theme.Text, TextAnchor.MiddleCenter);
                    Ui.Label(b, (o.PointsDelta >= 0 ? "+" : "") + o.PointsDelta + " points → " + o.Points, Theme.FontLarge, o.Won ? Theme.Good : Theme.Bad, TextAnchor.MiddleCenter);
                });
                Load();
                // the duel plays on the Star Arena first (owner 2026-12-03), then the result
                if (o.Log != null && o.Log.Fighters != null && o.Log.Fighters.Count > 0)
                {
                    var playback = new BattlePlaybackScreen(o.Log, ArenaSkills(o.Log)) { Closed = Result };
                    App.Router.Push(playback);
                }
                else Result();
            });
        }

        /// <summary>MS4: an opponent avatar — a round portrait tinted per player (placeholder until player avatars exist).</summary>
        public static void Avatar(Transform row, string playerId, float size)
        {
            int h = 17;
            foreach (char ch in playerId ?? "") h = h * 31 + ch;
            var tint = Color.HSVToRGB((h & 0x7fffffff) % 360 / 360f, 0.45f, 0.95f);
            var disc = Ui.Dot(row, Color.Lerp(tint, Theme.PanelAlt, 0.6f), size, "Avatar");
            var face = SummonKit.Img(disc.transform, World.SummonArt.Icon("avatar"), "Face");
            face.color = tint;
            Ui.Stretch(face.rectTransform, size * 0.1f, size * 0.08f, size * 0.1f, size * 0.12f);
        }

        /// <summary>
        /// The skill strip of a duel (owner 2026-12-03: no run skills here, so the gear, hero and mount skills are listed and light up when
        /// they fire, like run skills): the player's worm's and mount's own skills from the battle.
        /// </summary>
        public static BattleHudContext ArenaSkills(RogueStars.Rules.Systems.BattleResult battle)
        {
            var ctx = new BattleHudContext { Permanent = new List<string>() };
            foreach (var f in battle.Fighters)
                if (f.Side == RogueStars.Rules.Systems.BattleSide.Player && f.Skills != null)
                    foreach (var id in f.Skills) if (!ctx.Permanent.Contains(id)) ctx.Permanent.Add(id);
            ctx.SkillCount = ctx.Permanent.Count;
            return ctx; // no run: the strip opens on the Permanent tab
        }

        /// <summary>Open the weekly rewards tab.</summary>
        public void ShowRewards() { _tab = 3; Rebuild(); }

        /// <summary>Open the arena (medal) shop tab.</summary>
        public void ShowShop() { _tab = 2; Rebuild(); }

        /// <summary>Items of this week already bought (rules: Shop.ItemBuys per weekly period).</summary>
        public static int BoughtThisPeriod(GameState s, ContentDb c, ShopItemDef item, long nowMs)
        {
            long period = item.Period == LimitPeriod.Daily ? MetaTime.DayIndex(c, nowMs) : item.Period == LimitPeriod.Weekly ? MetaTime.WeekIndex(c, nowMs) : 0;
            return s.Shop.ItemBuys.TryGetValue(item.Id, out var pc) && pc.Period == period ? pc.Count : 0;
        }

        /// <summary>
        /// Arena shop (owner 2026-12-02: the summon exchanges' structure): the shared exchange cards, three to a row: the Awaken Core,
        /// this week's three Mythics (the same for everyone, rolled at the week's start), the pull currencies, Diamonds, Gear Cores.
        /// </summary>
        private void MedalShop(RectTransform body)
        {
            long week = MetaTime.WeekIndex(Content, Now);
            var reset = Ui.Label(body, "", Theme.FontSmall, Theme.TextDim, TextAnchor.MiddleCenter, "Reset");
            Live(reset, () => "New offers and limits in " + Fmt.Duration(MetaTime.WeekStartMs(Content, week + 1) - Now));
            var items = new List<ShopItemDef>();
            foreach (var it in Content.ShopItems.Values) if (it.Section == ContentDb.ArenaShopSection) items.Add(it);
            int Order(ShopItemDef d) => d.Contents.Exists(r => r.Id == ProgressionCurrencies.PartAwakenCores) ? 0 : d.WeeklyPick ? 1 : 2;
            items.Sort((x, y) => Order(x) != Order(y) ? Order(x).CompareTo(Order(y)) : string.CompareOrdinal(x.Id, y.Id));
            items.RemoveAll(d => d.Contents.Count > 0 && !RewardGate.AnyUsable(State, Content, d.Contents, Now)); // e.g. Awaken Cores before a Mythic part
            if (items.Count == 0) { Note(body, "No arena shop items."); return; }
            var grid = ExchangeCard.Grid(body, ContentWidth(body), out float cell);
            foreach (var item in items)
            {
                var it = item;
                int bought = BoughtThisPeriod(State, Content, it, Now);
                bool soldOut = it.Limit > 0 && bought >= it.Limit;
                var reward = ShopSystem.Contents(State, Content, it, Now)[0];
                var price = ShopSystem.Price(State, Content, it, Now)[0];
                string title = it.WeeklyPick ? "Mythic " + PullReveal.ItemName(reward, Content) : it.Name;
                string limit = it.Limit > 0 ? "Weekly limit " + bought + "/" + it.Limit : "";
                bool can = State.Wallet.CanAfford(price.Currency, price.Amount) && Requirements.IsMet(State, Content, it.Requires, Now);
                ExchangeCard.Build(grid, cell, title, reward, Content, limit, soldOut, price.Amount, price.Currency, can, "ArenaItem:" + it.Id,
                    () => Run(new ShopBuyItem { ItemId = it.Id }, r => RewardSheet.Show(App, title, r)));
            }
        }

        /// <summary>
        /// The weekly rank rewards of the player's league (owner 2026-12-02: "explain weekly rewards somewhere"): one row per rank band
        /// (1, 2-3, 4-10, 11-20, 21-50, 51-100, 101-150) with its rewards as tiles; they arrive by mail when the week ends.
        /// </summary>
        private void WeeklyRewards(RectTransform body)
        {
            var leagues = Content.Arena.Leagues;
            if (leagues.Count == 0) return;
            var l = leagues[Mathf.Clamp(State.Arena.League, 0, leagues.Count - 1)];
            Kit.Ribbon(body, "Weekly rewards").name = "WeeklyRewards";
            Note(body, "By your rank in your group when the week ends; they arrive by mail.");
            int from = 1;
            foreach (var rr in l.RankRewards)
            {
                var card = Kit.Card(body, KitTone.Raised, 16, 6, "Band:" + rr.MaxRank);
                var row = Ui.Row(card, 110, 14, null, 0, "BandRow");
                row.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
                row.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>().childForceExpandWidth = false;
                var band = Kit.Title(row, from == rr.MaxRank ? "#" + from : "#" + from + "–" + rr.MaxRank, 34, Theme.Gold, TextAnchor.MiddleLeft, "Band");
                Ui.Size(band, 170, 110, 0);
                RewardTiles.Row(row, rr.Rewards, Content, State, Now, 96, "BandRewards");
                from = rr.MaxRank + 1;
            }
        }

        /// <summary>The page's content width beside the rail.</summary>
        private float ContentWidth(RectTransform body)
        {
            var vl = body.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
            float pads = vl != null ? vl.padding.left + vl.padding.right : ShopRail.Inset + 24;
            return Mathf.Max(560, BodyFrame.rect.width - pads);
        }

        private void Board(RectTransform body)
        {
            if (_board == null) { Note(body, "Loading…"); return; }
            Note(body, "Week " + _board.Week + " · group " + _board.GroupId + " (" + _board.GroupSize + ") · your rank " + (_board.MyRank > 0 ? "#" + _board.MyRank : "—"));
            foreach (var e in _board.Entries)
            {
                bool me = e.PlayerId == State.PlayerId;
                var row = Ui.Row(body, 84, 10, me ? Theme.Header : Theme.Panel, 12);
                row.name = "Rank:" + e.Rank;
                row.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
                if (me) KitMeta.Skin(row, Kit3Art.Panels + "frame_gold", new Vector4(30, 12, 30, 12));
                string medal = KitMeta.RankMedal(e.Rank);
                var coin = medal != null ? KitMeta.Piece(row, medal, 70, 70, "Medal") : null;
                if (coin != null && coin.sprite == null) { Ui.DestroyGo(coin.gameObject); coin = null; }
                if (coin == null)
                {
                    var rank = Ui.Label(row, "#" + e.Rank, Theme.FontSmall, me ? Theme.Warn : Theme.TextDim);
                    Ui.Size(rank, 100, -1, 0);
                }
                else
                {
                    // the medal is the rank (no "#1" beside it, no baked digits)
                    Ui.Size(coin, 100, 70, 0, 0);
                }
                Avatar(row, e.PlayerId, 52);
                Ui.Label(row, Fmt.PlayerName(e.DisplayName), Theme.FontSmall);
                Ui.Label(row, e.Points + " pts", Theme.FontSmall, Theme.Text, TextAnchor.MiddleRight);
            }
        }
    }
}
