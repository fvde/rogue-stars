using System;
using System.Collections.Generic;
using RogueStars.Client.UiKit;
using UnityEngine;

namespace RogueStars.Client.Screens
{
    /// <summary>
    /// A screen's tabs as the Shop's side rail (owner playtest 2026-12-02: "screens with tabs ... into the side bar structure, like
    /// the Shop and the City"): the kit side rail on the body frame's top-left (the Shop rail's size and place), the body kept clear.
    /// </summary>
    public static class SideTabs
    {
        public sealed class Tab
        {
            public string Id, Label;
            public Sprite Icon;
            public bool Badge;
            public Tab(string id, string label, Sprite icon, bool badge = false) { Id = id; Label = label; Icon = icon; Badge = badge; }
        }

        /// <summary>Kit icon by id (the owner's set), else a kit v3 icon of that name.</summary>
        public static Sprite Icon(string kitId, string kit3 = null) => KitArt.Get(kitId) ?? (kit3 != null ? Kit3Art.Get(Kit3Art.Icons + kit3) : null);

        /// <summary>Builds the tabs' rail on the screen (replacing <paramref name="old"/>) with <paramref name="active"/> raised; a tap calls <paramref name="select"/>.</summary>
        public static RectTransform Build(RectTransform screenRoot, RectTransform body, IList<Tab> tabs, string active, Action<string> select, RectTransform old)
        {
            var entries = new List<KitV2.RailEntry>();
            foreach (var t in tabs)
            {
                string id = t.Id;
                entries.Add(new KitV2.RailEntry { Name = "SideTab:" + t.Id, Label = t.Label, Icon = t.Icon, Badge = t.Badge, Active = t.Id == active, OnClick = () => select(id) });
            }
            return ScreenRail.Place(screenRoot, "SideTabs", entries, true, old, body);
        }
    }

    /// <summary>
    /// THE side rail of a screen (owner playtest 2026-12-02: "a singular UI primitive"): the kit side rail, always the same size and
    /// the same place, <see cref="Margin"/> in from the screen's left or right edge and <see cref="Top"/> under the top bar, on the
    /// screen's root (never inside its scroll body or a scaled design). A left rail keeps the body clear (<see cref="ShopRail.KeepClear"/>).
    /// Every screen with a rail goes through here: the Shop, the City's menus and modes, the events, every tabbed screen.
    /// </summary>
    public static class ScreenRail
    {
        public const float Margin = 16, Top = 24;

        public static RectTransform Place(RectTransform screenRoot, string name, IList<KitV2.RailEntry> entries, bool left, RectTransform old, RectTransform body = null, string railName = "Rail")
        {
            if (old != null) Ui.DestroyGo(old.gameObject);
            if (entries == null || entries.Count == 0) return null;
            var holder = Ui.Rect(screenRoot, name);
            holder.anchorMin = holder.anchorMax = holder.pivot = new Vector2(left ? 0 : 1, 1);
            holder.sizeDelta = new Vector2(KitV2.RailWidth, KitV2.RailHeight(entries));
            holder.anchoredPosition = new Vector2(left ? Margin : -Margin, -Top);
            KitV2.SideRail(holder, railName, 0, 0, entries, null, true); // the home's look: each button on its own tile (owner 2026-12-02: "the same as on the home page")
            holder.SetAsLastSibling();
            if (left && body != null) ShopRail.KeepClear(body);
            return holder;
        }
    }
}
