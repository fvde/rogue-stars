using System;
using System.Collections.Generic;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;

namespace RogueStars.Rules.Content
{
    /// <summary>
    /// Run mini-games (GDD §3.6): 14 short skill games on GAME tiles. The client plays a game and decides the tier itself
    /// (thresholds live in each game's client code); the rules only pick the game, its seed and the reward type, and pay
    /// the reward of the tier from <see cref="MinigameTuning.Rewards"/> — the one table to retune.
    /// </summary>
    public sealed partial class ContentDb
    {
        /// <summary>Mini-game definitions in a fixed order (deterministic picks).</summary>
        public readonly List<MinigameDef> Minigames = new List<MinigameDef>();
        public readonly MinigameTuning MinigameTuning = new MinigameTuning();

        public const string MinigameTileId = "minigame";

        public MinigameDef Minigame(string id)
        {
            if (id == null) return null;
            foreach (var m in Minigames) if (m.Id == id) return m;
            return null;
        }

        partial void BuildMinigames()
        {
            var tile = new TileDef
            {
                Id = MinigameTileId, Name = "Alien Arcade", Text = "Play a short mini-game for run coins or a skill roll.",
                Category = TileCategory.Minigame, Valence = TileValence.Special, MaxPerRun = MinigameTuning.MaxPerRun,
                ForceStop = true, // the worm stops at an arcade it passes (like a shop): every GAME tile on the path is played
            };
            BoardTiles[tile.Id] = tile;
            // every tile pool can emit it (board generation and refills), capped per run by TileDef.MaxPerRun
            foreach (var pool in TilePools.Values)
                if (!pool.Exists(w => w.Id == tile.Id)) pool.Add(new WeightedId(tile.Id, MinigameTuning.PoolWeight));

            Game("portal_slip", "Portal Slip", MinigameInput.Tap, "Tap when the portal is fully open — 5 slips, faster each time.");
            Game("comet_catch", "Comet Catch", MinigameInput.Drag, "Drag the worm into the comets' paths. Dodge the fiery ones!");
            Game("saucer_landing", "Saucer Landing", MinigameInput.Drag, "Drag the saucer gently onto the pad — mind the solar wind.");
            Game("clock_stopper", "Clock Stopper", MinigameInput.Tap, "Tap to stop the hand on the glowing time.");
            Game("wormhole_dash", "Wormhole Dash", MinigameInput.Tap, "Tap to switch lanes. Dodge rocks, grab coins.");
            Game("shield_parry", "Shield Block", MinigameInput.Tap, "Tap the shield of the same colour as the shot hits.");
            Game("slingshot_spore", "Slingshot Spore", MinigameInput.Drag, "Pull back and release to fling spores at the aliens.");
            Game("asteroid_slice", "Asteroid Slice", MinigameInput.Swipe, "Swipe to slice rocks. Spare the friendly aliens!");
            Game("jelly_stack", "Jelly Stack", MinigameInput.Tap, "Tap to drop each jelly block onto the tower.");
            Game("signal_echo", "Signal Echo", MinigameInput.Tap, "Watch the aliens' signal, then tap it back.");
            Game("fossil_flip", "Fossil Flip", MinigameInput.Tap, "Flip two cards at a time and match the fossils.");
            Game("codebreaker_hatch", "Codebreaker Hatch", MinigameInput.Tap, "Crack the 4-colour code in 8 tries. No timer.");
            Game("odd_alien_out", "Odd Alien Out", MinigameInput.Tap, "Tap the alien that looks different.");
            Game("slot_pod", "Slot Pod", MinigameInput.Tap, "Tap to stop each reel. Match the symbols!");

            var t = MinigameTuning;
            // Coins vs the run economy (≈ 600–800 run coins per run, shop_standard: Common 40, Legendary 80, Mythic 120, heal 30,
            // stat 40): gold ≈ one or two good purchases (a Legendary + a stat, or a Mythic), a Miss a token. Coins only
            // (owner playtest 2026-12-02: "coins based on how well you did should be it"; the skill-roll prize is gone).
            // The coins grew by the skill roll's old share (half the games paid a skill, worth about a shop skill): 10/50/100/160 → 20/80/150/240.
            t.Rewards.Add(Tier(MinigameTier.Miss, 20));
            t.Rewards.Add(Tier(MinigameTier.Bronze, 80));
            t.Rewards.Add(Tier(MinigameTier.Silver, 150));
            t.Rewards.Add(Tier(MinigameTier.Gold, 240));
        }

        private void Game(string id, string name, MinigameInput input, string instruction) =>
            Minigames.Add(new MinigameDef { Id = id, Name = name, Input = input, Instruction = instruction });

        private static MinigameTierReward Tier(MinigameTier tier, long coins) => new MinigameTierReward { Tier = tier, Coins = coins };
    }

    public enum MinigameInput { Tap, Drag, Swipe }

    /// <summary>One mini-game: id (client class), name and the one-line instruction shown before it starts.</summary>
    [Serializable]
    public sealed class MinigameDef
    {
        public string Id;
        public string Name;
        public MinigameInput Input;
        public string Instruction;
        public double Weight = 1;
    }

    /// <summary>What one tier pays: run coins (money) or a skill roll (a 1-of-3 draft with these rarity odds).</summary>
    [Serializable]
    public sealed class MinigameTierReward
    {
        public MinigameTier Tier;
        /// <summary>Run coins for the medal (scaled by the level's shop prices, see MinigameTuning.ScaleCoinsWithShop); a Miss pays a token.</summary>
        public long Coins;
    }

    /// <summary>Placement, reward choice and the reward table of run mini-games.</summary>
    [Serializable]
    public sealed class MinigameTuning
    {
        /// <summary>Weight of the GAME tile in every tile pool (≈ 1 per run with the cap below).</summary>
        public double PoolWeight = 4;
        /// <summary>At most this many GAME tiles per run (each resolves once, then it is cleared). Owner 2026-12-05: one per run.</summary>
        public int MaxPerRun = 1;
        /// <summary>
        /// No GAME tiles on main levels below this: the Alien Arcade is level-unlocked run content (GDD §16,
        /// Features.RunMinigames unlocks at this − 1; tests keep the two in step).
        /// </summary>
        public int MinMainLevel = 15;
        /// <summary>Tier auto mode uses when farming (no player): a Miss = consolation coins only, no skill roll.</summary>
        public MinigameTier FarmingTier = MinigameTier.Miss;
        /// <summary>Coins scale with the level's shop (its Rare skill price / shop_standard's), so dear shops pay more.</summary>
        public bool ScaleCoinsWithShop = true;
        /// <summary>Rewards per tier (Miss, Bronze, Silver, Gold).</summary>
        public List<MinigameTierReward> Rewards = new List<MinigameTierReward>();

        public MinigameTierReward For(MinigameTier tier)
        {
            foreach (var r in Rewards) if (r.Tier == tier) return r;
            return Rewards.Count > 0 ? Rewards[0] : new MinigameTierReward { Tier = tier };
        }
    }
}
