using System.Collections.Generic;
using RogueStars.Client.App;
using RogueStars.Client.UiKit;
using RogueStars.Client.World;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Screens
{
    /// <summary>
    /// Rewards as tiles (owner playtest 2026-12-02: never "100 Diamonds, 2 Crates" as text): one kit reward slot per reward,
    /// its icon on the rarity tile, the amount inside. Only rewards with a use now (as <see cref="Fmt.Rewards(IEnumerable{Reward}, ContentDb, GameState, long)"/>).
    /// </summary>
    public static class RewardTiles
    {
        /// <summary>A left-aligned row of reward tiles of <paramref name="size"/>; returns the row ("—" label when nothing is usable yet).</summary>
        public static RectTransform Row(Transform parent, IEnumerable<Reward> rewards, ContentDb c, GameState s, long now, float size, string name = "Rewards", string state = "open")
        {
            var row = Ui.Row(parent, size, 8, null, 0, name);
            var h = row.GetComponent<HorizontalLayoutGroup>();
            h.childAlignment = TextAnchor.MiddleLeft; h.childForceExpandWidth = false;
            var list = s != null && rewards != null ? RewardGate.Usable(s, c, rewards, now) : new List<Reward>(rewards ?? new Reward[0]);
            if (list.Count == 0) { Ui.Label(row, "—", 26, Theme.TextDim, TextAnchor.MiddleLeft, "None"); return row; }
            foreach (var r in list) Tile(row, r, c, size, state);
            return row;
        }

        /// <summary>One reward tile: icon, rarity frame, the amount ("1.2K" for currencies, "×3" for several items).</summary>
        public static RectTransform Tile(Transform parent, Reward r, ContentDb c, float size, string state = "open")
        {
            string amount = r.Kind == RewardKinds.Currency ? Fmt.Num(r.Amount) : r.Amount > 1 ? "×" + Fmt.Num(r.Amount) : "";
            return KitV2.RewardSlot(parent, SummonArt.RewardIcon(r), amount, size, (int)PullReveal.TierOf(r, c), state, "Reward:" + r.Kind + ":" + r.Id);
        }
    }
}
