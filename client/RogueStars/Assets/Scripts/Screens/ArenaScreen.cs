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
            KitMeta.TitleBanner(body, KitRun.Boss, league, 900, "LeagueBanner", 50);
            var outer = Card(body, Theme.Header);
            KitMeta.Skin(outer, Kit3Art.Panels + "frame_plain", new Vector4(40, 34, 40, 34));
            var top = Ui.Row(outer, 210, 18, null, 0, "LeagueRow");
            top.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>().childForceExpandWidth = false;
            var rank = KitMeta.Piece(top, KitMeta.LeagueRank(a.League), 176, 206, "LeagueRank");
            if (rank.sprite == null) Ui.DestroyGo(rank.gameObject);
            var card = Ui.Column(top, 0, 0, null, "LeagueInfo");
            Ui.Size(card, -1, -1, 1);
            Ui.Label(card, league, Theme.FontLarge, Theme.Warn);
            KeyValue(card, "Points", a.Points + " (best " + a.BestPoints + ")");
            KeyValue(card, "This week", a.WeekWins + " W / " + a.WeekLosses + " L");
            KeyValue(card, "Tickets", State.Wallet.Get(Currencies.ArenaTickets).ToString());
            KeyValue(outer, "Arena Medals", Fmt.Num(State.Wallet.Get(Currencies.ArenaMedals)) + "  (+" + Content.Arena.MedalsPerWin + " win / +" + Content.Arena.MedalsPerLoss + " loss, weekly rank bonus)",
                Theme.CurrencyColor(Currencies.ArenaMedals));
            if (Debug.isDebugBuild && !Session.IsOnline) Note(outer, "Offline: fighting local bots (power comparison placeholder).").name = "DevHint"; // G7: dev builds only

            // the tabs as the side rail (owner playtest 2026-12-02)
            var tabs = new List<SideTabs.Tab>
            {
                new SideTabs.Tab("0", "Fight", SideTabs.Icon("icon_arena", "attack")),
                new SideTabs.Tab("1", "Ranking", SideTabs.Icon("icon_leaderboard", "leaderboard")),
                new SideTabs.Tab("2", "Medals", SideTabs.Icon("icon_arena_medals", "shop")),
            };
            _rail = SideTabs.Build(BodyFrame, body, tabs, _tab.ToString(), id => { _tab = int.Parse(id); Rebuild(); }, _rail);
            if (_tab == 2) { MedalShop(body); return; }
            if (_error != null) Ui.Label(body, Fmt.Humanize(_error), Theme.FontSmall, Theme.Bad);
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
                Modal(o.Won ? "Victory!" : "Defeat", b =>
                {
                    KitMeta.TitleBanner(b, o.Won ? KitRun.Success : KitRun.NoLuck, o.Won ? "VICTORY" : "DEFEAT", 620, "ResultBanner", 44);
                    Ui.Label(b, "vs " + Fmt.PlayerName(o.Opponent?.DisplayName ?? opp.DisplayName), Theme.FontNormal, Theme.Text, TextAnchor.MiddleCenter);
                    Ui.Label(b, (o.PointsDelta >= 0 ? "+" : "") + o.PointsDelta + " points → " + o.Points, Theme.FontLarge, o.Won ? Theme.Good : Theme.Bad, TextAnchor.MiddleCenter);
                });
                Load();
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

        /// <summary>Open the arena (medal) shop tab.</summary>
        public void ShowShop() { _tab = 2; Rebuild(); }

        /// <summary>Items of this week already bought (rules: Shop.ItemBuys per weekly period).</summary>
        public static int BoughtThisPeriod(GameState s, ContentDb c, ShopItemDef item, long nowMs)
        {
            long period = item.Period == LimitPeriod.Daily ? MetaTime.DayIndex(c, nowMs) : item.Period == LimitPeriod.Weekly ? MetaTime.WeekIndex(c, nowMs) : 0;
            return s.Shop.ItemBuys.TryGetValue(item.Id, out var pc) && pc.Period == period ? pc.Count : 0;
        }

        /// <summary>Arena shop: Arena Medals for Awaken Cores (weekly limit), part tokens, Data and Gear Cores.</summary>
        private void MedalShop(RectTransform body)
        {
            long week = MetaTime.WeekIndex(Content, Now);
            var reset = Ui.Label(body, "", Theme.FontSmall, Theme.TextDim);
            Live(reset, () => "Medals " + Fmt.Num(State.Wallet.Get(Currencies.ArenaMedals)) + " · limits reset in " + Fmt.Duration(MetaTime.WeekStartMs(Content, week + 1) - Now));
            var items = new List<ShopItemDef>();
            foreach (var it in Content.ShopItems.Values) if (it.Section == ContentDb.ArenaShopSection) items.Add(it);
            bool IsCore(ShopItemDef d) => d.Contents.Exists(r => r.Id == ProgressionCurrencies.PartAwakenCores);
            items.Sort((x, y) => IsCore(x) != IsCore(y) ? (IsCore(x) ? -1 : 1) : string.CompareOrdinal(x.Id, y.Id));
            if (items.Count == 0) Note(body, "No arena shop items.");
            items.RemoveAll(d => d.Contents.Count > 0 && !RewardGate.AnyUsable(State, Content, d.Contents, Now)); // e.g. Awaken Cores before a Mythic part
            foreach (var item in items)
            {
                var it = item;
                int bought = BoughtThisPeriod(State, Content, it, Now);
                bool soldOut = it.Limit > 0 && bought >= it.Limit;
                bool core = IsCore(it);
                var row = Ui.Row(body, 110, 10, core ? Color.Lerp(Theme.Warn, Theme.Panel, 0.7f) : Theme.Panel, 12);
                row.name = "ArenaItem:" + it.Id;
                string limit = it.Limit > 0 ? bought + "/" + it.Limit + " this " + (it.Period == LimitPeriod.Weekly ? "week" : it.Period == LimitPeriod.Daily ? "day" : "account") : "no limit";
                Ui.Label(row, it.Name + "\n<size=22>" + Fmt.Rewards(it.Contents, Content, State, Now) + " · " + limit + (core ? " · the endgame part awakening currency" : "") + "</size>", Theme.FontSmall, core ? Theme.Warn : Theme.Text);
                bool ok = !soldOut && State.Wallet.CanAfford(it.Price) && Requirements.IsMet(State, Content, it.Requires, Now);
                var coin = KitMeta.Piece(row, Kit3Art.Banners + "medal_purple", 64, 64, "MedalCoin");
                if (coin.sprite == null) Ui.DestroyGo(coin.gameObject);
                Ui.Button(row, soldOut ? "Sold out" : Fmt.Costs(it.Price, Content), () => Run(new ShopBuyItem { ItemId = it.Id }), Theme.CurrencyColor(Currencies.ArenaMedals), 300, 86, ok, Theme.FontSmall).name = "Buy:" + it.Id;
            }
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
