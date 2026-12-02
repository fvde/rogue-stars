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

        private RectTransform _rail;
        private int _railTab = -1;

        protected override void Build(RectTransform body)
        {
            // the tabs as the side rail (owner playtest 2026-12-02)
            if (_rail == null || _railTab != Tab)
            {
                _railTab = Tab;
                var tabs = new System.Collections.Generic.List<SideTabs.Tab> { new SideTabs.Tab("0", "Parts", SideTabs.Icon("icon_parts", "equip")), new SideTabs.Tab("1", "Runes", SideTabs.Icon("icon_runes", "skills")) };
                _rail = SideTabs.Build(BodyFrame, body, tabs, Tab.ToString(), id => { Tab = int.Parse(id); Refresh(); }, _rail);
            }
            if (Tab == 1) { Runes(body); return; } // keyed parts inside (in-place updates)
            BuildInventory(body, "Parts");
        }
    }
}
