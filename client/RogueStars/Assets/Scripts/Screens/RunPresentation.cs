using System;
using System.Collections.Generic;
using RogueStars.Client.App;
using RogueStars.Client.UiKit;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using UnityEngine;

namespace RogueStars.Client.Screens
{
    /// <summary>What a landing popup shows and how it moves (the run screen picks the particles by kind).</summary>
    public enum PopupKind { Text, Coins, Heal, Hurt, Stat, Xp, LevelUp, Fight, Event, Boss, Loot }

    /// <summary>One floating feedback line after a landing ("+6% ATK", "+25 coins", "FIGHT!").</summary>
    public struct LandingPopup
    {
        public string Text;
        public Color Color;
        public PopupKind Kind;
        public LandingPopup(string text, Color color, PopupKind kind) { Text = text; Color = color; Kind = kind; }
        public override string ToString() => Text;
    }

    /// <summary>The worm's numbers for the run HUD, with every run modification applied.</summary>
    public struct RunHudStats
    {
        public double Hp, MaxHp, Atk, Def;
        public int Level, Xp, XpNeed;
    }

    /// <summary>One miniboss marker on the boss clock: where (0..1 of the bar) and whether the clock passed it.</summary>
    public struct BossClockMarker
    {
        public float At;
        public bool Passed;
    }

    /// <summary>The boss clock bar: fill (awakening 0..1), "Roll n/N", how far the approaching boss is and the miniboss markers.</summary>
    public sealed class BossClockInfo
    {
        public float Fill;
        public string RollText;
        /// <summary>"Boss in 23" (steps to the boss's tile, RunSystem.StepsToBoss), "Boss here!" on the worm's tile; null without one.</summary>
        public string ApproachText;
        /// <summary>A fixed path: "42 tiles to the boss", written on the bar (null otherwise).</summary>
        public string DistanceText;
        public readonly List<BossClockMarker> Markers = new List<BossClockMarker>();
    }

    /// <summary>One tile of the skill tray.</summary>
    public struct SkillTile
    {
        public string SkillId, Name, LevelText;
        public Rarity Rarity;
        public Color Color;
        public int Level, MaxLevel;
    }

    /// <summary>The skill tray: shown tiles and how many skills hide behind the "+N" tile (0 = none).</summary>
    public sealed class SkillTray
    {
        public readonly List<SkillTile> Tiles = new List<SkillTile>();
        public int Overflow;
    }

    /// <summary>
    /// Pure presentation helpers of the run screen (tested): HUD numbers, skill colours by rarity, landing feedback from
    /// the rules' outcome data (or the tile definition where a tile kind has none yet).
    /// </summary>
    public static class RunPresentation
    {
        // ---- HUD ----------------------------------------------------------------------------------

        /// <summary>Run XP needed for the next run level (the rules' RunSystem.XpNeeded).</summary>
        public static int XpNeeded(ContentDb c, ActiveRun run) => RunSystem.XpNeeded(c, run.Level);

        /// <summary>
        /// HP, ATK and DEF of the worm in this run with every run modification (skills at their levels, perks, buffs, curses,
        /// level modifiers) and the run level / XP: the rules' RunSystem.WormStats and RunSystem.LevelInfo.
        /// </summary>
        public static RunHudStats Hud(ContentDb c, ActiveRun run)
        {
            var lv = RunSystem.LevelInfo(c, run);
            var s = new RunHudStats { Hp = Math.Max(0, run.WormHp), MaxHp = run.WormMaxHp, Level = lv.Level, Xp = lv.Xp, XpNeed = lv.XpNeeded };
            try
            {
                var w = RunSystem.WormStats(c, run);
                s.Atk = w.Atk;
                s.Def = w.Def;
                s.MaxHp = w.MaxHp;
                s.Hp = w.Hp;
            }
            catch (Exception) { /* an incomplete test loadout: show what the run state has */ }
            if (run.WormHp < 0) s.Hp = s.MaxHp;
            return s;
        }

        // ---- boss clock -------------------------------------------------------------------------

        /// <summary>
        /// The boss clock under the top strip: "Roll n/N" (N = RunSystem.BossRollEstimate), the boss's awakening as the bar's
        /// fill and one skull pip per miniboss of the run (playtest 0.1.308: RunTuning.MinibossesPerRun lairs on the path,
        /// spread evenly along the rail), bright once beaten; none on levels without lairs.
        /// </summary>
        public static BossClockInfo BossClock(ContentDb c, ActiveRun run)
        {
            // a fixed path has no awakening: the bar shows how far along the path to the boss's arena the worm is
            bool path = PathRail(run, out float end, out int here, out var onPath);
            double fill = path ? here / (double)end : run.Awakening / RunSystem.MeterFull(c, run); // a loop's bar is larger (RunTuning.LoopBossMeter)
            var info = new BossClockInfo { Fill = (float)Math.Max(0, Math.Min(1, fill)), RollText = RunScreen.RollText(c, run), ApproachText = ApproachText(run) };
            if (path)
            {
                // a fixed path: the bar is the way to the boss — its lairs where they stand on the path, the tiles still to go
                onPath.Sort((a, b) => a.X.CompareTo(b.X));
                foreach (var t in onPath)
                    info.Markers.Add(new BossClockMarker { At = t.X / end, Passed = t.Cleared || t.X < here });
                int steps = RunSystem.StepsToBoss(run);
                if (steps > 0) info.DistanceText = steps + (steps == 1 ? " tile" : " tiles") + " to the boss";
                return info;
            }
            var level = c.RunLevel(run.LevelId);
            bool lairs = level != null && level.FixedTiles.Exists(ft => ft.TileId == "miniboss");
            int n = lairs ? c.RunTuning.MinibossesPerRun : 0;
            for (int i = 0; i < n; i++)
                info.Markers.Add(new BossClockMarker { At = (i + 1f) / (n + 1f), Passed = run.MinibossesDefeated > i });
            return info;
        }

        /// <summary>
        /// The way to a path's boss (Fixed, and the stretch of a Looping ring the worm walks): its length and the worm's place in
        /// path steps (tile X), its lairs. A Looping stretch runs from the other arena to the boss's (owner 2026-12-05: the rail
        /// showed the whole ring's lairs; each stretch's X starts over, and stretch 2's boss stands on the start, X 0).
        /// </summary>
        public static bool PathRail(ActiveRun run, out float end, out int here, out List<RunTile> lairs)
        {
            end = 0; here = 0; lairs = null;
            if (!RunBoard.IsPath(run.Shape) || run.BossTile < 0 || run.BossTile >= run.Tiles.Count) return false;
            if (run.Shape != BoardShape.Looping)
            {
                end = run.Tiles[run.BossTile].X;
                here = run.Tiles[run.Position].X;
                lairs = run.Tiles.FindAll(t => t.TileId == "miniboss");
                return end > 0;
            }
            int start = run.BossTile == run.BoardEnd ? 0 : run.BoardEnd;
            var seen = new HashSet<int> { start };
            var todo = new Queue<int>(); todo.Enqueue(start);
            int maxX = 0;
            lairs = new List<RunTile>();
            while (todo.Count > 0)
            {
                var t = run.Tiles[todo.Dequeue()];
                if (t.Id == run.BossTile) continue;
                if (t.Id != start) { maxX = Math.Max(maxX, t.X); if (t.TileId == "miniboss") lairs.Add(t); }
                foreach (int n in t.Next) if (seen.Add(n)) todo.Enqueue(n);
            }
            end = run.BossTile == 0 ? maxX + 1 : run.Tiles[run.BossTile].X;
            here = run.Position == start ? 0 : run.Position == run.BossTile ? (int)end : run.Tiles[run.Position].X;
            return end > 0;
        }

        /// <summary>The boss approaching on the board: "Boss in 23" (steps), "Boss here!", null without a boss on the board (pure).</summary>
        public static string ApproachText(ActiveRun run)
        {
            int steps = RunSystem.StepsToBoss(run);
            // a fixed path just counts the tiles left to the arena (owner, 2026-12-01: "45 Tiles", not "Boss in 45 Tiles")
            return steps < 0 ? null : steps == 0 ? "Boss here!" : RunBoard.IsPath(run.Shape) ? steps + (steps == 1 ? " Tile" : " Tiles") : "Boss in " + steps;
        }

        // ---- skill tray ---------------------------------------------------------------------------

        /// <summary>"Lv 2/3": a run skill's level and its tier's max level (Common 3, Legendary 2, Mythic 1).</summary>
        public static string LevelText(ContentDb c, SkillDef s, int level) =>
            "Lv " + Math.Max(1, level) + "/" + c.RunTuning.MaxSkillLevelOf(s?.Rarity ?? Rarity.Common);

        /// <summary>
        /// The skill tray of <paramref name="slots"/> tiles (pure): every run skill in the order gained with its tier colour and
        /// "Lv x/max"; with more skills than slots the last tile is "+N" (the skills not shown) and opens the full list.
        /// </summary>
        /// <summary>
        /// The skills shown during a run: only the run's own (drafted, signatures, found). Gear, hero, mount and Laboratory skills
        /// still apply in battle (RunSystem.ActiveSkillIds) but are not listed (owner, 2026-11-29).
        /// </summary>
        public static List<string> ShownSkills(ActiveRun run) => new List<string>(run.Skills);

        public static SkillTray Tray(ContentDb c, ActiveRun run, int slots) => Tray(c, ShownSkills(run), id => RunDraft.Level(run, id), slots);

        public static SkillTray Tray(ContentDb c, IList<string> skillIds, Func<string, int> level, int slots)
        {
            var tray = new SkillTray();
            int count = skillIds?.Count ?? 0;
            int show = count <= slots ? count : Math.Max(0, slots - 1);
            for (int i = 0; i < show; i++)
            {
                string id = skillIds[i];
                var s = c.Skill(id);
                int lv = Math.Max(1, level != null ? level(id) : 1);
                tray.Tiles.Add(new SkillTile
                {
                    SkillId = id, Name = s?.Name ?? id, Rarity = s?.Rarity ?? Rarity.Common, Color = SkillColor(s),
                    Level = lv, MaxLevel = c.RunTuning.MaxSkillLevelOf(s?.Rarity ?? Rarity.Common), LevelText = LevelText(c, s, lv),
                });
            }
            tray.Overflow = count - show;
            return tray;
        }

        // ---- skill colours ------------------------------------------------------------------------

        /// <summary>A run skill's colour: its tier (Common grey, Legendary orange, Mythic red).</summary>
        public static Color SkillColor(SkillDef s) => Theme.SkillTierColor(s?.Rarity ?? Rarity.Common);

        public static Color SkillColor(ContentDb c, string skillId) => SkillColor(skillId != null ? c.Skill(skillId) : null);

        // ---- landing feedback ---------------------------------------------------------------------

        /// <summary>Outcome sources that are a player decision with their own result sheet; any other source is a tile's outcome shown as popups.</summary>
        public static bool IsSheetSource(string source) =>
            source == "event" || source == "treasure" || source == "campfire" || source == "minigame" || source == "quest";

        /// <summary>
        /// Feedback after the worm lands on <paramref name="tile"/>: from the rules' outcome lines when this landing published
        /// one (<paramref name="outcome"/>, not a sheet source), otherwise from what the tile is (fight, event, shop…) or its
        /// definition's numbers (buff/curse, supply, hazard, shard, boss tile). Never empty for a real tile (pure).
        /// </summary>
        public static List<LandingPopup> Landing(ContentDb c, ActiveRun run, RunTile tile, bool battle, RunOutcome outcome)
        {
            var list = new List<LandingPopup>();
            var def = tile != null && c.BoardTiles.TryGetValue(tile.TileId ?? "", out var d) ? d : null;
            var cat = def?.Category ?? TileCategory.Empty;
            // the worm reached the boss: its tile's own content does not count, the boss fight is next
            if (run != null && tile != null && tile.Id == run.BossTile && run.Phase == RunPhase.Encounter && run.EncounterKind == "boss")
            {
                list.Add(new LandingPopup("BOSS!", Theme.Bad, PopupKind.Boss));
                return list;
            }
            if (battle || cat == TileCategory.Enemy || cat == TileCategory.Elite || cat == TileCategory.Miniboss)
                list.Add(new LandingPopup(cat == TileCategory.Elite ? "ELITE FIGHT!" : cat == TileCategory.Miniboss ? "MINIBOSS!" : "FIGHT!", Theme.Bad, PopupKind.Fight));
            // a resolved tile: the rules' tile outcome of this landing (ActiveRun.TileOutcomes)
            if ((outcome == null || IsSheetSource(outcome.Source)) && run != null && tile != null) outcome = TileOutcome(run, tile) ?? outcome;
            if (outcome != null && !IsSheetSource(outcome.Source))
            {
                foreach (var l in outcome.Lines) { var p = FromLine(l, c); if (p.HasValue) list.Add(p.Value); }
                if (list.Count > 0) return list;
            }
            switch (cat)
            {
                case TileCategory.Event: list.Add(new LandingPopup("EVENT!", Theme.Purple, PopupKind.Event)); break;
                case TileCategory.Treasure: list.Add(new LandingPopup("TREASURE!", Theme.Gold, PopupKind.Event)); break;
                case TileCategory.Campfire: list.Add(new LandingPopup("CAMPFIRE", Theme.Good, PopupKind.Event)); break;
                case TileCategory.Shop: list.Add(new LandingPopup("SHOP!", Theme.Blue, PopupKind.Event)); break;
                case TileCategory.Minigame: list.Add(new LandingPopup("MINI-GAME!", Theme.Premium, PopupKind.Event)); break;
                case TileCategory.Quest: list.Add(new LandingPopup("A VISITOR!", Theme.Gold, PopupKind.Event)); break;
                case TileCategory.BossGate: list.Add(new LandingPopup("BOSS ARENA", Theme.Bad, PopupKind.Boss)); break;
                default:
                    if (!battle) list.AddRange(FromTileDef(def, RunSystem.StatTilePct(c, run, tile, def)));
                    break;
            }
            if (list.Count == 0) list.Add(new LandingPopup(def != null ? def.Name : "Landed", Theme.TextDim, PopupKind.Text));
            return list;
        }

        /// <summary>The rules' outcome of landing on <paramref name="tile"/> in the latest move (not a pass), or null.</summary>
        public static RunOutcome TileOutcome(ActiveRun run, RunTile tile)
        {
            for (int i = run.TileOutcomes.Count - 1; i >= 0; i--)
            {
                var o = run.TileOutcomes[i];
                if (o.Tile == tile.Id && o.Source != "pass") return o;
            }
            return null;
        }

        /// <summary>
        /// Tile kinds that resolve on landing: the rules publish a structured outcome for each (ActiveRun.TileOutcomes), so
        /// their popups come from outcome data; <see cref="FromTileDef"/> only serves boards without it (hand-built tests).
        /// </summary>
        public static readonly TileCategory[] FallbackKinds =
        {
            TileCategory.Empty, TileCategory.StatBuff, TileCategory.StatDebuff, TileCategory.Loot, TileCategory.Hazard,
            TileCategory.Pickup, TileCategory.BossTile, TileCategory.Start,
        };

        /// <summary>Popups from a tile definition (the fallback for tile kinds without outcome data; pure).</summary>
        public static List<LandingPopup> FromTileDef(TileDef def, double statPct = 0)
        {
            var list = new List<LandingPopup>();
            if (def == null) return list;
            switch (def.Category)
            {
                case TileCategory.StatBuff:
                case TileCategory.StatDebuff:
                {
                    // the tile's own roll (RunSystem.StatTilePct, ±7–13 %); without a run tile only the direction and the stat
                    bool up = def.Category == TileCategory.StatBuff;
                    string amount = statPct != 0 ? Fmt.Pct(Math.Abs(statPct)) + " " : "";
                    list.Add(new LandingPopup((up ? "+" : "−") + amount + StatName(def.Stat.ToString()), up ? Theme.Good : Theme.Bad, PopupKind.Stat));
                    break;
                }
                case TileCategory.Loot:
                {
                    int n = Math.Max(1, (int)def.Value);
                    list.Add(new LandingPopup("+" + n + " loot", Theme.Gold, PopupKind.Loot));
                    break;
                }
                case TileCategory.Pickup:
                    if (def.Coins > 0) list.Add(new LandingPopup("+" + def.Coins + " coins", Theme.Gold, PopupKind.Coins));
                    if (def.Value > 0) list.Add(new LandingPopup("+" + Fmt.Whole(def.Value) + " XP", Theme.Premium, PopupKind.Xp));
                    break;
                case TileCategory.Hazard:
                    if (def.Value > 0) list.Add(new LandingPopup("−" + Fmt.Pct(def.Value) + " HP", Theme.Bad, PopupKind.Hurt));
                    if (def.Coins > 0) list.Add(new LandingPopup("−" + def.Coins + " coins", Theme.Bad, PopupKind.Hurt));
                    if (def.PushBack > 0) list.Add(new LandingPopup("Next roll −" + def.PushBack, Theme.Warn, PopupKind.Text));
                    break;
                case TileCategory.BossTile:
                    if (Math.Abs(def.MeterDelta) > 0.01)
                        list.Add(new LandingPopup("Boss " + (def.MeterDelta > 0 ? "+" : "−") + Fmt.Whole(Math.Abs(def.MeterDelta)) + "% awake", def.MeterDelta > 0 ? Theme.Bad : Theme.Good, PopupKind.Boss));
                    if (def.BossStatPct > 0) list.Add(new LandingPopup("Boss +" + Fmt.Pct(def.BossStatPct) + " stronger", Theme.Bad, PopupKind.Boss));
                    if (def.Coins > 0) list.Add(new LandingPopup("+" + def.Coins + " coins", Theme.Gold, PopupKind.Coins));
                    break;
                case TileCategory.Empty:
                    list.Add(new LandingPopup("Quiet… nothing here", Theme.TextDim, PopupKind.Text));
                    break;
                case TileCategory.Start:
                    list.Add(new LandingPopup(def.Name, Theme.TextDim, PopupKind.Text));
                    break;
            }
            return list;
        }

        private static string StatName(string id) => id == "Hp" ? "max HP" : id == "Atk" ? "ATK" : id == "Def" ? "DEF" : id == "CritChance" ? "CRIT" : id == "Speed" ? "SPD"
            : Enum.TryParse<StatId>(id, out var st) ? RunScenes.StatLabel(st) : id;

        /// <summary>A short popup for one rules outcome line (null for "nothing happened"; pure).</summary>
        public static LandingPopup? FromLine(OutcomeLine l, ContentDb c)
        {
            string sign = l.Amount >= 0 ? "+" : "−";
            double a = Math.Abs(l.Amount);
            var good = l.Good ? Theme.Good : Theme.Bad;
            switch (l.Kind)
            {
                case OutcomeKind.Coins: return new LandingPopup(sign + Fmt.Whole(a) + " coins", l.Good ? Theme.Gold : Theme.Bad, l.Good ? PopupKind.Coins : PopupKind.Hurt);
                case OutcomeKind.Hp: return new LandingPopup(sign + Fmt.Num(a) + " HP", good, l.Good ? PopupKind.Heal : PopupKind.Hurt);
                case OutcomeKind.Stat: return new LandingPopup(sign + Fmt.Pct(a) + " " + StatName(l.Id), good, PopupKind.Stat);
                case OutcomeKind.SkillGained: return new LandingPopup("New skill: " + (c.Skill(l.Id)?.Name ?? l.Id), SkillColor(c, l.Id), PopupKind.Text);
                case OutcomeKind.SkillLost: return new LandingPopup("Lost " + (c.Skill(l.Id)?.Name ?? l.Id), Theme.Bad, PopupKind.Hurt);
                case OutcomeKind.SkillLevel: return new LandingPopup(c.Skill(l.Id) != null ? SkillText.Title(c, c.Skill(l.Id), (int)a) : l.Id + " Lv " + Fmt.Whole(a), SkillColor(c, l.Id), PopupKind.Text);
                case OutcomeKind.Xp: return new LandingPopup("+" + Fmt.Whole(a) + " XP", Theme.Premium, PopupKind.Xp);
                case OutcomeKind.LevelUp: return new LandingPopup("LEVEL UP!", Theme.Gold, PopupKind.LevelUp);
                case OutcomeKind.AccountLoot: return new LandingPopup("+" + (l.Reward != null ? Fmt.Reward(l.Reward, c) : l.Id), Theme.Gold, PopupKind.Loot);
                case OutcomeKind.Awakening: return new LandingPopup("Boss " + sign + Fmt.Whole(a) + "% awake", good, PopupKind.Boss);
                case OutcomeKind.AwakenRate: return new LandingPopup("Boss wakes " + Fmt.Pct(a) + (l.Amount >= 0 ? " faster" : " slower"), good, PopupKind.Boss);
                case OutcomeKind.BossStat:
                    return new LandingPopup(l.Id != null ? RunScenes.BossStatText(l.Id, l.Amount) : "Boss " + sign + Fmt.Pct(a) + " stronger", good, PopupKind.Boss);
                case OutcomeKind.Danger: return new LandingPopup("Danger " + sign + Fmt.Whole(a), good, PopupKind.Text);
                case OutcomeKind.Battle: return null; // the battle playback is the feedback
                case OutcomeKind.SkillRoll: return new LandingPopup("Skill roll!", Theme.Purple, PopupKind.Text);
                case OutcomeKind.Nothing: return null;
                case OutcomeKind.Empty: return new LandingPopup("Quiet… nothing here", Theme.TextDim, PopupKind.Text);
                case OutcomeKind.Avoided: return new LandingPopup("Avoided!", Theme.Good, PopupKind.Text);
                case OutcomeKind.StepPenalty: return new LandingPopup("Next roll −" + Fmt.Whole(a), Theme.Warn, PopupKind.Text);
                case OutcomeKind.CoinBonus: return new LandingPopup("+" + Fmt.Whole(a) + " " + (l.Id ?? "bonus"), Theme.Gold, PopupKind.Coins); // the quest coin bonus
                case OutcomeKind.QuestStep: return new LandingPopup(l.Good ? "Story moves on!" : "The story waits", l.Good ? Theme.Gold : Theme.TextDim, PopupKind.Text);
                case OutcomeKind.EnemiesStronger:
                    return l.Amount < 0 ? new LandingPopup("Enemies " + Fmt.Pct(a) + " weaker", Theme.Good, PopupKind.Text)
                        : new LandingPopup("Enemies +" + Fmt.Pct(a) + " stronger", Theme.Bad, PopupKind.Text);
                default: return new LandingPopup(RunScreen.OutcomeLineText(l, c), good, PopupKind.Text);
            }
        }

        /// <summary>
        /// The popups of a decision result that flies in (RunOutcome.Show = Popups): one per line the board would show, minus
        /// the story step (the toast carries it) and the fight (its playback was the reveal) (pure; tested).
        /// </summary>
        public static List<LandingPopup> FlyIn(RunOutcome o, ContentDb c)
        {
            var list = new List<LandingPopup>();
            if (o == null) return list;
            foreach (var l in o.Lines)
            {
                if (l.Kind == OutcomeKind.QuestStep && o.Toast != null) continue;
                var p = FromLine(l, c);
                if (p.HasValue) list.Add(p.Value);
            }
            return list;
        }

        /// <summary>
        /// The pickup a passed tile pays (shards, coin clusters trigger on pass): a small popup, the tile itself keeps its
        /// look (only landed tiles are marked). Null when passing does nothing (pure).
        /// </summary>
        public static LandingPopup? Pass(ContentDb c, RunTile tile) => Pass(c, null, tile);

        /// <summary>The pass outcome the rules recorded for this tile in the latest move (pickups, skill coins), else the tile's pickup.</summary>
        public static LandingPopup? Pass(ContentDb c, ActiveRun run, RunTile tile)
        {
            if (run != null && tile != null)
                for (int i = run.TileOutcomes.Count - 1; i >= 0; i--)
                {
                    var o = run.TileOutcomes[i];
                    if (o.Tile != tile.Id || o.Source != "pass") continue;
                    foreach (var l in o.Lines) { var p = FromLine(l, c); if (p.HasValue) return p; }
                }
            var def = tile != null && c.BoardTiles.TryGetValue(tile.TileId ?? "", out var d) ? d : null;
            if (def == null || !def.TriggersOnPass) return null;
            if (def.Category == TileCategory.Pickup && def.Coins > 0) return new LandingPopup("+" + def.Coins + " coins", Theme.Gold, PopupKind.Coins);
            return null;
        }
    }
}
