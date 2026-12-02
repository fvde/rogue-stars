using RogueStars.Client.App;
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
    /// Summon event exchange shop: the type's exchange tokens (earned per draw, kept between events) buy featured shards,
    /// tickets and supplies, each limited per event (docs/design/summon-events.md).
    /// </summary>
    public sealed class SummonExchangeScreen : UiScreen
    {
        public SummonEventType Type;

        public SummonExchangeScreen() { }
        public SummonExchangeScreen(SummonEventType type) { Type = type; }

        public override string Title => "Exchange Shop";
        // the game's look (owner playtest 2026-12-02): the app's bar with the event's currencies, the nav, a back button
        public override float HeaderHeight => 0;
        protected override string ActiveMainTab => "planet";

        protected override void Build(RectTransform body)
        {
            var def = Content.SummonType(Type);
            var ev = SummonEventSystem.CurrentEvent(State, Content, Type, Now);
            var prog = SummonEventSystem.Progress(State, Content, Type, Now);
            if (def == null || ev == null) { Note(body, "No summon event running."); return; }
            var head = Ui.Row(body, 90, 16, null, 0, "Head");
            head.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            head.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
            var t = Kit.Title(head, "Exchange", 48, Color.white, TextAnchor.MiddleLeft, "Title");
            Ui.Size(t, -1, 90, 1);
            Note(body, Fmt.CurrencyName(def.TokenCurrency, Content) + " come with Rare (10), Epic (20) and Legendary (100) pulls and are kept between events. Limits reset with every event.").name = "TokenRule";
            float cell = Mathf.Floor((Mathf.Max(640, BodyFrame.rect.width - 48) - 2 * 16) / 3);
            var grid = Ui.Grid(body, new Vector2(cell, 420), 3, 16);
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
                var title = KitLabel.Label(card, ItemTitle(item, reward), 28, Color.white, TextAlignmentOptions.Center, true, KitLabelStyle.Outlined, "Name", false);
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
            }
        }

        private string ItemTitle(SummonExchangeItemDef item, Reward reward) =>
            reward.Kind == RewardKinds.HeroShards || (reward.Kind == RewardKinds.Currency && reward.Id.StartsWith("shards_"))
                ? Fmt.CurrencyName(reward.Kind == RewardKinds.HeroShards ? Currencies.HeroShards(reward.Id) : reward.Id, Content)
                : reward.Kind == RewardKinds.Alien || reward.Kind == RewardKinds.Blueprint || reward.Kind == RewardKinds.Part
                    ? "Mythic " + PullReveal.ItemName(reward, Content) // this event's pick, the same for every player
                    : item.Name;
    }
}
