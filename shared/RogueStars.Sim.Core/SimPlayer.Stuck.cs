using System;
using System.Collections.Generic;
using System.Linq;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;

namespace RogueStars.Sim
{
    /// <summary>One lost frontier level of the "spend only when stuck" player and what it spent before retrying.</summary>
    public sealed class StuckEvent
    {
        public int Day, Level;
        public string LevelId;
        public long PowerBefore, PowerAfter;
        /// <summary>Per source (pulls, parts, worm, heroes, mounts, lab, city): Power gained right away and currency spent.</summary>
        public readonly List<(string source, long powerGain, Dictionary<string, long> spent)> Spends = new();
        /// <summary>Result of the next attempt at the level (null = never retried within the simulation).</summary>
        public bool? RetryWon;
        public int RetryDay;
    }

    public sealed partial class SimPlayer
    {
        /// <summary>Every lost frontier level of a <see cref="SpendProfile.HoardsUntilStuck"/> player, in order.</summary>
        public readonly List<StuckEvent> StuckLog = new();
        private StuckEvent _pendingRetry;
        private bool _spendPass;

        /// <summary>True while a hoarding player is not in a spend pass: power spending is skipped (collecting is not).</summary>
        private bool Hoarding => Spend.HoardsUntilStuck && !_spendPass;

        /// <summary>Spend-pass sources in order: pulls first (new items), then the direct Power sinks, the Lab and the City last.</summary>
        public static readonly string[] StuckSources = { "pulls", "parts", "worm", "heroes", "mounts", "lab", "city" };

        /// <summary>
        /// The spend pass after a lost frontier level: every source in <see cref="StuckSources"/> order spends what it can (the
        /// normal bot routines), Power and wallet deltas are logged per source. Returns true if anything was spent (worth a retry).
        /// </summary>
        private bool StuckSpend(string levelId, int level)
        {
            var ev = new StuckEvent { Day = DayIndex + 1, Level = level, LevelId = levelId };
            RefreshPower();
            ev.PowerBefore = _power;
            _spendPass = true;
            bool any = false;
            try
            {
                UseTime(Timing.Upgrades);
                foreach (var src in StuckSources)
                {
                    var before = Tracked.ToDictionary(c => c, Bal);
                    long p0 = _power;
                    switch (src)
                    {
                        case "pulls": Gacha(); break;
                        case "parts": if (Unlocked(Features.Parts)) Parts(); break;
                        case "worm": Worm(); break;
                        case "heroes": Heroes(); break;
                        case "mounts": Mounts(); break;
                        case "lab": Lab(); break;
                        case "city": City(); break;
                    }
                    RefreshPower();
                    var spent = new Dictionary<string, long>();
                    foreach (var c in Tracked) { long d = before[c] - Bal(c); if (d > 0) spent[c] = d; }
                    if (spent.Count > 0 || _power != p0) { ev.Spends.Add((src, _power - p0, spent)); any = true; }
                }
            }
            finally { _spendPass = false; }
            ev.PowerAfter = _power;
            StuckLog.Add(ev);
            _pendingRetry = ev;
            return any && ev.PowerAfter > ev.PowerBefore;
        }
    }
}
