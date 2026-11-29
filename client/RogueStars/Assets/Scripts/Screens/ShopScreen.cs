using System.Collections.Generic;
using RogueStars.Client.App;
using RogueStars.Client.UiKit;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Screens
{
    /// <summary>
    /// The Shop (owner, 2026-11-27): the one screen for pulls and purchases, the hub's "Shop" tab. Two rows of section chips in
    /// the footer: the pull sections Aliens / Blueprints / Parts first (ShopScreen.Pulls.cs, each once its pull feature is
    /// unlocked), then the offer sections, there from the start (no unlock, owner 2026-11-27): Offers, Diamonds, Passes, Items, Ads (catalogue,
    /// offers, Diamond items and rewarded ads). Real money buys only Diamond packs and passes (GameSession.Purchase: IStoreGateway →
    /// dev receipt offline / /v1/iap/verify online); every other offer is priced in Diamonds (ShopBuyOffer, confirmed on the kit v3
    /// purchase dialog). Kit v3 showpieces (batch 2): the Diamond ladder, offers on premium_panel, items in product frames. The "Passes" chip opens the Passes page (<see cref="PassesScreen"/>: daily gift,
    /// Monthly Pass, the Forever products, season pass, funds) instead of switching the section.
    /// </summary>
    public sealed partial class ShopScreen : UiScreen
    {
        private static readonly string[] Tabs = { "Offers", "Diamonds", "Passes", "Items", "Ads" };
        /// <summary>Index of the "Offers" chip (the hub's Offer icon opens it).</summary>
        public const int OffersTab = 0;
        /// <summary>Index of the "Passes" chip: opens the Passes page.</summary>
        public const int PassesTab = 2;
        /// <summary>The open section: a pull type, or (null) the offer chip <see cref="_tab"/>.</summary>
        private GachaType? _pull;
        private int _tab;
        /// <summary>False until a section was chosen (the first unlocked section then opens).</summary>
        private bool _chosen;

        public ShopScreen() { }

        /// <summary>Opens on the pull section of <paramref name="type"/> (the Aliens screen's Shop chip).</summary>
        public ShopScreen(GachaType type) { _pull = type; _chosen = true; }

        /// <summary>Opens on an offer section (<see cref="OffersTab"/>: the hub's Offer icon).</summary>
        public ShopScreen(int offerTab) { _tab = offerTab; _chosen = true; }

        public override string Title => "Shop";
        /// <summary>The board nav along the bottom (shared by every main tab).</summary>
        protected override string ActiveMainTab => HubLayout.ShopTab;
        // the pulls come with Parts / Aliens / the City; the offers need no unlock (no intro)
        public override string[] IntroFeatures => new[] { Features.Parts, Features.Aliens, Features.BiomassFarm };

        /// <summary>The section chips sit at the bottom (kit chip tabs in the footer, pulls above offers), the back button in the header.</summary>
        public override float FooterHeight => HasPullRow ? 124 + 84 + FooterSpacing : 124;

        private GameState Loaded => App?.Session?.State;
        private bool HasPullRow => Loaded != null && PullSections(Loaded, Content).Count > 0;

        /// <summary>The open section's name ("Aliens", "Offers"): tests and screenshots.</summary>
        public string Section => _pull.HasValue ? PullSectionName(_pull.Value) : Tabs[_tab];

        protected override void Build(RectTransform body)
        {
            var pulls = PullSections(State, Content);
            // an unavailable or not yet chosen section falls back to the first one there is (the first pull section, else Offers)
            if (_pull.HasValue && !pulls.Contains(_pull.Value)) { _pull = null; _chosen = false; }
            if (!_chosen) { _pull = pulls.Count > 0 ? (GachaType?)pulls[0] : null; _tab = OffersTab; _chosen = true; }

            if (Footer != null)
            {
                if (pulls.Count > 0)
                {
                    var names = new List<string>();
                    var free = new List<bool>();
                    foreach (var t in pulls) { names.Add(PullSectionName(t)); free.Add(State.Gacha.FreePulls(t) > 0); } // a free 10× waits there
                    int sel = _pull.HasValue ? pulls.IndexOf(_pull.Value) : -1;
                    Part(Footer, "pulls", K(string.Join(",", names), string.Join(",", free), sel), f =>
                        Kit.TabChips(f, names, sel, i => { _pull = pulls[i]; Refresh(); }, 84, free).Buttons[0].transform.parent.name = "PullSections");
                }
                // the offer sections: always there (no unlock)
                var dots = new bool[Tabs.Length];
                dots[PassesTab] = ShopSystem.PassClaimables(State, Content, Now).Count > 0; // something to claim on the Passes page
                int tab = _pull.HasValue ? -1 : _tab;
                Part(Footer, "offers", K(dots[PassesTab], tab), f =>
                    Kit.TabChips(f, Tabs, tab, i =>
                    {
                        if (i == PassesTab) { App.Router.Push(new PassesScreen()); return; }
                        _pull = null; _tab = i; Refresh();
                    }, 84, dots).Buttons[0].transform.parent.name = "OfferSections");
            }
            // the section's content is one part: it changes with commands (a new version), payments, ad rewards on their way
            // and the offers' clock; a refresh without any of these keeps it
            Part(body, "content", ContentKey(), BuildContent);
        }

        /// <summary>In place: the section chips and the section's content are keyed parts.</summary>
        protected override bool InPlace => true;

        private string ContentKey()
        {
            var k = new System.Text.StringBuilder(VersionKey(_pull, _tab, _standard, Session.IsOnline, Session.PurchasesDisabled, Now / 60000));
            foreach (var id in Session.PendingPayments) k.Append(id).Append(',');
            if (!_pull.HasValue && _tab == 4) foreach (var id in Content.AdPlacements.Keys) if (Session.IsAdPending(id)) k.Append(id).Append(',');
            return k.ToString();
        }

        private void BuildContent(RectTransform body)
        {
            if (_pull.HasValue) { BuildPulls(body, _pull.Value); return; }
            // G7: store / offline hints are for developers only
            if (Debug.isDebugBuild) Note(body, !Session.IsOnline ? "Offline mode: purchases complete instantly with dev receipts." : "Store: " + Session.Store.Name + ".").name = "DevHint";
            switch (_tab)
            {
                case 0:
                    _featuredId = null;
                    Featured(body);
                    Products(body, ProductKind.StarterPack);
                    Rolling(body);
                    Products(body, ProductKind.FlashOffer);
                    Products(body, ProductKind.GiftPack);
                    break;
                case 1: DiamondsTab(body); break;
                case 3: Items(body); break;
                case 4: Ads(body); break;
            }
        }

        /// <summary>Products of a kind, cheapest first (real-money price, then Diamond price, then id).</summary>
        private List<ProductDef> OfKind(ProductKind kind)
        {
            var list = new List<ProductDef>();
            foreach (var p in Content.Products.Values) if (p.Kind == kind) list.Add(p);
            list.Sort((a, b) => a.PriceUsdCents != b.PriceUsdCents ? a.PriceUsdCents.CompareTo(b.PriceUsdCents)
                : a.PriceDiamonds != b.PriceDiamonds ? a.PriceDiamonds.CompareTo(b.PriceDiamonds) : string.CompareOrdinal(a.Id, b.Id));
            return list;
        }

        private void Products(RectTransform body, ProductKind kind)
        {
            var list = OfKind(kind);
            if (list.Count == 0) return;
            list.RemoveAll(p => !Usable(p) || !Active(p) || (_tab == OffersTab && p.Id == _featuredId));
            if (list.Count == 0) return;
            Kit.Ribbon(body, SectionTitle(kind)).name = "Section:" + kind;
            ProductGrid(body, list);
        }

        /// <summary>Offer card width in the two-column grid (board px); the Diamond ladder and item cards (three to a row).</summary>
        public const float OfferCardWidth = 450, PackCardWidth = 296, PackCardHeight = 440;

        /// <summary>Offers two to a row (equal heights); a lone offer takes the full width.</summary>
        private void ProductGrid(RectTransform body, List<ProductDef> list)
        {
            if (list.Count == 1) { ProductCard(body, list[0], true); return; }
            for (int i = 0; i < list.Count; i += 2)
            {
                var row = Ui.Row(body, 0, 14, null, 0, "OfferRow");
                row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = true;
                ProductCard(row, list[i], false);
                if (i + 1 < list.Count) ProductCard(row, list[i + 1], false);
                else Ui.Size(Ui.Spacer(row), OfferCardWidth, -1, 1);
            }
        }

        // ---- Diamonds tab (mockup 2) ---------------------------------------------------------------------------------------

        /// <summary>
        /// The Diamonds tab (mockup 2): the first-purchase bonus told once on <c>offer_banner_planet</c> with the mascot and a
        /// <c>burst_gold</c> "x2" (while a pack still has it and every such pack doubles), the star divider, then the escalating
        /// ladder three to a row (<see cref="KitShop.Ladder"/> art in <see cref="KitShop.LadderFrames"/>), the amount and the price
        /// on the green real-money button; <c>badge_plus</c> on a pack whose first-purchase bonus is still open, <c>badge_crown</c>
        /// and a "Best value" ribbon on the pack with the most Diamonds per dollar. No other badges: the data has no gifts.
        /// </summary>
        private void DiamondsTab(RectTransform body)
        {
            var list = OfKind(ProductKind.DiamondPack);
            list.RemoveAll(p => !Usable(p) || !Active(p));
            if (list.Count == 0) return;
            bool open = false, doubles = true;
            foreach (var p in list)
                if (BonusOpen(p)) { open = true; if (DiamondsIn(p.FirstPurchaseBonus) != DiamondsIn(p.Contents)) doubles = false; }
            var best = BestValue(list);
            if (open && doubles) BonusBanner(body);
            var divider = KitShop.Piece(body, Kit3Art.Panels + "divider_star", "Section:DiamondPack");
            Ui.Size(divider.rectTransform, -1, 80, 1, 0);
            for (int i = 0; i < list.Count; i += 3)
            {
                var row = Ui.Row(body, PackCardHeight + 44, 12, null, 0, "PackRow");
                var hl = row.GetComponent<HorizontalLayoutGroup>();
                hl.childAlignment = TextAnchor.LowerCenter; hl.childForceExpandWidth = false; hl.childForceExpandHeight = false;
                for (int j = i; j < i + 3 && j < list.Count; j++) PackCard(row, list[j], j, list[j] == best);
            }
        }

        /// <summary>The pack with the most Diamonds per dollar (null with fewer than two packs). Pure; tested.</summary>
        public static ProductDef BestValue(List<ProductDef> packs)
        {
            ProductDef best = null;
            double bestRate = 0;
            foreach (var p in packs)
            {
                double rate = p.PriceUsdCents > 0 ? (double)DiamondsIn(p.Contents) / p.PriceUsdCents : 0;
                if (rate > bestRate + 1e-9) { bestRate = rate; best = p; }
            }
            return packs.Count < 2 ? null : best;
        }

        private bool BonusOpen(ProductDef p) => p.FirstPurchaseBonus.Count > 0 && ShopSystem.PurchaseCount(State, p.Id) == 0;

        private static long DiamondsIn(List<Reward> rewards)
        {
            long n = 0;
            foreach (var r in rewards) if (r.Kind == RewardKinds.Currency && r.Id == Currencies.Diamonds) n += r.Amount;
            return n;
        }

        /// <summary>The Diamonds tab header: "First purchase: double Diamonds" on the planet banner, the mascot, a gold "x2" sticker.</summary>
        private void BonusBanner(RectTransform body)
        {
            var holder = Ui.Rect(body, "BonusBanner");
            Ui.Size(holder, -1, 340, 1, 0);
            var banner = KitShop.Piece(holder, Kit3Art.Shop + "offer_banner_planet", "Banner");
            var brt = banner.rectTransform;
            brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(0.5f, 0.5f);
            brt.sizeDelta = new Vector2(820, 340); brt.anchoredPosition = new Vector2(60, 0);
            // the banner keeps its aspect (≈ 614 × 340): text across its sky
            var title = KitLabel.Label(banner.transform, "First purchase: double Diamonds", 44, Color.white, TMPro.TextAlignmentOptions.Center, true, KitLabelStyle.Outlined, "Title", true);
            KitShop.Anchor(title.rectTransform, 0.24f, 0.5f, 0.8f, 0.8f);
            KitLabel.Fit(title, 28);
            var sub = KitLabel.Label(banner.transform, "on every pack, once", 32, new Color32(0xFF, 0xD5, 0x4A, 255), TMPro.TextAlignmentOptions.Center, false, KitLabelStyle.Outlined, "Subtitle", false);
            KitShop.Anchor(sub.rectTransform, 0.24f, 0.36f, 0.8f, 0.5f);
            var mascot = KitShop.Piece(holder, Kit3Art.Shop + "mascot_worm", "Mascot");
            var mrt = mascot.rectTransform;
            mrt.anchorMin = mrt.anchorMax = mrt.pivot = new Vector2(0.5f, 0.5f);
            mrt.sizeDelta = new Vector2(280, 264); mrt.anchoredPosition = new Vector2(-300, -20);
            if (Application.isPlaying) UiBob.On(mrt, 6, 2.4f);
            KitShop.Sticker(holder, "burst_gold", "x2", 140, new Vector2(0.5f, 0.5f), new Vector2(350, 120), "Burst");
        }

        /// <summary>One Diamond pack on the ladder (rung = its place, cheapest first).</summary>
        private void PackCard(Transform row, ProductDef p, int rung, bool best)
        {
            var col = Ui.Rect(row, "Pack:" + p.Id);
            Ui.Size(col, PackCardWidth, PackCardHeight + 44, 0, 0);
            var card = Ui.Rect(col, "Offer:" + p.Id);
            card.anchorMin = new Vector2(0, 0); card.anchorMax = new Vector2(1, 0); card.pivot = new Vector2(0.5f, 0);
            card.sizeDelta = new Vector2(0, PackCardHeight); card.anchoredPosition = Vector2.zero;
            var frame = card.gameObject.AddComponent<Image>();
            frame.raycastTarget = false;
            if (!Kit3Art.Apply(frame, Kit3Art.Get(KitShop.LadderFrame(rung)))) frame.color = Theme.Panel;
            var art = KitShop.Piece(card, KitShop.LadderArt(rung), "PackArt");
            KitShop.Anchor(art.rectTransform, 0.13f, 0.44f, 0.87f, 0.88f);
            var amount = KitLabel.Label(card, Fmt.Whole(DiamondsIn(p.Contents)), 60, Color.white, TMPro.TextAlignmentOptions.Center, true, KitLabelStyle.Outlined, "OfferName", false);
            KitShop.Anchor(amount.rectTransform, 0.08f, 0.28f, 0.92f, 0.43f);
            KitLabel.Fit(amount, 36);
            string block = ShopSystem.PurchaseBlockReason(State, Content, p, Now);
            if (block != null)
            {
                var why = KitLabel.Label(card, Fmt.Humanize(block), 24, Theme.TextDim, TMPro.TextAlignmentOptions.Center, false, KitLabelStyle.Plain, "Blocked", true);
                KitShop.Anchor(why.rectTransform, 0.1f, 0.07f, 0.9f, 0.25f);
            }
            else KitShop.Anchor((RectTransform)PurchaseButton(card, Session, p, "", -1, 84).transform, 0.11f, 0.08f, 0.89f, 0.25f);
            if (BonusOpen(p)) KitShop.Corner(card, Kit3Art.Shop + "badge_plus", 80, new Vector2(1, 1), new Vector2(-16, best ? -100 : -16), "BonusBadge");
            if (!best) return;
            KitShop.Corner(card, Kit3Art.Shop + "badge_crown", 80, new Vector2(1, 1), new Vector2(-16, -16), "BestValueBadge");
            var tag = KitShop.Tag(col, "gold", "Best value", 230, 76, "BestValue");
            tag.GetComponent<LayoutElement>().ignoreLayout = true;
            tag.anchorMin = tag.anchorMax = tag.pivot = new Vector2(0.5f, 1);
            tag.anchoredPosition = new Vector2(0, 8);
        }

        /// <summary>
        /// Rewards follow use: an offer is only shown when its headline (first) reward has a use now; offers for locked
        /// features stay hidden (bought anyway, their contents would wait in the reward stash, kept in full).
        /// </summary>
        private bool Usable(ProductDef p) => Usable(State, Content, p, Now);

        public static bool Usable(GameState state, ContentDb content, ProductDef p, long now)
        {
            var list = p.Contents.Count > 0 ? p.Contents : p.DailyRewards.Count > 0 ? p.DailyRewards : p.FirstPurchaseBonus;
            return list.Count == 0 || RewardGate.HasUse(state, content, list[0], now);
        }

        /// <summary>MS1: offers outside their schedule are hidden instead of listed as "offer not active".</summary>
        private bool Active(ProductDef p) => p.Schedule == null || p.Schedule.TryActive(Now, out _, out _);

        /// <summary>Title of a shop item section: the "tokens" section holds the pull currencies (Crates, Signals, Schematics), never "Tokens".</summary>
        public static string ItemSectionTitle(string section) => section == "tokens" ? "Pull Currencies" : Fmt.Humanize(section);

        /// <summary>Player-facing section titles ("Starter Packs", "Flash Offers"), never the code ids.</summary>
        public static string SectionTitle(ProductKind kind)
        {
            switch (kind)
            {
                case ProductKind.StarterPack: return "Starter Packs";
                case ProductKind.FlashOffer: return "Flash Offers";
                case ProductKind.GiftPack: return "Gift Packs";
                case ProductKind.DiamondPack: return "Diamond Packs";
                case ProductKind.MonthlyPass: return "Monthly Pass";
                case ProductKind.Permanent: return "Forever";
                case ProductKind.RollingOffer: return "Special Offer";
                default: return Fmt.Words(kind.ToString());
            }
        }

        /// <summary>
        /// The key art of an offer (kit v3 pack 04): starter packs the Diamond chest, rolling offers the blue cargo, flash offers
        /// the orange cargo, a pure Diamond gift pack the Diamond capsule, other gift packs a closed rare crate.
        /// </summary>
        public static string KeyArt(ProductDef p)
        {
            switch (p.Kind)
            {
                case ProductKind.StarterPack: return Kit3Art.Rewards + "diamond_chest";
                case ProductKind.RollingOffer: return Kit3Art.Rewards + "cargo_blue";
                case ProductKind.FlashOffer: return Kit3Art.Rewards + "cargo_orange";
                case ProductKind.GiftPack: return DiamondsOnly(p) ? Kit3Art.Rewards + "diamond_capsule" : KitReveal.CrateId(2, false);
                default: return Kit3Art.Rewards + "cargo_satellite";
            }
        }

        private static bool DiamondsOnly(ProductDef p)
        {
            foreach (var r in p.Contents) if (r.Kind != RewardKinds.Currency || r.Id != Currencies.Diamonds) return false;
            foreach (var r in p.DailyRewards) if (r.Kind != RewardKinds.Currency || r.Id != Currencies.Diamonds) return false;
            return true;
        }

        /// <summary>Usable rewards of an offer, and a hint that the rest arrives with later features (never named).</summary>
        private string OfferRewards(List<Reward> rewards)
        {
            string text = Fmt.Rewards(rewards, Content, State, Now);
            return RewardGate.Usable(State, Content, rewards, Now).Count < rewards.Count ? text + " + more for later features" : text;
        }

        private void Rolling(RectTransform body)
        {
            foreach (var chain in Content.RollingChains.Values)
            {
                string stepId = ShopSystem.CurrentRollingStep(State, Content, chain.Id);
                var p = Content.Product(stepId);
                if (p == null || !Usable(p)) continue;
                Kit.Ribbon(body, SectionTitle(ProductKind.RollingOffer));
                ProductCard(body, p, true);
            }
        }

        // ---- Offers tab ------------------------------------------------------------------------------------------------

        /// <summary>
        /// One offer on <c>02 premium_panel</c> (gold wings): ribbon tags (once, days, time left), its key art (<see cref="KeyArt"/>),
        /// name, contents as reward slots, daily / bonus notes and the buy button: blue Diamond price (confirmed on the purchase
        /// dialog), green real money (Diamonds only), gold free claim. <paramref name="wide"/> = full width, art beside the text.
        /// </summary>
        private void ProductCard(Transform parent, ProductDef p, bool wide)
        {
            string block = ShopSystem.PurchaseBlockReason(State, Content, p, Now);
            float w = wide ? 1000 : OfferCardWidth;
            float k = w / 500f; // premium_panel is drawn to the card's width (FitWidth)
            var card = Ui.Rect(parent, "Offer:" + p.Id);
            var img = card.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            if (!Kit3Art.Apply(img, Kit3Art.Get(Kit3Art.Shop + "premium_panel"))) img.color = Theme.Panel;
            var v = card.gameObject.AddComponent<VerticalLayoutGroup>();
            int R(float x) => Mathf.RoundToInt(x);
            v.padding = new RectOffset(R(32 * k), R(32 * k), R(92 * k), R(50 * k));
            v.spacing = 8; v.childAlignment = TextAnchor.UpperCenter;
            v.childControlWidth = v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            if (wide) Ui.Size(card, -1, -1, 1, 0); else Ui.Size(card, OfferCardWidth, -1, 0, 1);

            Transform text = card;
            if (wide)
            {
                var top = Ui.Row(card, 250, 18, null, 0, "Head");
                top.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
                var art = KitShop.Piece(top, KeyArt(p), "PackArt");
                Ui.Size(art.rectTransform, 250, 250, 0, 0);
                var col = Ui.Column(top, 14, 0, null, "Text");
                Ui.Size(col, -1, -1, 1);
                text = col;
            }
            OfferTags(text, p, wide);
            if (!wide)
            {
                var art = KitShop.Piece(card, KeyArt(p), "PackArt");
                Ui.Size(art.rectTransform, -1, 170, 1, 0);
            }
            var anchor = wide ? TMPro.TextAlignmentOptions.MidlineLeft : TMPro.TextAlignmentOptions.Center;
            var name = KitLabel.Label(text, OfferName(p), wide ? 52 : 40, Color.white, anchor, true, KitLabelStyle.Outlined, "OfferName", true);
            if (p.Contents.Count > 0) Slots(text, p.Contents, wide ? 104 : 92, wide);
            if (p.Contents.Count > 0 && RewardGate.Usable(State, Content, p.Contents, Now).Count < p.Contents.Count)
                Ui.Label(text, "+ more for later features", Theme.FontSmall, Theme.Cream, wide ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter, "Note");
            if (p.FirstPurchaseBonus.Count > 0 && ShopSystem.PurchaseCount(State, p.Id) == 0)
                Ui.Label(text, "First purchase bonus: " + OfferRewards(p.FirstPurchaseBonus), Theme.FontSmall, Theme.Good, wide ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter);
            if (p.DailyRewards.Count > 0)
                Ui.Label(text, "Daily: " + OfferRewards(p.DailyRewards) + (p.DailyDays > 0 ? " for " + p.DailyDays + " days" : " forever"), Theme.FontSmall, Theme.Cream, wide ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter, "Note");
            if (!wide) Ui.Size(Ui.Spacer(card), -1, 0, 1, 1); // the buttons sit at the bottom of equal-height cards

            var row = Ui.Column(wide ? text : card, 8, 0, null, "Buy");
            if (block != null) Ui.Label(row, Fmt.Humanize(block), Theme.FontSmall, Theme.TextDim, TextAnchor.MiddleCenter);
            else if (ShopSystem.IsFree(p)) KitShop.PriceButton(row, KitShop.Coins, "Claim free", null, () => Run(new ShopClaimFree { ProductId = p.Id }), -1, 90, true, "ClaimFree:" + p.Id);
            else if (ShopSystem.IsDiamondPriced(p)) DiamondPriceButton(row, p, 90);
            else PurchaseButton(row, Session, p, "", -1, 90);
            if (p.DailyRewards.Count > 0 && ShopSystem.DailyGrantActive(State, Content, p.Id, Now))
                Kit.Button(row, "Claim daily", () => Run(new ShopClaimDaily { ProductId = p.Id }), KitButtonColor.Positive, -1, 80, ShopSystem.CanClaimDaily(State, Content, p.Id, Now));
        }

        /// <summary>The ribbon tags of an offer: once (lifetime limit 1), the daily days, the time left of a flash offer.</summary>
        private void OfferTags(Transform parent, ProductDef p, bool wide)
        {
            var row = Ui.Row(parent, 62, 6, null, 0, "Tags");
            var hl = row.GetComponent<HorizontalLayoutGroup>();
            hl.childAlignment = wide ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter; hl.childForceExpandWidth = false;
            int n = 0;
            if (p.Limit == 1) { KitShop.Tag(row, "purple", "Once", 140, 62); n++; }
            if (p.DailyDays > 0) { KitShop.Tag(row, "blue", p.DailyDays + " days", 160, 62); n++; }
            if (p.Schedule != null && p.Schedule.TryActive(Now, out _, out long end))
            {
                var t = KitShop.Tag(row, "amber", "", 250, 62, "Tag:Ends");
                Live(t.Find("Text").GetComponent<TMPro.TMP_Text>(), () => Fmt.Duration(end - Now) + " left");
                n++;
            }
            if (n == 0) Ui.DestroyGo(row.gameObject);
        }

        /// <summary>The contents of an offer as reward slots (icon + amount).</summary>
        private static void Slots(Transform parent, List<Reward> rewards, float size, bool left)
        {
            var row = Ui.Row(parent, size, 8, null, 0, "Contents");
            var hl = row.GetComponent<HorizontalLayoutGroup>();
            hl.childAlignment = left ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter; hl.childForceExpandWidth = false; hl.childForceExpandHeight = false;
            for (int i = 0; i < rewards.Count && i < 4; i++)
                Kit.RewardSlot(row, World.SummonArt.RewardIcon(rewards[i]), "×" + Fmt.Num(rewards[i].Amount), size, "open", null, "Slot:" + rewards[i].Id);
        }

        /// <summary>The blue Diamond price of a Diamond-priced offer; a tap opens the purchase confirmation.</summary>
        private Button DiamondPriceButton(Transform row, ProductDef p, float height)
        {
            bool afford = State.Wallet.CanAfford(Currencies.Diamonds, p.PriceDiamonds);
            return KitShop.PriceButton(row, KitShop.Diamonds, Fmt.Whole(p.PriceDiamonds), KitV2.CurrencyIcon(Currencies.Diamonds), () => ConfirmOffer(p), -1, height, afford, "BuyOffer:" + p.Id);
        }

        /// <summary>The purchase confirmation of a Diamond-priced offer (<see cref="KitShop.PurchaseDialog"/>): contents, price, ShopBuyOffer.</summary>
        public UiModal ConfirmOffer(ProductDef p)
        {
            var all = new List<Reward>(p.Contents);
            string message = Fmt.Rewards(all, Content) + (p.DailyRewards.Count > 0 ? " + " + Fmt.Rewards(p.DailyRewards, Content) + " a day" : "");
            return KitShop.PurchaseDialog(App.ModalLayer, OfferName(p), message, Fmt.Whole(p.PriceDiamonds), KitV2.CurrencyIcon(Currencies.Diamonds),
                () => Run(new ShopBuyOffer { ProductId = p.Id }));
        }

        /// <summary>
        /// The buy button of a real-money product (Diamond packs and passes, <c>price_button_green</c>): "Soon" while the store does
        /// not offer it yet (T53), "PENDING" while a payment waits for approval (T52; both <c>price_button_gray</c>), else
        /// <paramref name="verb"/> + price. The real-money flow is GameSession.Purchase.
        /// </summary>
        public static Button PurchaseButton(Transform row, GameSession session, ProductDef p, string verb, float width, float height)
        {
            if (!session.IsOffered(p.Id)) return KitShop.PriceButton(row, KitShop.Off, "Soon", null, null, width, height, false, "ComingSoon:" + p.Id);
            if (session.PendingPayments.Contains(p.Id)) return KitShop.PriceButton(row, KitShop.Off, "PENDING", null, null, width, height, false, "Pending:" + p.Id);
            return KitShop.PriceButton(row, KitShop.Money, verb + Fmt.Price(p.PriceUsdCents), null, () => session.Purchase(p.Id), width, height, true, "Buy:" + p.Id);
        }

        /// <summary>The Offers tab's banner: the best usable offer on sale (flash, rolling, starter, then gift), wide.</summary>
        private void Featured(RectTransform body)
        {
            ProductDef best = null;
            var order = new[] { ProductKind.FlashOffer, ProductKind.StarterPack, ProductKind.GiftPack };
            foreach (var kind in order)
            {
                foreach (var p in OfKind(kind)) if (Usable(p) && Active(p)) { best = p; break; }
                if (best != null) break;
            }
            if (best == null) return;
            Kit.Ribbon(body, "Featured", new Color32(0xB0, 0x6A, 0x1E, 255));
            ProductCard(body, best, true);
            _featuredId = best.Id;
        }

        private string _featuredId;

        /// <summary>"Rolling Offer 1" → "Special Offer · Step 1" (the chain step reads as progress, not a code name).</summary>
        private static string OfferName(ProductDef p) =>
            p.Kind == ProductKind.RollingOffer && p.Name != null && p.Name.StartsWith("Rolling Offer ") ? "Special Offer · Step " + p.Name.Substring(14) : p.Name;

        // ---- Items tab -------------------------------------------------------------------------------------------------

        /// <summary>The shop items by section, three cards to a row (<see cref="ItemCard"/>).</summary>
        private void Items(RectTransform body)
        {
            var bySection = new SortedDictionary<string, List<ShopItemDef>>();
            foreach (var it in Content.ShopItems.Values)
            {
                if (it.Section == GuildSystem.ShopSection || it.Section == ContentDb.ArenaShopSection) continue; // own shops (Guild, Arena)
                if (it.Id == Content.Shop.DailyGiftItemId) continue; // the free daily gift lives on the Passes page
                if (it.Contents.Count > 0 && !RewardGate.AnyUsable(State, Content, it.Contents, Now)) continue; // for a locked feature
                if (!bySection.TryGetValue(it.Section, out var l)) bySection[it.Section] = l = new List<ShopItemDef>();
                l.Add(it);
            }
            foreach (var kv in bySection)
            {
                Kit.Ribbon(body, ItemSectionTitle(kv.Key));
                for (int i = 0; i < kv.Value.Count; i += 3)
                {
                    var row = Ui.Row(body, ItemCardHeight, 12, null, 0, "ItemRow");
                    var hl = row.GetComponent<HorizontalLayoutGroup>();
                    hl.childAlignment = TextAnchor.MiddleCenter; hl.childForceExpandWidth = false;
                    for (int j = i; j < i + 3 && j < kv.Value.Count; j++) ItemCard(row, kv.Value[j]);
                }
            }
        }

        public const float ItemCardHeight = 420;

        /// <summary>The frame rung of an item by its Diamond-equivalent price: under 100 gray, 200 green, 1 000 blue, 1 500 purple, else gold.</summary>
        public static int ItemRung(ShopItemDef it)
        {
            long price = it.Price.Count > 0 ? it.Price[0].Amount : 0;
            return price < 100 ? 0 : price < 200 ? 1 : price < 1000 ? 2 : price < 1500 ? 3 : 4;
        }

        /// <summary>
        /// One shop item in a <c>product_frame</c> (the exchange-shop style of the plan): its reward art, name, what is left of its
        /// limit and the price on <c>price_button_blue</c> (Diamonds) / <c>gold</c> (other currencies, free).
        /// </summary>
        private void ItemCard(Transform row, ShopItemDef it)
        {
            var card = Ui.Rect(row, "Item:" + it.Id);
            Ui.Size(card, PackCardWidth, ItemCardHeight, 0, 0);
            var frame = card.gameObject.AddComponent<Image>();
            frame.raycastTarget = false;
            if (!Kit3Art.Apply(frame, Kit3Art.Get(KitShop.LadderFrame(ItemRung(it))))) frame.color = Theme.Panel;
            if (it.Contents.Count > 0)
            {
                var art = Ui.Panel(card, Color.white, "ItemArt");
                art.sprite = World.SummonArt.RewardIcon(it.Contents[0]); art.preserveAspect = true; art.raycastTarget = false;
                KitShop.Anchor(art.rectTransform, 0.24f, 0.55f, 0.76f, 0.86f);
            }
            var name = KitLabel.Label(card, it.Name, 38, Color.white, TMPro.TextAlignmentOptions.Center, true, KitLabelStyle.Outlined, "ItemName", false);
            KitShop.Anchor(name.rectTransform, 0.08f, 0.41f, 0.92f, 0.54f);
            KitLabel.Fit(name, 24);
            int bought = ShopSystem.ItemBought(State, Content, it, Now);
            if (it.Limit > 0)
            {
                string per = it.Period == LimitPeriod.Daily ? " today" : it.Period == LimitPeriod.Weekly ? " this week" : "";
                var left = KitLabel.Label(card, (it.Limit - bought) + "/" + it.Limit + " left" + per, 26, Theme.Cream, TMPro.TextAlignmentOptions.Center, false, KitLabelStyle.Outlined, "Limit", false);
                KitShop.Anchor(left.rectTransform, 0.08f, 0.29f, 0.92f, 0.4f);
                KitLabel.Fit(left, 18);
            }
            bool can = State.Wallet.CanAfford(it.Price) && (it.Limit <= 0 || bought < it.Limit);
            Button b;
            if (it.Price.Count == 0) b = KitShop.PriceButton(card, KitShop.Coins, "Free", null, () => Run(new ShopBuyItem { ItemId = it.Id }), -1, 84, can, "Buy:" + it.Id);
            else
            {
                var c = it.Price[0];
                b = KitShop.PriceButton(card, c.Currency == Currencies.Diamonds ? KitShop.Diamonds : KitShop.Coins, Fmt.Whole(c.Amount), KitV2.CurrencyIcon(c.Currency),
                    () => Run(new ShopBuyItem { ItemId = it.Id }), -1, 84, can, "Buy:" + it.Id);
            }
            KitShop.Anchor((RectTransform)b.transform, 0.1f, 0.08f, 0.9f, 0.26f);
        }

        private void Ads(RectTransform body)
        {
            bool noAds = ShopSystem.HasNoAds(State, Content);
            if (noAds) Note(body, "No Ads owned: rewards are instant.");
            foreach (var a in Content.AdPlacements.Values)
            {
                if (a.Rewards.Count == 0 || !RewardGate.AnyUsable(State, Content, a.Rewards, Now)) continue;
                var ad = a;
                int left = ShopSystem.AdViewsLeft(State, Content, ad.Id, Now);
                var row = Ui.Row(body, 90, 10, Theme.Panel, 12);
                Ui.Label(row, ad.Name + "\n<size=22>" + Fmt.Rewards(ad.Rewards, Content, State, Now) + " — " + left + "/" + ad.DailyCap + " left today</size>", Theme.FontSmall);
                if (Session.IsAdPending(ad.Id)) AdPending(row); // T51: a spinner until the server grants the reward
                else Kit.Button(row, noAds ? "Claim" : "Watch", () => Session.WatchAd(ad.Id), KitButtonColor.Positive, 220, 76, left > 0);
            }
        }

        /// <summary>The ad button while its reward is on the way (online, G1 T51): a spinning ring and "Pending".</summary>
        public static RectTransform AdPending(Transform row)
        {
            var box = Ui.Row(row, 76, 8, null, 0, "AdPending");
            Ui.Size(box, 220, 76, 0);
            var ring = Ui.Panel(box, Theme.Good, "Spinner");
            ring.sprite = UiShapes.CircleRing; ring.type = UnityEngine.UI.Image.Type.Filled;
            ring.fillMethod = UnityEngine.UI.Image.FillMethod.Radial360; ring.fillAmount = 0.75f;
            Ui.Size(ring, 44, 44, 0);
            if (Application.isPlaying) ring.gameObject.AddComponent<UiSpin>();
            Ui.Label(box, "Pending", Theme.FontSmall, Theme.TextDim);
            return box;
        }
    }
}
