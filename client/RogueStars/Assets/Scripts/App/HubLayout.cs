using System.Collections.Generic;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;

namespace RogueStars.Client.App
{
    /// <summary>
    /// What the planet hub shows for a state (onboarding v2, GDD §16): bottom tabs, the right-hand column (offer, pass,
    /// mail, more), the left-hand live-event column, visible currency chips and the guided action of each unlock.
    /// Pure queries so tests can check the day-1 hub and reachability without building UI. The bottom nav always holds all
    /// five tabs (locked ones dimmed with a lock, owner 2026-11-28); elsewhere locked features don't appear and only
    /// <see cref="Features.Next"/> is teased.
    /// </summary>
    public static class HubLayout
    {
        public sealed class Entry
        {
            public string Id;
            public string Label;
            public string Glyph;
            /// <summary>ScreenCatalog id opened by the entry (null = none, e.g. the Planet tab itself).</summary>
            public string ScreenId;
            /// <summary>Hub icon id (<c>tab_&lt;id&gt;</c> by default; the camp tab shows a campsite, "camp").</summary>
            public string Icon;
            /// <summary>A nav tab whose feature is not unlocked yet (shown locked in its place).</summary>
            public bool Locked;
            /// <summary>The feature that unlocks a locked tab (its "unlocks at level N" hint).</summary>
            public string Feature;
            public Entry(string id, string label, string glyph, string screenId) { Id = id; Label = label; Glyph = glyph; ScreenId = screenId; Icon = "tab_" + id; }
        }

        public const string PlanetTab = "planet";
        /// <summary>The camp tab's icon id: a campsite (the run's campfire marker: a pot over the fire; owner 2026-12-03, was the crashed saucer).</summary>
        public const string CampIcon = "camp";
        /// <summary>The Shop tab (pulls and offers in one screen, owner 2026-11-27) and its icon (the hub's shop stall).</summary>
        public const string ShopTab = "shop";

        /// <summary>
        /// Bottom tabs (daily features) in the board nav's order (Shop, Worm, Planet, City, Aliens; "New · home"; the Arena moved
        /// to the right rail, owner 2026-12-01), always all five
        /// in the same places (owner, 2026-11-28: "always the same, with future elements locked"): the Planet and the Shop are
        /// always open (the Shop's offers need no unlock, owner 2026-11-27; its pull sections come with their own features),
        /// the others are <see cref="Entry.Locked"/> until their <see cref="Entry.Feature"/> unlocks.
        /// </summary>
        public static List<Entry> Tabs(GameState s, ContentDb c)
        {
            var list = new List<Entry>();
            list.Add(new Entry(ShopTab, "Shop", "$", "shop") { Icon = "shop" });
            list.Add(Gate(s, c, new Entry("worm", "Worm", "~", "worm"), Features.Parts));
            list.Add(new Entry(PlanetTab, "Planet", "O", null));
            // one entry for the camp (level 6-14: crash site + Launch Pod) and the City (from 15): same screen, other icon
            if (Features.IsUnlocked(s, c, Features.BiomassFarm)) list.Add(new Entry("city", "City", "#", "city"));
            else if (Features.IsUnlocked(s, c, Features.AlienSquad)) list.Add(new Entry("city", "Camp", "#", "city") { Icon = CampIcon });
            else list.Add(Gate(s, c, new Entry("city", "City", "#", "city"), Features.AlienSquad));
            list.Add(Gate(s, c, new Entry("aliens", "Aliens", "A", "aliens"), Features.Aliens));
            return list;
        }

        private static Entry Gate(GameState s, ContentDb c, Entry e, string feature)
        {
            e.Feature = feature;
            e.Locked = !Features.IsUnlocked(s, c, feature);
            return e;
        }

        /// <summary>"Arena unlocks at level 30": the hint of a locked entry (the feature's main-level gate from content).</summary>
        public static string LockedHint(ContentDb c, string label, string featureId)
        {
            var f = featureId != null ? c.Feature(featureId) : null;
            long level = f != null ? Features.UnlockLevel(f) : 0;
            return level > 0 ? label + " unlocks at level " + level : label + " unlocks later";
        }

        /// <summary>The nav icon of a tab: the kit's <c>icon_&lt;id&gt;</c> when present, else the hub icon (the camp: a campsite).</summary>
        public static UnityEngine.Sprite TabIcon(Entry e)
        {
            if (e.Icon == CampIcon) return UiKit.ArtCatalog.SliceMarker("rest") ?? World.CityArt.Saucer();
            string kit = e.Id == ShopTab ? "icon_shop" : e.Id == PlanetTab ? "icon_planet" : e.Id == "city" ? "icon_city" : null;
            if (e.Id == "aliens") return UiKit.KitArt.Get("icon_aliens") ?? UiKit.ArtCatalog.Alien("alien_blorp") ?? World.ScreenArt.HubIcon(e.Icon); // no kit icon yet: an alien
            return (kit != null ? UiKit.KitArt.Get(kit) : null) ?? World.ScreenArt.HubIcon(e.Icon);
        }

        /// <summary>
        /// Whether a bottom tab (every screen's nav) shows the red "!" (the one marker, owner 2026-11-28: no "NEW" / "▲ UP" /
        /// counts): the Worm while an equipped part can be levelled with the Ore the player has
        /// (<see cref="GearGuide.HasAffordableUpgrade"/>), the Shop while the Passes page has claims and there is no Pass icon,
        /// and a tab on the day its feature unlocked.
        /// </summary>
        public static bool TabBadge(GameState s, ContentDb c, long now, string tabId)
        {
            if (tabId == "worm" && (GearGuide.HasAffordableUpgrade(s, c) || WormLevelReady(s, c))) return true;
            if (tabId == ShopTab && !LeftRail(s, c, now).Exists(x => x.Id == "pass") && ShopSystem.PassClaimables(s, c, now).Count > 0) return true;
            if (tabId == ShopTab && Screens.ShopRail.AnyFree(s, c, now)) return true; // a free pull or ad reward waits (owner, 2026-12-01)
            return IsNewToday(s, c, now, tabId);
        }

        /// <summary>The worm can be levelled with the Biomass the player has (Worm tab and its Levels tab, owner 2026-12-03).</summary>
        public static bool WormLevelReady(GameState s, ContentDb c)
        {
            if (!Features.IsUnlocked(s, c, Features.WormLevel)) return false;
            long cost = WormSystem.NextLevelCost(s, c);
            return cost >= 0 && s.Wallet.CanAfford(Currencies.Biomass, cost);
        }

        /// <summary>
        /// A tab's feature was unlocked today and the tab was not opened since (it gets the "!"; owner 2026-12-03: the Camp and
        /// Aliens tabs kept it all day with nothing to do: opening the tab is what it asks for).
        /// </summary>
        private static bool IsNewToday(GameState s, ContentDb c, long now, string tabId)
        {
            // the Shop tab itself is always there (its offers need no unlock): NEW on the day a pull section opens
            if (tabId == ShopTab) return ShopNewToday(s, c, now);
            string feature = tabId == "worm" ? Features.Parts : tabId == "city" ? Features.AlienSquad : tabId == "aliens" ? Features.Aliens : null;
            if (feature == null || !UnlockedToday(s, c, now, feature)) return false;
            int seen = -1;
            try { seen = UnityEngine.PlayerPrefs.GetInt("tab_seen_day_" + tabId, -1); } catch { }
            return seen != (int)GameClock.DayIndex(c, now);
        }

        /// <summary>Forgets which tabs were opened (tests start clean).</summary>
        public static void ClearTabsSeen()
        {
            try { foreach (var id in new[] { "worm", "city", "aliens" }) UnityEngine.PlayerPrefs.DeleteKey("tab_seen_day_" + id); } catch { }
        }

        /// <summary>A bottom tab was opened today: its "new today" marker goes.</summary>
        public static void TabSeen(ContentDb c, long now, string tabId)
        {
            if (string.IsNullOrEmpty(tabId)) return;
            int day = (int)GameClock.DayIndex(c, now);
            try
            {
                if (UnityEngine.PlayerPrefs.GetInt("tab_seen_day_" + tabId, -1) == day) return;
                UnityEngine.PlayerPrefs.SetInt("tab_seen_day_" + tabId, day); UnityEngine.PlayerPrefs.Save();
            }
            catch { }
        }

        /// <summary>
        /// A pull section opened today and the Shop's Portal has not been looked at since (owner 2026-12-03: the Shop's "!" must point
        /// at a rail entry: the Portal carries it too, and both go once the Portal was opened; ShopScreen marks it).
        /// </summary>
        public static bool ShopNewToday(GameState s, ContentDb c, long now)
        {
            bool fresh = UnlockedToday(s, c, now, Features.PartPulls) || UnlockedToday(s, c, now, Features.AlienPulls) || UnlockedToday(s, c, now, Features.Blueprints);
            if (!fresh) return false;
            int seen = -1;
            try { seen = UnityEngine.PlayerPrefs.GetInt("shop_portal_seen_day", -1); } catch { }
            return seen != (int)GameClock.DayIndex(c, now);
        }

        /// <summary>The Portal was opened today (the "new" marker goes).</summary>
        public static void ShopPortalSeen(ContentDb c, long now)
        {
            try { UnityEngine.PlayerPrefs.SetInt("shop_portal_seen_day", (int)GameClock.DayIndex(c, now)); UnityEngine.PlayerPrefs.Save(); } catch { }
        }

        private static bool UnlockedToday(GameState s, ContentDb c, long now, string feature)
        {
            if (!s.Onboarding.Unlocked.TryGetValue(feature, out long at)) return false;
            return GameClock.DayIndex(c, at) == GameClock.DayIndex(c, now);
        }

        /// <summary>
        /// Left rail (board "New · home"), top to bottom: the pass, then the live events (added by the hub). No Growth Fund (funds
        /// removed, owner 2026-12-02). No Offer entry (owner, 2026-12-01): the Shop's Offers tab has them.
        /// </summary>
        public static List<Entry> LeftRail(GameState s, ContentDb c, long now)
        {
            var list = new List<Entry>();
            // no Offer entry (owner, 2026-12-01): the offers are the Shop's Offers tab
            if (Features.IsUnlocked(s, c, Features.SeasonPass)) list.Add(new Entry("pass", "Pass", "P", "season") { Icon = "pass" });
            return list;
        }

        /// <summary>
        /// Right rail, top to bottom: daily quests, the summon events (hero / mount), the Arena (owner, 2026-12-01: off the nav),
        /// mail, then the invasions (added by the hub; each only when it applies). No "More" any more (owner, 2026-12-01): every
        /// screen has its place (City menus, the Worm's features, the nav, this rail).
        /// </summary>
        public static List<Entry> RightRail(GameState s, ContentDb c, long now)
        {
            var list = new List<Entry>();
            if (Features.IsUnlocked(s, c, Features.Parts)) list.Add(new Entry("quests", "Quests", "!", "quests") { Icon = "quests" });
            // hero and mount summons are separate events, each with its own entry (owner, 2026-12-01)
            if (Features.IsUnlocked(s, c, Features.Heroes)) list.Add(new Entry("summon", "Hero Event", "&", "summon") { Icon = "summon" });
            if (Features.IsUnlocked(s, c, Features.Mounts)) list.Add(new Entry("summon_mount", "Mount Event", "&", "summon_mount") { Icon = "summon_mount" });
            if (Features.IsUnlocked(s, c, Features.Arena)) list.Add(new Entry("arena", "Arena", "X", "arena") { Icon = "arena" });
            // Mail from day 1, but not before the first run (the very first hub is PLAY and the Shop only, even with the welcome mail waiting).
            if (Features.IsUnlocked(s, c, Features.Parts)) list.Add(new Entry("mail", "Mail", "@", "mail") { Icon = "mail" });
            return list;
        }

        /// <summary>At most this many live-event icons; more events are behind the Observatory icon.</summary>
        public const int MaxLiveIcons = 3;

        /// <summary>The live events once Invasions are unlocked (each opens the Observatory): events on the left rail, invasions on the right.</summary>
        public static List<ActiveLiveEvent> LiveEvents(GameState s, ContentDb c, long now) =>
            Features.IsUnlocked(s, c, Features.Invasions) ? LiveOpsSystem.ActiveEvents(s, c, now) : new List<ActiveLiveEvent>();

        /// <summary>A timed offer on sale now (flash / rolling / starter / gift pack), for the "Offer" icon.</summary>
        public static ProductDef LimitedOffer(GameState s, ContentDb c, long now)
        {
            ProductDef best = null;
            foreach (var p in ShopSystem.AvailableProducts(s, c, now))
            {
                if (p.Kind != ProductKind.FlashOffer && p.Kind != ProductKind.RollingOffer && p.Kind != ProductKind.StarterPack && p.Kind != ProductKind.GiftPack) continue;
                if (p.PriceUsdCents <= 0) continue;
                if (best == null || string.CompareOrdinal(p.Id, best.Id) < 0) best = p;
            }
            return best;
        }

        /// <summary>
        /// Every catalog screen the hub can open for this state: PLAY (portals), tabs, both columns, the City's menus, the Worm's features and the profile
        /// chip (settings, worm). Tests assert this covers every unlocked catalog screen.
        /// </summary>
        public static HashSet<string> Reachable(GameState s, ContentDb c, long now)
        {
            var set = new HashSet<string> { "portals", "settings" };
            if (Features.IsUnlocked(s, c, Features.Parts)) { set.Add("worm"); set.Add("parts"); } // parts: the Worm tab holds the same inventory
            foreach (var t in Tabs(s, c)) if (t.ScreenId != null && !t.Locked) set.Add(t.ScreenId);
            if (set.Contains("shop")) set.Add("signals"); // the former pull screen's id: an alias of the Shop
            foreach (var r in RightRail(s, c, now)) if (r.ScreenId != null) set.Add(r.ScreenId);
            foreach (var l in LeftRail(s, c, now)) if (l.ScreenId != null) set.Add(l.ScreenId);
            if (Features.IsUnlocked(s, c, Features.Guilds)) set.Add("guild"); // the Guild edge tab
            if (Features.IsUnlocked(s, c, Features.Invasions)) set.Add("observatory");
            // the City's building menus (laboratory, forge, breeding; the Launch Pod opens the Aliens tab) and the Worm's features
            if (set.Contains("city")) foreach (var m in new[] { (Features.Laboratory, "laboratory"), (Features.Forge, "forge"), (Features.Breeding, "breeding") })
                if (Features.IsUnlocked(s, c, m.Item1)) set.Add(m.Item2);
            if (set.Contains("worm"))
            {
                if (Features.IsUnlocked(s, c, Features.Heroes)) set.Add("heroes");
                if (Features.IsUnlocked(s, c, Features.Mounts)) set.Add("mounts");
                if (Features.IsUnlocked(s, c, Features.Laboratory)) set.Add("laboratory");
            }
            set.Add("passes"); // Shop → "Passes"
            set.Add("season"); // Shop → "Season" (and the Pass icon once the season pass is unlocked)
            return set;
        }

        /// <summary>Display order of the wallet currencies (top bar first, then the details list).</summary>
        public static readonly string[] CurrencyOrder =
        {
            Currencies.Stamina, Currencies.Diamonds, Currencies.Biomass, Currencies.Data, Currencies.Grain, Currencies.Ore,
            Currencies.Fuel, Currencies.ArenaTickets, Currencies.ArenaMedals, Currencies.GearCores, Currencies.Metal, Currencies.HeroXp,
            Currencies.PartTokens, Currencies.AlienTokens, Currencies.BlueprintTokens, Currencies.LoopKeys, Currencies.InvasionAttempts,
            Currencies.GuildMarks, ProgressionCurrencies.PartAwakenCores,
            Currencies.HeroTickets, Currencies.MountTickets, Currencies.HeroSigils, Currencies.MountBolts,
        };

        /// <summary>
        /// Currencies the player has a use for yet, in display order (the bar shows the first few, "All" lists the rest).
        /// Which ones is the rules' reward-use mapping (<see cref="RewardGate.CurrencyHasUse"/>, ContentDb.RewardUses): the
        /// same rule that keeps unusable rewards out of the wallet.
        /// </summary>
        public static List<string> VisibleCurrencies(GameState s, ContentDb c)
        {
            var list = new List<string>();
            foreach (var id in CurrencyOrder) if (RewardGate.CurrencyHasUse(s, c, id)) list.Add(id);
            return list;
        }

        /// <summary>The unlock moment's single guided action: button text and the screen it opens.</summary>
        public static Entry UnlockAction(string featureId)
        {
            switch (featureId)
            {
                case Features.Parts: return new Entry(featureId, "EQUIP YOUR PARTS", null, "worm");
                case Features.BiomassFarm: return new Entry(featureId, "BUILD THE FARM", null, "city");
                case Features.WormLevel: return new Entry(featureId, "LEVEL UP THE WORM", null, "worm");
                case Features.Laboratory: return new Entry(featureId, "START FIRST RESEARCH", null, "laboratory");
                case Features.GrainFarm: return new Entry(featureId, "BUILD THE GRAIN FARM", null, "city");
                case Features.Aliens: return new Entry(featureId, "MEET YOUR ALIEN", null, "aliens");
                case Features.AlienSquad: return new Entry(featureId, "MEET YOUR SQUAD", null, "aliens");
                case Features.Heroes: return new Entry(featureId, "CHOOSE A HERO", null, "heroes");
                case Features.OreMine: return new Entry(featureId, "BUILD THE ORE MINE", null, "city");
                case Features.Runes: return new Entry(featureId, "SEE YOUR PARTS", null, "parts");
                case Features.Mounts: return new Entry(featureId, "SADDLE UP", null, "mounts");
                case Features.Breeding: return new Entry(featureId, "BUILD THE PEN", null, "city");
                case Features.SeasonPass: return new Entry(featureId, "SEE THE PASS", null, "season");
                case Features.Arena: return new Entry(featureId, "ENTER THE ARENA", null, "arena");
                case Features.Overcharged: return new Entry(featureId, "PLAY OVERCHARGED", null, "portals");
                case Features.Guilds: return new Entry(featureId, "FIND A GUILD", null, "guild");
                case Features.Invasions: return new Entry(featureId, "DEFEND THE PLANET", null, "observatory");
                case Features.Loop: return new Entry(featureId, "THE LOOP", null, "portals");
                case Features.Forge: return new Entry(featureId, "OPEN THE FORGE", null, "forge");
                case Features.DarkSide: return new Entry(featureId, "CROSS OVER", null, "portals");
                case Features.RunMiniboss: case Features.RunTwoDice: case Features.RunCampfire:
                case Features.RunSignatures: case Features.RunMinigames: case Features.AutoRoll:
                    return new Entry(featureId, "PLAY", null, "portals");
                case Features.SignatureIce: case Features.SignatureLightning: case Features.SignatureCounter: case Features.SignatureAlien:
                case Features.SignatureTime:
                    return new Entry(featureId, "PLAY", null, "portals");
                default: return new Entry(featureId, "LET'S GO", null, "portals");
            }
        }

        /// <summary>Glyph of a feature on the unlock moment.</summary>
        public static string FeatureGlyph(string featureId)
        {
            switch (featureId)
            {
                case Features.Parts: case Features.WormLevel: return "~";
                case Features.BiomassFarm: case Features.GrainFarm: case Features.OreMine: return "#";
                case Features.Laboratory: return "Lab";
                case Features.Aliens: case Features.AlienSquad: case Features.Breeding: return "@";
                case Features.Arena: return "X";
                default: return "*";
            }
        }

        /// <summary>The first pending celebration's whole unlock group (its not yet celebrated members), or null.</summary>
        public static List<string> PendingGroup(GameState s, ContentDb c)
        {
            var pending = OnboardingSystem.PendingCelebrations(s, c);
            if (pending.Count == 0) return null;
            string group = c.Feature(pending[0])?.GroupId ?? pending[0];
            var list = new List<string>();
            foreach (var id in pending) if ((c.Feature(id)?.GroupId ?? id) == group) list.Add(id);
            return list;
        }
    }
}
