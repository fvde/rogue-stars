using System;
using RogueStars.Client.App;
using RogueStars.Client.Services;
using RogueStars.Client.UiKit;
using RogueStars.Client.World;
using RogueStars.Client.World.Anim;
using RogueStars.Rules.Systems;
using RogueStars.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Screens
{
    /// <summary>
    /// Offline/online toggle, server URL, display name, run auto mode and the Developer card (owner dev tools: reset progress,
    /// jump to account day N, offline cheats; offline always, online only for players on the server's allowlist).
    /// Trial screen of the modular controls V2 (docs/design/ui-modular-controls.md): its buttons, switch and text fields are the
    /// shared modular prefabs and its labels TMP (<see cref="KitLabel"/>) while <see cref="Modular"/> is on (default); off = the
    /// previous Ui / kit controls exactly as before.
    /// </summary>
    public sealed class SettingsScreen : UiScreen
    {
        public override string Title => "Settings";
        public override bool AutoRebuild => false; // keep text inputs intact

        /// <summary>The modular controls V2 trial switch (off = the previous controls and TMP_Text labels).</summary>
        public static bool Modular = true;

        /// <summary>The trial is on and its assets are built.</summary>
        public static bool UseModular => Modular && RSControls.Available && KitLabel.Font(true) != null;

        protected override void Build(RectTransform body)
        {
            var s = App.Settings;
            var card = Card(body);
            // no online switch, server field or run auto mode section (owner 2026-12-02)
            var firebase = (Session.Service as RemoteGameService)?.Auth as FirebaseAuthProvider;
            if (firebase != null) AccountSection(card, firebase);
            Sec(card, "Display name");
            var name = Field(card, CurrentName(State?.DisplayName, s.DisplayName), "Worm");
            Btn(card, "Save", () =>
            {
                s.DisplayName = string.IsNullOrWhiteSpace(name()) ? "Worm" : name().Trim();
                s.Save();
                App.Start();
            }, Theme.Accent);

            if (AnimSettings.Enabled) // animation is deferred (AnimSettings.Enabled = false): no control
            {
            var animCard = Card(body);
            animCard.name = "AnimCard";
            Sec(animCard, "Animation");
            Nt(animCard, "Auto turns the animation down on a slow phone (little memory or few cores). Reduced: everything draws still and nothing is updated.");
            Btn(animCard, "Animation: " + AnimSettings.Label(AnimSettings.Level, AnimSettings.Reduced), () => { AnimSettings.Level = AnimSettings.Next(AnimSettings.Level); Rebuild(); },
                AnimSettings.Level == AnimLevel.Auto ? Theme.Button : Theme.Accent, -1, "AnimLevel");
            }

            // graphics (owner 2026-12-03): LOW / MEDIUM / HIGH, kept on this device; HIGH by default
            var gfx = Card(body);
            gfx.name = "GraphicsCard";
            Sec(gfx, "Graphics");
            Nt(gfx, "Lower it if the planet runs slowly on your phone: fewer shadows, lights and effects.");
            var gr = Ui.Row(gfx, Theme.ButtonHeight, 10, null, 0, "GraphicsLevels");
            foreach (var lvl in new[] { GraphicsLevel.Low, GraphicsLevel.Medium, GraphicsLevel.High })
            {
                var l = lvl;
                Btn(gr, GraphicsQuality.Label(l), () => { GraphicsQuality.Level = l; Rebuild(); }, GraphicsQuality.Level == l ? Theme.Accent : Theme.Button, -1, "Graphics:" + GraphicsQuality.Label(l));
            }

            // the crash story again (it plays once on a new player's first launch)
            var storyCard = Card(body);
            storyCard.name = "StoryCard";
            Sec(storyCard, "Story");
            Nt(storyCard, "How your worm came to the planet.");
            Btn(storyCard, "Watch the story", () => App.Router.Push(new StoryScreen()), Theme.Accent, -1, "WatchStory");
            // the unlock stories, once their unlock happened (owner, 2026-12-01: every unlocked animation can be watched again)
            var stories = new (string feature, StoryKind kind, string label)[]
            {
                (Features.Parts, StoryKind.Parts, "Watch: Worm Parts"),
                (Features.WormLevel, StoryKind.Biomass, "Watch: Worm Levels"),
                (Features.Aliens, StoryKind.Aliens, "Watch: Aliens"),
                (Features.BiomassFarm, StoryKind.City, "Watch: City"),
            };
            foreach (var st in stories)
            {
                if (!Features.IsUnlocked(State, Content, st.feature)) continue;
                var kind = st.kind;
                Btn(storyCard, st.label, () => App.Router.Push(new StoryScreen(kind)), Theme.Accent, -1, "WatchStory:" + kind);
            }

            // Owner dev tools: offline in the editor/development builds, online only when the server's allowlist says so (session devTools).
            var tools = Session.Service?.DevTools;
            if (tools != null) DeveloperCard(body, tools, Session.Service as LocalGameService);
        }

        // ---- trial controls (modular V2 + TMP while UseModular, else the previous ones) --------------------------------

        private static Component Sec(Transform parent, string text) =>
            UseModular ? KitLabel.Label(parent, text, Theme.Type(Theme.FontLarge), Theme.Gold, TextAlignmentOptions.MidlineLeft, true, KitLabelStyle.Plain, "Section") : Section(parent, text);

        private static Component Nt(Transform parent, string text) =>
            UseModular ? KitLabel.Label(parent, text, Theme.Type(Theme.FontSmall), Theme.TextDim, TextAlignmentOptions.MidlineLeft, false, KitLabelStyle.Plain, "Note") : Note(parent, text);

        private static Component KV(Transform parent, string key, string value, Color? valueColor = null)
        {
            if (!UseModular) return KeyValue(parent, key, value, valueColor);
            var row = Ui.Row(parent, 48, 10);
            var k = KitLabel.Label(row, key, Theme.Type(Theme.FontSmall), Theme.TextDim, TextAlignmentOptions.MidlineLeft, false, KitLabelStyle.Plain, "Label", false);
            Ui.Size(k, 330, -1, 0);
            return KitLabel.Label(row, value, Theme.Type(Theme.FontSmall), valueColor ?? Theme.Text, TextAlignmentOptions.MidlineLeft, false, KitLabelStyle.Plain, "Label", false);
        }

        /// <summary>A button of the legacy <paramref name="color"/> (modular: its theme, legacy_mapping.json); keeps the callback and the name.</summary>
        private static Button Btn(Transform parent, string text, Action onClick, Color color, float width = -1, string name = null)
        {
            var b = UseModular ? RSControls.Button(parent, text, onClick, RSControls.ColorOf(color), width, Theme.ButtonHeight, true, null, 36).Button
                : Ui.Button(parent, text, onClick, color, width);
            if (name != null) b.name = name;
            return b;
        }

        /// <summary>A text field; returns its current text.</summary>
        private static Func<string> Field(Transform parent, string value, string placeholder)
        {
            if (UseModular)
            {
                var f = RSControls.Field(parent, value, placeholder, Theme.ButtonHeight);
                return () => f.text;
            }
            var i = Ui.Input(parent, value, placeholder);
            return () => i.text;
        }

        /// <summary>A label whose text changes later; returns the setter.</summary>
        private static Action<string> LiveLabel(Transform parent, string text, int size, Color color, bool display, string name)
        {
            if (UseModular)
            {
                var t = KitLabel.Label(parent, text, Theme.Type(size), color, TextAlignmentOptions.Center, display, KitLabelStyle.Plain, name);
                return v => t.text = v;
            }
            var l = display ? Ui.Display(parent, text, size, color, TextAnchor.MiddleCenter, name) : Ui.Label(parent, text, size, color, TextAnchor.MiddleCenter, name);
            return v => l.text = v;
        }

        /// <summary>MS5: "Offline" (never "offline — connected"); online shows the connection state.</summary>
        public static string ModeLine(bool online, string status) =>
            !online ? "Offline" : "Online" + (string.IsNullOrEmpty(status) || status == "idle" ? "" : " — " + status);

        /// <summary>MS5: the name field shows the name the header shows (the player's display name), else the saved setting.</summary>
        public static string CurrentName(string stateName, string settingName) =>
            !string.IsNullOrWhiteSpace(stateName) ? stateName : settingName;

        // ---- Developer ------------------------------------------------------------------------------------------

        public static readonly string[] JumpProfiles = { "casual", "active", "hardcore" };
        public static readonly string[] JumpProfileLabels = { "Casual", "Active", "Hardcore" };
        public static readonly string[] JumpProfileNotes =
        {
            "Casual: two short sessions a day (~15 min).",
            "Active: four sessions a day (~1 h).",
            "Hardcore: seven sessions a day (~3 h).",
        };

        /// <summary>Day and profile picked in the jump modal (kept while the screen lives).</summary>
        public int JumpDay { get; private set; } = 7;
        public int JumpProfile { get; private set; } = 1;
        /// <summary>A dev tools call is running (buttons ignore taps).</summary>
        public bool DevBusy { get; private set; }

        public static string JumpDayLabel(int day) => "Day " + day;

        private void DeveloperCard(RectTransform body, IDevTools tools, LocalGameService local)
        {
            var dev = Card(body, Theme.PanelAlt);
            dev.name = "DeveloperCard";
            Sec(dev, "Developer");
            if (!string.IsNullOrEmpty(App.DevStatus)) Nt(dev, App.DevStatus).name = "DevStatus"; // T58: dev tool results stay in the panel
            Nt(dev, local != null
                ? "Offline save: " + local.SavePath
                : "Owner tools on this server (player id " + (Session.Service as RemoteGameService)?.PlayerId + "). They replace this account's progress.");
            var row = Ui.Row(dev, Theme.ButtonHeight, 10);
            Btn(row, "Reset progress…", ConfirmReset, Theme.Bad, -1, "DevReset");
            Btn(row, "Jump to day…", OpenJump, Theme.Accent, -1, "DevJump");
            Btn(dev, "Test Loop run (no key)", StartTestLoop, Theme.Accent, -1, "DevTestLoop");
            if (local == null) return;
            Sec(dev, "Cheats (offline only)");
            bool all = State.Flags.Contains(Features.DevUnlockAllFlag);
            Btn(dev, all ? "Relock features (dev)" : "Unlock all features (dev)", () => { local.DevSetFlag(Features.DevUnlockAllFlag, !all); Rebuild(); }, Theme.Button, -1, "DevUnlockAll");
        }

        /// <summary>
        /// Owner test (owner 2026-12-05): a real Loop run — the highest level beaten, push deeper or go home, no main-level
        /// progress — without a Loop Key and before the Loop unlocks (the server allows it to dev-tools players only). A run in
        /// progress is shown instead.
        /// </summary>
        public void StartTestLoop()
        {
            if (State.Run.Active != null) { App.Router.Push(new RunScreen()); return; }
            var level = Content.RunLevel(RunSystem.LoopLevelId(State, Content));
            if (level == null) return;
            SignaturePick.StartRun(App, new RunStart { PortalId = level.PortalId, LevelId = level.Id, Mode = RunMode.Loop, TestLoop = true }, r =>
            {
                if (r.Ok) { App.Router.Push(new RunScreen()); return; }
                App.DevStatus = "Test Loop run: " + Fmt.Humanize(r.Error);
                Rebuild();
            });
        }

        public void ConfirmReset() =>
            Modal("Reset progress?", b => Ui.Label(b, "Replaces this account with a brand-new player on day 1 (starter kit, nothing unlocked). This cannot be undone.",
                    Theme.FontNormal, Theme.TextDim, TextAnchor.MiddleCenter),
                new ModalButton("Cancel", null),
                new ModalButton("Reset", () => RunDevTool("Resetting…", (t, done) => t.Reset(done)), Theme.Bad));

        public void OpenJump()
        {
            Modal("Jump to day", b =>
            {
                Ui.Label(b, "Replaces this account's progress with a player who played every day so far in the chosen style (levels, worm, parts, city, aliens, laboratory, unlocks).",
                    Theme.FontSmall, Theme.TextDim, TextAnchor.MiddleCenter);
                var row = Ui.Row(b, Theme.ButtonHeight, 10);
                Action<string> dayLabel = null;
                Action<string> profileNote = null;
                void Step(int delta)
                {
                    JumpDay = Mathf.Clamp(JumpDay + delta, RogueStars.Sim.AccountAgeJump.MinDays, RogueStars.Sim.AccountAgeJump.MaxDays);
                    dayLabel(JumpDayLabel(JumpDay));
                }
                Btn(row, "−7", () => Step(-7), Theme.Button, 120, "JumpDay-7");
                Btn(row, "−1", () => Step(-1), Theme.Button, 120, "JumpDay-1");
                dayLabel = LiveLabel(row, JumpDayLabel(JumpDay), Theme.FontLarge, Theme.Cream, true, "JumpDay");
                Btn(row, "+1", () => Step(1), Theme.Button, 120, "JumpDay+1");
                Btn(row, "+7", () => Step(7), Theme.Button, 120, "JumpDay+7");
                Ui.TabBar(b, JumpProfileLabels, JumpProfile, i => { JumpProfile = i; profileNote(JumpProfileNotes[i]); });
                profileNote = LiveLabel(b, JumpProfileNotes[JumpProfile], Theme.FontSmall, Theme.TextDim, false, "JumpProfileNote");
            },
            new ModalButton("Cancel", null),
            new ModalButton("Jump", () =>
            {
                int day = JumpDay;
                string profile = JumpProfiles[JumpProfile];
                RunDevTool("Simulating " + day + (day == 1 ? " day" : " days") + " of a " + profile + " player…", (t, done) => t.Jump(day, profile, done));
            }, Theme.Accent));
        }

        /// <summary>Runs a dev tool, then reloads the app on the new state (hub) and toasts the result.</summary>
        private void RunDevTool(string working, Action<IDevTools, Action<ServiceResult<DevToolsOutcome>>> call)
        {
            var tools = Session.Service?.DevTools;
            if (tools == null || DevBusy) return;
            DevBusy = true;
            App.DevStatus = working; // T58: shown inside the dev panel
            Rebuild();
            var service = Session.Service;
            call(tools, r =>
            {
                DevBusy = false;
                if (!r.Ok) { App.DevStatus = "Dev tools: " + Fmt.Humanize(r.Error); Rebuild(); return; }
                App.DevStatus = r.Value.Summary;
                App.Start(service);
            });
        }

        /// <summary>Firebase account: Play Games or guest (anonymous), with "Link Play Games" for guests.</summary>
        private void AccountSection(RectTransform card, FirebaseAuthProvider auth)
        {
            Sec(card, "Account");
            var user = auth.User;
            string who = user == null ? "not signed in" : user.IsAnonymous ? "Guest (anonymous)" : user.HasPlayGames ? "Google Play Games" : "Signed in";
            KV(card, "Account", who, user != null && !user.IsAnonymous ? Theme.Good : Theme.Warn);
            if (user != null) Nt(card, "Player id " + user.Uid);
            if (!string.IsNullOrEmpty(auth.LastEvent)) Nt(card, "Last sign-in step: " + auth.LastEvent);
            if (user != null && user.IsAnonymous)
            {
                Nt(card, auth.PlayGamesAvailable
                    ? "Guest progress lives on this device only. Link Play Games to keep it across devices."
                    : "Play Games sign-in is not configured in this build.");
                if (auth.PlayGamesAvailable)
                    Btn(card, "Link Play Games", () => auth.LinkPlayGames(r =>
                    {
                        if (r.Ok) App.Start(); // T54: the row switches to "Google Play Games"
                        else Session.Error(Fmt.Humanize(r.Error));
                    }), Theme.Accent);
            }
        }
    }
}
