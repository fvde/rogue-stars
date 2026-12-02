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
    /// The Shop's pull sections (owner, 2026-11-27): Aliens / Blueprints / Parts (paid with Signals / Schematics / Crates).
    /// Owner review 2026-11-29 ("the items / aliens / blueprints being featured inside in a gorgeous way; hide pity, odds and
    /// all the technical stuff in a ?"): each section is the featured banner on kit v3 art with the featured items on their
    /// rarity pedestals, then the pull buttons; the visible fixed pity ("Mythic x/100", "Legendary x/40"), the 10-pull rule,
    /// the featured share and the published odds sit in the banner's "?" dialog (<see cref="PullInfo"/>). Reveal: blueprints /
    /// aliens NEW or +50 shards.
    /// </summary>
    public sealed partial class ShopScreen
    {
        /// <summary>Pull rows top to bottom (owner, 2026-12-01: Parts, Aliens, Blueprints); each once its pull feature is unlocked.</summary>
        private static readonly GachaType[] PullTypes = { GachaType.Part, GachaType.Alien, GachaType.Blueprint };

        /// <summary>The section name of a pull type: "Aliens", "Blueprints", "Parts" (chips, banner, intro texts).</summary>
        public static string PullSectionName(GachaType type) =>
            type == GachaType.Alien ? "Aliens" : type == GachaType.Blueprint ? "Blueprints" : type == GachaType.Part ? "Parts" : Fmt.Words(type.ToString());

        /// <summary>The pull sections the player has unlocked, in display order.</summary>
        public static List<GachaType> PullSections(GameState state, ContentDb content)
        {
            var list = new List<GachaType>();
            foreach (var t in PullTypes)
                if (content.GachaConfig.Types.ContainsKey(t) && Features.IsUnlocked(state, content, GachaSystem.FeatureFor(t))) list.Add(t);
            return list;
        }

        /// <summary>A banner card on the Portal: its width and height (board px) and the gap between cards.</summary>
        public const float CardWidth = 660, CardHeight = 600, CardGap = 20, SectionGap = 48; // the next banner peeks in: the row scrolls sideways

        /// <summary>
        /// The Portal (owner, 2026-12-01): one row per unlocked pull type (Parts, Aliens, Blueprints), each a sideways strip
        /// of its running banners (the featured banner, then the standard pool) as compact cards.
        /// </summary>
        private void BuildPortal(RectTransform body)
        {
            var types = PullSections(State, Content);
            if (types.Count == 0) { Note(body, "The portal opens with your first parts: clear the first level.").name = "PortalLocked"; return; }
            bool first = true;
            foreach (var type in types)
            {
                if (!Content.GachaConfig.Types.TryGetValue(type, out var def)) continue;
                // room above each header (owner playtest 2026-12-02: a header sat closer to the section before it)
                if (!first) Ui.Size(Ui.Rect(body, "SectionGap"), -1, SectionGap, 1, 0);
                first = false;
                Kit.Ribbon(body, PullSectionName(type)).name = "Row:" + type;
                var view = Ui.Rect(body, "Banners:" + type);
                Ui.Size(view, -1, CardHeight, 1, 0);
                view.gameObject.AddComponent<RectMask2D>();
                var strip = Ui.Rect(view, "Strip");
                strip.anchorMin = new Vector2(0, 0); strip.anchorMax = new Vector2(0, 1); strip.pivot = new Vector2(0, 0.5f);
                var hl = strip.gameObject.AddComponent<HorizontalLayoutGroup>();
                hl.spacing = CardGap; hl.childControlWidth = false; hl.childControlHeight = false; hl.childForceExpandWidth = false; hl.childAlignment = TextAnchor.MiddleLeft;
                strip.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
                // sideways only when the swipe is sideways, snapping card by card; an up / down drag scrolls the page
                var sr = view.gameObject.AddComponent<LockedScrollRect>();
                sr.content = strip; sr.viewport = view; sr.horizontal = true; sr.vertical = false; sr.movementType = ScrollRect.MovementType.Elastic;
                sr.SnapStep = CardWidth + CardGap; sr.inertia = false;
                var banner = GachaSystem.ActiveBanner(Content, type, Now);
                if (banner != null) BannerCard(strip, type, def, banner);
                BannerCard(strip, type, def, null);
            }
        }

        /// <summary>
        /// One banner as a card: its name, the time left and the "?" on top, the featured items on their pedestals (the standard
        /// pool: an Epic crate), then the pull buttons of the pull results (<see cref="PullOption"/>: "1 ×" / "10 ×" with the
        /// pull currency, the Diamond price when short, FREE for a free or ad pull, with the red "!").
        /// </summary>
        private void BannerCard(RectTransform strip, GachaType type, GachaTypeDef def, ActiveBannerInfo banner)
        {
            bool std = banner == null;
            var card = Ui.Rect(strip, std ? "Card:" + type + ":standard" : "Card:" + type);
            card.sizeDelta = new Vector2(CardWidth, CardHeight);
            var frame = card.gameObject.AddComponent<Image>();
            frame.raycastTarget = true; // drags on the card scroll the strip
            if (!Kit3Art.Apply(frame, Kit3Art.Get(Kit3Art.Panels + "modal_reward"))) frame.color = Theme.PanelAlt;

            var th = banner?.Theme;
            if (th == null)
            {
                var crate = KitReveal.Crate(card, (int)Rarity.Epic, 260, "FeaturedStage");
                At(crate.Stage.Root, 0.5f, 0, 0, 150, 260, 312);
            }
            else
            {
                var all = new List<BannerFeature>();
                foreach (var tier in new[] { Rarity.Mythic, Rarity.Legendary }) all.AddRange(th.FeaturedIn(tier));
                if (all.Count == 0) all.Add(new BannerFeature { Kind = th.FeaturedKind, Id = th.FeaturedId, Rarity = th.FeaturedRarity, Tier = th.FeaturedTier });
                for (int i = 1; i < all.Count && i <= 2; i++) FeaturedStage(card, all[i], i == 1 ? 0.2f : 0.8f, 150, 170, "FeaturedSide" + i, true);
                FeaturedStage(card, all[0], 0.5f, 260, 150, "FeaturedStage", false);
            }
            var title = KitLabel.Label(card, th != null ? th.Name : "Standard " + PullSectionName(type), 44, Color.white, TextAlignmentOptions.Center, true, KitLabelStyle.Outlined, "BannerName", false);
            At(title.rectTransform, 0.5f, 1, 0, -64, 560, 58);
            KitLabel.Fit(title, 26);
            if (banner != null)
            {
                var ends = KitLabel.Label(card, "", 26, Theme.Cream, TextAlignmentOptions.Center, false, KitLabelStyle.Outlined, "EndsIn", false);
                At(ends.rectTransform, 0.5f, 1, 0, -118, 420, 34);
                Live(ends, () => Fmt.Duration(banner.EndMs - Now) + " left");
            }
            var help = KitV2.HelpButton(card, () => PullInfo(type, banner?.Id), 72);
            help.name = "PullInfo";
            At((RectTransform)help.transform, 1, 1, -70, -60, 72, 72);

            // the pull buttons: the pull results' buttons (one row, each as wide as its content)
            var row = Ui.Rect(card, "PullButtons");
            At(row, 0.5f, 0, 0, 26, CardWidth - 40, 112);
            var rl = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            rl.spacing = 24; rl.childAlignment = TextAnchor.MiddleCenter;
            rl.childControlWidth = rl.childControlHeight = true; rl.childForceExpandWidth = rl.childForceExpandHeight = false;
            string bannerId = banner?.Id;
            foreach (int n in new[] { 1, 10 })
            {
                var o = PullOption(type, def, n);
                int count = n;
                var b = PullRevealPlayer.FitButton(row, o.Caption, o.Icon, o.Face, o.Can, PullButtonName(type, n, o.Pay, std), () => DoPull(type, count, o.Pay, bannerId));
                if (o.Free) Kit.NotifyDot(b.transform); // the one red "!": something free waits
            }
        }

        /// <summary>How a pull button reads and pays (the Portal's cards and the pull results share it).</summary>
        public struct PullChoice
        {
            public string Caption, Icon;
            public Color Face;
            public bool Can, Free;
            public GachaPayment Pay;
        }

        /// <summary>
        /// One pull button (owner, 2026-12-01): FREE when a free 10× (10) or an ad pull (1) waits; else "1 ×" / "10 ×" with the
        /// pull currency's icon while the balance covers it; else the Diamond price with the Diamond icon (red when short).
        /// </summary>
        public PullChoice PullOption(GachaType type, GachaTypeDef def, int n)
        {
            if (n == 10 && State.Gacha.FreePulls(type) > 0)
                return new PullChoice { Caption = "FREE", Face = Theme.Hex(0xF6C94A), Can = true, Free = true, Pay = GachaPayment.Free };
            if (n == 1 && ShopRail.AdPullLeft(State, Content, type, Now))
                return new PullChoice { Caption = "FREE", Icon = "ad", Face = Theme.Hex(0xF6C94A), Can = true, Free = true, Pay = GachaPayment.Ad };
            long tokenCost = n == 1 ? def.TokenCost1 : def.TokenCost10, diaCost = n == 1 ? def.DiamondCost1 : def.DiamondCost10;
            if (State.Wallet.Get(def.TokenCurrency) >= tokenCost)
                return new PullChoice { Caption = n + " ×", Icon = def.TokenCurrency, Face = Theme.Accent, Can = true, Pay = GachaPayment.Tokens };
            return new PullChoice { Caption = Fmt.Num(diaCost), Icon = Currencies.Diamonds, Face = Theme.Premium, Can = State.Wallet.Get(Currencies.Diamonds) >= diaCost, Pay = GachaPayment.Diamonds };
        }

        /// <summary>"Pull:Part:10:Free" (the featured card), "…:std" on the standard pool's card.</summary>
        public static string PullButtonName(GachaType type, int n, GachaPayment pay, bool standard) =>
            "Pull:" + type + ":" + n + ":" + pay + (standard ? ":std" : "");

        /// <summary>Runs a pull; an ad pull shows its ad first.</summary>
        private void DoPull(GachaType type, int count, GachaPayment pay, string bannerId)
        {
            if (pay != GachaPayment.Ad) { Pull(type, count, pay, bannerId); return; }
            if (!Content.GachaConfig.Types.TryGetValue(type, out var def)) return;
            Session.Ads.Show(def.AdPlacementId, ad => { if (ad.Ok) Pull(type, 1, GachaPayment.Ad, bannerId, ad.Value); });
        }

        /// <summary>A featured item on its tier's pedestal and aura, the art bobbing above the disc; side ones smaller, named.</summary>
        private void FeaturedStage(RectTransform hero, BannerFeature f, float x, float w, float bottom, string name, bool side)
        {
            var st = KitReveal.Pedestal(hero, (int)f.Tier, w, name);
            st.Root.anchorMin = st.Root.anchorMax = new Vector2(x, 0);
            st.Root.pivot = new Vector2(0.5f, 0);
            st.Root.anchoredPosition = new Vector2(0, bottom);
            var art = SummonKit.Img(st.Root, FeaturedSprite(f.Kind, f.Id), "FeaturedSprite");
            float a = w * 0.8f;
            SummonKit.Place(art, new Vector2(0.5f, 0), new Vector2(0, w * 0.34f), new Vector2(a, a));
            if (Application.isPlaying) UiBob.On(art.rectTransform, w * 0.02f, 2.4f);
            // tap a featured item: what it does (owner playtest 2026-12-02: "I want to know right away what I'm pulling for")
            ItemTip.Tappable(art.rectTransform, () => App.ModalLayer, f.Kind, f.Id, FeaturedName(f.Kind, f.Id), f.Tier, () => Content, () => State);
            if (!side) return;
            var label = KitLabel.Label(st.Root, FeaturedName(f.Kind, f.Id), 22, Color.white, TextAlignmentOptions.Center, true, KitLabelStyle.Outlined, "SideName", false);
            // inside the card: up to two lines under the side pedestal (owner playtest 2026-12-02: long names ran off the card)
            SummonKit.Place(label.rectTransform, new Vector2(0.5f, 0), new Vector2(0, -52), new Vector2(w + 20, 60));
            label.textWrappingMode = TMPro.TextWrappingModes.Normal;
            KitLabel.Fit(label, 14);
        }

        /// <summary>The featured item's art: the alien, the building, the part's icon (any other reward: its icon).</summary>
        private static Sprite FeaturedSprite(string kind, string id)
        {
            var art = kind == RewardKinds.Alien ? ArtCatalog.Alien(id) : null;
            return art != null ? art : SummonArt.RewardIcon(new Reward(kind, id, 1));
        }

        /// <summary>Placement outside any layout: anchor (<paramref name="ax"/>, <paramref name="ay"/>), pivot (0.5, ay), offset and size.</summary>
        private static void At(RectTransform rt, float ax, float ay, float x, float y, float w, float h)
        {
            var le = rt.GetComponent<LayoutElement>();
            if (le != null) le.ignoreLayout = true;
            rt.anchorMin = rt.anchorMax = new Vector2(ax, ay);
            rt.pivot = new Vector2(0.5f, ay);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        /// <summary>"Parts pull" (the pull type's name, ContentDb.Gacha).</summary>
        private string PullName(GachaType type) => Content.GachaConfig.Types.TryGetValue(type, out var d) ? d.Name : PullSectionName(type) + " pull";

        /// <summary>"1 Signal" / "10 Crates" (the pull type's currency).</summary>
        public static string TokenCost(long n, string currency) => Fmt.Amount(n, currency);

        /// <summary>Every featured item, by tier: "Laboratory (Mythic) · Blueprint Relay, Alien Signal Beacon, Part Fabricator (Legendary)".</summary>
        private string FeaturedLine(BannerTheme th)
        {
            var parts = new List<string>();
            foreach (var tier in new[] { Rarity.Mythic, Rarity.Legendary })
            {
                var names = new List<string>();
                foreach (var f in th.FeaturedIn(tier)) names.Add(FeaturedName(f.Kind, f.Id));
                if (names.Count > 0) parts.Add(string.Join(", ", names) + " (" + tier + ")");
            }
            return parts.Count > 0 ? string.Join(" · ", parts) : FeaturedName(th.FeaturedKind, th.FeaturedId);
        }

        /// <summary>The featured item's name, without its rarity ("Plasma Blaster").</summary>
        private string FeaturedName(string kind, string id)
        {
            if (kind == RewardKinds.Part && id != null && Content.PartsConfig.Defs.TryGetValue(id, out var pd)) return pd.Name;
            if (kind == RewardKinds.Alien) return Content.AlienType(id)?.Name ?? id;
            if (kind == RewardKinds.Blueprint) return Content.Blueprint(id)?.Name ?? id;
            return Fmt.Reward(new Reward(kind, id, 1), Content);
        }

        /// <summary>
        /// The visible, fixed pity of the pull type: "Mythic 37/100" and "Legendary 12/40" (rarity colours) as two progress bars,
        /// and the 10-pull rule. Nothing else changes the odds (docs/design/pull-system.md).
        /// </summary>
        public static RectTransform PityRow(Transform parent, GachaType type, GachaTypeDef def, GameState state, ContentDb content)
        {
            var pity = GachaSystem.Pity(state, content, type);
            var col = Ui.Column(parent, 6, 14, new Color(0.08f, 0.04f, 0.06f, 0.75f), "Pity");
            if (pity.MythicPity > 0) PityBar(col, "PityMythic", "Mythic " + pity.Mythic + "/" + pity.MythicPity, (float)pity.Mythic / pity.MythicPity, Rarity.Mythic);
            if (pity.LegendaryPity > 0) PityBar(col, "PityLegendary", "Legendary " + pity.Legendary + "/" + pity.LegendaryPity, (float)pity.Legendary / pity.LegendaryPity, Rarity.Legendary);
            var rule = Ui.Label(parent, "Guaranteed Mythic by pull " + pity.MythicPity + ", Legendary by pull " + pity.LegendaryPity + " (fixed, never changes)."
                + (def.TenPullGuarantee ? " Every 10× pull has at least one " + def.TenPullMinTier + "." : ""), Theme.FontSmall, Theme.Cream, TextAnchor.MiddleCenter);
            rule.name = "PityRule";
            return col;
        }

        private static void PityBar(Transform parent, string name, string text, float value, Rarity r)
        {
            var row = Ui.Row(parent, 44, 12, null, 0, name + "Row");
            var label = Ui.Display(row, text, Theme.FontSmall, Theme.RarityColor(r), TextAnchor.MiddleLeft, name);
            Ui.Size(label, 270, 44, 0);
            var bar = Ui.Bar(row, value, Theme.RarityColor(r), null, 30);
            bar.Holder.name = name + "Bar";
        }

        private string _lastBanner;

        private void Pull(GachaType type, int count, GachaPayment pay, string bannerId, string adToken = null)
        {
            Run(new GachaPull { PullType = type, Count = count, Payment = pay, BannerId = bannerId, AdToken = adToken }, r =>
            {
                if (!r.Ok) return;
                var result = r.Payload as GachaPullResult ?? (r.Payload as JToken)?.ToObject<GachaPullResult>(ClientJson.WireSerializer);
                if (result != null) { _lastBanner = bannerId; Reveal(result, type, bannerId); }
            });
        }

        /// <summary>The shared pull reveal (SG1): charge → crack → deal → hold → banner; Pull ×1 / ×10 again with tokens or Diamonds.</summary>
        public UiModal Reveal(GachaPullResult result) => Reveal(result, result.Type, result.BannerId ?? _lastBanner);

        public UiModal Reveal(GachaPullResult result, GachaType type, string bannerId)
        {
            // the portal chamber (owner's sketch 05): one animation for the Aliens, Parts and Blueprints pulls
            var o = new RevealOptions { Title = result.Items.Count > 1 ? result.Items.Count + "× " + PullName(type) : PullName(type), Skip = SummonEventScreen.SkipAnimation, Chamber = true };
            if (Content.GachaConfig.Types.TryGetValue(type, out var def))
            {
                foreach (int n in new[] { 1, 10 })
                {
                    int count = n;
                    var c = PullOption(type, def, n);
                    o.Again.Add(new RevealAction
                    {
                        Caption = c.Caption, Name = "Again:" + n, Plain = true, Icon = c.Icon, Cost = c.Caption,
                        Can = c.Can, Face = c.Face,
                        OnClick = () => DoPull(type, count, c.Pay, bannerId),
                    });
                }
            }
            return PullReveal.Show(App.ModalLayer, PullReveal.FromGacha(result, Content, State, Now), o);
        }

        /// <summary>
        /// The banner's "?" ("Modal:PullInfo"): every featured item by tier, the featured share and the time left (a banner),
        /// the visible pity counters and rule (<see cref="PityRow"/>), the published odds by tier and the shard note.
        /// </summary>
        public UiModal PullInfo(GachaType type, string bannerId)
        {
            if (!Content.GachaConfig.Types.TryGetValue(type, out var def)) return null;
            var banner = bannerId != null ? GachaSystem.ActiveBanner(Content, type, Now) : null;
            var odds = GachaSystem.GetOdds(Content, type, bannerId, Now);
            return KitV2.Dialog(App.ModalLayer, banner != null ? banner.Theme.Name : "Standard " + PullSectionName(type), b =>
            {
                if (banner != null)
                {
                    var th = banner.Theme;
                    Ui.Display(b, "Featured: " + FeaturedLine(th), Theme.FontNormal, Theme.Cream, TextAnchor.MiddleCenter, "FeaturedLine").textWrappingMode = TextWrappingModes.Normal;
                    Ui.Label(b, Fmt.Whole(th.FeaturedShare * 100) + "% of each featured tier's results are featured · ends in " + Fmt.Duration(banner.EndMs - Now),
                        Theme.FontSmall, Theme.Cream, TextAnchor.MiddleCenter, "FeaturedShare");
                }
                PityRow(b, type, def, State, Content);
                Ui.Display(b, "Published odds", Theme.FontNormal, Theme.Gold, TextAnchor.MiddleLeft, "OddsTitle");
                foreach (var tier in odds.Tiers)
                {
                    var items = new List<string>();
                    foreach (var it in tier.Items)
                    {
                        if (items.Count >= 6) { items.Add("…"); break; }
                        items.Add(Fmt.Reward(new Reward(it.Kind, it.Id, it.Amount, it.Rarity), Content) + (it.Featured ? " (featured)" : "") + " " + Fmt.Odds(it.Percent));
                    }
                    Ui.Label(b, "<b>" + tier.Tier + " " + Fmt.Odds(tier.Percent) + (tier.FeaturedPercent > 0 ? " · " + Fmt.Whole(tier.FeaturedPercent) + "% featured" : "") + "</b>  "
                        + string.Join(", ", items), 22, Theme.RarityColor(tier.Tier), TextAnchor.MiddleLeft, "Odds:" + tier.Tier).richText = true;
                }
                if (odds.BatchShards > 0 && type != GachaType.Part) Note(b, "A blueprint or alien is " + odds.BatchShards + " shards: the first unlocks it.");
            }, null, KitV2.DialogWidth, null, "PullInfo");
        }
    }
}
