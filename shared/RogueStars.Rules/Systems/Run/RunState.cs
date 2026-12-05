using System;
using System.Collections.Generic;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;

namespace RogueStars.Rules.Core
{
    public sealed partial class GameState
    {
        /// <summary>Runs: the active run (if any), level progress and feats.</summary>
        public RunState Run = new RunState();
        /// <summary>Laboratory research levels and draft-pool toggles.</summary>
        public LabState Lab = new LabState();
    }
}

namespace RogueStars.Rules.Systems
{
    public enum RunMode { Normal, Overcharged, Loop, DarkSide, Invasion }

    /// <summary>What the run is waiting for. The client shows the matching UI (RunSystem.Decision names the decision).</summary>
    /// <summary>Signature: the run-start signature pick on the run board, before the first roll (RunPickSignature).</summary>
    public enum RunPhase { AwaitRoll, ChooseBranch, Event, Draft, Shop, Defeated, InvasionChoice, LoopChoice, Completed, Failed, Encounter, Minigame, Quest, Signature }

    /// <summary>
    /// The decision the run waits for (RunSystem.Decision). Roll and GiveUp (defeated with the revive used: no other
    /// option) are clear steps that auto mode performs; every other kind needs the player unless farming.
    /// </summary>
    public enum RunDecision { None, Roll, Branch, Event, Treasure, Campfire, Draft, Shop, Revive, GiveUp, InvasionChoice, LoopChoice, Encounter, Minigame, Quest, Signature }

    public enum ReviveMethod { Ad, Diamonds }

    public enum ShopOfferKind { Skill, Heal, Stat }

    [Serializable]
    public sealed class RunState
    {
        /// <summary>
        /// Keeps the last battle's log (not part of the state) across the engine's JSON clone, so the device that fought a
        /// battle can still play it after later commands; only while the battle is still the run's last one.
        /// </summary>
        internal static void CarryBattleLogs(GameState from, GameState to)
        {
            var a = from?.Run?.Active;
            var b = to?.Run?.Active;
            if (a != null && b != null && a.LastBattleLog != null && b.LastBattleLog == null && a.RunId == b.RunId && a.BattleCount == b.BattleCount)
                b.LastBattleLog = a.LastBattleLog;
            var sa = from?.Run?.LastSummary;
            var sb = to?.Run?.LastSummary;
            if (sa != null && sb != null && sa.LastBattleLog != null && sb.LastBattleLog == null && sa.RunId == sb.RunId)
                sb.LastBattleLog = sa.LastBattleLog;
        }

        /// <summary>The run in progress, or null.</summary>
        public ActiveRun Active;
        /// <summary>Summary of the last finished run (for the result screen).</summary>
        public RunSummary LastSummary;
        /// <summary>Progress per level id (normal mode; Overcharged tracked via OverchargedCleared).</summary>
        public Dictionary<string, LevelProgress> Levels = new Dictionary<string, LevelProgress>();
        /// <summary>
        /// Endless campaign: progress of main / Dark Side levels far behind the frontier, folded out of <see cref="Levels"/>
        /// (RunSystem.CompactProgress) so the state stays small however far a player gets. Read through RunSystem.Progress.
        /// </summary>
        public ProgressArchive MainArchive = new ProgressArchive();
        public ProgressArchive DarkArchive = new ProgressArchive();
        public long RunsStarted;
        /// <summary>Seed of the run-start signature offers (set once for a new player from its seed; 0 for older saves).</summary>
        public ulong SignatureSeed;
        /// <summary>Daily Biomass surge: reset-day of the counter and won portal runs that used the bonus that day.</summary>
        public long BiomassBonusDay = -1;
        public int BiomassBonusRuns;
        /// <summary>
        /// "Longest survived": the most rolls of any finished run (won or lost) per level, for the levels played most recently
        /// (RunSystem.LongestRolls; at most RunSystem.LongestRollsKept entries, the newest last).
        /// </summary>
        public List<LevelRolls> LongestRolls = new List<LevelRolls>();
    }

    [Serializable]
    public sealed class LevelRolls
    {
        public string LevelId;
        public int Rolls;
    }

    [Serializable]
    public sealed class LevelProgress
    {
        public bool Cleared;
        public bool OverchargedCleared;
        public int Clears;
        /// <summary>The 3 feats: [0] clear, [1] HP left ≥ x%, [2] boss beaten within N rounds.</summary>
        public List<bool> Feats = new List<bool> { false, false, false };
    }

    /// <summary>
    /// Compact progress of levels 1 … Full + Flags.Length of one endless sequence (main campaign or Dark Side): levels 1 … Full
    /// are fully done (cleared, Overcharged cleared, all 3 feats); level Full + k is encoded in Flags[k − 1] as one base-32 digit
    /// of bits 1 cleared, 2 Overcharged cleared, 4/8/16 feats 1–3. One byte per archived level at most, nothing once complete.
    /// </summary>
    [Serializable]
    public sealed class ProgressArchive
    {
        public int Full;
        public string Flags = "";
    }

    [Serializable]
    public sealed class RunTile
    {
        public int Id;
        public string TileId;
        public List<int> Next = new List<int>();
        /// <summary>Topology hint (column along the path, lane: 0 trunk / first fork arm, 1 second arm, −1 boss arena).</summary>
        public int X, Y;
        /// <summary>
        /// Iso grid cell (RunBoard grid layout; whole numbers): +PosX runs up-right on screen, +PosY up-left, so the path climbs
        /// as PosX + PosY grows and PosX − PosY is its screen-horizontal place . Neighbouring path
        /// tiles are side neighbours on the grid, no two tiles share a cell. Display only: no rule reads it.
        /// </summary>
        public double PosX, PosY;
        /// <summary>Grid heading the path enters this tile with, in degrees: 0 = +Y, 90 = +X, 180 = −Y, −90 = −X.</summary>
        public double Dir;
        /// <summary>Platform height of the tile's block (0 ground, 1 raised section); neighbours differ by at most 1 (a step).</summary>
        public int Height;
        /// <summary>The path reaches this tile with a jump: it stands two cells on from the tile before, the cell between is a gap
        /// (a cliff the worm hops over). Display only.</summary>
        public bool Jump;
        /// <summary>Board look of the tile's segment (display only): 0 = board game (flush tiles on the grid), 1 = natural trail
        /// (smaller, slightly offset tiles).</summary>
        public int Look;
        /// <summary>Board segment the tile belongs to (the start tile: 0, the boss arena: the worm's); −1 = no 2D layout (hand-built boards).</summary>
        public int Segment = -1;
        /// <summary>Extra enemy strength % on this tile (campfire light, boss actions).</summary>
        public double BonusPct;
        public bool Fixed;
        /// <summary>
        /// A loop's miniboss slot (owner 2026-12-03): one of three big tiles along the loop's trunk (never on a fork arm, so no path
        /// skips it); when the awakening clock calls a miniboss it appears on the next slot ahead of the worm, replacing the tile.
        /// </summary>
        public bool MinibossSlot;
        public int TimesResolved;
        /// <summary>Resolved (fight won, pickup taken, event decided): kept on the board as it was, drawn cleared.</summary>
        public bool Cleared;

        /// <summary>A copy (every field; its own Next list).</summary>
        public RunTile Copy()
        {
            var t = (RunTile)MemberwiseClone();
            t.Next = new List<int>(Next);
            return t;
        }
    }

    /// <summary>One half of The Loop's ring (ActiveRun.LoopRing): a fixed path's board as RunBoard laid it.</summary>
    [Serializable]
    public sealed class LoopHalf
    {
        public List<RunTile> Tiles = new List<RunTile>();
        public int EndTile;
        public int Segments;
        public List<RunSetPiece> SetPieces = new List<RunSetPiece>();
    }

    /// <summary>
    /// A set-piece slot the board layout keeps free inside a loop (fork rectangle) or a hairpin: grid cells X..X+W−1 ×
    /// Y..Y+H−1 that no tile ever takes (display only: the client stands a large prop there).
    /// </summary>
    [Serializable]
    public sealed class RunSetPiece
    {
        public int X, Y, W, H;
        public int Height;
        public int Segment;
        /// <summary>"loop" (inside a fork) or "hairpin" (inside a U-turn).</summary>
        public string Shape;
    }

    [Serializable]
    public sealed class ShopOffer
    {
        public ShopOfferKind Kind;
        public string SkillId;
        public StatMod Stat;
        public double Value;
        public long Price;
        /// <summary>The price before a SALE (0 = not on sale; Price is what it costs).</summary>
        public long ListPrice;
        public bool Sold;
    }

    [Serializable]
    public sealed partial class ActiveRun
    {
        public string RunId;
        public string PortalId;
        public string LevelId;
        public RunMode Mode;
        public long StartedMs;
        /// <summary>Run RNG stream (forked from the player stream at start): a run is reproducible from it.</summary>
        public Rng Rng = new Rng();
        /// <summary>The board's own stream (forked from Rng per level): segments are the same whenever they are appended (the boss grows the board up to its tile).</summary>
        public Rng BoardRng = new Rng();
        /// <summary>Loadout snapshot taken at run start (worm, parts, hero, mount, aliens, lab pool).</summary>
        public CombatLoadout Loadout = new CombatLoadout();
        public int Threat;

        // board
        public List<RunTile> Tiles = new List<RunTile>();
        public int Position;
        public List<int> Trail = new List<int>();
        /// <summary>
        /// The tile the boss waits on: a path's arena (Fixed); on a lap (Circular) −1 until the full meter
        /// brings the boss to the worm's tile. Reaching it (a move ends on or passes it) starts the boss fight, and the tile's own
        /// content is ignored.
        /// </summary>
        public int BossTile = -1;
        /// <summary>The board's shape (RunBoard.LevelShape): a fixed path to the boss or a lap (Circular).</summary>
        public BoardShape Shape;
        /// <summary>An owner test run on The Loop's board (RunStart.TestLoop).</summary>
        public bool TestLoop;
        /// <summary>Loop boards: laps completed (the worm passed the campsite) and where in <see cref="Trail"/> this lap began.</summary>
        public int Laps;
        public int LapStart;
        /// <summary>The open end of the path and the segments generated so far (RunBoard: the board grows ahead of the worm).</summary>
        public int BoardEnd;
        public int BoardSegments;
        /// <summary>Set-piece slots of the board's grid layout (RunBoard.Board.SetPieces; display only).</summary>
        public List<RunSetPiece> SetPieces = new List<RunSetPiece>();
        /// <summary>Counts the boards set up in this run (RunSystem.SetupBoard): a new number = a new board (its tile ids start
        /// over). One per level; a mode that walks several boards in a row (The Loop's stretches) sets up each the same way.</summary>
        public int BoardNo;
        /// <summary>Steps the next roll loses (Gravity Vortex).</summary>
        public int StepPenaltyNext;
        /// <summary>Phase Encounter: "ambush" (a miniboss of the awakening clock) or "boss" (the worm reached the boss's tile, or the boss came to the worm).</summary>
        public string EncounterKind;
        public RunPhase Phase = RunPhase.AwaitRoll;
        public int StepsLeft;
        public List<int> BranchOptions = new List<int>();
        public int ChosenNext = -1;
        public int Rolls;
        /// <summary>Hard roll limit: the boss comes at the latest after this roll (the awakening meter is the usual clock).</summary>
        public int MaxRolls;
        public int Dice = 1;
        public int ExtraDicePermanent;
        public int ExtraDiceNext;
        public List<int> LastDice = new List<int>();

        // boss awakening
        public string BossId;
        public double Awakening;
        /// <summary>
        /// The boss's pace for the current move (its AwakenPerRoll), added once the move is over — after the landing's fight,
        /// event or shop (owner 2026-12-03: the bar fills after each encounter; full, no further roll, the boss comes).
        /// </summary>
        public bool AwakenAfterMove;
        public int ActionsTriggered;
        public double AwakeningReductionPct;
        public double BossStatPct;
        /// <summary>Boss ATK / HP % of event choices that name one stat (Rites: "Boss −20% ATK"; on top of BossStatPct).</summary>
        public double BossAtkPct, BossHpPct;
        public bool BossFought;

        // worm
        public double WormHp = -1;
        public double WormMaxHp;
        public int Level = 1;
        public int Xp;
        /// <summary>All run XP earned so far (level-ups included).</summary>
        public int XpTotal;
        public int PendingDrafts;
        /// <summary>Mythic choices waiting (one per miniboss beaten, RunTuning.MythicChoices skills of Mythic rarity).</summary>
        public int PendingMythicDrafts;
        /// <summary>The open draft is a mythic choice (from a miniboss), not a level-up draft.</summary>
        public bool MythicDraft;
        /// <summary>
        /// Skill choices an event, chest or campfire granted (owner, 2026-12-01): pick 1 of 3 skills of the given rarity, one per
        /// entry (Rarity as int), in order. <see cref="RarityDraft"/> is the rarity of the open one, -1 when the open draft is
        /// another kind.
        /// </summary>
        public List<int> PendingRarityDrafts = new List<int>();
        public int RarityDraft = -1;
        public List<string> Skills = new List<string>();
        /// <summary>The run's signature skill (also in Skills; null for runs saved before the signatures pass).</summary>
        public string SignatureId;
        /// <summary>
        /// Every signature the run holds, in the order found (skill redesign: the start pick, then minibosses and Resonance events;
        /// at most RunTuning.MaxSignatures). Empty for runs saved before: <see cref="RunSystem.Signatures"/> falls back to SignatureId.
        /// </summary>
        public List<string> SignatureIds = new List<string>();
        /// <summary>The unowned signatures a Resonance event offers (its options "first" / "second" pick from this list).</summary>
        public List<string> SignatureChoice = new List<string>();
        /// <summary>
        /// The run-start signature offer while the pick is open on the board (phase Signature: RunStart with PickOnBoard); empty
        /// once picked (RunPickSignature) or when the pick was sent with RunStart.
        /// </summary>
        public List<string> StartSignatures = new List<string>();
        /// <summary>Rage the next battle starts with (Ambush Instinct, set when landing on an enemy tile; cleared by the battle).</summary>
        public double PendingStartRage;
        /// <summary>Plague (lab Mythic), run-scoped: stacks of each status (name) inflicted while the run owned Plague.</summary>
        public Dictionary<string, int> PlagueStacks = new Dictionary<string, int>();
        /// <summary>Level of an owned run skill when above 1 (a skill drafted / bought again levels up, RunTuning.MaxSkillLevel).</summary>
        public Dictionary<string, int> SkillLevels = new Dictionary<string, int>();
        /// <summary>Every skill, skill level and stat perk gained in this run, in order (result screen, HUD build size).</summary>
        public List<RunGain> Gains = new List<RunGain>();
        public List<string> ReplacedSkills = new List<string>();
        public List<StatMod> RunStats = new List<StatMod>();
        public long Coins;
        /// <summary>% more on every run-coin gain (the worm's talent tiers, set at the start).</summary>
        public double CoinGainPct;

        // loot
        public List<Reward> PendingLoot = new List<Reward>();
        /// <summary>
        /// Indices into PendingLoot of event biome chests: their roll is already the doubled biome amount, so the biome reward
        /// (CampaignDef.BiomeRewardMult) leaves them alone at payout (they still read as biome lines).
        /// </summary>
        public List<int> BiomeChestLoot = new List<int>();
        /// <summary>Rare drops won so far (LevelDef.RareDrops): paid unscaled on a won run (doublable by the ad), lost otherwise.</summary>
        public List<Reward> PendingRare = new List<Reward>();
        public int Danger;
        /// <summary>Account-loot opportunities offered so far (events / guarded caches that pay meta loot; RunTuning.MaxAccountLootOffersPerRun).</summary>
        public int AccountLootOffers;
        public int SkipNegativeEvents;

        // decisions
        public List<string> DraftOffer = new List<string>();
        public int DraftRerolls;
        public int DraftsWithoutLegendary;
        public List<ShopOffer> Shop = new List<ShopOffer>();
        /// <summary>Rerolls in the open shop (reset on every new shop visit: the reroll price starts at the base again).</summary>
        public int ShopRerolls;
        /// <summary>Shops opened this run (the first one always offers a skill at the cheapest price, RunSystem.StartCoins).</summary>
        public int ShopsVisited;
        public string EventId;
        /// <summary>The options the open event offers (indexes; empty = all of them). The Treasure Pod: one rolled price + Leave.</summary>
        public List<int> EventOffer = new List<int>();
        public int EventTile = -1;
        /// <summary>Events event tiles drew so far (shared and biome events; no event repeats within a run).</summary>
        public List<string> EventsSeen = new List<string>();
        public string LastEventText;
        /// <summary>What the last event / chest / campfire choice or shop visit did (result screen); null before the first.</summary>
        public RunOutcome LastOutcome;
        /// <summary>Increases with every new <see cref="LastOutcome"/> (the client shows each outcome once).</summary>
        public int OutcomeSeq;
        /// <summary>
        /// What every tile did since the last roll, in order (GDD §3.2 "every tile shows what it did"): one outcome per tile
        /// landed on (source "tile", or "battle" for a fight) and per pickup / skill effect while passing (source "pass"), plus
        /// the encounter fights (ambush miniboss) and a fight retried after a revive ("battle"). Each has RunOutcome.Tile and a
        /// RunOutcome.Seq from <see cref="TileOutcomeSeq"/> (the client animates those it has not shown yet). Decisions
        /// (events, chests, campfires, mini-games) report through <see cref="LastOutcome"/>; shops report nothing.
        /// </summary>
        public List<RunOutcome> TileOutcomes = new List<RunOutcome>();
        public int TileOutcomeSeq;

        // battles
        public int BattleCount;
        /// <summary>The last battle's result without its log (BattleResult.Summary); the rules read it after the battle.</summary>
        public BattleResult LastBattle;
        /// <summary>The last battle fought in this process, log included (never persisted or hashed: internal + NonSerialized).</summary>
        [NonSerialized] internal BattleResult LastBattleLog;
        /// <summary>The last battle for playback: with its log when it was fought on this device, else the summary.</summary>
        public BattleResult LastBattleForPlayback() => LastBattleLog ?? LastBattle;
        public bool ReviveUsed;
        public List<CombatantSpec> DefeatEnemies = new List<CombatantSpec>();
        public string DefeatKind;
        public int DefeatXp;
        public long DefeatCoins;
        public List<RunEffect> DefeatFollowUp = new List<RunEffect>();
        /// <summary>A lost event fight's result, published once a revive wins the retry (its follow-up effects then get feedback).</summary>
        public RunOutcome DefeatOutcome;
        public int BossRounds;
        public int BattlesWon;
        /// <summary>Minibosses spawned by the awakening clock so far (RunTuning.MinibossAtMeter) and waiting to attack.</summary>
        public int MinibossesSpawned;
        public int PendingAmbushes;
        public int MinibossesDefeated;
        /// <summary>
        /// The run's miniboss order (RunSystem.MinibossOrder: the level's ElitePool shuffled by the run's seed, drawn with the
        /// board): the k-th miniboss fight meets entry k (wrapping). Empty for runs saved before: the level's MinibossId.
        /// </summary>
        public List<string> MinibossOrder = new List<string>();
        public int ShopBuys;

        /// <summary>Extra enemy multiplier on top of the threat curve (The Loop's pushes: ×RunTuning.LoopEnemyGrowth each); 0 = 1.</summary>
        public double ThreatScale;

        // The Loop (docs/design/looping-path-and-dark-side.md §2)
        /// <summary>Bosses beaten and pushed past in this Loop (k: enemies ×1.5^k). The stretch being walked is LoopPushes + 1.</summary>
        public int LoopPushes;
        /// <summary>Bosses beaten in this Loop (the stretches whose rewards are banked, still pending: a loss loses them all).</summary>
        public int LoopBossesBeaten;
        /// <summary>PendingLoot index where the stretch being walked began (its loot takes that stretch's multiplier).</summary>
        public int LoopStretchLoot;
        /// <summary>The Loop's biome (design §2.2: one per Loop, chosen at random): its ground, scenery and biome events; null = the level's.</summary>
        public string RunBiome;
        /// <summary>
        /// The Loop's ring round the planet, laid once when it starts (RunBoard.GenerateLoopRing): its halves, each an ordinary
        /// fixed path from one arena to the other. Stretch k walks a copy of half (k − 1) mod 2 (RunSystem.Loop.cs); the client
        /// sizes the planet to the ring and draws the half not walked as scenery. Null off the Loop.
        /// </summary>
        public List<LoopHalf> LoopRing;
    }

    /// <summary>Kind of one line of a <see cref="RunOutcome"/>.</summary>
    /// <summary>
    /// Kind of one line of a <see cref="RunOutcome"/>. Empty: an empty tile (Id = tile id). Nothing: the tile / choice had no
    /// effect (Id = tile id for tiles, e.g. a toll with no coins left). Avoided: a boon kept a negative tile away. StepPenalty:
    /// the next roll moves Amount steps less (Gravity Vortex).
    /// </summary>
    /// <remarks>
    /// The numbers travel (server replies, saves): never reorder or remove a kind. 7 was Shards (retired 2026-12-01; dropping
    /// it shifted every later kind and an older server's "+820 loot" read as "Boss wakes 820% sooner").
    /// </remarks>
    public enum OutcomeKind { Coins, Hp, Stat, SkillGained, SkillLost, Xp, LevelUp, AccountLoot = 8, Awakening, AwakenRate, BossStat, Danger, Battle, Nothing, SkillLevel, SkillRoll, Empty, Avoided, StepPenalty,
        /// <summary>Run coins the account's quest bonus added (Id = the bonus name, e.g. Starglint; the Coins line shows the rest).</summary>
        CoinBonus,
        /// <summary>A quest boon: the account coin bonus is now Amount coins per gain (Id = the bonus name).</summary>
        QuestBoon,
        /// <summary>A quest encounter's step: Id "advanced" / "waits" / "complete", Amount = the chapter the story is at now.</summary>
        QuestStep,
        /// <summary>Enemy tiles ahead grew stronger (campfire, treasure pod): Amount = the bonus in %, Id = how many tiles; a negative Amount = weakened (Rites).</summary>
        EnemiesStronger }

    /// <summary>
    /// How the client shows a decision's result (event outcome rules, owner 2026-11): a sheet only for news (a gamble with the
    /// chance meter, a random pick, a milestone); deterministic results fly into the HUD as popups (an optional one-line
    /// <see cref="RunOutcome.Toast"/>, "You move on." for a result without effect); a lost fight goes straight to the revive.
    /// </summary>
    public enum OutcomeShow { Sheet, Popups, Revive }

    /// <summary>
    /// One addition to the run's build: a new skill (Level 1), a skill level-up (Level 2+) or a stat perk (Stat set).
    /// Source: "draft" (level-up draft), "mythic" (miniboss choice), "shop", "event" (events, chests, campfires), "minigame" (a mini-game's skill roll) or "boon"
    /// (granted at run start by meta skills).
    /// </summary>
    [Serializable]
    public sealed class RunGain
    {
        public string Source;
        public string SkillId;
        public int Level = 1;
        public StatMod Stat;
        public RunGain() { }
        public RunGain(string source, string skillId, int level) { Source = source; SkillId = skillId; Level = level; }
    }

    /// <summary>One thing that happened (gained / lost), with its number; Good = in the player's favour.</summary>
    [Serializable]
    public sealed class OutcomeLine
    {
        public OutcomeKind Kind;
        /// <summary>Skill id, stat name, reward id or battle kind.</summary>
        public string Id;
        public double Amount;
        /// <summary>AccountLoot: the pending reward (paid when the boss is beaten).</summary>
        public Reward Reward;
        public bool Good;
        public OutcomeLine() { }
        public OutcomeLine(OutcomeKind kind, string id, double amount, bool good) { Kind = kind; Id = id; Amount = amount; Good = good; }
    }

    /// <summary>
    /// Structured result of an event / chest / campfire option or a shop visit: what was chosen, whether chance was involved
    /// (the chance of the lucky outcome and whether it hit) and every gain or loss as a line (the client's result screen).
    /// </summary>
    [Serializable]
    public sealed class RunOutcome
    {
        /// <summary>"event", "treasure", "campfire", "minigame" or "quest" (decision results, LastOutcome); tile outcomes: "tile", "pass", "battle" (TileOutcomes).</summary>
        public string Source;
        public string EventId;
        public string Title;
        public string Choice;
        public string Text;
        /// <summary>The option had more than one weighted outcome.</summary>
        public bool Chance;
        /// <summary>Chance of the option's first (lucky) outcome, 0..100.</summary>
        public double SuccessChancePct;
        public bool Success;
        public List<OutcomeLine> Lines = new List<OutcomeLine>();
        /// <summary>Decision results: result sheet, HUD popups (+ <see cref="Toast"/>) or straight to the revive (a lost fight).</summary>
        public OutcomeShow Show;
        /// <summary>One short line shown with popups ("You move on.", a story journal line); null = none.</summary>
        public string Toast;
        /// <summary>Tile outcomes (ActiveRun.TileOutcomes): the run tile index, its tile def id, the sequence number; −1 / null otherwise.</summary>
        public int Tile = -1;
        public string TileId;
        public int Seq;
    }

    /// <summary>
    /// One granted run reward with its source. The result-screen ad doubles every line the result screen lists (playtest
    /// 0.1.359: "double rewards" left some out): run loot (pending loot found in the run, event chests and Loop stretch rewards
    /// included), the level's completion rewards and completion loot rolls (Biomass surge and run-reward modifiers included),
    /// first-clear milestone chests / portal bonuses, feat Diamonds and rare drops. Rewards stashed by RewardGate (no use yet)
    /// are neither listed nor doubled; run-only resources (run coins, run XP, skills) are not account rewards.
    /// </summary>
    [Serializable]
    public sealed class RunRewardLine
    {
        public const string RunLoot = "run_loot", Completion = "completion", CompletionRoll = "completion_roll",
            Milestone = "milestone", Feat = "feat", RareDrop = "rare_drop";
        public Reward Reward;
        public string Source;
        public bool Doublable;
        /// <summary>Paid ×CampaignDef.BiomeRewardMult as the level's biome resource (result screen: "Ore 100 (×2 biome)").</summary>
        public bool Biome;
        /// <summary>True once RunDoubleRewards granted this line a second time.</summary>
        public bool Doubled;

        /// <summary>Every source the result screen lists is doubled by the ad (playtest 0.1.359).</summary>
        public static bool IsDoublable(string source) =>
            source == RunLoot || source == Completion || source == CompletionRoll || source == Milestone || source == Feat || source == RareDrop;
    }

    [Serializable]
    public sealed class RunSummary
    {
        public string RunId;
        public string LevelId;
        public RunMode Mode;
        public bool Won;
        /// <summary>
        /// Everything granted for this run, in total (result screen): after RunDoubleRewards the doubled currencies show their
        /// doubled amounts and the second copies of item drops are listed too.
        /// </summary>
        public List<Reward> Granted = new List<Reward>();
        /// <summary>The single amounts the "double run rewards" ad pays again (see RunRewardLine.IsDoublable).</summary>
        public List<Reward> Doublable = new List<Reward>();
        /// <summary>
        /// Rewards of this run kept for later (RewardGate: their feature is not unlocked yet; released when it unlocks). The result
        /// screen shows them too, locked (owner 2026-12-03: a blueprint won and not shown).
        /// </summary>
        public List<Reward> Stashed = new List<Reward>();
        /// <summary>One line per granted reward with its source and whether the ad doubles it / doubled it (result screen badges).</summary>
        public List<RunRewardLine> Rewards = new List<RunRewardLine>();
        /// <summary>What RunDoubleRewards granted (empty before).</summary>
        public List<Reward> DoubledGranted = new List<Reward>();
        /// <summary>True if this run used one of the day's Biomass surge runs (RunTuning.DailyBiomassBonusRuns).</summary>
        public bool BiomassBonus;
        /// <summary>True once RunDoubleRewards was used for this run.</summary>
        public bool Doubled;
        public List<int> NewFeats = new List<int>();
        public int Rolls;
        public int Level;
        /// <summary>The Loop: bosses beaten (stretches banked).</summary>
        public int LoopBosses;
        public int XpTotal;
        /// <summary>Account-loot opportunities offered in the run (The Loop: all its stretches).</summary>
        public int AccountLootOffers;
        /// <summary>Account-loot items found during the run (before completion rolls; The Loop: its stretches banked).</summary>
        public int AccountLootDrops;
        /// <summary>The run's build gains (skills, skill levels, stat perks) with their sources (result screen).</summary>
        public List<RunGain> Gains = new List<RunGain>();
        public int Minibosses;
        public int ShopBuys;
        /// <summary>The level's longest survived run in rolls, this one included ("Longest Journey").</summary>
        public int LongestRolls;
        /// <summary>The run's last battle without its log (BattleResult.Summary).</summary>
        public BattleResult LastBattle;
        /// <summary>The run's last battle fought in this process, log included (never persisted or hashed).</summary>
        [NonSerialized] internal BattleResult LastBattleLog;
        /// <summary>The last battle for playback: with its log when it was fought on this device, else the summary.</summary>
        public BattleResult LastBattleForPlayback() => LastBattleLog ?? LastBattle;
    }

    // ---- laboratory -------------------------------------------------------------------------

    [Serializable]
    public sealed class LabState
    {
        public Dictionary<string, LabEntry> Entries = new Dictionary<string, LabEntry>();
    }

    [Serializable]
    public sealed class LabEntry
    {
        /// <summary>Researched level (0 = not researched).</summary>
        public int Level;
        /// <summary>Toggled on for the run draft pool.</summary>
        public bool Enabled;
        /// <summary>Level being researched (0 = idle).</summary>
        public int ResearchingLevel;
        /// <summary>End time when the research started (the live value is the timer's end: LaboratorySystem.ReadyAtMs).</summary>
        public long ReadyAtMs;
        /// <summary>City TimerSystem timer of the running research (kind "lab_research").</summary>
        public string TimerId;
        /// <summary>True while the running research uses the Research Annex slot (longer timer).</summary>
        public bool InAnnex;
    }
}
