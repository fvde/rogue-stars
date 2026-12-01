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
        /// <summary>Pull sections in display order; each shows once its pull feature is unlocked (GachaSystem.FeatureFor).</summary>
        private static readonly GachaType[] PullTypes = { GachaType.Alien, GachaType.Blueprint, GachaType.Part };
        private bool _standard;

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

        /// <summary>Height of the featured banner (<c>05 modal_reward</c>: gold wings and star on top, light rays from the bottom).</summary>
        public const float BannerHeight = 800;

        /// <summary>
        /// A pull section: the Featured / Standard chips (while a banner runs), the banner (<see cref="BannerHero"/>), then the
        /// pull buttons: the free 10× (gold, the red "!"), Pull ×1 / ×10 with the pull currency (<c>price_button_purple</c>) and
        /// with Diamonds (<c>price_button_blue</c>), the ad pull. A cost the balance does not cover turns red.
        /// </summary>
        private void BuildPulls(RectTransform body, GachaType type)
        {
            if (!Content.GachaConfig.Types.TryGetValue(type, out var def)) { Note(body, "Not available."); return; }

            var banner = GachaSystem.ActiveBanner(Content, type, Now);
            if (banner != null)
            {
                var mode = Kit.TabChips(body, new[] { "Featured", "Standard" }, _standard ? 1 : 0, i => { _standard = i == 1; Refresh(); }, 76);
                mode.Buttons[0].transform.parent.name = "BannerMode";
                foreach (var b in mode.Buttons) b.name = "Mode:" + b.name.Substring(b.name.IndexOf(':') + 1); // not section chips ("Tab:")
            }
            bool useBanner = banner != null && !_standard;
            string bannerId = useBanner ? banner.Id : null;
            BannerHero(body, type, useBanner ? banner : null);

            long tokens = State.Wallet.Get(def.TokenCurrency);
            long dia = State.Wallet.Get(Currencies.Diamonds);
            var tokenIcon = KitV2.CurrencyIcon(def.TokenCurrency);
            var diaIcon = KitV2.CurrencyIcon(Currencies.Diamonds);
            int free = State.Gacha.FreePulls(type);
            if (free > 0)
            {
                var fb = KitShop.PriceButton(body, KitShop.Coins, "Free 10× pull" + (free > 1 ? " (" + free + ")" : ""), tokenIcon,
                    () => Pull(type, 10, GachaPayment.Free, bannerId), -1, 100, true, "Pull:10:free");
                Kit.NotifyDot(fb.transform); // the one red "!": a free 10× waits
            }
            var grid = Ui.Row(body, 0, 18, null, 0, "PullButtons");
            grid.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = false;
            foreach (int n in new[] { 1, 10 })
            {
                int count = n;
                long tokenCost = n == 1 ? def.TokenCost1 : def.TokenCost10, diaCost = n == 1 ? def.DiamondCost1 : def.DiamondCost10;
                var col = Ui.Column(grid, 10, 0, null, "Pull×" + n);
                Ui.Size(col, -1, -1, 1);
                var cap = KitLabel.Label(col, "Pull ×" + n, 42, Color.white, TextAlignmentOptions.Center, true, KitLabelStyle.Outlined, "Caption", false);
                Ui.Size(cap.rectTransform, -1, 52, 1, 0);
                PullButton(col, KitShop.Summon, tokenIcon, Fmt.Num(tokenCost), tokens >= tokenCost, () => Pull(type, count, GachaPayment.Tokens, bannerId), "Pull:" + n + ":tokens");
                PullButton(col, KitShop.Diamonds, diaIcon, Fmt.Num(diaCost), dia >= diaCost, () => Pull(type, count, GachaPayment.Diamonds, bannerId), "Pull:" + n + ":diamonds");
            }
            if (!string.IsNullOrEmpty(def.AdPlacementId))
            {
                int left = ShopSystem.AdViewsLeft(State, Content, def.AdPlacementId, Now);
                KitShop.PriceButton(body, left > 0 ? KitShop.Coins : KitShop.Off, "Free pull (ad) · " + left + " left today", null, () => Session.Ads.Show(def.AdPlacementId, ad =>
                {
                    if (ad.Ok) Pull(type, 1, GachaPayment.Ad, bannerId, ad.Value);
                }), -1, 100, left > 0, "Pull:1:ad");
            }
        }

        /// <summary>
        /// The banner on <c>05 modal_reward</c>: the headline featured item big on its tier's pedestal and aura
        /// (<see cref="KitReveal.Pedestal"/>), up to two more featured items on smaller pedestals beside it (named), the headline's
        /// name and its tier on the tier's ribbon (<see cref="KitRarity"/>); on top the banner's name, the time left and the round
        /// "?" (<see cref="PullInfo"/>). The standard pool shows an Epic crate (every 10× holds an Epic or better).
        /// </summary>
        private void BannerHero(RectTransform body, GachaType type, ActiveBannerInfo banner)
        {
            var hero = Ui.Rect(body, "BannerCard");
            Ui.Size(hero, -1, BannerHeight, 1, 0);
            var frame = hero.gameObject.AddComponent<Image>();
            frame.raycastTarget = false;
            if (!Kit3Art.Apply(frame, Kit3Art.Get(Kit3Art.Panels + "modal_reward"))) frame.color = Theme.PanelAlt;

            var th = banner?.Theme;
            if (th == null)
            {
                var crate = KitReveal.Crate(hero, (int)Rarity.Epic, 440, "FeaturedStage");
                At(crate.Stage.Root, 0.5f, 0, 0, 90, 440, 528);
            }
            else
            {
                // the headline item and the further featured ones, Mythic before Legendary
                var all = new List<BannerFeature>();
                foreach (var tier in new[] { Rarity.Mythic, Rarity.Legendary }) all.AddRange(th.FeaturedIn(tier));
                if (all.Count == 0) all.Add(new BannerFeature { Kind = th.FeaturedKind, Id = th.FeaturedId, Rarity = th.FeaturedRarity, Tier = th.FeaturedTier });
                var head = all[0];
                for (int i = 1; i < all.Count && i <= 2; i++) FeaturedStage(hero, all[i], i == 1 ? 0.15f : 0.85f, 210, 250, "FeaturedSide" + i, true);
                FeaturedStage(hero, head, 0.5f, 380, 210, "FeaturedStage", false);
                var name = KitLabel.Label(hero, FeaturedName(head.Kind, head.Id), 54, Color.white, TextAlignmentOptions.Center, true, KitLabelStyle.Outlined, "Featured", false);
                At(name.rectTransform, 0.5f, 0, 0, 160, all.Count > 1 ? 480 : 820, 66); // clear of the side names
                KitLabel.Fit(name, 30);
                var ribbon = KitShop.Tag(hero, KitRarity.Of((int)head.Tier).Ribbon, head.Tier.ToString(), 300, 90, "FeaturedTier");
                At(ribbon, 0.5f, 0, 0, 70, 300, 90);
                if (all.Count > 3)
                {
                    var more = KitLabel.Label(hero, "+" + (all.Count - 3) + " more featured", 28, Theme.Cream, TextAlignmentOptions.Center, false, KitLabelStyle.Outlined, "MoreFeatured", false);
                    At(more.rectTransform, 0.85f, 0, 0, 170, 220, 40);
                    KitLabel.Fit(more, 20);
                }
            }

            // on top of the stage: the name, the "?", the time left on an amber ribbon over the frame's top left
            var title = KitLabel.Label(hero, th != null ? th.Name : "Standard " + PullSectionName(type), 58, Color.white, TextAlignmentOptions.Center, true, KitLabelStyle.Outlined, "BannerName", false);
            At(title.rectTransform, 0.5f, 1, 0, -100, 640, 72);
            KitLabel.Fit(title, 34);
            if (banner != null)
            {
                var tag = KitShop.Tag(hero, "amber", "", 400, 84, "Tag:Ends");
                At(tag, 0, 1, 220, -10, 400, 84);
                var ends = tag.Find("Face/Text").GetComponent<TMP_Text>();
                ends.name = "EndsIn";
                Live(ends, () => Fmt.Duration(banner.EndMs - Now) + " left");
            }
            var help = KitV2.HelpButton(hero, () => PullInfo(type, banner?.Id), 92);
            help.name = "PullInfo";
            At((RectTransform)help.transform, 1, 1, -96, -90, 92, 92);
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
            if (!side) return;
            var label = KitLabel.Label(st.Root, FeaturedName(f.Kind, f.Id), 28, Color.white, TextAlignmentOptions.Center, true, KitLabelStyle.Outlined, "SideName", false);
            SummonKit.Place(label.rectTransform, new Vector2(0.5f, 0), new Vector2(0, -38), new Vector2(w + 40, 40));
            KitLabel.Fit(label, 20);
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

        /// <summary>A pull price button (kit v3 <c>price_button_&lt;colour&gt;</c>, currency icon + cost); the cost turns red when the balance is short.</summary>
        private static void PullButton(Transform col, string colour, Sprite icon, string cost, bool can, System.Action onClick, string name)
        {
            var b = KitShop.PriceButton(col, colour, cost, icon, onClick, -1, 96, can, name);
            if (can) return;
            foreach (var t in b.GetComponentsInChildren<TMP_Text>(true)) if (t.name == "Text") t.color = Theme.Bad; // SM2/SG2: the price, not have/need
        }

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
                    long tokenCost = n == 1 ? def.TokenCost1 : def.TokenCost10;
                    long diaCost = n == 1 ? def.DiamondCost1 : def.DiamondCost10;
                    bool tokens = State.Wallet.Get(def.TokenCurrency) >= tokenCost;
                    o.Again.Add(new RevealAction
                    {
                        Caption = "Pull ×" + n, Name = "Again:" + n,
                        Icon = tokens ? SummonArt.IconOfCurrency(def.TokenCurrency) : "diamond",
                        Cost = tokens ? TokenCost(tokenCost, def.TokenCurrency) : Fmt.Num(diaCost),
                        Can = tokens || State.Wallet.Get(Currencies.Diamonds) >= diaCost,
                        Face = tokens ? Theme.Accent : Theme.Premium,
                        OnClick = () => Pull(type, count, tokens ? GachaPayment.Tokens : GachaPayment.Diamonds, bannerId),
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
