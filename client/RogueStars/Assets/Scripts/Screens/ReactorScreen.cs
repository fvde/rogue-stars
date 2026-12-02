using System.Collections.Generic;
using RogueStars.Client.App;
using RogueStars.Client.UiKit;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using UnityEngine;

namespace RogueStars.Client.Screens
{
    /// <summary>
    /// Fusion Reactor (docs/design/pull-system.md): job slots (one per working alien), running jobs with timers / speed-ups / Collect, and
    /// a new job: pick alien or blueprint copies as the source (spare copies beyond 10★ shown), a target of the same type and a higher
    /// rarity, the units; the cost (source copies + Grain / Ore), the time and the output are shown before Start.
    /// </summary>
    public sealed class ReactorScreen : UiScreen
    {
        private ReactorKind _kind;
        private string _source, _target;
        private int _units = 1;

        public ReactorScreen() { }

        public ReactorScreen(ReactorKind kind, string source = null, string target = null, int units = 1)
        {
            _kind = kind; _source = source; _target = target; _units = Mathf.Max(1, units);
        }

        public override string Title => "Fusion Reactor";

        public const string Intro = "Fuse spare copies into a copy of a rarer alien or blueprint of your choice. One job per alien working here.";

        protected override void Build(RectTransform body)
        {
            Note(body, Intro).name = "Intro";
            var b = ShardReactorSystem.Building(State, Content);
            if (CitySystem.Owned(State, ContentDb.ShardReactorId) == null) { Note(body, "Win the Fusion Reactor (Mythic blueprint) from a Blueprints pull in the Shop to build it.").name = "NotOwned"; return; }
            if (!CitySystem.IsBuilt(b)) { Note(body, "Place and finish building the Fusion Reactor in the City first.").name = "NotBuilt"; return; }

            int slots = ShardReactorSystem.JobSlots(State, Content), workers = ShardReactorSystem.WorkerSlots(State, Content);
            var head = Ui.Row(body, 56, 10, null, 0, "Slots");
            Ui.Label(head, "Jobs " + State.Reactor.Jobs.Count + "/" + slots, Theme.FontLarge, Theme.Text).name = "JobCount";
            Ui.Label(head, "Worker slots " + workers + " · " + Fmt.Stars(CitySystem.Stars(State, b.BlueprintId)), Theme.FontSmall, Theme.TextDim, TextAnchor.MiddleRight);
            Note(body, "Workers: " + CitySystem.Workers(State, b.Uid).Count + "/" + workers + " (+1 slot at 5★ and at 10★) · Grain "
                       + W(State.Wallet.Get(Currencies.Grain)) + " · Ore " + W(State.Wallet.Get(Currencies.Ore)));
            if (slots == 0) Ui.Button(body, "Assign an alien to work here", () => App.Open("aliens"), Theme.Accent, -1, 76).name = "ManageAliens";

            Jobs(body);
            NewJob(body, slots);
        }

        // ---- running jobs --------------------------------------------------------------------------------------------

        private void Jobs(RectTransform body)
        {
            if (State.Reactor.Jobs.Count == 0) return;
            Section(body, "Running jobs");
            foreach (var j in State.Reactor.Jobs)
            {
                var job = j;
                var card = Card(body, Color.Lerp(RarityColor(job.Kind, job.TargetId), Theme.Panel, 0.8f));
                card.name = "Job:" + job.Id;
                Ui.Label(card, Copies(job.SourceCopies, ItemName(job.Kind, job.SourceId)) + "  →  " + Copies(job.OutputCopies, ItemName(job.Kind, job.TargetId)),
                    Theme.FontNormal, Theme.Text);
                bool done = ShardReactorSystem.IsDone(State, job, Now);
                if (!done) TimerControls(card, job.TimerId, "Fusing");
                Ui.Button(card, "Collect", () => Collect(job), Theme.Good, -1, Theme.ButtonHeight, done).name = "Collect";
            }
        }

        /// <summary>Collects a finished job and shows its output through the shared pull reveal (SG1): NEW when it unlocked the item.</summary>
        public void Collect(ReactorJob job)
        {
            var kind = job.Kind;
            string target = job.TargetId;
            long copies = job.OutputCopies;
            bool ownedBefore = Owned(kind, target);
            Run(new ReactorCollect { JobId = job.Id }, r => { if (r.Ok) RevealOutput(kind, target, copies, !ownedBefore && Owned(kind, target)); });
        }

        /// <summary>The reveal of one reactor output (tests call it directly).</summary>
        public UiModal RevealOutput(ReactorKind kind, string target, long copies, bool unlocked)
        {
            var reward = new Reward(kind == ReactorKind.Alien ? RewardKinds.Alien : RewardKinds.Blueprint, target, 1);
            var item = new RevealItem
            {
                Kind = reward.Kind, Id = target, Name = ItemName(kind, target), Tier = ShardReactorSystem.RarityOf(Content, kind, target) ?? Rarity.Common,
                Art = PullReveal.ArtFor(reward), IsNew = unlocked, Badge = unlocked ? (copies > 1 ? "+" + W(copies - 1) + (copies == 2 ? " copy" : " copies") : "") : "+" + W(copies) + (copies == 1 ? " copy" : " copies"),
            };
            return PullReveal.Show(App.ModalLayer, new List<RevealItem> { item }, new RevealOptions { Title = "Fusion complete", Skip = SummonEventScreen.SkipAnimation });
        }

        private bool Owned(ReactorKind kind, string id) => kind == ReactorKind.Alien ? AlienSystem.Owned(State, id) != null : CitySystem.Owned(State, id) != null;

        // ---- new job -------------------------------------------------------------------------------------------------

        private void NewJob(RectTransform body, int slots)
        {
            Section(body, "New job");
            Ui.TabBar(body, new List<string> { "Alien copies", "Blueprint copies" }, (int)_kind, i => { _kind = (ReactorKind)i; _source = null; _target = null; Rebuild(); });

            // Sources: every item of the kind with duplicate copies, spare (beyond 10★) first.
            var sources = new List<string>();
            foreach (var id in ShardReactorSystem.Items(Content, _kind))
                if (State.Wallet.Get(ShardReactorSystem.CopyCurrency(_kind, id)) > 0 && ShardReactorSystem.Targets(State, Content, _kind, id).Count > 0) sources.Add(id);
            if (sources.Count == 0) { Note(body, "No copies to fuse yet: spare copies come from pulls of items you have maxed.").name = "NoSources"; return; }
            if (_source != null && !sources.Contains(_source)) _source = null;
            Note(body, "Source copies (spare beyond 10★ in brackets)");
            var grid = Ui.Grid(body, new Vector2(300, 84), 3, 8);
            grid.name = "Sources";
            foreach (var id in sources)
            {
                string src = id;
                long have = State.Wallet.Get(ShardReactorSystem.CopyCurrency(_kind, src)), spare = ShardReactorSystem.ExcessCopies(State, Content, _kind, src);
                Ui.Button(grid, ItemName(_kind, src) + "\n<size=20>" + W(have) + " (" + W(spare) + ")</size>", () => { _source = src; _target = null; Rebuild(); },
                    src == _source ? Theme.Accent : Color.Lerp(RarityColor(_kind, src), Theme.Panel, 0.55f), -1, 84, true, 22).name = "Source:" + src;
            }
            if (_source == null) { Note(body, "Pick the copies to fuse."); return; }

            var targets = ShardReactorSystem.Targets(State, Content, _kind, _source);
            if (_target != null && !targets.Contains(_target)) _target = null;
            Note(body, "Target (same type, a higher rarity)");
            var tg = Ui.Grid(body, new Vector2(300, 84), 3, 8);
            tg.name = "Targets";
            foreach (var id in targets)
            {
                string tgt = id;
                int stars = ShardReactorSystem.StarsOf(State, _kind, tgt);
                Ui.Button(tg, ItemName(_kind, tgt) + "\n<size=20>" + ShardReactorSystem.RarityOf(Content, _kind, tgt) + (stars > 0 ? " · " + stars + "★" : " · not owned") + "</size>",
                    () => { _target = tgt; Rebuild(); },
                    tgt == _target ? Theme.Accent : Color.Lerp(RarityColor(_kind, tgt), Theme.Panel, 0.4f), -1, 84, true, 22).name = "Target:" + tgt;
            }
            if (_target == null) { Note(body, "Pick the item to fuse into."); return; }

            var units = Ui.Row(body, 80, 10, null, 0, "Units");
            Ui.Button(units, "−", () => { _units = Mathf.Max(1, _units - 1); Rebuild(); }, Theme.Button, 100, 80, _units > 1, 36);
            Ui.Label(units, _units + (_units == 1 ? " unit" : " units"), Theme.FontLarge, Theme.Text, TextAnchor.MiddleCenter).name = "UnitCount";
            Ui.Button(units, "+", () => { _units = Mathf.Min(Content.ShardReactor.MaxUnits, _units + 1); Rebuild(); }, Theme.Button, 100, 80, _units < Content.ShardReactor.MaxUnits, 36);

            var q = ShardReactorSystem.Quote(State, Content, _kind, _source, _target, _units);
            if (q.Error != null) { Note(body, Fmt.Humanize(q.Error)); return; }
            long haveCopies = State.Wallet.Get(ShardReactorSystem.CopyCurrency(_kind, _source));
            bool copiesOk = haveCopies >= q.SourceCopies, fuelOk = State.Wallet.CanAfford(q.FuelCurrency, q.Fuel);
            var cost = Card(body, Theme.PanelAlt);
            cost.name = "Quote";
            KeyValue(cost, "Uses", Copies(q.SourceCopies, ItemName(_kind, _source)) + " (have " + W(haveCopies) + ")", copiesOk ? Theme.Text : Theme.Bad);
            KeyValue(cost, "Fuel", Fmt.Pay(q.Fuel, q.FuelCurrency), fuelOk ? Theme.Text : Theme.Bad);
            KeyValue(cost, "Time", Fmt.Duration(q.DurationMs));
            KeyValue(cost, "Makes", Copies(q.OutputCopies, ItemName(_kind, _target)), RarityColor(_kind, _target));
            bool free = State.Reactor.Jobs.Count < slots;
            Ui.Button(body, free ? "Start fusing" : "All jobs busy", () => Run(new ReactorStart { Kind = _kind, SourceId = _source, TargetId = _target, Units = _units }, r => { if (r.Ok) _units = 1; }),
                Theme.Accent, -1, Theme.ButtonHeight, free && copiesOk && fuelOk).name = "Start";
        }

        /// <summary>"3 Blorp copies" / "1 Nebulisk copy".</summary>
        private static string Copies(long n, string name) => W(n) + " " + name + (n == 1 ? " copy" : " copies");

        /// <summary>Whole numbers in full ("61,400"): costs and balances on this screen are exact.</summary>
        private static string W(long v) => v.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);

        private string ItemName(ReactorKind kind, string id) =>
            kind == ReactorKind.Alien ? Content.AlienType(id)?.Name ?? id : Content.Blueprint(id)?.Name ?? id;

        private Color RarityColor(ReactorKind kind, string id) => Theme.RarityColor(ShardReactorSystem.RarityOf(Content, kind, id) ?? Rarity.Common);
    }
}
