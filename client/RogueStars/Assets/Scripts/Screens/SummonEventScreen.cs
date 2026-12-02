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
            // the shared banner at the Shop's banner size (owner 2026-12-02: "banners not sized correctly"), centred in the page
            var holder = Ui.Row(b, ShopScreen.CardHeight, 0, null, 0, "BannerRow");
            var hl = holder.GetComponent<HorizontalLayoutGroup>();
            hl.childAlignment = TextAnchor.MiddleCenter; hl.childForceExpandWidth = false; hl.childControlWidth = false; hl.childControlHeight = false;
            PullBanner.Build(holder, App, spec, ShopScreen.CardWidth, ShopScreen.CardHeight, "EventCard");
            // Skip animation under the banner (it sat on the frame's bottom ornament)
            var skip = Ui.Button(b, SkipAnimation ? "✓ Skip animation" : "Skip animation", () => { SkipAnimation = !SkipAnimation; Rebuild(); }, new Color(0, 0, 0, 0), -1, 56, true, 26);
            skip.name = "SkipAnimation";
        }

        /// <summary>
        /// The pull progress (owner playtest 2026-12-02): this event's pulls from 10 to 300 in a strip that scrolls sideways (snapping),
        /// each step its reward tile (a tap: its tooltip; a ready one claims) with its count; 300 = another copy of the featured one.
        /// </summary>
        private void ProgressTrack(RectTransform b, SummonEventTypeDef def, SummonEventProgress prog)
        {
            int pulls = prog?.Pulls ?? 0;
            Kit.Ribbon(b, "Pull progress · " + pulls + " pulls").name = "ProgressRibbon";
            const float cell = 150, gap = 10, tile = 120;
            var view = Ui.Rect(b, "Track");
            Ui.Size(view, -1, 210, 1, 0);
            view.gameObject.AddComponent<RectMask2D>();
            var strip = Ui.Rect(view, "Strip");
            strip.anchorMin = new Vector2(0, 0); strip.anchorMax = new Vector2(0, 1); strip.pivot = new Vector2(0, 0.5f);
            var hl = strip.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = gap; hl.childControlWidth = false; hl.childControlHeight = false; hl.childForceExpandWidth = false; hl.childAlignment = TextAnchor.MiddleLeft;
            hl.padding = new RectOffset(10, 10, 0, 0);
            strip.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            var sr = view.gameObject.AddComponent<LockedScrollRect>();
            sr.content = strip; sr.viewport = view; sr.horizontal = true; sr.vertical = false; sr.movementType = ScrollRect.MovementType.Clamped;
            sr.SnapStep = cell + gap; sr.inertia = false;
            int firstOpen = -1, prev = 0;
            for (int i = 0; i < def.Milestones.Count; i++)
            {
                var m = def.Milestones[i];
                var reward = SummonEventSystem.Resolve(m.Rewards[0], prog?.FeaturedId);
                bool claimed = prog != null && prog.Claimed.Contains(SummonEventSystem.MilestoneKey(m.Pulls));
                bool ready = SummonEventSystem.MilestoneClaimable(prog, m);
                if (firstOpen < 0 && !claimed) firstOpen = i;
                var col = Ui.Rect(strip, "Milestone:" + m.Pulls);
                col.sizeDelta = new Vector2(cell, 200);
                // the segment of the bar up to this step
                float fill = m.Pulls <= prev ? 1 : Mathf.Clamp01((float)(pulls - prev) / (m.Pulls - prev));
                var seg = Kit.ProgressPill(col, fill, ready || claimed ? Theme.Good : Theme.Blue, null, 16);
                seg.Holder.anchorMin = new Vector2(0, 0); seg.Holder.anchorMax = new Vector2(1, 0); seg.Holder.pivot = new Vector2(0.5f, 0);
                seg.Holder.sizeDelta = new Vector2(gap, 16); seg.Holder.anchoredPosition = new Vector2(0, 44);
                prev = m.Pulls;
                var t = RewardTiles.Tile(col, reward, Content, tile, claimed ? "claimed" : ready ? "ready" : "open");
                t.anchorMin = t.anchorMax = new Vector2(0.5f, 1); t.pivot = new Vector2(0.5f, 1); t.anchoredPosition = new Vector2(0, -4);
                if (ready)
                {
                    var btn = t.GetComponent<Button>();
                    btn.onClick.RemoveAllListeners();
                    int pullsAt = m.Pulls;
                    btn.onClick.AddListener(() => Run(new SummonMilestoneClaim { EventType = Type, Pulls = pullsAt }, r => RewardSheet.Show(App, pullsAt + " pulls", r)));
                    KitV2.Badge(t, "Ready");
                }
                var label = KitLabel.Label(col, m.Pulls + (m.Pulls == def.Milestones[def.Milestones.Count - 1].Pulls ? " · copy!" : ""), 24, ready ? Theme.Good : Color.white, TextAlignmentOptions.Center, false, KitLabelStyle.Outlined, "Pulls", false);
                var lr = label.rectTransform;
                lr.anchorMin = new Vector2(0, 0); lr.anchorMax = new Vector2(1, 0); lr.pivot = new Vector2(0.5f, 0);
                lr.sizeDelta = new Vector2(0, 34); lr.anchoredPosition = new Vector2(0, 4);
            }
            // open on the next step to take
            if (firstOpen > 0)
            {
                Canvas.ForceUpdateCanvases();
                strip.anchoredPosition = new Vector2(-Mathf.Max(0, firstOpen - 1) * (cell + gap), 0);
            }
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
            Note(body, Fmt.CurrencyName(def.TokenCurrency, Content) + " come with Rare (10), Epic (20) and Legendary (100) pulls and are kept between events. Limits reset with every event.").name = "TokenRule";
            float cell = Mathf.Floor((Mathf.Max(600, BodyFrame.rect.width - ShopRail.Inset - 48) - 2 * 16) / 3); // three across beside the rail
            var grid = Ui.Grid(body, new Vector2(cell, 420), 3, 16);
            grid.name = "ExchangeGrid";
            foreach (var x in def.Exchange)
            {
                var item = x;
                var reward = SummonEventSystem.ExchangeReward(State, Content, item, ev.FeaturedId, ev.Id);
                int bought = SummonEventSystem.ExchangeBought(prog, item.Id);
                bool soldOut = item.EventLimit > 0 && bought >= item.EventLimit;
                bool afford = State.Wallet.Get(def.TokenCurrency) >= item.Price;
                var card = Ui.Rect(grid, "Item:" + item.Id);
                var frame = card.gameObject.AddComponent<Image>();
                if (!Kit3Art.Apply(frame, Kit3Art.Get(Kit3Art.Panels + "modal_reward"))) frame.color = Theme.PanelAlt;
                var title = KitLabel.Label(card, ExchangeTitle(item, reward), 28, Color.white, TextAlignmentOptions.Center, true, KitLabelStyle.Outlined, "Name", false);
                SummonKit.Place(title.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -44), new Vector2(cell - 56, 56)); // under the frame's top ornament
                title.textWrappingMode = TextWrappingModes.Normal;
                KitLabel.Fit(title, 18);
                var tile = RewardTiles.Tile(card, reward, Content, 150, soldOut ? "claimed" : "open");
                tile.anchorMin = tile.anchorMax = new Vector2(0.5f, 1); tile.pivot = new Vector2(0.5f, 1); tile.anchoredPosition = new Vector2(0, -104);
                var limit = Ui.Label(card, SummonView.LimitText(prog, item), 24, Theme.Cream, TextAnchor.MiddleCenter, "Limit");
                SummonKit.Place(limit, new Vector2(0.5f, 1), new Vector2(0, -262), new Vector2(cell - 20, 34));
                var row = Ui.Rect(card, "BuyRow");
                SummonKit.Place(row, new Vector2(0.5f, 0), new Vector2(0, 24), new Vector2(cell - 30, 100));
                var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>();
                hl.childAlignment = TextAnchor.MiddleCenter; hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = false;
                var buy = PullRevealPlayer.FitButton(row, soldOut ? "Sold out" : Fmt.Num(item.Price), soldOut ? null : def.TokenCurrency, afford && !soldOut ? Theme.Accent : Theme.Button, !soldOut && afford, "Buy:" + item.Id,
                    () => Run(new SummonExchangeBuy { EventType = Type, ItemId = item.Id }, r => RewardSheet.Show(App, item.Name, r)));
                // a wide price ("5000") shrinks to the card instead of running past it
                var ble = buy.GetComponent<LayoutElement>();
                if (ble != null && ble.preferredWidth > cell - 30) buy.transform.localScale = Vector3.one * ((cell - 30) / ble.preferredWidth);
            }
        }

        private string ExchangeTitle(SummonExchangeItemDef item, Reward reward) =>
            reward.Kind == RewardKinds.HeroShards || (reward.Kind == RewardKinds.Currency && reward.Id.StartsWith("shards_"))
                ? Fmt.CurrencyName(reward.Kind == RewardKinds.HeroShards ? Currencies.HeroShards(reward.Id) : reward.Id, Content)
                : reward.Kind == RewardKinds.Alien || reward.Kind == RewardKinds.Blueprint || reward.Kind == RewardKinds.Part
                    ? "Mythic " + PullReveal.ItemName(reward, Content) // this event's pick, the same for every player
                    : item.Name;

        // ---- packs --------------------------------------------------------------------------------------------------

        /// <summary>The packs page: the daily ad ticket and the event's packs, each with its daily limit.</summary>
        private void Packs(RectTransform body, SummonEventTypeDef def, SummonEventInfo ev)
        {
            PageTitle(body, "Event Packs");
            var t = Ui.Label(body, "", Theme.FontSmall, Theme.TextDim, TextAnchor.MiddleCenter, "TimeLeft");
            Live(t, () => SummonView.TimeLeft(ev.EndMs, Now));
            // the daily ad ticket (instant while ads are disabled or with No Ads)
            var ad = Content.AdPlacement(def.AdPlacementId);
            if (ad != null)
            {
                SummonKit.CreamCard(body, ad.Name, out var b);
                int left = ShopSystem.AdViewsLeft(State, Content, ad.Id, Now);
                PackRow(b, ad.Rewards, "Daily limit " + (ad.DailyCap - left) + "/" + ad.DailyCap, row =>
                {
                    if (Session.IsAdPending(ad.Id)) { ShopScreen.AdPending(row); return; } // T51
                    var btn = SummonKit.ActionButton(row, Session.NoAds ? "Free" : "", Session.NoAds ? null : "ad", null,
                        () => Session.WatchAd(ad.Id, _ => Rebuild()), Theme.Hex(0xF2C23C), 240, 96, left > 0, "Pack:" + ad.Id);
                    SummonKit.Badge(btn.transform, left);
                });
            }
            foreach (var id in def.PackProductIds)
            {
                var p = Content.Product(id);
                if (p == null) continue;
                SummonKit.CreamCard(body, p.Name, out var b);
                string block = ShopSystem.PurchaseBlockReason(State, Content, p, Now);
                PackRow(b, p.Contents, "Daily limit " + ShopSystem.DailyPurchaseCount(State, Content, p.Id, Now) + "/" + p.DailyLimit, row =>
                {
                    if (!Session.IsOffered(p.Id)) Ui.Button(row, "Soon", null, Theme.Button, 240, 96, false, 30).name = "ComingSoon:" + p.Id;
                    else if (Session.PendingPayments.Contains(p.Id)) Ui.Button(row, "PENDING", null, Theme.Button, 240, 96, false, 30).name = "Pending:" + p.Id; // T52
                    else SummonKit.ActionButton(row, Fmt.Price(p.PriceUsdCents), null, null, () => Session.Purchase(p.Id, _ => Rebuild()), SummonKit.Lime, 240, 96, block == null, "Pack:" + p.Id);
                });
            }
        }

        private void PackRow(RectTransform body, List<Reward> rewards, string limit, System.Action<RectTransform> button)
        {
            var row = Ui.Row(body, 150, 14, null, 0, "PackRow");
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            foreach (var r in rewards) SummonKit.RewardTile(row, r, 120);
            Ui.Size(Ui.Rect(row, "Spacer"), -1, 10, 1);
            var col = Ui.Column(row, 4, 0, null, "Buy");
            Ui.Size(col, 260, 150, 0);
            Ui.Label(col, limit, 24, SummonKit.Brown, TextAnchor.MiddleCenter, "Limit");
            button(col);
        }

        // ---- pass ---------------------------------------------------------------------------------------------------

        /// <summary>
        /// The pass page: one row per event day, a free and a premium reward each; a day unlocks at every reset of the event. The premium
        /// track is a real-money product ("Soon" while purchases are off); Claim all takes every unlocked reward.
        /// </summary>
        private void Pass(RectTransform body, SummonEventTypeDef def, SummonEventInfo ev, SummonEventProgress prog)
        {
            PageTitle(body, def.Name + " Pass");
            var count = Ui.Label(body, "", Theme.FontSmall, Theme.TextDim, TextAnchor.MiddleCenter, "Countdown");
            Live(count, () => { string n = SummonView.NextPassDay(State, Content, Type, Now); return n.Length > 0 ? n : SummonView.TimeLeft(ev.EndMs, Now); });
            var actions = Ui.Row(body, 100, 16, null, 0, "PassActions");
            bool any = SummonEventSystem.ClaimablePassDays(State, Content, Type, Now) > 0;
            SummonKit.ActionButton(actions, "Claim all", null, null, () => Run(new SummonPassClaimAll { EventType = Type }), SummonKit.Lime, -1, 96, any, "ClaimAll");
            if (prog != null && !prog.PassPremium)
            {
                var p = Content.Product(def.PassProductId);
                if (p != null)
                {
                    if (!Session.IsOffered(p.Id)) Ui.Button(actions, "Premium: soon", null, Theme.Button, -1, 96, false, 30).name = "ComingSoon:" + p.Id;
                    else if (Session.PendingPayments.Contains(p.Id)) Ui.Button(actions, "Premium: PENDING", null, Theme.Button, -1, 96, false, 30).name = "Pending:" + p.Id; // T52
                    else SummonKit.ActionButton(actions, "Premium " + Fmt.Price(p.PriceUsdCents), null, null, () => Session.Purchase(p.Id), Theme.Hex(0xF2C23C), -1, 96,
                        ShopSystem.PurchaseBlockReason(State, Content, p, Now) == null, "BuyPremium");
                }
            }
            var cols = Ui.Row(body, 90, 0, null, 0, "Tracks");
            PassHead(cols, "Free", Theme.Hex(0xBCD8FF), Theme.Hex(0x5A2848));
            Ui.Size(Ui.Rect(cols, "DayHead"), 90, 90, 0);
            PassHead(cols, "Premium", Theme.Hex(0xFFD24A), Theme.Hex(0xC8862C));
            int unlocked = SummonEventSystem.PassDaysUnlocked(State, Content, Type, Now);
            bool premium = prog != null && prog.PassPremium;
            foreach (var d in def.Pass)
            {
                var day = d;
                var row = Ui.Row(body, 180, 0, null, 0, "Day:" + day.Day);
                PassTrack(row, day, false, unlocked, prog, Theme.Hex(0x5A2848));
                var mid = Ui.Rect(row, "DayBadge");
                Ui.Size(mid, 90, 180, 0);
                var badge = Ui.Panel(mid, day.Day <= unlocked ? Theme.Hex(0xF2A93C) : Theme.Hex(0x7A5A3C), "Badge");
                badge.sprite = UiShapes.Circle;
                SummonKit.Place(badge, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(78, 78));
                var bt = SummonKit.Chunky(badge.transform, day.Day.ToString(), 40, Color.white, TextAnchor.MiddleCenter, "Number");
                Ui.Stretch(bt.rectTransform);
                PassTrack(row, day, true, unlocked, prog, Theme.Hex(0xC8862C), premium);
            }
        }

        private static void PassHead(Transform cols, string text, Color face, Color bg)
        {
            var cell = Ui.Panel(cols, bg, "Head:" + text);
            Ui.Size(cell, -1, 90, 1);
            var pill = Ui.RoundPanel(cell.transform, face, 26, "Pill");
            SummonKit.Place(pill, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(240, 70));
            var t = SummonKit.Chunky(pill.transform, text, 36, Color.white, TextAnchor.MiddleCenter, "Label");
            Ui.Stretch(t.rectTransform);
        }

        private void PassTrack(Transform row, SummonPassDayDef day, bool premiumTrack, int unlocked, SummonEventProgress prog, Color bg, bool premiumOwned = true)
        {
            var cell = Ui.Panel(row, bg, (premiumTrack ? "Premium:" : "Free:") + day.Day);
            Ui.Size(cell, -1, 180, 1);
            var tiles = Ui.Row(cell.transform, 130, 10, null, 0, "Tiles");
            Ui.Stretch(tiles, 10, 25, 10, 25);
            var hl = tiles.GetComponent<HorizontalLayoutGroup>();
            hl.childAlignment = TextAnchor.MiddleCenter; hl.childForceExpandWidth = false;
            bool claimed = prog != null && prog.Claimed.Contains(SummonEventSystem.PassKey(day.Day, premiumTrack));
            bool open = day.Day <= unlocked && premiumOwned;
            bool claimable = open && !claimed;
            foreach (var r in premiumTrack ? day.Premium : day.Free)
            {
                var tile = SummonKit.RewardTile(tiles, SummonEventSystem.Resolve(r, prog?.FeaturedId), 120, null, claimed || !open, claimed ? "claimed" : open ? null : "locked");
                if (claimable)
                {
                    var b = tile.gameObject.AddComponent<Button>();
                    int dd = day.Day;
                    b.onClick.AddListener(() => Run(new SummonPassClaim { EventType = Type, Day = dd, Premium = premiumTrack }));
                    UiPulse.On(tile, 0.05f, 1.2f, 1);
                }
            }
        }

        // ---- tasks --------------------------------------------------------------------------------------------------

        /// <summary>The tasks page: the event's tasks with progress, reward and Claim / Go; Claim all.</summary>
        private void Tasks(RectTransform body, SummonEventTypeDef def)
        {
            PageTitle(body, "Tasks");
            Ui.Button(body, "Claim all", () => Run(new SummonTaskClaimAll { EventType = Type }), SummonKit.Lime, -1, 96,
                SummonEventSystem.ClaimableTasks(State, Content, Type, Now) > 0, 34).name = "ClaimAll";
            foreach (var st in SummonEventSystem.Tasks(State, Content, Type, Now))
            {
                var s = st;
                var line = def.Tasks.Find(l => l.Id == s.LineId);
                SummonKit.CreamCard(body, s.Text, out var b);
                Ui.Bar(b, s.Target > 0 ? (float)System.Math.Min(s.Progress, s.Target) / s.Target : 1, SummonKit.Lime,
                    Fmt.Num(System.Math.Min(s.Progress, s.Target)) + "/" + Fmt.Num(s.Target), 44);
                var row = Ui.Row(b, 130, 14, null, 0, "TaskRow");
                row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
                SummonKit.RewardTile(row, s.Reward, 112);
                Ui.Size(Ui.Rect(row, "Spacer"), -1, 10, 1);
                if (s.Done) Ui.Label(row, "Done", Theme.FontNormal, SummonKit.Brown, TextAnchor.MiddleRight, "Done");
                else if (s.Claimable)
                    SummonKit.ActionButton(row, "CLAIM", null, null, () => Run(new SummonTaskClaim { EventType = Type, LineId = s.LineId }), SummonKit.Lime, 220, 96, true, "Claim:" + s.LineId);
                else
                    SummonKit.ActionButton(row, "GO", null, null, () => App.Open(SummonView.GoScreen(line)), Theme.Hex(0xF2C23C), 220, 96, true, "Go:" + s.LineId);
            }
        }
    }
}
