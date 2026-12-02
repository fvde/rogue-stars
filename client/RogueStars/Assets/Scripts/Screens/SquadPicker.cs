using System;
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
    /// THE squad picker (owner 2026-12-02: "a better UI with just the icons of the aliens"): every owned alien not in the squad as an
    /// icon tile (the shared reward slot: its rarity frame, the alien centred, its stars bottom right), best rarity and stars first;
    /// a tap seats it at the Launch Pod. Used by the Aliens screen's empty seats and the Launch Pod's "+".
    /// </summary>
    public static class SquadPicker
    {
        public const float TileSize = 160, Gap = 16;
        public const int Columns = 4;

        /// <summary>The aliens that can take a seat: owned, not in the squad; best rarity, then stars, then id.</summary>
        public static List<OwnedAlien> Candidates(GameState s, ContentDb c)
        {
            var list = new List<OwnedAlien>();
            foreach (var a in s.Aliens.Owned.Values) if (!s.Aliens.Squad.Contains(a.TypeId)) list.Add(a);
            list.Sort((x, y) =>
            {
                var rx = c.AlienType(x.TypeId)?.Rarity ?? Rarity.Common;
                var ry = c.AlienType(y.TypeId)?.Rarity ?? Rarity.Common;
                if (rx != ry) return ry.CompareTo(rx);
                return x.Stars != y.Stars ? y.Stars.CompareTo(x.Stars) : string.CompareOrdinal(x.TypeId, y.TypeId);
            });
            return list;
        }

        /// <summary>Opens the picker over <paramref name="layer"/>; <paramref name="pick"/> gets the chosen alien's type id.</summary>
        public static UiModal Show(Transform layer, GameState s, ContentDb c, Action<string> pick)
        {
            Ui.Clear(layer);
            UiModal modal = null;
            modal = Ui.Modal(layer, "Choose a squad member", b =>
            {
                var candidates = Candidates(s, c);
                if (candidates.Count == 0) { Ui.Label(b, "Every alien already flies with the squad.", Theme.FontSmall, Theme.TextDim, TextAnchor.MiddleCenter, "NoneLeft"); return; }
                var grid = Ui.Grid(b, new Vector2(TileSize, TileSize), Columns, Gap);
                grid.name = "SquadPicks";
                grid.GetComponent<GridLayoutGroup>().childAlignment = TextAnchor.UpperCenter;
                foreach (var a in candidates)
                {
                    string id = a.TypeId;
                    var tier = (int)(c.AlienType(id)?.Rarity ?? Rarity.Common);
                    var tile = KitV2.RewardSlot(grid, ArtCatalog.Alien(id) ?? HudArt.AlienCritter(AliensScreen.FallbackColor(id)), a.Stars + "★", TileSize, tier, "open", "Pick:" + id);
                    var btn = tile.GetComponent<Button>() ?? tile.gameObject.AddComponent<Button>();
                    if (btn.targetGraphic == null) btn.targetGraphic = tile.GetComponentInChildren<Graphic>();
                    btn.onClick.RemoveAllListeners();
                    btn.onClick.AddListener(() => { Ui.Clear(layer); pick(id); });
                }
            }, new ModalButton("Close", null));
            modal.Root.name = "Modal:Seat";
            return modal;
        }
    }
}
