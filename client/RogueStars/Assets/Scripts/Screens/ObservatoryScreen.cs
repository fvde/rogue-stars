using System.Collections.Generic;
using RogueStars.Client.App;
using RogueStars.Client.Services;
using RogueStars.Client.UiKit;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using TMPro;
using UnityEngine;

namespace RogueStars.Client.Screens
{
    /// <summary>Active and upcoming invasions / planetary events, invasion attacks and the active modifier stack.</summary>
    public sealed class ObservatoryScreen : UiScreen
    {
        private List<InvasionInfo> _invasions;
        private string _invasionError;

        public override string Title => "Observatory";

        public override void OnShow() => LoadInvasions();

        private void LoadInvasions()
        {
            if (!Session.IsReady) return;
            Session.Service.Invasions(r =>
            {
                _invasions = r.Ok ? r.Value : null;
                _invasionError = r.Ok ? null : r.Error;
                Rebuild();
            });
        }

        protected override void Build(RectTransform body)
        {
            Invasions(body);
            Events(body);
            Upcoming(body);
            Modifiers(body);
        }

        /// <summary>One invasion on the Observatory: the calendar occurrence (rules) and, when attackable, its service instance.</summary>
        public sealed class InvasionRow
        {
            public ActiveLiveEvent Event;
            public InvasionInfo Instance;
        }

        /// <summary>
        /// One consistent invasion list: every active calendar invasion (rules <see cref="LiveOpsSystem.ActiveEvents"/>)
        /// matched with the service instance of the same rules occurrence id (online: the server materialises one
        /// instance per occurrence; offline: the local service lists the occurrences themselves), then instances the
        /// calendar does not know (server-pushed extras) with their display names. Pure (tests).
        /// </summary>
        public static List<InvasionRow> MergeInvasions(ContentDb content, List<ActiveLiveEvent> calendar, List<InvasionInfo> instances)
        {
            var rows = new List<InvasionRow>();
            var used = new HashSet<InvasionInfo>();
            foreach (var ev in calendar)
            {
                if (ev.Kind != LiveOpsKind.Invasion) continue;
                InvasionInfo match = null;
                if (instances != null)
                    foreach (var i in instances)
                        if (!used.Contains(i) && OccurrenceOf(i) == ev.OccurrenceId) { match = i; break; }
                if (match != null) used.Add(match);
                rows.Add(new InvasionRow { Event = ev, Instance = match });
            }
            if (instances != null)
                foreach (var i in instances)
                {
                    if (used.Contains(i)) continue;
                    var def = content.Invasion(i.TypeId);
                    rows.Add(new InvasionRow
                    {
                        Instance = i,
                        Event = new ActiveLiveEvent
                        {
                            OccurrenceId = OccurrenceOf(i), EventId = OccurrenceOf(i), Kind = LiveOpsKind.Invasion, RefId = i.TypeId,
                            Name = !string.IsNullOrEmpty(i.Name) ? i.Name : def?.Name ?? "Invasion",
                            StartMs = i.StartsMs, EndMs = i.EndsMs, Surprise = !i.Scheduled,
                        },
                    });
                }
            return rows;
        }

        private static string OccurrenceOf(InvasionInfo i) => string.IsNullOrEmpty(i.OccurrenceId) ? i.Id : i.OccurrenceId;

        private void Invasions(RectTransform body)
        {
            KitMeta.TitleBanner(body, KitRun.Boss, "Invasions", 680, "InvasionsBanner", 44);
            bool unlocked = Session.IsUnlocked(Features.Invasions);
            if (!unlocked) Note(body, "Invasions unlock later (" + Requirements.Describe(Content, Content.Feature(Features.Invasions)?.Requires ?? new RequirementSet()) + ").");
            else
            {
                Note(body, "Attempts left: " + State.Wallet.Get(Currencies.InvasionAttempts) + ". An attempt: 3 battles (enemies, a miniboss, the boss) with skill picks between; flee after a battle to keep the loot, a loss pays nothing.");
                if (_invasionError != null) Ui.Label(body, Fmt.Humanize(_invasionError), Theme.FontSmall, Theme.Bad);
            }
            var rows = MergeInvasions(Content, LiveOpsSystem.ActiveEvents(State, Content, Now), _invasions);
            if (rows.Count == 0) Note(body, _invasions == null && unlocked ? "Loading…" : "No invasion right now.");
            foreach (var row in rows)
            {
                var e = row.Event;
                var inst = row.Instance;
                var card = Card(body, Color.Lerp(Theme.ValenceColor(Valence.Boss), Theme.Panel, 0.7f));
                KitMeta.Skin(card, Kit3Art.Panels + "frame_portal", new Vector4(52, 56, 52, 52));
                EventHead(card, "invader", e.Name + (e.Surprise ? " (surprise!)" : ""), Theme.ValenceColor(Valence.Boss), () => "Ends in " + Fmt.Duration(e.EndMs - Now));
                var def = Content.Invasion(e.RefId);
                if (def != null) Note(card, def.Description);
                Note(card, "Your guild scores with you against 5 guilds of similar strength; the guild's rank pays a chest when the invasion ends.");
                // invasions v2: one button per tier (locked ones say when they open); an attempt is a run on the run screen
                if (!unlocked) continue;
                var tiers = Ui.Row(card, 96, 10, null, 0, "Tiers");
                for (int t = 0; t < Content.InvasionRuns.Tiers.Count; t++)
                {
                    int tier = t;
                    var td = Content.InvasionRuns.Tiers[t];
                    bool open = RunSystem.InvasionTierUnlocked(State, Content, t);
                    string label = td.Name.Replace(" Invasion", "") + "\n<size=20>" + (open ? "×" + td.RewardMult + " rewards" : "level " + td.UnlockLevel) + "</size>";
                    Ui.Button(tiers, label, () => StartAttempt(e.RefId, tier), open ? Theme.ValenceColor(Valence.Enemy) : Theme.Panel, -1, 96,
                        open && State.Wallet.Get(Currencies.InvasionAttempts) > 0, 24).name = "Tier:" + t;
                }
            }
        }

        /// <summary>Starts an invasion attempt (RunMode.Invasion) at the tier and opens the run screen.</summary>
        public void StartAttempt(string invasionId, int tier) =>
            SignaturePick.StartRun(App, new RunStart { LevelId = RunSystem.InvasionLevelId(State, Content), Mode = RunMode.Invasion, InvasionId = invasionId, InvasionTier = tier },
                r => { if (r.Ok) App.Router.Push(new RunScreen()); else Session.Error(Fmt.Humanize(r.Error)); });

        private void Events(RectTransform body)
        {
            KitMeta.TitleBanner(body, KitRun.LiveEvent, "Planetary events", 680, "EventsBanner", 44);
            int n = 0;
            foreach (var ev in LiveOpsSystem.ActiveEvents(State, Content, Now))
            {
                if (ev.Kind != LiveOpsKind.PlanetaryEvent) continue;
                var e = ev;
                n++;
                var card = Card(body, Color.Lerp(Theme.ValenceColor(Valence.Special), Theme.Panel, 0.7f));
                KitMeta.Skin(card, Kit3Art.Panels + "frame_blue", new Vector4(46, 40, 46, 38));
                EventHead(card, "comet", e.Name, Theme.ValenceColor(Valence.Special), () => "Ends in " + Fmt.Duration(e.EndMs - Now));
                var def = Content.PlanetaryEvent(e.RefId);
                if (def != null) { Note(card, def.Description); Ui.Label(card, Describe(def.Modifiers), Theme.FontSmall, Theme.Warn); }
            }
            if (n == 0) Note(body, "The skies are quiet.");
        }

        private void Upcoming(RectTransform body)
        {
            Section(body, "Upcoming (14 days)");
            var list = LiveOpsSystem.UpcomingEvents(Content, Now, 14 * MetaTime.Day);
            if (list.Count == 0) Note(body, "Nothing announced.");
            foreach (var ev in list)
            {
                var e = ev;
                var card = Card(body, Theme.PanelAlt);
                KitMeta.Skin(card, Kit3Art.Panels + "frame_plain", new Vector4(40, 30, 40, 30));
                bool inv = e.Kind == LiveOpsKind.Invasion;
                EventHead(card, inv ? "invader" : "comet", (inv ? "Invasion · " : "Event · ") + e.Name, Theme.TextDim, () => "Starts in " + Fmt.Duration(e.StartMs - Now));
            }
        }

        /// <summary>MS4: an event card's head — its art (placeholder icon), name and a countdown chip.</summary>
        private void EventHead(Transform card, string icon, string name, Color accent, System.Func<string> countdown)
        {
            var head = Ui.Row(card, 110, 16, null, 0, "EventHead");
            head.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>().childForceExpandWidth = false;
            // kit v3: invasions under 01 emblem_ufo, Diamond Rain on 02 orbital_diamond, other events the 02 planet
            string kitArt = icon == "invader" ? Kit3Art.Banners + "emblem_ufo" : name.Contains("Diamond Rain") ? Kit3Art.Shop + "orbital_diamond" : Kit3Art.Shop + "planet";
            var art = SummonKit.Img(head, Kit3Art.Get(kitArt) ?? World.SummonArt.Icon(icon), "EventArt");
            Ui.Size(art, 100, 100, 0);
            var t = Ui.Display(head, name, Theme.FontNormal, Theme.Text, TextAnchor.MiddleLeft, "EventName");
            Ui.Size(t, -1, 100, 1);
            var chip = Ui.Chip(head, countdown(), Color.Lerp(accent, Theme.Background, 0.55f), Theme.Text, 22, 48, accent, "Countdown");
            Live(chip.GetComponentInChildren<TMP_Text>(), countdown);
        }

        private void Modifiers(RectTransform body)
        {
            Section(body, "Active modifiers");
            int n = 0;
            foreach (var mod in State.Modifiers)
            {
                if (!mod.ActiveAt(Now)) continue;
                var m = mod;
                n++;
                bool good = m.Multiplier >= 1;
                var row = Ui.Row(body, 80, 10, Theme.Panel, 12);
                Ui.Label(row, (m.Description ?? m.Target) + "  ×" + Fmt.OneDecimal(m.Multiplier) + "\n<size=22>" + m.Source + "</size>", Theme.FontSmall, Theme.ValenceColor(good ? Valence.Positive : Valence.Negative));
                Live(Ui.Label(row, "", Theme.FontSmall, Theme.TextDim, TextAnchor.MiddleRight), () => m.EndMs == 0 ? "permanent" : Fmt.Duration(m.EndMs - Now));
            }
            if (n == 0) Note(body, "No modifiers active.");
        }

        private static string Describe(List<ModifierDef> mods)
        {
            var parts = new List<string>();
            foreach (var m in mods) parts.Add(m.Description ?? (m.Target + " ×" + Fmt.OneDecimal(m.Multiplier)));
            return parts.Count == 0 ? "—" : string.Join(", ", parts);
        }
    }
}
