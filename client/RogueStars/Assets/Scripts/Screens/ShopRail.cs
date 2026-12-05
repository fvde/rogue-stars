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
    /// The Shop's tabs (owner, 2026-12-01): the home's side rail down the left (<see cref="KitV2.SideRail"/>, the same control,
    /// other names and icons): Portal (the pulls), Passes, Offers, Diamonds, Items. A red "!" wherever something free waits
    /// (a free or ad pull, a free ad reward, a pass claim). Shared by <see cref="ShopScreen"/> and <see cref="PassesScreen"/>;
    /// it sits on the screen's body frame (it does not scroll), the body's content keeps clear of it.
    /// </summary>
    public sealed class ShopRail
    {
        public const string Portal = "portal", Passes = "passes", Season = "season", Offers = "offers", Diamonds = "diamonds", Items = "items";
        public static readonly string[] Sections = { Portal, Passes, Season, Offers, Diamonds, Items };

        /// <summary>Content inset from the left so nothing sits under the rail.</summary>
        public const float Inset = KitV2.RailWidth + 24;

        private RectTransform _rail;
        private string _key;

        public static string Label(string section) =>
            section == Portal ? "Portal" : section == Passes ? "Passes" : section == Season ? "Season" : section == Offers ? "Offers" : section == Diamonds ? "Diamonds" : "Items";

        private static Sprite Icon(string section)
        {
            switch (section)
            {
                case Portal: return KitArt.Get("icon_shop_portal") ?? Kit3Art.Get(Kit3Art.Shop + "portal_gate");
                case Passes: return KitArt.Get("icon_pass") ?? Kit3Art.Get(Kit3Art.Icons + "ticket");
                case Season: return KitArt.Get("icon_season") ?? Kit3Art.Get(Kit3Art.Icons + "crown") ?? Kit3Art.Get(Kit3Art.Icons + "ticket");
                case Offers: return KitArt.Get("icon_offers") ?? Kit3Art.Get(Kit3Art.Icons + "gift");
                case Diamonds: return KitArt.Get("icon_diamond_shop") ?? Kit3Art.Get(Kit3Art.Shop + "diamond_small_pile") ?? KitArt.Get("icon_diamond");
                default: return KitArt.Get("icon_items") ?? KitArt.Get("icon_crates") ?? Kit3Art.Get(Kit3Art.Icons + "inventory");
            }
        }

        /// <summary>Whether a section has something free waiting (its red "!").</summary>
        public static bool Badge(GameState s, ContentDb c, long now, string section)
        {
            switch (section)
            {
                case Portal:
                    if (HubLayout.ShopNewToday(s, c, now)) return true; // a pull section opened today
                    foreach (var t in ShopScreen.PullSections(s, c))
                        if (s.Gacha.FreePulls(t) > 0 || AdPullLeft(s, c, t, now)) return true;
                    return false;
                case Passes: return ShopSystem.PassClaimables(s, c, now).Exists(p => p.Kind != PassClaimKind.SeasonLevel);
                case Season: return ShopSystem.PassClaimables(s, c, now).Exists(p => p.Kind == PassClaimKind.SeasonLevel);
                case Diamonds: case Items:
                    foreach (var ad in ShopScreen.AdsFor(s, c, now, section)) if (ShopSystem.AdViewsLeft(s, c, ad.Id, now) > 0) return true;
                    return false;
                default: return false;
            }
        }

        /// <summary>An ad pull of the type is left today.</summary>
        public static bool AdPullLeft(GameState s, ContentDb c, GachaType t, long now) =>
            c.GachaConfig.Types.TryGetValue(t, out var def) && !string.IsNullOrEmpty(def.AdPlacementId) && ShopSystem.AdViewsLeft(s, c, def.AdPlacementId, now) > 0;

        /// <summary>Anything free anywhere in the Shop (the nav's Shop tab shows the red "!").</summary>
        public static bool AnyFree(GameState s, ContentDb c, long now)
        {
            foreach (var sec in Sections) if (sec != Passes && sec != Season && Badge(s, c, now, sec)) return true;
            return false;
        }

        /// <summary>Builds (or keeps) the rail on <paramref name="frame"/> with <paramref name="active"/> open; a tap calls <paramref name="select"/>.</summary>
        public void Build(RectTransform frame, string active, GameState s, ContentDb c, long now, Action<string> select)
        {
            var entries = new List<KitV2.RailEntry>();
            var key = new System.Text.StringBuilder(active).Append('|');
            foreach (var sec in Sections)
            {
                string id = sec;
                bool badge = Badge(s, c, now, sec);
                key.Append(sec).Append(badge).Append(',');
                entries.Add(new KitV2.RailEntry { Name = "Shop:" + sec, Label = Label(sec), Icon = Icon(sec), Badge = badge, Active = sec == active, OnClick = () => select(id) });
            }
            if (_rail != null && _key == key.ToString()) { _rail.SetAsLastSibling(); return; }
            _rail = ScreenRail.Place(frame, "ShopRail", entries, true, _rail); // the one rail primitive (frame: the screen's root)
            _key = key.ToString();
        }

        /// <summary>Keeps a screen body's content clear of the rail.</summary>
        public static void KeepClear(RectTransform body)
        {
            var vl = body.GetComponent<VerticalLayoutGroup>();
            if (vl != null && vl.padding.left != (int)Inset) vl.padding = new RectOffset((int)Inset, vl.padding.right, vl.padding.top, vl.padding.bottom);
        }
    }
}
