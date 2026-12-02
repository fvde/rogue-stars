using RogueStars.Client.App;
using RogueStars.Client.UiKit;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using UnityEngine;

namespace RogueStars.Client.Screens
{
    /// <summary>
    /// Parts: the same gear inventory as the Worm tab without the worm (every owned part, filters, sort, detail, merge
    /// picker, awakening: <see cref="GearScreen"/>) plus the rune inventory tab. Opened by the Worm's Runes button and deep
    /// links. Feeding and the Replicator are the Forge building's (<see cref="ForgeScreen"/>).
    /// </summary>
    public sealed class PartsScreen : GearScreen
    {
        private static readonly string[] Tabs = { "Parts", "Runes" };

        /// <summary>0 = parts, 1 = runes.</summary>
        public int Tab;

        public override string Title => "Parts";

        public override string Subtitle =>
            Fmt.Pay(State.Wallet.Get(Currencies.Ore), Currencies.Ore) + "   " + Fmt.Pay(State.Wallet.Get(Currencies.GearCores), Currencies.GearCores)
            + "   " + (Fmt.Icon(ProgressionCurrencies.PartAwakenCores) is string aw ? State.Wallet.Get(ProgressionCurrencies.PartAwakenCores) + "/" + Content.PartsConfig.AwakenCost + " " + aw
                : "Awaken Cores " + State.Wallet.Get(ProgressionCurrencies.PartAwakenCores) + "/" + Content.PartsConfig.AwakenCost);

        protected override string ActiveMainTab => "worm"; // a page of the Worm tab

        protected override void Build(RectTransform body)
        {
            Part(body, "tabs", K(Tab), b => Ui.TabBar(b, Tabs, Tab, i => { Tab = i; Refresh(); }, 76));
            if (Tab == 1) { Runes(body); return; } // keyed parts inside (in-place updates)
            BuildInventory(body, "Parts");
        }
    }
}
