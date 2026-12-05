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
    /// The season pass, its own Shop tab (owner 2026-12-05: "redesign the season pass into its own tab in the store and make it two
    /// snakes next to each other, for free season and premium season"): the season's level, XP and time left, the Premium
    /// purchase and "Claim all"; under it the free track and the premium track side by side, each a reward snake of its levels
    /// (RewardSnake, two columns): a reached level's tile is ready to claim (premium: once Premium is owned), the line fills with the
    /// season level.
    /// </summary>
    public sealed class SeasonScreen : UiScreen
    {
        public override string Title => "Season pass";
        public override float HeaderHeight => 0;
        protected override string ActiveMainTab => HubLayout.ShopTab;
        private readonly ShopRail _rail = new ShopRail();

        private void Select(string section)
        {
            if (section == ShopRail.Season) return;
            if (section == ShopRail.Passes) { App.Router.Replace(new PassesScreen()); return; }
            App.Router.Replace(ShopScreen.Of(section));
        }

        protected override void Build(RectTransform body)
        {
            ShopRail.KeepClear(body);
            _rail.Build(Root, ShopRail.Season, State, Content, Now, Select);
            Kit.Ribbon(body, "Season " + (ShopSystem.SeasonIndex(Content, Now) + 1), new Color32(0x5A, 0x4A, 0x9C, 255));
            if (!Session.IsUnlocked(Features.SeasonPass)) { Note(body, "Locked: " + Requirements.Describe(Content, Content.Feature(Features.SeasonPass)?.Requires ?? new RequirementSet())); return; }
            var sp = Content.SeasonPass;
            int level = ShopSystem.SeasonLevel(State, Content);
            bool premium = ShopSystem.HasPremiumSeason(State, Content, Now);
            long xp = ShopSystem.SeasonXp(State, Content);

            var card = Card(body, Theme.Header);
            Kit.ProgressPill(card, sp.XpPerLevel > 0 ? (xp % sp.XpPerLevel) / (float)sp.XpPerLevel : 0, Theme.Premium, "Level " + level + " — " + xp + " XP");
            Live(Note(card, ""), () => "Season ends in " + Fmt.Duration(ShopSystem.SeasonEndMs(Content, Now) - Now));
            var row = Ui.Row(card, 84);
            if (!premium)
            {
                var pp = Content.Product(sp.PremiumProductId);
                if (pp != null)
                {
                    bool offered = Session.IsOffered(pp.Id), pending = Session.PendingPayments.Contains(pp.Id);
                    Kit.Button(row, !offered ? "Premium: soon" : pending ? "Premium: PENDING" : "Get Premium " + Fmt.Price(pp.PriceUsdCents),
                        () => Session.Purchase(pp.Id), KitButtonColor.Premium, -1, 84, offered && !pending).name = "BuyPremium";
                }
            }
            else Ui.Label(row, "Premium owned", Theme.FontSmall, Theme.Good);
            int claimable = ShopSystem.PassClaimables(State, Content, Now).FindAll(p => p.Kind == PassClaimKind.SeasonLevel).Count;
            Kit.Button(row, claimable > 0 ? "Claim all (" + claimable + ")" : "Claim all", () => Run(new SeasonPassClaimAll(), r => RewardSheet.Show(App, "Season pass", r)),
                claimable > 0 ? KitButtonColor.Positive : KitButtonColor.Secondary, -1, 84, claimable > 0).name = "ClaimAll";

            // the two tracks side by side, each a snake of its levels
            float w = ContentWidth(body);
            var tracks = Ui.Row(body, 0, 16, null, 0, "Tracks");
            tracks.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.UpperLeft;
            Track(tracks, (w - 16) / 2, false, sp, level, premium);
            Track(tracks, (w - 16) / 2, true, sp, level, premium);
        }

        /// <summary>One track (free or premium): its title over its reward snake.</summary>
        private void Track(RectTransform parent, float w, bool premiumTrack, SeasonPassDef sp, int level, bool premiumOwned)
        {
            var col = Ui.Column(parent, 8, 0, null, premiumTrack ? "PremiumTrack" : "FreeTrack");
            Ui.Size(col, w, -1, 0, 0);
            var title = KitLabel.Label(col, premiumTrack ? (premiumOwned ? "Premium" : "Premium · locked") : "Free", 36,
                premiumTrack ? Theme.Gold : Color.white, TMPro.TextAlignmentOptions.Center, true, KitLabelStyle.Outlined, premiumTrack ? "PremiumTitle" : "FreeTitle");
            Ui.Size(title.rectTransform, w, 52, 0, 0);
            var steps = new List<RewardSnake.Step>();
            var levels = new List<int>();
            foreach (var l in sp.Levels)
            {
                var rewards = premiumTrack ? l.Premium : l.Free;
                if (rewards == null || rewards.Count == 0) continue;
                bool claimed = State.Shop.SeasonClaims.Contains((premiumTrack ? "p:" : "f:") + l.Level);
                steps.Add(new RewardSnake.Step
                {
                    At = l.Level, Reward = rewards[0], Claimed = claimed,
                    Ready = !claimed && l.Level <= level && (!premiumTrack || premiumOwned),
                    Label = "Lv " + l.Level,
                });
                levels.Add(l.Level);
            }
            RewardSnake.Build(col, w, Content, steps, level, i =>
            {
                int lv = levels[i];
                Run(new SeasonPassClaim { Level = lv, Premium = premiumTrack }, r => RewardSheet.Show(App, "Level " + lv, r));
            }, premiumTrack ? "PremiumSnake" : "FreeSnake", 2);
        }

        /// <summary>The page's content width: the body beside the rail, minus its paddings.</summary>
        private float ContentWidth(RectTransform body)
        {
            var vl = body.GetComponent<VerticalLayoutGroup>();
            float pads = vl != null ? vl.padding.left + vl.padding.right : ShopRail.Inset + 24;
            return Mathf.Max(560, BodyFrame.rect.width - pads);
        }
    }
}
