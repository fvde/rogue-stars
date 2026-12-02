using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using RogueStars.Client.App;
using RogueStars.Client.Services;
using RogueStars.Client.UiKit;
using RogueStars.Client.World;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Screens
{
    /// <summary>
    /// Summon event (docs/design/summon-events.md), one screen with the home's side rail as its pages (owner 2026-12-02: the rail
    /// switches the main page and stays visible, like the Shop): Summon (the featured hero / mount on the shared
    /// <see cref="PullBanner"/> at the Shop's banner size, Luck, 1× / 10× Draw with the event's tickets only, the pull progress),
    /// Exchange (tokens buy the event's offers), Packs, Pass (a free and a premium reward per event day) and Tasks, with their red
    /// "!". The bar shows the event's own pull and exchange currencies. Hero and mount events are separate screens (owner,
    /// 2026-12-01), each with its own entry on the hub.
    /// </summary>
    public sealed class SummonEventScreen : UiScreen
    {
        /// <summary>Skip the card-by-card reveal of draws (kept for the app session).</summary>
        public static bool SkipAnimation;

        public SummonEventType Type = SummonEventType.Hero;

        public const string SummonPage = "summon", ExchangePage = "exchange", PacksPage = "packs", PassPage = "pass", TasksPage = "tasks";
        public static readonly string[] Pages = { SummonPage, ExchangePage, PacksPage, PassPage, TasksPage };
        private string _page = SummonPage;

        public SummonEventScreen() { }
        public SummonEventScreen(SummonEventType type, string page = null) { Type = type; if (page != null) _page = page; }

        /// <summary>The open page (<see cref="Pages"/>).</summary>
        public string Page => _page;

        /// <summary>Opens a page in place: the rail stays, the body shows the page from its top.</summary>
        public void Select(string page)
        {
            if (page == _page || System.Array.IndexOf(Pages, page) < 0) return;
            _page = page;
            Rebuild();
            ScrollToTop();
        }

        public override string Title => "Summon";
        // the Shop's look (owner playtest 2026-12-02: "it looks completely different"): the app's top bar with the event's own
        // currencies, the bottom nav, the Shop rail's size and place, a banner card like the Portal's, the progress track under it
        public override float HeaderHeight => 0;
        protected override string ActiveMainTab => "planet";

        private SummonEventTypeDef Def => Content.SummonType(Type);
        private RectTransform _rail;

        protected override void Build(RectTransform body)
        {
            var def = Def;
            var ev = SummonEventSystem.CurrentEvent(State, Content, Type, Now);
            var prog = SummonEventSystem.Progress(State, Content, Type, Now);
            Rail();
            ShopRail.KeepClear(body);
            _contentW = ContentWidth(body, BodyFrame);
            if (def == null || ev == null) { Note(body, "Summon events start with the Heroes unlock.").name = "NoEvent"; return; }
            switch (_page)
            {
                case ExchangePage: Exchange(body, def, ev, prog); return;
                case PacksPage: Packs(body, def, ev); return;
                case PassPage: Pass(body, def, ev, prog); return;
                case TasksPage: Tasks(body, def); return;
            }
            Part(body, "banner", K(ev.Id, State.Wallet.Get(def.TicketCurrency), SummonEventSystem.Luck(State, Type), SkipAnimation, Owned(ev.FeaturedId)), b => Banner(b, def, ev));
            Part(body, "progress", K(prog?.Pulls ?? 0, prog?.Claimed.Count ?? 0), b => ProgressTrack(b, def, prog));
            var next = SummonEventSystem.NextEvent(State, Content, Type, Now);
            if (next != null)
                Ui.Label(body, "Next: " + Content.SummonEventName(next.FeaturedId, SummonView.FeaturedName(Content, Type, next.FeaturedId)), Theme.FontSmall, Theme.TextDim, TextAnchor.MiddleCenter, "Next");
        }

        /// <summary>The home's rail (the shared <see cref="ScreenRail"/>): the event's pages, the open one raised, their red "!".</summary>
        private void Rail()
        {
            KitV2.RailEntry E(string page, string label, string icon, bool badge) =>
                new KitV2.RailEntry { Name = "Side:" + page, Label = label, Icon = SummonArt.Icon(icon), Badge = badge, Active = page == _page, OnClick = () => Select(page) };
            var entries = new List<KitV2.RailEntry>
            {
                E(SummonPage, "Summon", Type == SummonEventType.Hero ? "hero_ticket" : "mount_ticket", false),
                E(ExchangePage, "Exchange", "exchange", false),
                E(PacksPage, "Packs", "packs", SummonView.PacksBadge(State, Content, Type, Now) > 0),
                E(PassPage, "Pass", "pass", SummonView.PassBadge(State, Content, Type, Now) > 0),
                E(TasksPage, "Tasks", "tasks", SummonView.TaskBadge(State, Content, Type, Now) > 0),
            };
            _rail = ScreenRail.Place(Root, "SideRail", entries, true, _rail); // the one rail primitive
        }

        /// <summary>A page's heading: the event ribbon with its title.</summary>
        private void PageTitle(RectTransform body, string title) => Kit.Ribbon(body, title).name = "PageTitle";

        private string Owned(string id) => OwnedLine(id);

        /// <summary>The event's banner: the shared <see cref="PullBanner"/> with the featured one as the prize, what you own of it, Luck and the ticket pulls.</summary>
        private void Banner(RectTransform b, SummonEventTypeDef def, SummonEventInfo ev)
        {
            string featuredName = SummonView.FeaturedName(Content, Type, ev.FeaturedId);
            int luck = SummonEventSystem.Luck(State, Type), max = SummonEventSystem.LuckMax(Content, Type);
            var spec = new PullBannerSpec
            {
                Title = Content.SummonEventName(ev.FeaturedId, featuredName), TitleName = "EventName",
                TimeLeft = () => SummonView.TimeLeft(ev.EndMs, Now), TimeName = "TimeLeft",
                OnInfo = Info, InfoName = "LuckInfo",
                Note = featuredName + " · " + OwnedLine(ev.FeaturedId),
                ProgressFill = max > 0 ? (float)luck / max : 0, ProgressLabel = "Luck " + luck + "/" + max,
            };
            spec.Items.Add(new PullBannerItem
            {
                Kind = Type == SummonEventType.Hero ? RewardKinds.Hero : RewardKinds.Mount, Id = ev.FeaturedId, Name = featuredName, Tier = Rarity.Mythic,
                Art = SummonArt.Featured(Type, ev.FeaturedId),
            });
            // the event's pull currency only ("1 ×" / "10 ×"); short = disabled (never Diamonds)
            foreach (int n in new[] { 1, 10 })
            {
                int count = n;
                bool can = SummonView.PaysWithTickets(State, def, count);
                spec.Buttons.Add(new PullBannerButton { Caption = n + " ×", Icon = def.TicketCurrency, Face = can ? Theme.Accent : Theme.Button, Can = can, Name = "Draw:" + n, OnClick = () => Pull(count, ev.Id) });
            }
            // the shared banner exactly as wide as the progress below it (owner 2026-12-02); no Skip animation label
            PullBanner.Build(b, App, spec, _contentW, BannerHeight, "EventCard");
        }

        /// <summary>Height of the event's banner (its single featured item fills the stage).</summary>
        public const float BannerHeight = 900;

        /// <summary>The page's content width (the body beside the rail, minus its paddings): the banner and the progress share it.</summary>
        private float _contentW = 820;

        private static float ContentWidth(RectTransform body, RectTransform frame)
        {
            var vl = body.GetComponent<VerticalLayoutGroup>();
            float pads = vl != null ? vl.padding.left + vl.padding.right : ShopRail.Inset + 24;
            return Mathf.Max(560, frame.rect.width - pads);
        }

        /// <summary>Milestones per row of the progress snake; the size of a row and of its reward tile.</summary>
        public const int SnakeColumns = 4;
        public const float SnakeRow = 210, SnakeTile = 124, SnakeLine = 14;

        /// <summary>
        /// The pull progress (owner 2026-12-02: downwards, now there is room): the event's pull milestones on a snake line, left to right,
        /// then right to left on the next row, each its reward tile (a tap: its tooltip; a ready one claims) with its pull count under
        /// it; the line fills as the pulls come in. The last (300) is another copy of the featured one.
        /// </summary>
        private void ProgressTrack(RectTransform b, SummonEventTypeDef def, SummonEventProgress prog)
        {
            int pulls = prog?.Pulls ?? 0;
            Kit.Ribbon(b, "Pull progress · " + pulls + " pulls").name = "ProgressRibbon";
            int n = def.Milestones.Count, rows = (n + SnakeColumns - 1) / SnakeColumns;
            float w = _contentW, cellW = w / SnakeColumns;
            var area = Ui.Rect(b, "Track");
            Ui.Size(area, w, rows * SnakeRow + 10, 0, 0);
            Vector2 Center(int i)
            {
                int r = i / SnakeColumns, c = i % SnakeColumns;
                if (r % 2 == 1) c = SnakeColumns - 1 - c;
                return new Vector2((c + 0.5f) * cellW, -(r * SnakeRow + SnakeTile / 2 + 16));
            }
            var lines = Ui.Rect(area, "Line");
            Ui.Stretch(lines);
            // the line between steps, under the tiles: the dark track and its fill (done green, the open step part blue)
            int prev = 0;
            for (int i = 0; i < n; i++)
            {
                var m = def.Milestones[i];
                float fill = m.Pulls <= prev ? 1 : Mathf.Clamp01((float)(pulls - prev) / (m.Pulls - prev));
                if (i > 0) Segment(lines, Center(i - 1), Center(i), fill, "Seg:" + m.Pulls);
                prev = m.Pulls;
            }
            for (int i = 0; i < n; i++)
            {
                var m = def.Milestones[i];
                var reward = SummonEventSystem.Resolve(m.Rewards[0], prog?.FeaturedId);
                bool claimed = prog != null && prog.Claimed.Contains(SummonEventSystem.MilestoneKey(m.Pulls));
                bool ready = SummonEventSystem.MilestoneClaimable(prog, m);
                var col = Ui.Rect(area, "Milestone:" + m.Pulls);
                col.anchorMin = col.anchorMax = new Vector2(0, 1); col.pivot = new Vector2(0.5f, 0.5f);
                col.sizeDelta = new Vector2(cellW, SnakeRow); col.anchoredPosition = Center(i) + new Vector2(0, -(SnakeRow / 2 - SnakeTile / 2 - 16));
                var t = RewardTiles.Tile(col, reward, Content, SnakeTile, claimed ? "claimed" : ready ? "ready" : "open");
                t.anchorMin = t.anchorMax = new Vector2(0.5f, 1); t.pivot = new Vector2(0.5f, 1); t.anchoredPosition = new Vector2(0, -16);
                if (ready)
                {
                    var btn = t.GetComponent<Button>();
                    btn.onClick.RemoveAllListeners();
                    int pullsAt = m.Pulls;
                    btn.onClick.AddListener(() => Run(new SummonMilestoneClaim { EventType = Type, Pulls = pullsAt }, r => RewardSheet.Show(App, pullsAt + " pulls", r)));
                    KitV2.Badge(t, "Ready");
                }
                bool last = i == n - 1;
                var label = KitLabel.Label(col, m.Pulls + (last ? " · copy!" : ""), 24, ready ? Theme.Good : pulls >= m.Pulls ? Theme.Gold : Color.white, TextAlignmentOptions.Center, false, KitLabelStyle.Outlined, "Pulls", false);
                var lr = label.rectTransform;
                lr.anchorMin = lr.anchorMax = new Vector2(0.5f, 1); lr.pivot = new Vector2(0.5f, 1);
                lr.sizeDelta = new Vector2(cellW, 34); lr.anchoredPosition = new Vector2(0, -(16 + SnakeTile + 8));
            }
        }

        /// <summary>One piece of the snake line from <paramref name="a"/> to <paramref name="b"/> (straight: same row or one row down), filled to <paramref name="fill"/>.</summary>
        private static void Segment(RectTransform parent, Vector2 a, Vector2 b, float fill, string name)
        {
            var track = Ui.Rect(parent, name);
            track.anchorMin = track.anchorMax = new Vector2(0, 1);
            bool vertical = Mathf.Abs(a.x - b.x) < 1;
            float len = vertical ? Mathf.Abs(a.y - b.y) : Mathf.Abs(a.x - b.x);
            track.pivot = new Vector2(0, 0.5f);
            track.sizeDelta = new Vector2(len, SnakeLine);
            track.anchoredPosition = a;
            // point it from a towards b
            float angle = vertical ? (b.y < a.y ? -90 : 90) : (b.x < a.x ? 180 : 0);
            track.localRotation = Quaternion.Euler(0, 0, angle);
            var bg = track.gameObject.AddComponent<Image>();
            bg.raycastTarget = false;
            UiShapes.Round(bg, SnakeLine / 2);
            bg.color = Theme.Hex(0x2B2847);
            if (fill <= 0) return;
            var f = Ui.Rect(track, "Fill");
            f.anchorMin = Vector2.zero; f.anchorMax = new Vector2(fill, 1); f.offsetMin = f.offsetMax = Vector2.zero;
            var fi = f.gameObject.AddComponent<Image>();
            fi.raycastTarget = false;
            UiShapes.Round(fi, SnakeLine / 2);
            fi.color = fill >= 1 ? Theme.Good : Theme.Blue;
        }

        private string OwnedLine(string id)
        {
            if (Type == SummonEventType.Hero)
            {
                var h = HeroSystem.Get(State, id);
                return h == null ? "Not in your crew yet" : "Yours · " + Fmt.Stars(h.Stars);
            }
            var m = MountSystem.Get(State, id);
            return m == null ? "Not in your hangar yet" : "Yours · " + Fmt.Stars(m.Stars) + (m.Awaken > 0 ? " · Awakened " + m.Awaken : "");
        }

        /// <summary>"1 Crest" / "10 Crests" (the event type's pull currency).</summary>
        public static string TicketCost(long n, string currency) => Fmt.Amount(n, currency);

        public void Pull(int count, string eventId)
        {
            Run(new SummonPull { EventType = Type, Count = count, EventId = eventId }, r =>
            {
                if (!r.Ok) return;
                var result = r.Payload as SummonPullResult ?? (r.Payload as JToken)?.ToObject<SummonPullResult>(ClientJson.WireSerializer);
                if (result != null) Reveal(result);
            });
        }

        // ---- draw result ------------------------------------------------------------------------------------------

        /// <summary>
        /// The draw result through the shared pull reveal (SG1): one card per pull (rarity frame, art, amount, NEW ribbon,
        /// "+50 SHARDS" / FEATURED badge), the Luck line, OK and Draw ×1 / ×10 again. Skip Animation opens it in the end state.
        /// </summary>
        public UiModal Reveal(SummonPullResult result)
        {
            var def = Def;
            var o = new RevealOptions
            {
                Title = result.Items.Count > 1 ? "Summon ×" + result.Items.Count : "Summon",
                Name = "SummonResult",
                Skip = SkipAnimation,
                Chamber = true, // the Portal's pull animation (owner playtest 2026-12-02): the featured one is the Mythic
                Accent = SummonArt.Accent(Type),
                InfoName = "LuckAfter",
                Info = (result.LuckTriggered ? "Luck full — guaranteed! · " : "") + "Luck " + result.Luck + "/" + result.LuckMax
                    + "   +" + Fmt.Pay(result.Tokens, def?.TokenCurrency),
            };
            if (def != null)
            {
                foreach (int n in new[] { 1, 10 })
                {
                    int count = n;
                    o.Again.Add(new RevealAction
                    {
                        Caption = n + " ×", Name = "Again:" + n, Plain = true,
                        Icon = def.TicketCurrency,
                        Cost = TicketCost(count == 10 ? def.Gacha.TokenCost10 : def.Gacha.TokenCost1, def.TicketCurrency),
                        Can = SummonView.PaysWithTickets(State, def, count),
                        Face = SummonKit.Lime,
                        OnClick = () => Pull(count, result.EventId),
                    });
                }
            }
            return PullReveal.Show(App.ModalLayer, PullReveal.FromSummon(result, Content), o);
        }

        // ---- luck info ------------------------------------------------------------------------------------------------

        /// <summary>The "?": Luck (the pity) and its rule, the odds of every tier.</summary>
        private void Info()
        {
            var def = Def;
            Modal("Luck", b =>
            {
                int max = SummonEventSystem.LuckMax(Content, Type);
                Ui.Label(b, "Every draw adds 1 Luck. The featured " + SummonView.TypeNoun(Type) + " drops at a flat 1.2% per draw; when Luck reaches "
                    + max + ", that draw is the featured " + SummonView.TypeNoun(Type) + ". Luck is fixed: nothing else changes the odds. It is kept until the next "
                    + SummonView.TypeNoun(Type) + " summon event, so you can save up across events.", Theme.FontSmall, Theme.Text).name = "LuckRuleText";
                long batch = Content.ShardStars.BatchShards;
                Ui.Label(b, "A drop is " + batch + " shards of the featured " + SummonView.TypeNoun(Type) + ": the first unlocks it, then shards raise its stars (up to "
                    + Content.ShardStars.MaxStars + "★, " + Fmt.Num(Content.ShardStars.TotalTo(Content.ShardStars.MaxStars)) + " shards in all).", Theme.FontSmall, Theme.Text);
                if (def == null) return;
                double total = 0;
                foreach (var t in def.Gacha.Tiers) total += t.Weight;
                foreach (var t in def.Gacha.Tiers)
                {
                    var names = new List<string>();
                    foreach (var e in t.Pool)
                    {
                        if (names.Count >= 3) { names.Add("…"); break; }
                        var ev = SummonEventSystem.CurrentEvent(State, Content, Type, Now);
                        names.Add(SummonView.RewardName(SummonEventSystem.Resolve(new Reward(e.Kind, e.Id, e.Amount), ev?.FeaturedId), Content));
                    }
                    Ui.Label(b, t.Tier + " " + Fmt.Odds(t.Weight / total * 100) + ": " + string.Join(", ", names), 22, Theme.RarityColor(t.Tier));
                }
                if (def.Gacha.TenPullGuarantee) Note(b, "10× Draw: at least one " + def.Gacha.TenPullMinTier + " or better.");
            });
        }

        // ---- exchange ------------------------------------------------------------------------------------------------

        /// <summary>
        /// The exchange page: the type's exchange tokens (earned per draw, kept between events) buy the event's offers, each limited per
        /// event; one reward tile per offer with its price.
        /// </summary>
        private void Exchange(RectTransform body, SummonEventTypeDef def, SummonEventInfo ev, SummonEventProgress prog)
        {
            PageTitle(body, "Exchange");
            var grid = ExchangeCard.Grid(body, _contentW, out float cell); // the shared exchange card (the Arena's medal shop uses it too)
            foreach (var x in def.Exchange)
            {
                var item = x;
                var reward = SummonEventSystem.ExchangeReward(State, Content, item, ev.FeaturedId, ev.Id);
                int bought = SummonEventSystem.ExchangeBought(prog, item.Id);
                bool soldOut = item.EventLimit > 0 && bought >= item.EventLimit;
                bool afford = State.Wallet.Get(def.TokenCurrency) >= item.Price;
                ExchangeCard.Build(grid, cell, ExchangeTitle(item, reward), reward, Content, SummonView.LimitText(prog, item), soldOut, item.Price, def.TokenCurrency, afford,
                    "Item:" + item.Id, () => Run(new SummonExchangeBuy { EventType = Type, ItemId = item.Id }, r => RewardSheet.Show(App, item.Name, r)));
            }
        }

        private string ExchangeTitle(SummonExchangeItemDef item, Reward reward) =>
            reward.Kind == RewardKinds.HeroShards || (reward.Kind == RewardKinds.Currency && reward.Id.StartsWith("shards_"))
                ? Fmt.CurrencyName(reward.Kind == RewardKinds.HeroShards ? Currencies.HeroShards(reward.Id) : reward.Id, Content)
                : reward.Kind == RewardKinds.Alien || reward.Kind == RewardKinds.Blueprint || reward.Kind == RewardKinds.Part
                    ? "Mythic " + PullReveal.ItemName(reward, Content) // this event's pick, the same for every player
                    : reward.Kind == RewardKinds.Currency ? Fmt.CurrencyName(reward.Id, Content) // the currency's real name ("Saddles", not "Event pull")
                    : item.Name;

        // ---- packs --------------------------------------------------------------------------------------------------

        /// <summary>
        /// The packs page (the library's pieces, owner 2026-12-02): one card per pack (the daily ad one first) with its reward tiles, its
        /// daily limit and the shop's price button (the ad icon with the views left for the free one).
        /// </summary>
        private void Packs(RectTransform body, SummonEventTypeDef def, SummonEventInfo ev)
        {
            PageTitle(body, "Event Packs");
            var t = Ui.Label(body, "", Theme.FontSmall, Theme.TextDim, TextAnchor.MiddleCenter, "TimeLeft");
            Live(t, () => SummonView.TimeLeft(ev.EndMs, Now));
            var ad = Content.AdPlacement(def.AdPlacementId);
            if (ad != null)
            {
                int left = ShopSystem.AdViewsLeft(State, Content, ad.Id, Now);
                PackCard(body, ad.Name, ad.Rewards, "Daily limit " + (ad.DailyCap - left) + "/" + ad.DailyCap, row =>
                {
                    if (Session.IsAdPending(ad.Id)) { ShopScreen.AdPending(row); return; } // T51
                    var btn = PullRevealPlayer.FitButton(row, Session.NoAds ? "Claim" : "", Session.NoAds ? null : "ad", Theme.Good, left > 0, "Pack:" + ad.Id,
                        () => Session.WatchAd(ad.Id, _ => Rebuild()), RightColumn);
                    if (left > 0) Kit.NotifyDot(btn.transform, count: left);
                });
            }
            foreach (var id in def.PackProductIds)
            {
                var p = Content.Product(id);
                if (p == null) continue;
                string block = ShopSystem.PurchaseBlockReason(State, Content, p, Now);
                PackCard(body, p.Name, p.Contents, "Daily limit " + ShopSystem.DailyPurchaseCount(State, Content, p.Id, Now) + "/" + p.DailyLimit, row =>
                {
                    if (!Session.IsOffered(p.Id)) KitShop.PriceButton(row, KitShop.Coins, "Soon", null, null, RightColumn, 90, false, "ComingSoon:" + p.Id);
                    else if (Session.PendingPayments.Contains(p.Id)) KitShop.PriceButton(row, KitShop.Coins, "Pending", null, null, RightColumn, 90, false, "Pending:" + p.Id); // T52
                    else KitShop.PriceButton(row, KitShop.Diamonds, Fmt.Price(p.PriceUsdCents), null, () => Session.Purchase(p.Id, _ => Rebuild()), RightColumn, 90, block == null, "Pack:" + p.Id);
                });
            }
        }

        /// <summary>Width of a card's right column (its button) on the event pages.</summary>
        private const float RightColumn = 230;

        /// <summary>A pack: the library card, its title, its reward tiles, and on the right its limit over its button.</summary>
        private void PackCard(RectTransform body, string title, List<Reward> rewards, string limit, System.Action<RectTransform> button)
        {
            var card = Kit.Card(body, KitTone.Raised, 24, 8, "Card:" + title);
            var head = KitLabel.Label(card, title, 34, Color.white, TMPro.TextAlignmentOptions.MidlineLeft, true, KitLabelStyle.Outlined, "Title", false);
            head.textWrappingMode = TMPro.TextWrappingModes.Normal;
            var row = Ui.Row(card, 140, 14, null, 0, "PackRow");
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
            foreach (var r in rewards) RewardTiles.Tile(row, r, Content, 120);
            Ui.Size(Ui.Rect(row, "Spacer"), -1, 10, 1);
            var col = Ui.Column(row, 6, 0, null, "Buy");
            col.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            Ui.Size(col, RightColumn, 140, 0);
            Ui.Label(col, limit, 22, Theme.TextDim, TextAnchor.MiddleCenter, "Limit");
            button(col);
        }

        // ---- pass ---------------------------------------------------------------------------------------------------

        /// <summary>
        /// The pass page (the library's pieces): one card per event day with its free and its premium rewards as reward tiles (a tap on
        /// a reachable one claims it); Claim all and the premium button on top. A day unlocks at every reset of the event.
        /// </summary>
        private void Pass(RectTransform body, SummonEventTypeDef def, SummonEventInfo ev, SummonEventProgress prog)
        {
            PageTitle(body, def.Name + " Pass");
            var count = Ui.Label(body, "", Theme.FontSmall, Theme.TextDim, TextAnchor.MiddleCenter, "Countdown");
            Live(count, () => { string n = SummonView.NextPassDay(State, Content, Type, Now); return n.Length > 0 ? n : SummonView.TimeLeft(ev.EndMs, Now); });
            var actions = Ui.Row(body, 96, 16, null, 0, "PassActions");
            bool any = SummonEventSystem.ClaimablePassDays(State, Content, Type, Now) > 0;
            var all = Kit.Button(actions, "Claim all", () => Run(new SummonPassClaimAll { EventType = Type }), KitButtonColor.Positive, -1, 90, any);
            all.name = "ClaimAll";
            if (any) KitV2.Badge((RectTransform)all.transform, "Todo");
            if (prog != null && !prog.PassPremium)
            {
                var p = Content.Product(def.PassProductId);
                if (p != null)
                {
                    if (!Session.IsOffered(p.Id)) KitShop.PriceButton(actions, KitShop.Coins, "Premium: soon", null, null, -1, 90, false, "ComingSoon:" + p.Id);
                    else if (Session.PendingPayments.Contains(p.Id)) KitShop.PriceButton(actions, KitShop.Coins, "Pending", null, null, -1, 90, false, "Pending:" + p.Id); // T52
                    else KitShop.PriceButton(actions, KitShop.Diamonds, "Premium " + Fmt.Price(p.PriceUsdCents), null, () => Session.Purchase(p.Id), -1, 90,
                        ShopSystem.PurchaseBlockReason(State, Content, p, Now) == null, "BuyPremium");
                }
            }
            int unlocked = SummonEventSystem.PassDaysUnlocked(State, Content, Type, Now);
            bool premium = prog != null && prog.PassPremium;
            // the columns' heads once over the days (owner 2026-12-02: the page was redone: no label per row, nothing stretched)
            var heads = PassRow(body, 48, "PassHeads");
            Ui.Size(Ui.Rect(heads, "DaySpace"), PassBadge, 10, 0);
            Ui.Size(Ui.Label(heads, "Free", 26, Theme.TextDim, TextAnchor.MiddleCenter, "FreeHead").rectTransform, -1, 48, 1);
            Ui.Size(Ui.Rect(heads, "DividerSpace"), PassDivider, 10, 0);
            Ui.Size(Ui.Label(heads, "Premium", 26, Theme.Gold, TextAnchor.MiddleCenter, "PremiumHead").rectTransform, -1, 48, 1);
            foreach (var d in def.Pass)
            {
                var day = d;
                bool open = day.Day <= unlocked;
                // one compact card style for every day (the raised frame's rim made the open days twice as tall); an open day is lit
                var card = Kit.Card(body, KitTone.Well, 16, 0, "Day:" + day.Day);
                if (open && card.TryGetComponent<Image>(out var ci)) ci.color = Color.Lerp(ci.color, Theme.Accent, 0.25f);
                var row = PassRow(card, PassTile + 24, "DayRow");
                // the day's number in a hex badge of fixed size, centred in its own square (never stretched by the row)
                var holder = Ui.Rect(row, "DayBadge");
                Ui.Size(holder, PassBadge, PassBadge, 0, 0);
                var hex = KitMeta.Hex(holder, null, PassBadge * 0.86f, null, "Hex");
                hex.anchorMin = hex.anchorMax = hex.pivot = new Vector2(0.5f, 0.5f);
                hex.sizeDelta = new Vector2(PassBadge * 0.86f, PassBadge * 0.86f * 0.875f);
                hex.anchoredPosition = Vector2.zero;
                var bt = Kit.Title(hex, day.Day.ToString(), 38, open ? Color.white : Theme.TextDim, TextAnchor.MiddleCenter, "Number");
                Ui.Stretch(bt.rectTransform);
                PassTrack(row, day, false, unlocked, prog, true);
                var div = Ui.Panel(row, new Color(1, 1, 1, 0.12f), "Divider");
                Ui.Size(div.rectTransform, PassDivider, PassTile, 0, 0);
                PassTrack(row, day, true, unlocked, prog, premium);
            }
        }

        /// <summary>The pass page's sizes: the reward tiles, the day badge's square, the divider between free and premium.</summary>
        public const float PassTile = 104, PassBadge = 96, PassDivider = 4;

        /// <summary>A row of the pass page: children keep their own height (never stretched), centred vertically.</summary>
        private static RectTransform PassRow(Transform parent, float height, string name)
        {
            var row = Ui.Row(parent, height, 14, null, 0, name);
            var h = row.GetComponent<HorizontalLayoutGroup>();
            h.childForceExpandWidth = false; h.childForceExpandHeight = false; h.childAlignment = TextAnchor.MiddleLeft;
            return row;
        }

        /// <summary>One side of a pass day: its reward tiles centred in its half (premium on a gold wash); a tap on a reachable tile claims it.</summary>
        private void PassTrack(RectTransform row, SummonPassDayDef day, bool premiumTrack, int unlocked, SummonEventProgress prog, bool owned)
        {
            var tiles = PassRow(row, PassTile + 12, (premiumTrack ? "Premium:" : "Free:") + day.Day);
            Ui.Size(tiles, -1, PassTile + 12, 1);
            var h = tiles.GetComponent<HorizontalLayoutGroup>();
            h.childAlignment = TextAnchor.MiddleCenter; h.spacing = 10;
            if (premiumTrack) UiShapes.Round(tiles.gameObject.AddComponent<Image>(), 18).color = new Color(Theme.Gold.r, Theme.Gold.g, Theme.Gold.b, 0.12f);
            bool claimed = prog != null && prog.Claimed.Contains(SummonEventSystem.PassKey(day.Day, premiumTrack));
            bool open = day.Day <= unlocked && owned;
            foreach (var r in premiumTrack ? day.Premium : day.Free)
            {
                var tile = RewardTiles.Tile(tiles, SummonEventSystem.Resolve(r, prog?.FeaturedId), Content, PassTile, claimed ? "claimed" : open ? "ready" : "locked");
                if (!open || claimed) continue;
                int dd = day.Day;
                if (tile.TryGetComponent<Button>(out var b)) { b.onClick.RemoveAllListeners(); b.onClick.AddListener(() => Run(new SummonPassClaim { EventType = Type, Day = dd, Premium = premiumTrack })); }
                KitV2.Badge(tile, "Ready");
            }
        }

        // ---- tasks --------------------------------------------------------------------------------------------------

        /// <summary>The tasks page: the event's tasks as the daily quests' rows (<see cref="QuestRow"/>): the reward tile, the task over its bar, Claim / GO; Claim all.</summary>
        private void Tasks(RectTransform body, SummonEventTypeDef def)
        {
            PageTitle(body, "Tasks");
            var all = Kit.Button(body, "Claim all completed", () => Run(new SummonTaskClaimAll { EventType = Type }), KitButtonColor.Positive, -1, Theme.ButtonHeight,
                SummonEventSystem.ClaimableTasks(State, Content, Type, Now) > 0);
            all.name = "ClaimAll";
            foreach (var st in SummonEventSystem.Tasks(State, Content, Type, Now))
            {
                var s = st;
                var line = def.Tasks.Find(l => l.Id == s.LineId);
                QuestRow.Build(body, "Task:" + s.LineId, left => RewardTiles.Tile(left, s.Reward, Content, 112, s.Done ? "claimed" : "open"),
                    s.Text, s.Progress, s.Target, null, s.Done, s.Claimable,
                    s.Claimable ? "Claim" : "GO",
                    () => { if (s.Claimable) Run(new SummonTaskClaim { EventType = Type, LineId = s.LineId }); else App.Open(SummonView.GoScreen(line)); },
                    true, (s.Claimable ? "Claim:" : "Go:") + s.LineId);
            }
        }
    }
}
