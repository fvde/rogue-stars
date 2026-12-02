using System;
using RogueStars.Client.App;
using RogueStars.Client.UiKit;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Screens
{
    /// <summary>
    /// THE exchange shop card (owner 2026-12-02: the Arena's medals "the same store structure as the Heroes / Mounts exchanges"): the
    /// reward frame, its title under the top ornament, the reward tile (a tap: its tooltip), the limit and the price button (the
    /// currency's icon, short amounts, shrinking text). Three to a row (<see cref="Grid"/>).
    /// </summary>
    public static class ExchangeCard
    {
        public const float Height = 420, Gap = 16;

        /// <summary>A grid of exchange cards, three to a row over <paramref name="width"/>; returns it and the card width.</summary>
        public static RectTransform Grid(Transform parent, float width, out float cell, string name = "ExchangeGrid")
        {
            cell = Mathf.Floor((Mathf.Max(600, width) - 2 * Gap) / 3);
            var grid = Ui.Grid(parent, new Vector2(cell, Height), 3, Gap);
            grid.name = name;
            return grid;
        }

        public static RectTransform Build(Transform grid, float cell, string title, Reward reward, ContentDb content, string limit, bool soldOut,
            long price, string currency, bool can, string name, Action onBuy)
        {
            var card = Ui.Rect(grid, name);
            var frame = card.gameObject.AddComponent<Image>();
            if (!Kit3Art.Apply(frame, Kit3Art.Get(Kit3Art.Panels + "modal_reward"))) frame.color = Theme.PanelAlt;
            var t = KitLabel.Label(card, title, 28, Color.white, TextAlignmentOptions.Center, true, KitLabelStyle.Outlined, "Name", false);
            SummonKit.Place(t.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -44), new Vector2(cell - 56, 56)); // under the frame's top ornament
            t.textWrappingMode = TextWrappingModes.Normal;
            KitLabel.Fit(t, 18);
            var tile = RewardTiles.Tile(card, reward, content, 150, soldOut ? "claimed" : "open");
            tile.anchorMin = tile.anchorMax = new Vector2(0.5f, 1); tile.pivot = new Vector2(0.5f, 1); tile.anchoredPosition = new Vector2(0, -104);
            var l = Ui.Label(card, limit, 24, Theme.Cream, TextAnchor.MiddleCenter, "Limit");
            SummonKit.Place(l, new Vector2(0.5f, 1), new Vector2(0, -262), new Vector2(cell - 20, 34));
            var row = Ui.Rect(card, "BuyRow");
            SummonKit.Place(row, new Vector2(0.5f, 0), new Vector2(0, 24), new Vector2(cell - 30, 100));
            var hl = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.childAlignment = TextAnchor.MiddleCenter; hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = false;
            PullRevealPlayer.FitButton(row, soldOut ? "Sold out" : SummonView.Compact(price), soldOut ? null : currency, can && !soldOut ? Theme.Accent : Theme.Button,
                can && !soldOut, "Buy:" + name.Substring(name.IndexOf(':') + 1), () => onBuy?.Invoke(), cell - 40);
            return card;
        }
    }
}
