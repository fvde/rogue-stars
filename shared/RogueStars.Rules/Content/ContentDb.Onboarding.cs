using System;
using System.Collections.Generic;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;

namespace RogueStars.Rules.Content
{
    /// <summary>What a requirement measures. See <see cref="Requirements"/> for how each kind is read.</summary>
    public enum RequirementKind
    {
        /// <summary>Highest main level cleared ≥ Target (counter <c>main_level_max</c>).</summary>
        MainLevel,
        /// <summary>Worm level ≥ Target (counter <c>worm_level</c>).</summary>
        WormLevel,
        /// <summary>state.Counter(Key) ≥ Target.</summary>
        Counter,
        /// <summary>state.Flags contains Key (owned item / entitlement / tutorial flag).</summary>
        Flag,
        /// <summary>Wallet balance of Key ≥ Target (owned items stored as currencies, e.g. shards).</summary>
        Currency,
        /// <summary>Feature Key unlocked.</summary>
        Feature,
        /// <summary>
        /// Account at least Target days old, counted in daily resets (GameClock.DayIndex): 0 on the creation day,
        /// 1 from the first reset after it ("day 2"), ... Not used by feature gates (GDD §16: nothing unlocks by calendar day).
        /// </summary>
        AccountAgeDays,
        /// <summary>Blueprint Key owned (pulled or granted): building features unlock with their blueprint, not by level.</summary>
        Blueprint,
    }

    [Serializable]
    public sealed class RequirementDef
    {
        public RequirementKind Kind;
        public string Key;
        public long Target;
        /// <summary>Optional display text; generated when empty.</summary>
        public string Text;

        public RequirementDef() { }
        public RequirementDef(RequirementKind kind, string key, long target, string text = null) { Kind = kind; Key = key; Target = target; Text = text; }
    }

    /// <summary>All (default) or any of the listed requirements. Empty = always met.</summary>
    [Serializable]
    public sealed class RequirementSet
    {
        public bool Any;
        public List<RequirementDef> Items = new List<RequirementDef>();

        public static RequirementSet All(params RequirementDef[] items) { var s = new RequirementSet(); s.Items.AddRange(items); return s; }
        public static RequirementSet AnyOf(params RequirementDef[] items) { var s = All(items); s.Any = true; return s; }
    }

    /// <summary>Animation of one <see cref="FeatureIntroStep"/> (the client draws it; an unknown kind shows the art still).</summary>
    public static class IntroAnim
    {
        /// <summary>A hand pointer taps the art.</summary>
        public const string Tap = "tap";
        /// <summary>The art breathes (scale + glow).</summary>
        public const string Pulse = "pulse";
        /// <summary>The art slides in from the side into its place.</summary>
        public const string Slide = "slide";
        /// <summary>A number counts up next to the art.</summary>
        public const string Count = "count";
        /// <summary>The art turns (dice, signal dish).</summary>
        public const string Spin = "spin";
        /// <summary>The art hops.</summary>
        public const string Bounce = "bounce";
        /// <summary>A bar under the art fills up.</summary>
        public const string Fill = "fill";

        public static readonly string[] All = { Tap, Pulse, Slide, Count, Spin, Bounce, Fill };
    }

    /// <summary>One panel of a feature's intro (unlock screen and its "?" replay): a short line, an art key, an animation.</summary>
    [Serializable]
    public sealed class FeatureIntroStep
    {
        public string Text;
        /// <summary>ArtCatalog key (<c>Art/Intro/&lt;Art&gt;</c>); the client draws a fallback while the file is missing.</summary>
        public string Art;
        /// <summary>One of <see cref="IntroAnim"/>.</summary>
        public string Anim;

        public FeatureIntroStep() { }
        public FeatureIntroStep(string text, string art, string anim) { Text = text; Art = art; Anim = anim; }
    }

    /// <summary>
    /// A gated feature (GDD §16). Every feature unlocks at a main level cleared (the player level), never by calendar day.
    /// The client hides locked features; only the next one is teased (<see cref="RogueStars.Rules.Systems.Features.Next"/>).
    /// </summary>
    [Serializable]
    public sealed class FeatureDef
    {
        public string Id;
        public string Name;
        /// <summary>One line of what the feature does (unlock moment, hub teaser).</summary>
        public string Description;
        /// <summary>
        /// Unlock group: features with the same group unlock together. Null = its own group (the id). Members share their
        /// requirements. The level-unlock table gives every feature its own level, so no content uses groups today.
        /// </summary>
        public string Group;
        public string GroupId => string.IsNullOrEmpty(Group) ? Id : Group;
        /// <summary>Position in the onboarding order (GDD §16).</summary>
        public int Order;
        public RequirementSet Requires = new RequirementSet();
        /// <summary>One-time gift claimed with the unlock celebration (FeatureCelebrate).</summary>
        public List<Reward> UnlockRewards = new List<Reward>();
        /// <summary>Optional tutorial step the UI should offer after unlocking.</summary>
        public string TutorialStep;
        /// <summary>
        /// Granted automatically the moment the unlock is recorded (the feature's starter items, e.g. the first
        /// alien when Aliens unlock). Unlike <see cref="UnlockRewards"/> it does not wait for the celebration.
        /// </summary>
        public List<Reward> UnlockGrants = new List<Reward>();
        /// <summary>
        /// Run content (new tiles or rules on the board): introduced after the level before the first level that has it
        /// (the level's own content fields carry it, ContentDb.Campaign).
        /// </summary>
        public bool RunContent;
        /// <summary>
        /// The unlock banner's one sentence ("Unlocked a second dice"; owner, 2026-12-01: short, one sentence). Null = "Unlocked " + <see cref="Name"/>.
        /// </summary>
        public string Banner;
        /// <summary>The unlock banner's sentence (<see cref="Banner"/> or "Unlocked " + the name).</summary>
        public string BannerLine => string.IsNullOrEmpty(Banner) ? "Unlocked " + Name : Banner;
        /// <summary>ArtCatalog key of the unlock screen's big art (<c>Art/Intro/&lt;Art&gt;</c>, drawn fallback).</summary>
        public string Art;
        /// <summary>The explainer (2–4 panels) of the unlock screen; the feature's "?" button replays it.</summary>
        public List<FeatureIntroStep> Intro = new List<FeatureIntroStep>();
        /// <summary>
        /// Content version that added the feature id (1 = the original features, 2 = level unlocks). A save from before
        /// version 2 gets the version-2 features its level already meets recorded and celebrated silently: it already had
        /// that content (OnboardingSystem.Migrate).
        /// </summary>
        public int Since = 1;
    }

    [Serializable]
    public sealed class TutorialStepDef
    {
        public string Id;
        public string Name;
        /// <summary>Step that must be completed first (optional).</summary>
        public string After;
        /// <summary>Feature that must be unlocked before this step can complete (optional).</summary>
        public string FeatureId;
        public List<Reward> Rewards = new List<Reward>();
    }

    [Serializable]
    public sealed class OnboardingConfig
    {
        /// <summary>Max lobby popups (offers, celebrations, news) shown per day.</summary>
        public int MaxLobbyPopupsPerDay = 3;
        /// <summary>
        /// Items every new player starts with (first parts, first blueprint). Starting currencies live in
        /// EconomyConfig.StartingWallet (Progression). Granted through the owners' granters.
        /// </summary>
        public List<Reward> StarterKit = new List<Reward>();
        /// <summary>Onboarding content version of new saves (see FeatureDef.Since, OnboardingState.Version).</summary>
        public int Version = 3; // 3: Portal Patrol (2026-11-30)
    }

    /// <summary>Daily/weekly reset anchors shared by quests, shop limits, ads, arena and guild.</summary>
    [Serializable]
    public sealed class ResetConfig
    {
        /// <summary>Daily reset at 00:00 UTC + offset.</summary>
        public long DailyResetOffsetMs;
        /// <summary>Any Monday 00:00 UTC (default 1970-01-05).</summary>
        public long WeeklyResetAnchorMs = 4 * MetaTime.Day;
    }

    public sealed partial class ContentDb
    {
        public readonly Dictionary<string, FeatureDef> FeatureDefs = new Dictionary<string, FeatureDef>();
        /// <summary>Features sorted by <see cref="FeatureDef.Order"/>.</summary>
        public readonly List<FeatureDef> FeatureOrder = new List<FeatureDef>();
        public readonly Dictionary<string, TutorialStepDef> TutorialSteps = new Dictionary<string, TutorialStepDef>();
        public readonly OnboardingConfig Onboarding = new OnboardingConfig();
        public readonly ResetConfig Resets = new ResetConfig();

        public FeatureDef Feature(string id) => id != null && FeatureDefs.TryGetValue(id, out var f) ? f : null;

        public void AddFeature(FeatureDef f)
        {
            if (FeatureDefs.ContainsKey(f.Id)) throw new InvalidOperationException("duplicate feature " + f.Id);
            FeatureDefs[f.Id] = f;
            FeatureOrder.Add(f);
            FeatureOrder.Sort((a, b) => a.Order != b.Order ? a.Order.CompareTo(b.Order) : string.CompareOrdinal(a.Id, b.Id));
        }

        private static RequirementDef ReqMain(long level) => new RequirementDef(RequirementKind.MainLevel, null, level);
        private static RequirementDef ReqFeature(string id) => new RequirementDef(RequirementKind.Feature, id, 1);

        /// <summary>First main level whose board has the run content of <paramref name="featureId"/> (the gate is the level before).</summary>
        public int RunContentLevel(string featureId)
        {
            var f = Feature(featureId);
            return f == null ? 0 : (int)Features.UnlockLevel(f) + 1;
        }

        /// <summary>The ready biome whose first visit is main level <paramref name="level"/> (an unlock slot), or null.</summary>
        private CampaignBiomeDef DebutBiomeAt(int level)
        {
            foreach (var b in Campaign.Biomes) if (BiomeDebutLevel(b.Id) == level && level > 1) return b;
            return null;
        }

        partial void BuildOnboarding()
        {
            int order = 0;
            FeatureDef F(string id, string name, long level, long diamonds, string tutorial, string description, int since = 1, bool run = false)
            {
                var f = new FeatureDef
                {
                    Id = id, Name = name, Order = ++order, Requires = RequirementSet.All(ReqMain(level)), TutorialStep = tutorial,
                    Description = description, Since = since, RunContent = run, Art = id,
                };
                if (diamonds > 0) f.UnlockRewards.Add(Reward.Cur(Currencies.Diamonds, diamonds));
                AddFeature(f);
                return f;
            }
            FeatureDef R(string id, string name, long level, string description) => F(id, name, level, 0, null, description, 2, true);
            // A building's feature: unlocks when its blueprint is owned (after the City), never by level.
            FeatureDef B(string id, string name, string blueprintId, long diamonds, string tutorial, string description)
            {
                var f = F(id, name, 0, diamonds, tutorial, description);
                f.Requires = RequirementSet.All(ReqFeature(Features.BiomassFarm), new RequirementDef(RequirementKind.Blueprint, blueprintId, 1));
                return f;
            }

            // GDD §16 level unlocks: every feature unlocks at a main level cleared (the player level: Requirements.MainLevelCounter),
            // never by calendar day, one new thing per level up to level 20 (level 1: Parts), then every 2 levels, then every 3–4. Systems come
            // before what depends on them and every reward kind waits for its use (RewardGate). Run content is introduced
            // after the level before the first board that has it. Main level numbers are global (1, 2, 3, …; every level is its own portal).
            // Unlocks come with pulls (owner, 2026-11-25): Parts open the Shop's Parts pulls, Aliens its Aliens pulls, the City its
            // Blueprints pulls (Features.PartPulls / AlienPulls / Blueprints are the same ids), each with one free 10× pull of that type.
            F(Features.Parts, "Parts", 1, 20, "equip_part", "Bolt parts onto your worm and pull new ones in the Shop: your first 10× Parts pull is free.");
            // Daily Quests are no feature (owner, 2026-11-26): no unlock moment, intro or gift. The hub shows their button once Parts
            // is unlocked (the first level cleared: the day-1 hub keeps nothing but the play button and the Shop), see HubLayout.
            // Shops stand on the board from the first run (owner, 2026-11-27): no unlock. Signatures are the second unlock, in their slot.
            R(Features.RunSignatures, "Signatures", Campaign.SignatureChoiceFromLevel - 1, "Every run now starts with a signature: pick one of three and collect its synergy to awaken it. Fire, Radiation, Bleed and Combo to start; more come with new biomes.");
            // Signature unlocks (biome design, 2026-11-28): each one new signature + the new biome it calls home, the biome's first visit
            // the level after the unlock (no Laboratory packages). Unlocks when the level before is cleared, like all run content.
            FeatureDef S(SkillFamily family)
            {
                var u = Campaign.SignatureUnlocks.Find(x => x.Family == family);
                var biome = DebutBiomeAt(u.Level);
                string sig = SkillText.FamilyName(family);
                var f = R(u.FeatureId, biome != null ? sig + " & " + biome.Name : sig + " Signature", u.Level - 1,
                    "A new signature: " + sig + ". It can be offered at the start of every run." +
                    (biome != null ? " New biome next level: " + biome.Name + ", where " + SkillText.WeatherName(biome.Boost) + " hits +" + Campaign.WeatherBoostPct + "%." : ""));
                return f;
            }
            F(Features.WormLevel, "Worm Level & Talents", 3, 20, "level_worm", "Feed Biomass to level the worm and walk the talent road for permanent perks.");
            R(Features.RunMiniboss, "Minibosses & Mythics", Campaign.MinibossesFromLevel - 1, "Two minibosses guard the path. Beat one for a Mythic skill.");
            R(Features.RunTwoDice, "Two Dice & Forks", Campaign.ForksFromLevel - 1, "Roll two dice and choose your way where the path forks.");
            // The crash site comes first (owner, 2026-11-25): the Aliens unlock brings the Launch Pod, built on the crash site at once, so
            // the squad flies from level 6 (Launch Pod = the squad seats). Its feature unlocks with the Aliens in one moment (one group).
            var aliens = F(Features.Aliens, "Aliens", 6, 50, "meet_alien", "Your first alien lands with a Launch Pod at your crash site: aliens in its seat join your runs. Pull more in the Shop: your first 10× Aliens pull is free.");
            var squad = F(Features.AlienSquad, "Launch Pod", 6, 30, null, "The Launch Pod stands at your crash site: the aliens in its seats are your run squad.");
            squad.Group = aliens.Id;
            F(Features.AutoRoll, "Auto Roll", 7, 0, null, "Hold the dice to roll on its own. It stops for every choice.", since: 2);
            // Portal Patrol (owner, 2026-11-30): the tangible reward for clearing portals, idle income that grows with every main level.
            F(Features.Patrol, "Portal Patrol", 8, 0, null, "Your worm patrols the portals you cleared and brings back Biomass, Ore and more every minute, up to 12 hours. Every portal you beat raises the haul.", since: 3);
            var campfire = R(Features.RunCampfire, "Campfires", Campaign.CampfiresFromLevel - 1, "Campfires on the board: rest to heal or train a skill.");
            S(SkillFamily.Ice).Group = campfire.Id; // the same level as the campfires: one unlock moment
            // The Shop's offers (Offers, Diamonds, Passes, Items, Ads, the daily gift) are no feature (owner, 2026-11-27): there from the
            // start, no unlock moment, intro or teaser entry. Only its pull sections wait for Parts / Aliens / the City.
            R(Features.RunMinigames, "Alien Arcade", MinigameTuning.MinMainLevel - 1, "Game tiles on the board: a quick game for coins or a skill.");
            // City design: aliens at level 6, the City at 15 (players arrive with several aliens to staff the first buildings).
            F(Features.BiomassFarm, "City", 15, 20, "build_biomass_farm", "Your crash site grows into a City: the land around the Launch Pod opens for building, and the Shop's Blueprints pulls with it: your first 10× Blueprints pull is free.");
            // Buildings come from their blueprint, not from a level (owner, 2026-11-25): these features unlock the moment the blueprint
            // is owned (pulled). No level, so the hub teaser skips them (Features.Next).
            B(Features.Laboratory, "Laboratory", LaboratoryId, 30, "research_skill", "Build the Laboratory in the City and staff it: research makes your worm stronger or adds new skills to every run.");
            F(Features.Heroes, "Heroes", 18, 50, "hero_summon", "Hero summon events open: pull for hero shards and copies. A hero adds its kit to every run.");
            S(SkillFamily.Lightning);
            B(Features.GrainFarm, "Grain Farm", "bp_grain_farm", 20, null, "Grain feeds the colony: breeding runs on it.");
            B(Features.OreMine, "Ore Mine", "bp_ore_mine", 20, null, "Ore powers part merges, the Replicator and upgrades.");
            F(Features.Mounts, "Mounts", 26, 50, null, "Ride into battle: mounts add stats, a shield and their own attacks. Summon events bring more mounts.");
            F(Features.Runes, "Runes", 28, 30, null, "Socket runes into parts for extra stats.");
            F(Features.Funds, "Funds", 30, 0, null, "Growth funds pay out Diamonds as you clear main levels.");
            F(Features.Arena, "Arena", 32, 50, null, "Fight other players' worms for league points and Arena Medals.");
            B(Features.Breeding, "Breeding Pen", "bp_breeding_pen", 50, null, "Breed two aliens for a child with better genes.");
            S(SkillFamily.Counter);
            F(Features.SeasonPass, "Season Pass", 36, 0, null, "Earn pass points from daily quests for a track of rewards every season.");
            F(Features.Overcharged, "Overcharged Levels", 40, 50, null, "Replay cleared levels with harder modifiers for bigger rewards.");
            F(Features.Guilds, "Guilds", 42, 50, null, "Join a guild: chat, a guild shop and invasions together.");
            F(Features.Invasions, "Invasions", 44, 50, null, "Invaders attack the planet: deal damage with your guild for rewards.");
            F(Features.Burrow, "Burrow", 46, 50, null, "Dig ever deeper with Burrow keys: cash out or risk it all.");
            F(Features.Forge, "Forge", 50, 50, null, "Forge extra slots into your best parts.");
            F(Features.DarkSide, "Dark Side of the Planet", 53, 100, null, "An endless dark campaign that pays in laboratory Data.");
            S(SkillFamily.AlienSynergy);
            S(SkillFamily.Time);
            // Planned biomes past the signatures announce themselves when their art is in and their slot comes (biome-only unlocks).
            foreach (var b in Campaign.Biomes)
            {
                int at = BiomeDebutLevel(b.Id);
                if (at <= 1 || Campaign.SignatureUnlocks.Exists(u => u.Level == at)) continue;
                R(Features.BiomePrefix + b.Id, b.Name, at - 1, "New biome next level: " + b.Name + ", where " + SkillText.WeatherName(b.Boost) + " hits +" + Campaign.WeatherBoostPct + "%.");
            }
            BuildFeatureIntros();
            // the unlock banners' sentences (owner, 2026-12-01); the rest say "Unlocked " + the name
            var banners = new Dictionary<string, string>
            {
                [Features.RunSignatures] = "Unlocked Signature Skills", [Features.RunMiniboss] = "Unlocked minibosses",
                [Features.RunTwoDice] = "Unlocked a second dice", [Features.RunCampfire] = "Unlocked campfires",
                [Features.AutoRoll] = "Unlocked auto roll", [Features.RunMinigames] = "Unlocked the Alien Arcade",
                [Features.Laboratory] = "Unlocked the Laboratory", [Features.GrainFarm] = "Unlocked the Grain Farm",
                [Features.OreMine] = "Unlocked the Ore Mine", [Features.Breeding] = "Unlocked breeding",
                [Features.Arena] = "Unlocked the Arena", [Features.SeasonPass] = "Unlocked the Season Pass",
                [Features.Overcharged] = "Unlocked Overcharged levels", [Features.Burrow] = "Unlocked the Burrow",
                [Features.Forge] = "Unlocked the Forge", [Features.DarkSide] = "Unlocked the Dark Side",
                [Features.BiomassFarm] = "Unlocked the City", [Features.AlienSquad] = "Unlocked the Launch Pod",
            };
            foreach (var f in FeatureOrder)
            {
                if (banners.TryGetValue(f.Id, out var line)) f.Banner = line;
                else if (f.Id.StartsWith(Features.BiomePrefix, StringComparison.Ordinal)) f.Banner = "Unlocked a new biome: " + f.Name;
            }

            void T(string id, string name, string after, string feature, long diamonds = 0)
            {
                var t = new TutorialStepDef { Id = id, Name = name, After = after, FeatureId = feature };
                if (diamonds > 0) t.Rewards.Add(Reward.Cur(Currencies.Diamonds, diamonds));
                TutorialSteps[id] = t;
            }
            // Starter kit (new player) and items granted when a feature unlocks (GDD §16 onboarding order).
            var kit = Onboarding.StarterKit;
            // parts v2: one Common per slot (the same set an old save is reset to)
            foreach (var id in PartsConfig.StarterParts) kit.Add(new Reward(RewardKinds.Part, id, 1, (int)PartRarity.Common));
            kit.Add(new Reward(RewardKinds.Blueprint, "bp_biomass_farm", 1));
            void G(string featureId, Reward r) => FeatureDefs[featureId].UnlockGrants.Add(r);
            // The former starting wallet, each part with the unlock that gives it a use (rewards follow use, GDD §13).
            G(Features.Parts, Reward.Cur(Currencies.Ore, 500));
            G(Features.BiomassFarm, Reward.Cur(Currencies.Biomass, 500));
            // One free 10× pull of each pull type with its unlock (no guarantee in any of them: the Launch Pod comes with the Aliens).
            G(Features.Parts, new Reward(RewardKinds.FreePull, nameof(GachaType.Part), 1));
            G(Features.Aliens, Reward.Cur(Currencies.Grain, 300));
            G(Features.Aliens, new Reward(RewardKinds.FreePull, nameof(GachaType.Alien), 1));
            G(Features.BiomassFarm, new Reward(RewardKinds.FreePull, nameof(GachaType.Blueprint), 1));
            G(Features.Laboratory, Reward.Cur(Currencies.Data, 60)); // the first researches (later: daily chests, Dark Side)
            G(Features.Aliens, new Reward(RewardKinds.Alien, "alien_blorp", 1));
            // The Launch Pod blueprint (1★) is not an unlock grant (blueprint rewards wait for the City, RewardGate): the onboarding
            // settler's CitySystem.EnsureCrashSitePod gives it and builds its first copy on the crash site right after the Aliens unlock.
            G(Features.Heroes, Reward.Cur(Currencies.HeroTickets, 10)); // the first hero summon event's 10× pull (no starter hero: heroes only come from events)
            G(Features.Mounts, Reward.Cur(Currencies.MountTickets, 10)); // the first mount summon event's 10× pull
            G(Features.Runes, new Reward(RewardKinds.Rune, "rune_vigor", 1, 0));

            T("wake_up", "The worm wakes", null, null);
            T("first_roll", "Roll the dice", "wake_up", null);
            T("first_battle", "Win a battle", "first_roll", null);
            T("first_run", "Finish your first run", "first_battle", null, 20);
            T("equip_part", "Equip a part", "first_run", Features.Parts, 10);
            T("level_worm", "Level up the worm", "equip_part", Features.WormLevel, 10);
            T("build_biomass_farm", "Build the Biomass Farm", "equip_part", Features.BiomassFarm, 10);
            T("research_skill", "Research a skill", "build_biomass_farm", Features.Laboratory, 10);
            T("meet_alien", "Meet your first alien", "level_worm", Features.Aliens, 10);
            T("hero_summon", "Pull in the hero summon event", null, Features.Heroes, 10);
        }

        /// <summary>The unlock-screen explainers (2–4 short panels each, GDD §16). Every feature has one (tests enforce it).</summary>
        private void BuildFeatureIntros()
        {
            void I(string featureId, params string[] steps)
            {
                var f = FeatureDefs[featureId];
                for (int i = 0; i + 2 < steps.Length; i += 3) f.Intro.Add(new FeatureIntroStep(steps[i], steps[i + 1], steps[i + 2]));
            }
            const string Tap = IntroAnim.Tap, Pulse = IntroAnim.Pulse, Slide = IntroAnim.Slide, Count = IntroAnim.Count,
                Spin = IntroAnim.Spin, Bounce = IntroAnim.Bounce, Fill = IntroAnim.Fill;

            I(Features.Parts,
                "Six slots: head, body, tail, legs and two arms.", "parts_slots", Pulse,
                "Put a part in a slot. Every part adds stats.", "part_equip", Slide,
                "Rarer parts add skills to every run.", "part_rare", Bounce,
                "Pull parts in the Shop. First 10× is free.", "signal", Pulse); // static and readable: a turning icon read as a glitch (owner playtest 2026-11-28)
            I(Features.WormLevel,
                "Feed Biomass to your worm to level it up.", "biomass", Count,
                "Every level adds HP and attack.", "worm_up", Bounce,
                "Levels open talents: perks that last forever.", "talents", Slide);
            I(Features.RunMiniboss,
                "Two minibosses hover over the path ahead.", "miniboss", Bounce,
                "Beat a miniboss to open a Mythic chest.", "chest_mythic", Tap,
                "Pick one Mythic: it changes the whole run.", "mythic", Pulse);
            I(Features.RunTwoDice,
                "From now on you roll two dice.", "dice", Spin,
                "Your worm moves farther each roll.", "worm_move", Slide,
                "Where the path forks, tap the way to go.", "fork", Tap);
            I(Features.BiomassFarm,
                "Your crash site grows into a City.", "city", Pulse,
                "Build on the land around the pod.", "farm_build", Tap,
                "An alien must work in a building to run it.", "biomass", Count,
                "Pull blueprints. The first 10× is free.", "blueprint_signal", Pulse);
            I(Features.AutoRoll,
                "Hold the dice to roll on its own.", "dice_hold", Tap,
                "Auto waits for every choice and fight.", "auto_pause", Pulse,
                "Tap anywhere to stop it.", "tap_stop", Tap);
            I(Features.Patrol,
                "Your worm patrols the portals you cleared.", "patrol", Pulse,
                "Rewards pile up by the minute, up to 12 hours.", "biomass", Count,
                "Every portal you beat raises the haul.", "portal", Fill);
            I(Features.RunCampfire,
                "Campfires now burn on the board.", "campfire", Pulse,
                "Rest to heal, or train a skill.", "campfire_choice", Tap);
            I(Features.RunSignatures,
                "Every run now starts with a signature pick.", "signature_pick", Tap,
                "Collect skills of its kind to awaken it.", "signature_awake", Fill,
                "Awake, its effect grows.", "signature", Pulse);
            I(Features.Laboratory,
                "Build the Laboratory and staff it to start research.", "lab", Pulse,
                "Research costs Data and takes time.", "data", Fill,
                "Skill nodes add new skills to your runs.", "package", Slide);
            I(Features.RunMinigames,
                "Game tiles now appear on the board.", "game_tile", Bounce,
                "Land on one to play a quick game.", "minigame", Tap,
                "Win a medal for coins or a skill.", "medal", Count);
            I(Features.Aliens,
                "Your first alien has arrived.", "alien", Bounce,
                "Pull more in the Shop. First 10× is free.", "alien_signal", Pulse);
            I(Features.AlienSquad,
                "A Launch Pod landed at your crash site.", "housing", Pulse,
                "Aliens in its seat join your runs.", "alien_fight", Slide,
                "Tap the Camp tab and the pod to pick your squad.", "alien_squad", Tap);
            I(Features.GrainFarm,
                "The Grain Farm grows Grain for breeding.", "grain_farm", Pulse,
                "Collect it in the City.", "grain", Count);
            I(Features.Heroes,
                "Hero summon events are open.", "hero_event", Bounce,
                "Pull with Crests for heroes and shards.", "hero_pull", Pulse,
                "Your hero adds its skills to every run.", "hero", Pulse);
            I(Features.OreMine,
                "The Ore Mine digs Ore while you are away.", "ore_mine", Pulse,
                "Ore levels up and merges your parts.", "ore", Count);
            I(Features.Mounts,
                "Mount summon events are open.", "mount_event", Bounce,
                "A mount adds stats, a shield and its own attacks.", "mount", Slide,
                "Level mounts with Fuel.", "fuel", Count);
            I(Features.Runes,
                "Runes fit into part sockets.", "rune", Slide,
                "Each rune adds extra stats.", "rune_stats", Count);
            I(Features.Funds,
                "Funds pay Diamonds as you clear levels.", "funds", Count,
                "Buy once, claim at every milestone.", "funds_claim", Tap);
            I(Features.Arena,
                "Fight other players' worms.", "arena", Bounce,
                "Wins bring league points and Arena Medals.", "arena_medal", Count,
                "Spend medals in the Arena shop.", "arena_shop", Tap);
            I(Features.Breeding,
                "Breed two aliens in the Breeding Pen.", "breeding", Pulse,
                "The child can get better genes.", "genes", Fill);
            I(Features.SeasonPass,
                "Daily quests give pass points.", "pass_points", Count,
                "Points climb a track of rewards each season.", "pass_track", Fill);
            I(Features.Overcharged,
                "Replay cleared levels Overcharged.", "overcharged", Pulse,
                "Tougher foes, bigger rewards.", "overcharged_reward", Bounce);
            I(Features.Guilds,
                "Join a guild or start your own.", "guild", Pulse,
                "Chat, a guild shop and invasions together.", "guild_shop", Slide);
            I(Features.Invasions,
                "Invaders attack the planet.", "invasion", Bounce,
                "Fight them from the Observatory.", "observatory", Tap,
                "Deal damage with your guild for rewards.", "invasion_reward", Count);
            I(Features.Burrow,
                "Dig down floor by floor with Burrow Keys.", "burrow", Slide,
                "Cash out between floors, or risk it all.", "burrow_cash", Tap);
            I(Features.Forge,
                "Forge an extra slot into a part.", "forge", Pulse,
                "More slots, more power from your best parts.", "forge_slot", Bounce);
            I(Features.DarkSide,
                "The dark side of the planet is open.", "dark_side", Pulse,
                "Endless levels with extreme rules.", "dark_rules", Bounce,
                "Clears pay Data for the Laboratory.", "data", Count);
            foreach (var u in Campaign.SignatureUnlocks)
            {
                var biome = DebutBiomeAt(u.Level);
                string sig = SkillText.FamilyName(u.Family);
                if (biome != null)
                    I(u.FeatureId,
                        "A new signature: " + sig + ".", "signature", Pulse,
                        biome.Name + " is your next level.", "biome", Slide,
                        SkillText.WeatherName(biome.Boost) + " hits +" + Campaign.WeatherBoostPct + "% there.", "weather", Bounce);
                else
                    I(u.FeatureId,
                        "A new signature: " + sig + ".", "signature", Pulse,
                        "It can be offered at the start of every run.", "signature_pick", Tap);
            }
            foreach (var f in FeatureOrder)
                if (f.Id.StartsWith(Features.BiomePrefix, StringComparison.Ordinal))
                {
                    var b = CampaignBiomeById(f.Id.Substring(Features.BiomePrefix.Length));
                    I(f.Id,
                        b.Name + " is your next level.", "biome", Slide,
                        SkillText.WeatherName(b.Boost) + " hits +" + Campaign.WeatherBoostPct + "% there.", "weather", Bounce);
                }
        }
    }
}
