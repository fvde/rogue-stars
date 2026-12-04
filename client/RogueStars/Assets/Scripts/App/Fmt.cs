using System.Collections.Generic;
using System.Globalization;
using System.Text;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;

namespace RogueStars.Client.App
{
    /// <summary>Display formatting for numbers, durations, currencies and rewards.</summary>
    public static class Fmt
    {
        /// <summary>An amount (balances, costs, rewards): <see cref="NumMode.Abbrev"/>.</summary>
        public static string Num(double v) => NumFmt.Abbrev(v);

        /// <summary>
        /// A price, compact from 1 000 on (owner 2026-12-04: "format all costs consistently, 4500 → 4.5k"): 4.5K, 15K, 1.2M, one decimal
        /// below 10 of a unit, rounded UP (a price never shows less than it is).
        /// </summary>
        public static string CostNum(double v)
        {
            double a = System.Math.Abs(v);
            if (a < 1000) return ((long)System.Math.Ceiling(v)).ToString(CultureInfo.InvariantCulture);
            double unit = a >= 1e9 ? 1e9 : a >= 1e6 ? 1e6 : 1e3;
            string suffix = unit == 1e9 ? "B" : unit == 1e6 ? "M" : "K";
            double s = v / unit;
            s = System.Math.Abs(s) < 10 ? System.Math.Ceiling(s * 10 - 1e-9) / 10 : System.Math.Ceiling(s - 1e-9);
            return s.ToString("0.#", CultureInfo.InvariantCulture) + suffix;
        }

        /// <summary>A number in the given mode (G3: Whole by default; OneDecimal for small rates; Abbrev for amounts).</summary>
        public static string N(double v, NumMode mode = NumMode.Whole) => NumFmt.Format(v, mode);

        public static string Whole(double v) => NumFmt.Whole(v);

        /// <summary>Rates and percentages: one decimal only below 10, no trailing ".0".</summary>
        public static string OneDecimal(double v) => NumFmt.OneDecimal(v);

        public static string Duration(long ms)
        {
            if (ms <= 0) return "0s";
            long s = (ms + 999) / 1000;
            long d = s / 86400, h = s % 86400 / 3600, m = s % 3600 / 60, sec = s % 60;
            if (d > 0) return d + "d " + h + "h";
            if (h > 0) return h + "h " + m.ToString("00") + "m";
            if (m > 0) return m + "m " + sec.ToString("00") + "s";
            return sec + "s";
        }

        public static string Pct(double v) => NumFmt.OneDecimal(v) + "%";

        /// <summary>Drop odds: like <see cref="Pct"/>, but a tiny non-zero chance reads "&lt;0.1%" instead of "0%".</summary>
        public static string Odds(double pct) => pct > 0 && pct < 0.05 ? "<0.1%" : Pct(pct);

        private static readonly Dictionary<string, string> Names = new Dictionary<string, string>
        {
            { Currencies.Biomass, "Biomass" }, { Currencies.Grain, "Grain" }, { Currencies.Ore, "Ore" },
            { Currencies.GearCores, "Gear Cores" }, { Currencies.Metal, "Metal" }, { Currencies.Fuel, "Fuel" },
            { Currencies.HeroXp, "Hero XP" }, { Currencies.Diamonds, "Diamonds" }, { Currencies.BlueprintTokens, "Schematics" },
            { Currencies.PartTokens, "Crates" }, { Currencies.AlienTokens, "Signals" }, { Currencies.Stamina, "Stamina" },
            { Currencies.ArenaTickets, "Arena Tickets" }, { Currencies.BurrowKeys, "Burrow Keys" }, { Currencies.InvasionAttempts, "Invasion Attempts" },
            { Currencies.GuildMarks, "Guild Marks" }, { RogueStars.Rules.Systems.ProgressionCurrencies.PartAwakenCores, "Awaken Cores" },
            { Currencies.Data, "Data" }, { Currencies.ArenaMedals, "Arena Medals" },
            { Currencies.HeroTickets, "Crests" }, { Currencies.MountTickets, "Saddles" },
            { Currencies.HeroSigils, "Star Sigils" }, { Currencies.MountBolts, "Hangar Bolts" },
        };

        /// <summary>
        /// Singular display names (used for an amount of exactly 1: "1 Crate", "3 Crates"). The pull currencies (owner, 2026-11-27):
        /// Signals pull Aliens, Schematics pull Blueprints, Crates pull Parts, Crests pull hero events, Saddles pull mount events.
        /// </summary>
        private static readonly Dictionary<string, string> Singular = new Dictionary<string, string>
        {
            { Currencies.AlienTokens, "Signal" }, { Currencies.BlueprintTokens, "Schematic" }, { Currencies.PartTokens, "Crate" },
            { Currencies.HeroTickets, "Crest" }, { Currencies.MountTickets, "Saddle" },
        };

        /// <summary>Short labels for the resource bar.</summary>
        private static readonly Dictionary<string, string> Short = new Dictionary<string, string>
        {
            { Currencies.Biomass, "BIO" }, { Currencies.Grain, "GRN" }, { Currencies.Ore, "ORE" }, { Currencies.Diamonds, "DIA" },
            { Currencies.Stamina, "STA" }, { Currencies.Fuel, "FUEL" }, { Currencies.GearCores, "CORE" }, { Currencies.Metal, "METAL" }, { Currencies.ArenaTickets, "TIX" },
            { Currencies.Data, "DATA" }, { Currencies.ArenaMedals, "MEDAL" }, { RogueStars.Rules.Systems.ProgressionCurrencies.PartAwakenCores, "AWAKEN" },
        };

        public static string CurrencyName(string id, ContentDb content = null)
        {
            if (id == null) return "?";
            if (Names.TryGetValue(id, out var n)) return n;
            if (content != null)
            {
                if (id.StartsWith("copies_bp_")) return (content.Blueprint(id.Substring(10))?.Name ?? id.Substring(10)) + " Copies";
                if (id.StartsWith("copies_alien_")) return (content.AlienType(id.Substring(13))?.Name ?? id.Substring(13)) + " Copies";
                if (id.StartsWith("shards_hero_")) return (content.HeroConfig.Defs.TryGetValue(id.Substring(12), out var h) ? h.Name : id.Substring(12)) + " Shards";
                if (id.StartsWith("shards_mount_")) return (content.MountConfig.Defs.TryGetValue(id.Substring(13), out var m) ? m.Name : id.Substring(13)) + " Shards";
            }
            return id.Replace('_', ' ');
        }

        /// <summary>The display name for an amount: singular for exactly 1 where the currency has one ("1 Crate"), else plural.</summary>
        public static string CurrencyName(string id, ContentDb content, long amount)
        {
            if (amount == 1 && id != null && Singular.TryGetValue(id, out var one)) return one;
            return CurrencyName(id, content);
        }

        /// <summary>"1 Crate" / "10 Crates": an amount with its currency name.</summary>
        public static string Amount(long amount, string currency, ContentDb content = null) =>
            Icon(currency) is string tag ? Num(amount) + " " + tag : Num(amount) + " " + CurrencyName(currency, content, amount);

        /// <summary>
        /// The currency's inline icon (owner playtest 2026-12-02: costs show the icon, not the name), or null without one (no
        /// GPU, no kit icon): <see cref="RogueStars.Client.UiKit.CurrencyGlyphs"/>.
        /// </summary>
        public static string Icon(string currency) => RogueStars.Client.UiKit.CurrencyGlyphs.Tag(currency);

        /// <summary>"900 [Biomass icon]" (the icon when it exists, else "900 Biomass").</summary>
        public static string Pay(double amount, string currency) => Icon(currency) is string tag ? CostNum(amount) + " " + tag : CostNum(amount) + " " + CurrencyName(currency);

        /// <summary>A price with its currency icon, compact (<see cref="CostNum"/>).</summary>
        public static string CostAmount(long amount, string currency, ContentDb content = null) =>
            Icon(currency) is string tag ? CostNum(amount) + " " + tag : CostNum(amount) + " " + CurrencyName(currency, content, amount);

        public static string CurrencyShort(string id) => Short.TryGetValue(id, out var s) ? s : CurrencyName(id);

        public static string Reward(Reward r, ContentDb content)
        {
            if (r == null) return "";
            switch (r.Kind)
            {
                case RewardKinds.Currency: return Amount(r.Amount, r.Id, content);
                case RewardKinds.Blueprint: return (r.Amount > 1 ? r.Amount + "× " : "") + "Blueprint " + (content?.Blueprint(r.Id)?.Name ?? r.Id);
                case RewardKinds.Alien: return (r.Amount > 1 ? r.Amount + "× " : "") + "Alien " + (content?.AlienType(r.Id)?.Name ?? r.Id);
                case RewardKinds.Part:
                {
                    string rar = content != null ? content.PartsConfig.RarityDef(r.Rarity).Name : r.Rarity.ToString();
                    string name = r.Id == "*" ? "random part" : content != null && content.PartsConfig.Defs.TryGetValue(r.Id, out var pd) ? pd.Name : r.Id;
                    return (r.Amount > 1 ? r.Amount + "× " : "") + rar + " " + name;
                }
                case RewardKinds.Rune:
                {
                    string name = r.Id == "*" ? "random rune" : content != null && content.PartsConfig.Runes.TryGetValue(r.Id, out var rd) ? rd.Name : r.Id;
                    return (r.Amount > 1 ? r.Amount + "× " : "") + ((Rarity)r.Rarity) + " " + name;
                }
                case RewardKinds.HeroShards:
                    return r.Amount + " " + (content != null && content.HeroConfig.Defs.TryGetValue(r.Id, out var hd) ? hd.Name : r.Id) + " shards";
                case RewardKinds.Mount:
                    return (r.Amount > 1 ? r.Amount + "× " : "") + "Mount " + (content != null && content.MountConfig.Defs.TryGetValue(r.Id, out var md) ? md.Name : r.Id);
                case RewardKinds.Hero:
                    return (r.Amount > 1 ? r.Amount + "× " : "") + "Hero " + (content != null && content.HeroConfig.Defs.TryGetValue(r.Id, out var hc) ? hc.Name : r.Id);
                case RewardKinds.FreePull: return FreePull(r, content);
                default: return r.Amount + "× " + r.Kind + " " + r.Id;
            }
        }

        /// <summary>"Free 10× Blueprints pull" (a free_pull reward: id = the pull type, amount = free 10× pulls).</summary>
        public static string FreePull(Reward r, ContentDb content)
        {
            string name = r.Id;
            if (content != null && System.Enum.TryParse<GachaType>(r.Id, out var t) && content.GachaConfig.Types.TryGetValue(t, out var d)) name = d.Name;
            return (r.Amount > 1 ? r.Amount + "× " : "") + "Free 10× " + name;
        }

        public static string Rewards(IEnumerable<Reward> rewards, ContentDb content)
        {
            if (rewards == null) return "";
            var sb = new StringBuilder();
            foreach (var r in rewards) { if (sb.Length > 0) sb.Append(", "); sb.Append(Reward(r, content)); }
            return sb.ToString();
        }

        /// <summary>
        /// Rewards the player can use now, formatted (reward previews, chests, calendars, shop contents): rewards whose currency
        /// or item kind has no use yet are left out (they would go to the reward stash, <see cref="RogueStars.Rules.Systems.RewardGate"/>).
        /// </summary>
        public static string Rewards(IEnumerable<Reward> rewards, ContentDb content, GameState state, long nowMs = 0)
        {
            if (state == null || rewards == null) return Rewards(rewards, content);
            var usable = RogueStars.Rules.Systems.RewardGate.Usable(state, content, rewards, nowMs);
            if (usable.Count == 0) foreach (var _ in rewards) return "—"; // nothing usable yet (not empty)
            return Rewards(usable, content);
        }

        /// <summary>
        /// Short chip texts for a reward list: currencies summed per id ("+520 Ore"), items of one kind counted when there are
        /// several ("3 Parts"), single items by name. Order of first appearance.
        /// </summary>
        public static List<string> RewardChips(IEnumerable<Reward> rewards, ContentDb content)
        {
            var order = new List<string>();
            var sums = new Dictionary<string, long>();
            var items = new Dictionary<string, List<Reward>>();
            if (rewards != null)
                foreach (var r in rewards)
                {
                    string key = r.Kind == RewardKinds.Currency ? "c:" + r.Id : "k:" + r.Kind;
                    if (!order.Contains(key)) order.Add(key);
                    if (r.Kind == RewardKinds.Currency) sums[key] = (sums.TryGetValue(key, out var v) ? v : 0) + r.Amount;
                    else { if (!items.TryGetValue(key, out var l)) items[key] = l = new List<Reward>(); l.Add(r); }
                }
            var chips = new List<string>();
            foreach (var key in order)
            {
                if (sums.TryGetValue(key, out var amount)) { chips.Add("+" + Amount(amount, key.Substring(2), content)); continue; }
                var l = items[key];
                long count = 0; foreach (var r in l) count += r.Kind == RewardKinds.HeroShards ? 1 : r.Amount;
                chips.Add(l.Count == 1 ? Reward(l[0], content) : count + " " + KindPlural(l[0].Kind));
            }
            return chips;
        }

        private static string KindPlural(string kind)
        {
            switch (kind)
            {
                case RewardKinds.Part: return "Parts";
                case RewardKinds.Rune: return "Runes";
                case RewardKinds.Blueprint: return "Blueprints";
                case RewardKinds.Alien: return "Aliens";
                case RewardKinds.Mount: return "Mounts";
                case RewardKinds.Hero: return "Heroes";
                case RewardKinds.HeroShards: return "hero shard packs";
                default: return kind;
            }
        }

        public static string Costs(IEnumerable<Cost> costs, ContentDb content = null)
        {
            if (costs == null) return "free";
            var sb = new StringBuilder();
            foreach (var c in costs) { if (sb.Length > 0) sb.Append(" + "); sb.Append(CostAmount(c.Amount, c.Currency, content)); }
            return sb.Length == 0 ? "free" : sb.ToString();
        }

        public static string Price(int usdCents) => usdCents <= 0 ? "FREE" : "$" + (usdCents / 100.0).ToString("0.00", CultureInfo.InvariantCulture);

        public static string Stars(int stars) => stars + "★";

        /// <summary>Display name of an owned part by uid (the awakened name once awakened); "Part" when unknown — never the uid.</summary>
        public static string PartName(ContentDb content, GameState state, string uid)
        {
            if (state != null && uid != null && state.Parts.Items.TryGetValue(uid, out var p)) return PartName(content, p);
            return "Part";
        }

        public static string PartName(ContentDb content, RogueStars.Rules.Systems.PartItem p)
        {
            if (content == null || p == null || !content.PartsConfig.Defs.ContainsKey(p.DefId)) return "Part";
            return RogueStars.Rules.Systems.PartsSystem.DisplayName(content, p);
        }

        /// <summary>A player's shown name: the display name, never the internal player id.</summary>
        public static string PlayerName(string displayName) => string.IsNullOrWhiteSpace(displayName) ? "Unnamed worm" : displayName;

        /// <summary>"LeftArm" → "left arm".</summary>
        public static string SplitWords(string camel)
        {
            if (string.IsNullOrEmpty(camel)) return "";
            var sb = new StringBuilder();
            for (int i = 0; i < camel.Length; i++)
            {
                char ch = camel[i];
                if (i > 0 && char.IsUpper(ch)) sb.Append(' ');
                sb.Append(char.ToLowerInvariant(ch));
            }
            return sb.ToString();
        }

        /// <summary>Display name of a stat: "HP", "ATK", "DEF", else the words of its id ("Crit chance").</summary>
        public static string StatName(RogueStars.Rules.Core.StatId stat)
        {
            string id = stat.ToString();
            if (id == "Hp" || id == "Atk" || id == "Def") return id.ToUpperInvariant();
            return Words(id);
        }

        /// <summary>The words of a PascalCase id: "AlienSynergy" → "Alien synergy".</summary>
        public static string Words(string id)
        {
            if (string.IsNullOrEmpty(id)) return "";
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < id.Length; i++)
            {
                char ch = id[i];
                if (i > 0 && char.IsUpper(ch)) { sb.Append(' '); sb.Append(char.ToLowerInvariant(ch)); }
                else sb.Append(ch);
            }
            return sb.ToString();
        }

        public static string Humanize(string snake)
        {
            if (string.IsNullOrEmpty(snake)) return "";
            var s = snake.Replace('_', ' ');
            return char.ToUpperInvariant(s[0]) + s.Substring(1);
        }

        /// <summary>Exact skill text with numbers (generated from the skill's effects), else its description.</summary>
        public static string SkillFull(RogueStars.Rules.Core.SkillDef s)
        {
            if (s == null) return "";
            var full = RogueStars.Rules.Core.SkillText.Full(s);
            return string.IsNullOrEmpty(full) ? s.Description ?? "" : full;
        }

        /// <summary>A card's text: the skill at a level (or its upgrade from <paramref name="owned"/>), costs marked for the warning colour.</summary>
        public static string SkillCard(RogueStars.Rules.Content.ContentDb c, RogueStars.Rules.Core.SkillDef s, int owned)
        {
            if (s == null) return "";
            var full = owned > 0 ? RogueStars.Rules.Core.SkillText.UpgradeFullMarked(c, s, owned, owned + 1) : RogueStars.Rules.Core.SkillText.FullMarked(c, s, 1);
            return string.IsNullOrEmpty(full) ? s.Description ?? "" : full;
        }
    }
}
