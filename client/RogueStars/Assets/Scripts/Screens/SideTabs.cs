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

        /// <summary>Builds the rail (replacing <paramref name="old"/>) with <paramref name="active"/> raised; a tap calls <paramref name="select"/>. Returns the rail.</summary>
        public static RectTransform Build(RectTransform frame, RectTransform body, IList<Tab> tabs, string active, Action<string> select, RectTransform old)
        {
            if (old != null) Ui.DestroyGo(old.gameObject);
            var entries = new List<KitV2.RailEntry>();
            foreach (var t in tabs)
            {
                string id = t.Id;
                entries.Add(new KitV2.RailEntry { Name = "SideTab:" + t.Id, Label = t.Label, Icon = t.Icon, Badge = t.Badge, Active = t.Id == active, OnClick = () => select(id) });
            }
            var holder = Ui.Rect(frame, "SideTabs");
            holder.anchorMin = holder.anchorMax = holder.pivot = new Vector2(0, 1);
            holder.sizeDelta = new Vector2(KitV2.RailWidth, KitV2.RailHeight(entries));
            holder.anchoredPosition = new Vector2(12, -16);
            KitV2.SideRail(holder, "Rail", 0, 0, entries, null);
            holder.SetAsLastSibling();
            ShopRail.KeepClear(body);
            return holder;
        }
    }
}
