using System.Collections.Generic;
using RogueStars.Client.App;
using RogueStars.Client.UiKit;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Screens
{
    /// <summary>
    /// Portal Patrol (owner, 2026-11-30): the home shortcut's dialog. Shows how long the worm has been patrolling (up to 12 h),
    /// what a collect gives now, the income per hour and what the next main portal adds to it, and the Quick Patrol (15 stamina
    /// for 3 hours of rewards, 3× a day). Rules: PatrolSystem.
    /// </summary>
    public static class PatrolPanel
    {
        public static UiModal Show(ClientApp app)
        {
            var s = app.Session;
            var info = PatrolSystem.Info(s.State, s.Content, s.NowMs);
            UiModal dialog = null;
            // the window stays open (owner playtest 2026-12-03): it is rebuilt with the new numbers, the reward sheet on top
            void Refresh(string title, CommandResult r)
            {
                dialog?.Close();
                Show(app);
                if (r != null && r.Ok) RewardSheet.Show(app, title, r);
            }
            var buttons = new List<ModalButton>
            {
                new ModalButton("Quick Patrol " + info.QuickStamina + " ⚡ (" + info.QuickLeft + " left)", () =>
                {
                    if (info.QuickLeft <= 0) { app.Feedback.Tip("No quick patrols left today. Back tomorrow."); return; }
                    if (!s.State.Wallet.CanAfford(Currencies.Stamina, info.QuickStamina)) { app.Feedback.Tip("Not enough stamina."); return; }
                    s.Run(new QuickPatrol(), r => Refresh("Quick patrol", r)); // what it brought, in the reward sheet
                }, null, true),
                new ModalButton(info.Pending.Count > 0 ? "Collect" : "Nothing yet", () =>
                {
                    if (info.Pending.Count == 0) { app.Feedback.Tip("Your worm just set out. Rewards pile up by the minute."); return; }
                    s.Run(new ClaimPatrol(), r => Refresh("Patrol haul", r));
                }, Theme.Accent, true),
            };
            dialog = KitV2.Dialog(app.ModalLayer, "Portal Patrol", b => Body(b, s, info), buttons, onClose: () => { }, name: "Patrol");
            return dialog;
        }

        private static void Body(RectTransform b, GameSession s, PatrolInfo info)
        {
            double h = info.ElapsedMs / 3_600_000.0, cap = info.CapMs / 3_600_000.0;
            var status = Ui.Label(b, info.ElapsedMs >= info.CapMs
                ? "The patrol is full: collect to keep it going."
                : "Patrolling for " + Duration(info.ElapsedMs) + " of " + Mathf.RoundToInt((float)cap) + "h.", Theme.FontNormal, Theme.Text, TextAnchor.MiddleCenter, "Status");
            status.textWrappingMode = TMPro.TextWrappingModes.Normal;
            Ui.Bar(b, cap > 0 ? (float)(h / cap) : 0, Theme.Accent, null, 36).Holder.name = "PatrolBar";

            Ui.Label(b, "Collect now", Theme.FontSmall, Theme.TextDim, TextAnchor.MiddleCenter, "PendingTitle");
            RewardRow(b, info.Pending, "Pending");

            Ui.Label(b, "Per hour · after your next portal", Theme.FontSmall, Theme.TextDim, TextAnchor.MiddleCenter, "RatesTitle");
            var rates = Ui.Row(b, 64, 18, null, 0, "Rates");
            rates.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            foreach (var r in info.Rates)
            {
                var cell = Ui.Row(rates, 64, 6, null, 0, "Rate:" + r.Currency);
                Icon(cell, r.Currency, 52);
                Ui.Label(cell, Rate(r.PerHour) + " → " + Rate(r.PerHourNext), Theme.FontSmall, Theme.Text, TextAnchor.MiddleLeft, "Text");
            }
        }

        private static void RewardRow(RectTransform parent, List<Reward> rewards, string name)
        {
            // the haul as reward tiles (a tap: its tooltip)
            var row = Ui.Row(parent, 120, 14, null, 0, name);
            row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            if (rewards.Count == 0) { Ui.Label(row, "–", Theme.FontNormal, Theme.TextDim, TextAnchor.MiddleCenter, "None"); return; }
            foreach (var r in rewards) RewardTiles.Tile(row, r, AppBootstrap.Current?.Session?.Content, 110);
        }

        private static void Icon(RectTransform parent, string currency, float size)
        {
            var go = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = KitV2.CurrencyIcon(currency); img.preserveAspect = true; img.raycastTarget = false;
            Ui.Size(img, size, size, 0);
        }

        private static string Rate(double perHour) => perHour >= 10 ? NumFmt.Abbrev(System.Math.Round(perHour)) : perHour.ToString(perHour < 1 ? "0.00" : "0.#");

        private static string Duration(long ms)
        {
            long m = ms / 60_000;
            return m >= 60 ? (m / 60) + "h " + (m % 60) + "m" : m + "m";
        }
    }
}
