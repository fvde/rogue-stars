using System;
using System.Collections.Generic;
using RogueStars.Client.App;
using RogueStars.Client.UiKit;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Screens
{
    /// <summary>
    /// The one way rewards are shown after a claim (owner playtest 2026-12-02: "unify all rewards experience"): the moment's
    /// banner (its title), then one reward box per item actually received, random ones already rolled to the exact item
    /// ("reward_rolled"), each tappable for its tooltip (<see cref="ItemTip"/>); Collect closes it.
    /// </summary>
    public static class RewardSheet
    {
        /// <summary>What a command granted, exactly: "reward" events (wildcards replaced by their "reward_rolled" items), currencies summed.</summary>
        public static List<Reward> FromEvents(IEnumerable<GameEvent> events)
        {
            var list = new List<Reward>();
            if (events == null) return list;
            foreach (var e in events)
            {
                if (e.Type != "reward" && e.Type != "reward_rolled") continue;
                string A(int i) => i < e.Args.Count ? e.Args[i] : "";
                if (e.Type == "reward" && A(1) == RogueStars.Rules.Systems.RewardWildcard.Any) continue; // its rolled items follow
                long.TryParse(A(2), out long amount);
                int.TryParse(A(3), out int rarity);
                var same = list.Find(r => r.Kind == A(0) && r.Id == A(1) && r.Rarity == rarity);
                if (same != null) same.Amount += amount;
                else list.Add(new Reward(A(0), A(1), amount, rarity));
            }
            return list;
        }

        /// <summary>Shows the sheet for a claim's result (nothing when it granted nothing). Returns the modal or null.</summary>
        public static UiModal Show(ClientApp app, string title, CommandResult result) =>
            result != null && result.Ok ? Show(app, title, FromEvents(result.Events)) : null;

        public static UiModal Show(ClientApp app, string title, IList<Reward> rewards)
        {
            if (rewards == null || rewards.Count == 0) return null;
            var c = app.Session.Content;
            var s = app.Session.State;
            UiModal modal = null;
            modal = Ui.Modal(app.ModalLayer, title, box =>
            {
                const int cols = 4;
                const float size = 170;
                for (int i = 0; i < rewards.Count; i += cols)
                {
                    var row = Ui.Row(box, size + 8, 14, null, 0, "RewardRow");
                    var hl = row.GetComponent<HorizontalLayoutGroup>();
                    hl.childAlignment = TextAnchor.MiddleCenter; hl.childForceExpandWidth = false;
                    for (int j = i; j < i + cols && j < rewards.Count; j++)
                    {
                        var r = rewards[j];
                        var tile = RewardTiles.Tile(row, r, c, size);
                        if (r.Kind != RewardKinds.Currency)
                            ItemTip.Tappable(tile, () => app.ModalLayer, r.Kind, r.Id, PullReveal.ItemName(r, c), PullReveal.TierOf(r, c), () => c, () => s);
                    }
                }
            }, new ModalButton("Collect", null));
            if (modal != null) modal.Root.name = "RewardSheet";
            return modal;
        }
    }
}
