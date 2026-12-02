using System;
using System.Collections.Generic;
using RogueStars.Rules.Core;

namespace RogueStars.Rules.Content
{
    /// <summary>
    /// A rage attack (owner-approved review "Rage Attacks" rev 2, 2026-12-02): what the worm does at full rage. Legendary and Mythic
    /// helmets carry one (picked from the part's own id: no save data, no reroll, no ranks); without one the worm uses
    /// <see cref="ContentDb.RageSlamId"/>. Every one counts as one rage attack (OnRageAttack fires once); the mechanics are in
    /// BattleSimulator.Rage.cs, keyed by <see cref="Id"/>.
    /// </summary>
    [Serializable]
    public sealed class RageAttackDef
    {
        public string Id;
        public string Name;
        /// <summary>Its synergy ("Fire" … "Time"), or null (Rage Slam).</summary>
        public string Synergy;
        /// <summary>What it does, one line (tooltips, the part sheet's rage slot, the battle banner's info).</summary>
        public string Text;
        /// <summary>Banner and glow colour (hex RGB).</summary>
        public string Color;
    }

    public sealed partial class ContentDb
    {
        public const string RageSlamId = "rage_slam";

        /// <summary>Every rage attack; index 0 is Rage Slam (the default), the rest are what helmets roll.</summary>
        public readonly List<RageAttackDef> RageAttacks = new List<RageAttackDef>
        {
            new RageAttackDef { Id = RageSlamId, Name = "Rage Slam", Text = "200% ATK to the front enemy.", Color = "B9B3D6" },
            new RageAttackDef { Id = "supernova_burst", Name = "Supernova Burst", Synergy = "Fire", Text = "200% ATK to every enemy, then 3 Heat on each.", Color = "FF7A1A" },
            new RageAttackDef { Id = "glacier_lance", Name = "Glacier Lance", Synergy = "Ice", Text = "200% ATK to the front enemy, then Freeze on every enemy (a boss loses 20 rage instead).", Color = "7FD8FF" },
            new RageAttackDef { Id = "storm_chain", Name = "Storm Chain", Synergy = "Lightning", Text = "200% ATK to the front enemy, then an Arc to 2 more enemies for 50% each. 2 Shock on every enemy hit.", Color = "FFE14D" },
            new RageAttackDef { Id = "fallout_bloom", Name = "Fallout Bloom", Synergy = "Radiation", Text = "200% ATK to the front enemy and 5 Radiation, then Radiation ticks once on every enemy.", Color = "8CFF4D" },
            new RageAttackDef { Id = "crimson_harvest", Name = "Crimson Harvest", Synergy = "Bleed", Text = "200% ATK to the front enemy. Consumes its Bleed: +20% damage and heal 2% max HP per stack.", Color = "E0304A" },
            new RageAttackDef { Id = "cyclone_flurry", Name = "Cyclone Flurry", Synergy = "Combo", Text = "5 hits of 50% ATK on random enemies; every hit can chain a combo (the chance drops with each one, as usual).", Color = "5CE0C0" },
            new RageAttackDef { Id = "bulwark_retort", Name = "Bulwark Retort", Synergy = "Counter", Text = "200% ATK to the front enemy and a shield of 15% max HP; you counter every hit until your next turn.", Color = "4C8BFF" },
            new RageAttackDef { Id = "hive_call", Name = "Hive Call", Synergy = "Alien", Text = "150% ATK to the front enemy, then every sidekick acts at once.", Color = "C084FC" },
            new RageAttackDef { Id = "echo_rewind", Name = "Echo Rewind", Synergy = "Time", Text = "200% ATK to the front enemy; an Echo repeats it at 50%. Refunds 25 rage.", Color = "F5C26B" },
        };

        public RageAttackDef RageAttack(string id)
        {
            foreach (var r in RageAttacks) if (r.Id == id) return r;
            return null;
        }
    }
}
