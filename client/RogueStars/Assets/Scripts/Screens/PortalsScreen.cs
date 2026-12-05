using System.Collections.Generic;
using RogueStars.Client.App;
using RogueStars.Client.UiKit;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Screens
{
    /// <summary>
    /// The level selection: the campaign as a chain of portals, one per level ("portal after portal"), each a round window
    /// with its biome peeking through (the biome's board art, ArtCatalog.BiomeFor), running upwards along a zig-zag road:
    /// cleared portals show their stars, the next level glows, locked ones are dimmed. Main / Overcharged / The Loop / Dark Side
    /// tabs, a header with the next level and the stamina, and a fixed bottom level card (star goals, START RUN with the entry
    /// cost, details). Tapping a portal selects it for the card. There are no boss levels: every level ends with its biome's
    /// boss. The campaign and the Dark Side are endless: both are shown as a bounded window around the frontier
    /// (RunSystem.NextMainLevel, the Dark Side max counter) built with ContentDb.MainLevel / DarkSideLevel; nothing iterates
    /// the whole campaign.
    /// </summary>
    public sealed class PortalsScreen : UiScreen
    {
        private static readonly string[] Tabs = { "Main", "Overcharged", "The Loop", "Dark Side" };
        private int _tab;
        private bool _tabFromSwitch; // the first build takes the Dark Side switch's side (design §4.3)
        /// <summary>Dark Side page (-1 = the page with the next level to clear).</summary>
        private int _page = -1;
        /// <summary>First main level shown (-1 = the window around the frontier).</summary>
        private int _mainStart = -1;
        /// <summary>Level shown in the bottom card (null = the next level to play on this tab).</summary>
        private string _selected;
        /// <summary>Scroll the map to the focused node on the next build (opening, tab or page change).</summary>
        private bool _focus = true;
        private TMP_Text _stamina;
        public const int DarkSidePageSize = 25;
        /// <summary>Dark Side pages browsable past the one holding the next level.</summary>
        public const int DarkSidePagesAhead = 1;
        /// <summary>Main levels per page: cleared ones before the next level, the next level, upcoming ones after it.</summary>
        public const int MainPageSize = 30;
        public const int MainLevelsBehind = 20;
        public const int MainLevelsAhead = 9;

        /// <summary>Map geometry: vertical distance between two portals and the portal sizes (next is bigger, locked smaller).</summary>
        public const float NodeStep = 236, NodeSize = 176, NextSize = 220, LockedSize = 156;
        /// <summary>
        /// The NEXT node's ring art (kit <c>map_node_next</c>: a purple ring with a gold ribbon, transparent centre), in px of
        /// the imported 904 × 787 file: the ring's centre, its hole's radius, the ribbon face's centre y and width. The hole
        /// frames 80% of the node (the biome window, the level number and the glow behind it); "NEXT" is set on the ribbon.
        /// </summary>
        public const float NextRingW = 904, NextRingCx = 454, NextRingCy = 388, NextRingHole = 270, NextRibbonY = 628, NextRibbonW = 600, NextHoleShare = 0.8f;
        /// <summary>Bottom level card rows.</summary>
        public const float CardTitleH = 60, GoalH = 46, StartH = 124, BiomeChipsH = 46, SideChipH = 40;
        /// <summary>The chapter rewards strip on top of the level card (Main tab).</summary>
        public const float ChapterH = 112;

        /// <summary>Visual state of a level node on the map.</summary>
        public enum MapNode { Locked, Open, Next, Cleared }

        /// <summary>Node state: the next level to clear glows, cleared ones show stars, unlocked others are open, the rest locked.</summary>
        public static MapNode NodeStateOf(bool unlocked, bool cleared, bool next)
        {
            if (next && unlocked) return MapNode.Next;
            if (cleared) return MapNode.Cleared;
            return unlocked ? MapNode.Open : MapNode.Locked;
        }

        /// <summary>Horizontal position (0..1 of the map width) of the n-th node along the path: a smooth zig-zag.</summary>
        public static float MapX(int pathIndex) => ZigZag[((pathIndex % ZigZag.Length) + ZigZag.Length) % ZigZag.Length];

        private static readonly float[] ZigZag = { 0.26f, 0.7f, 0.42f, 0.24f, 0.62f, 0.3f, 0.74f, 0.46f };

        /// <summary>
        /// Daily Biomass surge: the first won portal runs of the day pay Biomass ×N. Null (nothing shown) until Biomass has a
        /// use (RunSystem.BiomassSurgeActive): no surge counter or text before the City / worm levels.
        /// </summary>
        public static TMP_Text SurgeLabel(Transform parent, GameState s, ContentDb c, long now)
        {
            if (!RunSystem.BiomassSurgeActive(s, c, now)) return null;
            int left = RunSystem.BiomassBonusRunsLeft(s, c, now);
            var t = c.RunTuning;
            var label = Ui.Label(parent, "Biomass surge: " + left + "/" + t.DailyBiomassBonusRuns + " left today — won Main/Overcharged runs pay Biomass ×" + Fmt.OneDecimal(t.DailyBiomassBonusMult),
                Theme.FontSmall, left > 0 ? Theme.CurrencyColor(Currencies.Biomass) : Theme.TextDim);
            label.name = "BiomassSurge";
            return label;
        }

        // ---- endless windows (pure, O(1); tested) -----------------------------------------------------------

        /// <summary>Number of the next main level to clear (the frontier), clamped to the generated range.</summary>
        public static int MainFrontier(GameState s) =>
            (int)System.Math.Min(ContentDb.MaxGeneratedIndex - MainLevelsAhead, s.Counter(Requirements.MainLevelCounter) + 1);

        /// <summary>0-based index of the main portal holding the next level to clear (every level is its own portal: level − 1).</summary>
        public static int FrontierPortalIndex(GameState s, ContentDb c) => MainFrontier(s) - 1;

        /// <summary>
        /// The main levels to show: <paramref name="requestedStart"/> (-1 = around the frontier) clamped so the window never
        /// starts before level 1 and never goes past <see cref="MainLevelsAhead"/> levels beyond the next one. Returns the
        /// first level number and the number of levels (≤ <see cref="MainPageSize"/>).
        /// </summary>
        public static (int start, int count) MainWindow(int next, int requestedStart)
        {
            int last = next + MainLevelsAhead;
            int maxStart = System.Math.Max(1, last - MainPageSize + 1);
            int start = requestedStart < 1 ? System.Math.Max(1, next - MainLevelsBehind) : requestedStart;
            start = System.Math.Max(1, System.Math.Min(maxStart, start));
            return (start, System.Math.Min(MainPageSize, last - start + 1));
        }

        /// <summary>Next Dark Side level to clear (1-based).</summary>
        public static int DarkSideFrontier(GameState s) => (int)System.Math.Min(ContentDb.MaxGeneratedIndex - 1, s.Counter(RunSystem.DarkSideMaxCounter) + 1);

        /// <summary>Dark Side page to show (-1 = the frontier's page), clamped to [0, frontier page + DarkSidePagesAhead].</summary>
        public static int DarkSidePage(int frontier, int requested)
        {
            int frontierPage = (frontier - 1) / DarkSidePageSize;
            return requested < 0 ? frontierPage : Mathf.Clamp(requested, 0, frontierPage + DarkSidePagesAhead);
        }

        /// <summary>"BONUS" on every bonus-chest level (every 50th), "CHEST" on every other milestone level (every 10th), else null.</summary>
        public static string MilestoneMarker(ContentDb c, int levelNumber)
        {
            var k = c.Campaign;
            if (levelNumber <= 0) return null;
            if (k.BonusChestEveryLevels > 0 && levelNumber % k.BonusChestEveryLevels == 0) return "BONUS";
            if (k.MilestoneEveryLevels > 0 && levelNumber % k.MilestoneEveryLevels == 0) return "CHEST";
            return null;
        }

        /// <summary>Level numbers in full (no K/M abbreviation: "level 12345").</summary>
        public static string LevelNum(long n) => n.ToString(System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>A level's title: main levels "55. Gas Giant" (number and biome), Dark Side "Dark Side 7".</summary>
        public static string LevelTitle(LevelDef level)
        {
            if (level == null) return "";
            if (level.Number > 0 && level.PortalId != ContentDb.DarkSidePortalId) return LevelNum(level.Number) + ". " + level.Name;
            return level.Name;
        }

        private RunMode Mode => _tab == 1 ? RunMode.Overcharged : _tab == 2 ? RunMode.Loop : _tab == 3 ? RunMode.DarkSide : RunMode.Normal;

        /// <summary>The level of the bottom card (selected node, else the next one to play on this tab).</summary>
        public LevelDef SelectedLevel
        {
            get
            {
                if (State == null) return null;
                if (_selected != null) { var l = Content.RunLevel(_selected); if (l != null) return l; }
                return DefaultLevel();
            }
        }

        private LevelDef DefaultLevel()
        {
            switch (Mode)
            {
                case RunMode.DarkSide: return Content.DarkSideLevel(DarkSideFrontier(State));
                case RunMode.Loop: return Content.RunLevel(RunSystem.LoopLevelId(State, Content)); // the highest level beaten
                default:
                    var next = RunSystem.NextMainLevel(State, Content);
                    if (Mode == RunMode.Overcharged)
                    {
                        // first unlocked, not yet overcharged-cleared level of the frontier window
                        var (start, count) = MainWindow(MainFrontier(State), -1);
                        for (int n = start; n < start + count; n++)
                        {
                            var id = Content.MainLevelId(n);
                            if (RunSystem.IsLevelUnlocked(State, Content, id, RunMode.Overcharged) && !RunSystem.Progress(State, Content, id).OverchargedCleared)
                                return Content.RunLevel(id);
                        }
                    }
                    return next;
            }
        }

        /// <summary>Select a level for the bottom card (map node tap).</summary>
        public void Select(string levelId)
        {
            _selected = levelId;
            Refresh(); // in place: the two nodes whose ring changes and the level card
        }

        /// <summary>"?": the run content and the modes introduced level by level (GDD §16).</summary>

        public override string Title
        {
            get
            {
                if (State == null) return "Portals";
                if (Mode == RunMode.DarkSide) return Content.Portal(ContentDb.DarkSidePortalId)?.Name ?? "Dark Side";
                if (Mode == RunMode.Loop) return "The Loop";
                return "Portals";
            }
        }

        public override string Subtitle
        {
            get
            {
                if (State == null) return null;
                if (Mode == RunMode.DarkSide)
                {
                    int next = DarkSideFrontier(State);
                    return "Endless · cleared " + LevelNum(next - 1) + " · next level " + LevelNum(next);
                }
                if (Mode == RunMode.Loop) return "Round the whole planet · push deeper or go home";
                var lv = RunSystem.NextMainLevel(State, Content);
                long cleared = State.Counter(Requirements.MainLevelCounter);
                return (Mode == RunMode.Overcharged ? "Overcharged · " : "") + "Next: " + LevelTitle(lv) + " · " + LevelNum(cleared) + " cleared";
            }
        }

        public override float FooterHeight => FooterPadTop + FooterPadBottom + CardTitleH + FooterSpacing + BiomeChipsH + FooterSpacing + 3 * GoalH + 8 + FooterSpacing + StartH
                                              + (State != null && Mode == RunMode.Normal ? ChapterH + FooterSpacing : 0);

        protected override void BuildHeaderExtras(RectTransform header)
        {
            var chip = Ui.Chip(header, "", Theme.Panel, Theme.Text, 28, 64, null, "StaminaChip");
            _stamina = chip.GetComponentInChildren<TMP_Text>();
            var dot = Ui.Panel(chip, Color.white, "Icon");
            dot.sprite = World.SummonArt.CurrencyIcon(Currencies.Stamina); dot.preserveAspect = true; dot.raycastTarget = false;
            Ui.Size(dot, 40, 40, 0);
            dot.transform.SetAsFirstSibling();
            chip.GetComponent<HorizontalLayoutGroup>().spacing = 10;
        }

        public override void Tick()
        {
            base.Tick();
            if (_stamina != null && State != null)
                _stamina.text = Fmt.Num(State.Wallet.Get(Currencies.Stamina)) + "/" + EconomySystem.RegenCap(State, Content, Currencies.Stamina);
        }

        /// <summary>In place: the map's nodes, its road / decoration layer, the rows and the level card are keyed parts.</summary>
        protected override bool InPlace => true;

        protected override void Build(RectTransform body)
        {
            var active = State.Run.Active;
            if (active != null)
                Part(body, "active", K(active.LevelId, active.Mode), b =>
                {
                    var card = Ui.Card(b, Theme.Tint(Theme.Accent, 0.18f), Theme.Accent, Theme.RadiusCard, 24, 10);
                    Ui.Display(card, "Run in progress: " + (Content.RunLevel(active.LevelId) != null ? LevelTitle(Content.RunLevel(active.LevelId)) : active.LevelId) + " (" + active.Mode + ")", Theme.FontNormal, Theme.Cream);
                    Ui.Button(card, "Continue run", () => App.Router.Push(new RunScreen()), Theme.Accent);
                });
            if (!_tabFromSwitch) { _tabFromSwitch = true; if (DarkSideSwitch.Active(Session)) _tab = 3; }
            bool surgeOn = RunSystem.BiomassSurgeActive(State, Content, Now);
            bool darkOpen = Session.IsUnlocked(Features.DarkSide);
            Part(body, "top", K(surgeOn, surgeOn ? RunSystem.BiomassBonusRunsLeft(State, Content, Now) : 0, State.Wallet.Get(Currencies.LoopKeys), darkOpen, _tab), b =>
            {
                var top = Ui.Row(b, 64, 12);
                // the Dark Side switch (design §4.3): the same as the home screen's; on, this screen shows the Dark Side's progress
                if (darkOpen)
                {
                    bool on = _tab == 3;
                    var sw = Ui.Button(top, on ? "● DARK SIDE" : "○ Dark Side", () =>
                    {
                        DarkSideSwitch.On = !on;
                        _tab = on ? 0 : 3; _page = -1; _mainStart = -1; _selected = null; _focus = true; Refresh();
                    }, on ? DarkSideSwitch.Purple : Theme.Button, 230, 64, true, 24);
                    sw.name = "DarkSideSwitch";
                }
                var surge = SurgeLabel(top, State, Content, Now);
                if (surge != null) surge.fontSize = 24;
                else Ui.Label(top, "", 24, Theme.TextDim).name = "SurgeSpacer";
                Ui.Chip(top, "Loop Keys " + State.Wallet.Get(Currencies.LoopKeys), Theme.Panel, Theme.TextDim, 22, 52);
                Ui.Button(top, "Refill", () => StaminaModal.Show(this, App), Theme.Good, 170, 64, true, 26);
            });
            Part(body, "tabs", K(_tab), b => Ui.TabBar(b, Tabs, _tab, i => { _tab = i; _page = -1; _mainStart = -1; _selected = null; _focus = true; Refresh(); }));

            var mode = Mode;
            string gate = mode == RunMode.Overcharged ? Features.Overcharged : mode == RunMode.Loop ? Features.Loop : mode == RunMode.DarkSide ? Features.DarkSide : null;
            if (gate != null && !Session.IsUnlocked(gate))
            {
                var f = Content.Feature(gate);
                string locked = (f?.Name ?? gate) + " is locked: " + Requirements.Describe(Content, f?.Requires ?? new RequirementSet());
                Part(body, "gate", locked, b => Note(b, locked));
            }
            var map = new MapBuilder(this, mode);
            if (mode == RunMode.DarkSide)
            {
                string data = Fmt.Num(State.Wallet.Get(Currencies.Data));
                Part(body, "data", data, b => KeyValue(b, "Data", data + " (Laboratory research)", Theme.CurrencyColor(Currencies.Data)));
                var dark = Content.Portal(ContentDb.DarkSidePortalId);
                if (dark != null) DarkSide(body, dark, map);
            }
            else if (mode == RunMode.Loop) LoopPanel(body);
            else MainPortals(body, map);
            if (mode == RunMode.Normal) ChapterRewards();
            LevelCard(SelectedLevel, mode);
            if (_focus && map.Focus != null) ScrollToAfterBuild(map.Focus);
            _focus = false;
        }

        // ---- chapter rewards (owner 2026-11-29: "portal map and chapters are the same?" → the chapter rewards live here) ----

        /// <summary>
        /// The chapter of the next main level: chapters are the runs of <c>MilestoneEveryLevels</c> levels that end on a milestone
        /// chest (every 50th a bonus chest). Returns the chapter number, its first and last level and the levels cleared in it (pure).
        /// </summary>
        public static (int chapter, int first, int last, int cleared) Chapter(ContentDb c, long clearedLevels)
        {
            int m = System.Math.Max(1, c.Campaign.MilestoneEveryLevels);
            long cleared = System.Math.Max(0, clearedLevels);
            int chapter = (int)(cleared / m) + 1;
            int first = (chapter - 1) * m + 1, last = chapter * m;
            return (chapter, first, last, (int)(cleared - (first - 1)));
        }

        /// <summary>The crate art of a chapter chest: the bonus chest legendary, the milestone chest epic (<c>04 crate_*</c>).</summary>
        public static string ChestCrate(bool bonus, bool open) => KitReveal.CrateId(bonus ? 3 : 2, open);

        /// <summary>
        /// The chapter rewards strip, fixed on top of the level card while the Main tab shows (always in view; the map scrolls under
        /// it): the chapter chest's crate, "Chapter N rewards", what the chest at the chapter's last level pays on its first clear and
        /// the chapter's progress. A tap shows that level in the level card and scrolls the map to it.
        /// </summary>
        private void ChapterRewards()
        {
            if (Footer == null) return;
            var (chapter, first, last, cleared) = Chapter(Content, State.Counter(Requirements.MainLevelCounter));
            var chest = Content.MainLevel(last);
            if (chest == null) return;
            bool bonus = MilestoneMarker(Content, last) == "BONUS";
            int size = last - first + 1;
            string rewards = chest.FirstClearRewards.Count > 0 ? Fmt.Rewards(chest.FirstClearRewards, Content, State, Now) : "";
            Part(Footer, "chapter", K(chapter, cleared, bonus, rewards), f =>
            {
                var strip = Ui.RoundPanel(f, Theme.Hex(0x2A1D48), 26, "ChapterRewards");
                Ui.Size(strip, -1, ChapterH);
                UiShapes.Outline(strip.rectTransform, Theme.Gold, 26, 3);
                // placed by hand (no layout): the crate on the left, title / chest line / progress stacked right of it
                const float textX = 168, padR = 24;
                var crate = Ui.Panel(strip.transform, Color.white, "Crate");
                crate.sprite = Kit3Art.Get(ChestCrate(bonus, false)) ?? World.ScreenArt.Prop("chest_mythic");
                crate.preserveAspect = true; crate.raycastTarget = false;
                var crt = crate.rectTransform;
                crt.anchorMin = Vector2.zero; crt.anchorMax = new Vector2(0, 1); crt.pivot = new Vector2(0, 0.5f);
                crt.offsetMin = new Vector2(16, 8); crt.offsetMax = new Vector2(152, -8);
                var title = Ui.Display(strip.transform, "Chapter " + chapter + " rewards", 30, Theme.Cream, TextAnchor.MiddleLeft, "ChapterTitle");
                title.textWrappingMode = TextWrappingModes.NoWrap;
                Ui.Stretch(title.rectTransform, textX, 4, padR, ChapterH - 4 - 36);
                var what = Ui.Label(strip.transform, (bonus ? "Bonus chest" : "Chapter chest") + " at level " + LevelNum(last) + (rewards.Length > 0 ? ": " + rewards : ""),
                    22, Theme.Premium, TextAnchor.MiddleLeft, "ChapterChest");
                what.textWrappingMode = TextWrappingModes.NoWrap;
                what.overflowMode = TextOverflowModes.Ellipsis;
                Ui.Stretch(what.rectTransform, textX, 38, padR, ChapterH - 38 - 36);
                what.enableAutoSizing = true; what.fontSizeMin = 16; what.fontSizeMax = what.fontSize;
                int before = strip.transform.childCount;
                Ui.Bar(strip.transform, cleared / (float)size, Theme.Gold, cleared + " / " + size + " levels", 26);
                for (int i = before; i < strip.transform.childCount; i++) Ui.Stretch((RectTransform)strip.transform.GetChild(i), textX, ChapterH - 8 - 26, padR, 8);
                var tap = strip.gameObject.AddComponent<Button>();
                tap.targetGraphic = strip;
                string id = chest.Id;
                tap.onClick.AddListener(() => { _selected = id; _mainStart = -1; _focus = true; Refresh(); });
            });
        }

        /// <summary>Main / Overcharged: a page of the portal chain around the next level, with paging back to cleared ones.</summary>
        private void MainPortals(RectTransform body, MapBuilder map)
        {
            int next = MainFrontier(State);
            var (start, count) = MainWindow(next, _mainStart);
            Part(body, "mainNav", K(start, count, next), b =>
            {
                var nav = Ui.Row(b, 76, 10);
                Ui.Button(nav, "< Prev", () => { _mainStart = System.Math.Max(1, start - MainPageSize); _focus = true; Refresh(); }, Theme.Button, 190, 76, start > 1, 28).name = "MainPrev";
                var range = Ui.Label(nav, "Levels " + LevelNum(start) + "–" + LevelNum(start + count - 1) + " · next " + LevelNum(next),
                    Theme.FontSmall, Theme.TextDim, TextAnchor.MiddleCenter);
                range.name = "MainRange";
                Ui.Button(nav, "Next >", () => { _mainStart = start + MainPageSize; _focus = true; Refresh(); }, Theme.Button, 190, 76, start + count - 1 < next + MainLevelsAhead, 28).name = "MainNext";
            });
            if (_mainStart >= 1 && (next < start || next >= start + count))
                Part(body, "mainJump", K(next), b =>
                    Ui.Button(b, "Jump to level " + LevelNum(next), () => { _mainStart = -1; _focus = true; _selected = null; Refresh(); }, Theme.Warn).name = "MainFrontier");
            // one portal per level, the newest at the top: the chain climbs from the oldest level at the bottom
            for (int n = start + count - 1; n >= start; n--)
            {
                var l = Content.MainLevel(n);
                if (l != null) map.Add(l);
            }
            map.Draw(body);
        }

        /// <summary>The endless Dark Side: pages of levels around the next level to clear, each level showing its Data.</summary>
        private void DarkSide(RectTransform body, PortalDef portal, MapBuilder map)
        {
            int next = DarkSideFrontier(State);
            int page = DarkSidePage(next, _page);
            int lastPage = DarkSidePage(next, int.MaxValue);
            Part(body, "darkNav", K(page, lastPage), b =>
            {
                var nav = Ui.Row(b, 76, 10);
                Ui.Button(nav, "< Prev", () => { _page = Mathf.Max(0, page - 1); _focus = true; Refresh(); }, Theme.Button, 190, 76, page > 0, 28).name = "DarkPrev";
                Ui.Label(nav, "Levels " + LevelNum(page * DarkSidePageSize + 1) + "–" + LevelNum((page + 1) * DarkSidePageSize), Theme.FontSmall, Theme.TextDim, TextAnchor.MiddleCenter);
                Ui.Button(nav, "Next >", () => { _page = page + 1; _focus = true; Refresh(); }, Theme.Button, 190, 76, page < lastPage, 28).name = "DarkNext";
            });
            for (int i = (page + 1) * DarkSidePageSize; i >= page * DarkSidePageSize + 1; i--)
            {
                var lv = Content.DarkSideLevel(i);
                if (lv != null) map.Add(lv);
            }
            map.Draw(body);
        }

        // ---- the map ------------------------------------------------------------------------------------------

        /// <summary>Collects the portals of the page (top to bottom) and draws the road, the connector dots and the portals.</summary>
        private sealed class MapBuilder
        {
            private sealed class Node
            {
                public LevelDef Level;
                public MapNode State;
                public float Y;
                public float X;
            }

            private readonly PortalsScreen _s;
            private readonly RunMode _mode;
            private readonly List<Node> _nodes = new List<Node>();
            private float _y = 60;
            /// <summary>Node to scroll to (selected / next level).</summary>
            public RectTransform Focus;

            private readonly string _nextId;

            public MapBuilder(PortalsScreen s, RunMode mode) { _s = s; _mode = mode; _nextId = s.DefaultLevel()?.Id; }

            /// <summary>Add the next portal down the page (callers add from the newest level to the oldest).</summary>
            public void Add(LevelDef lv)
            {
                var content = _s.Content;
                bool unlocked = RunSystem.IsLevelUnlocked(_s.State, content, lv.Id, _mode);
                var prog = RunSystem.Progress(_s.State, content, lv.Id);
                bool cleared = _mode == RunMode.Overcharged ? prog.OverchargedCleared : prog.Cleared;
                var node = new Node { Level = lv, State = NodeStateOf(unlocked, cleared, lv.Id == _nextId) };
                node.Y = _y + NodeStep / 2;
                _y += NodeStep;
                _nodes.Add(node);
            }

            public void Draw(RectTransform body)
            {
                int count = _nodes.Count;
                for (int k = 0; k < count; k++)
                {
                    var n = _nodes[k];
                    // index along the path from the bottom; the level number keeps a portal's place stable across pages
                    int pathIndex = n.Level.Number > 0 ? n.Level.Number - 1 : count - 1 - k;
                    n.X = count == 1 ? 0.5f : MapX(pathIndex);
                }
                float w = _s.BodyFrame != null && _s.BodyFrame.rect.width > 100 ? _s.BodyFrame.rect.width - 48 : 930;
                // the map's frame (its height and the node list) is a part; the road layer and every portal are parts in it
                var layout = new System.Text.StringBuilder();
                var states = new System.Text.StringBuilder().Append(w).Append('|');
                foreach (var n in _nodes) { layout.Append(n.Level.Id).Append(','); states.Append((int)n.State); }
                var holder = _s.Part(body, "map", K(_y, layout.ToString()), b =>
                {
                    var h = Ui.Rect(b, "Map");
                    Ui.Size(h, -1, _y + 40);
                });
                _s.Part(holder, "deco", states.ToString(), h => Decoration(h, w));
                string selected = _s.SelectedLevel?.Id;
                foreach (var n in _nodes)
                {
                    var node = n;
                    bool sel = n.Level.Id == selected;
                    var rt = _s.Part(holder, "node:" + n.Level.Id, NodeKey(n, sel), h => NodeButton(h, node, sel));
                    if (sel || Focus == null && n.State == MapNode.Next) Focus = rt;
                }
            }

            /// <summary>Everything a node shows (its part key).</summary>
            private string NodeKey(Node n, bool selected)
            {
                var prog = RunSystem.Progress(_s.State, _s.Content, n.Level.Id);
                var feats = new System.Text.StringBuilder();
                foreach (var f in prog.Feats) feats.Append(f ? '1' : '0');
                return K(n.State, n.X, n.Y, selected, prog.Cleared, feats.ToString(), RunSystem.IsLevelUnlocked(_s.State, _s.Content, n.Level.Id, _mode),
                    RunSystem.LongestRolls(_s.State, n.Level.Id));
            }

            /// <summary>The night-sky backdrop, the road between consecutive portals and its connector dots (under the portals).</summary>
            private void Decoration(RectTransform holder, float w)
            {
                var sky = Ui.Panel(holder, Theme.Hex(0x170E22), "Backdrop");
                sky.raycastTarget = false;
                Ui.Stretch(sky.rectTransform, -24, 0, -24, 0);
                // a few faint stars (fixed pattern: the layer is rebuilt only when the nodes change)
                for (int i = 0; i < _nodes.Count * 3; i++)
                {
                    float x = Mathf.Repeat(i * 0.6180339f + 0.13f, 1f), y = 30 + Mathf.Repeat(i * 0.4142136f, 1f) * (_y - 20);
                    var star = Ui.Dot(holder, new Color(1, 1, 1, 0.08f + 0.1f * Mathf.Repeat(i * 0.37f, 1f)), 6 + (i % 3) * 3, "Star");
                    star.raycastTarget = false;
                    Place(star.rectTransform, x, y, new Vector2(6 + (i % 3) * 3, 6 + (i % 3) * 3));
                }
                int count = _nodes.Count;
                for (int k = 0; k + 1 < count; k++)
                {
                    var a = _nodes[k];
                    var b = _nodes[k + 1];
                    bool lit = b.State == MapNode.Cleared || b.State == MapNode.Next && a.State != MapNode.Locked;
                    Road(holder, a, b, w, lit);
                }
                // connector dots between consecutive portals (on the road, behind the portals)
                for (int k = 0; k + 1 < count; k++)
                {
                    var a = _nodes[k];
                    var b = _nodes[k + 1];
                    bool lit = b.State == MapNode.Cleared || b.State == MapNode.Next && a.State != MapNode.Locked;
                    var color = b.State == MapNode.Cleared ? Theme.AccentLight : lit ? Theme.Accent : Theme.Border;
                    for (int d = 1; d <= 3; d++)
                    {
                        float t = 0.3f + 0.2f * (d - 1);
                        var dot = Ui.Dot(holder, color, 16, "Connector");
                        Place(dot.rectTransform, Mathf.Lerp(b.X, a.X, t), Mathf.Lerp(b.Y, a.Y, t), new Vector2(16, 16));
                    }
                }
            }

            /// <summary>A road segment between two portals: a dark-edged sandy band, brighter where the path is open.</summary>
            private static void Road(RectTransform holder, Node a, Node b, float width, bool lit)
            {
                float dx = (b.X - a.X) * width, dy = -(b.Y - a.Y);
                float len = Mathf.Sqrt(dx * dx + dy * dy);
                float angle = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                var edge = Ui.RoundPanel(holder, new Color(0.1f, 0.05f, 0.04f, 0.85f), 23, "Road");
                edge.raycastTarget = false;
                Place(edge.rectTransform, (a.X + b.X) / 2, (a.Y + b.Y) / 2, new Vector2(len + 46, 46));
                edge.rectTransform.localRotation = Quaternion.Euler(0, 0, angle);
                var fill = Ui.RoundPanel(edge.transform, lit ? Theme.Hex(0xC89A5C) : Theme.Hex(0x6A5446), 16, "RoadFill");
                fill.raycastTarget = false;
                Ui.Stretch(fill.rectTransform, 7, 7, 7, 7);
            }

            private static void Place(RectTransform rt, float x, float y, Vector2 size)
            {
                rt.anchorMin = rt.anchorMax = new Vector2(x, 1);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = size;
                rt.anchoredPosition = new Vector2(0, -y);
            }

            /// <summary>
            /// One portal: a round window into the level's biome (its board art behind a circular mask), an energy ring and a
            /// metal rim (gold once cleared / next, bronze when open, dark when locked: the biome dimmed), the level number on
            /// a badge at its foot and, beside it, the biome name, the stars (cleared) or NEXT / best roll count, and the
            /// milestone chest chip.
            /// </summary>
            private RectTransform NodeButton(RectTransform holder, Node n, bool selected)
            {
                var content = _s.Content;
                var lv = n.Level;
                var prog = RunSystem.Progress(_s.State, content, lv.Id);
                bool dark = _mode == RunMode.DarkSide;
                bool locked = n.State == MapNode.Locked;
                float d = n.State == MapNode.Next ? NextSize : locked ? LockedSize : NodeSize;
                float radius = d / 2;

                var root = Ui.Rect(holder, "Level:" + lv.Id);
                Place(root, n.X, n.Y, new Vector2(d, d));
                var ring = n.State == MapNode.Next ? KitArt.Get("map_node_next") : null; // the NEXT node's ring art (else the drawn medal)
                if (n.State == MapNode.Next)
                {
                    var glow = Ui.RoundPanel(root, new Color(Theme.Accent.r, Theme.Accent.g, Theme.Accent.b, 0.38f), radius + 30, "Glow");
                    glow.raycastTarget = false;
                    Ui.Stretch(glow.rectTransform, -30, -30, -30, -30);
                    UiPulse.On(glow, 0.06f, 1.4f, 0.4f);
                }
                if (ring == null)
                {
                    var rimColor = locked ? Theme.Hex(0x3A2A38) : n.State == MapNode.Open ? Theme.Hex(0xB07A3C) : Theme.Gold;
                    var rim = Ui.RoundPanel(root, rimColor, radius + 12, "Medal");
                    rim.raycastTarget = false;
                    Ui.Stretch(rim.rectTransform, -12, -12, -12, -12);
                    UiShapes.Outline(rim.rectTransform, SliceKit.Ink, radius + 12, 4);
                }

                // the window: the biome's board art behind a circular mask (under the NEXT ring: just past its hole's edge)
                var face = Ui.Panel(root, Color.white, "Face");
                face.sprite = UiShapes.Circle;
                float faceInset = ring == null ? 0 : d * (1 - NextHoleShare) / 2 - 6;
                Ui.Stretch(face.rectTransform, faceInset, faceInset, faceInset, faceInset);
                face.gameObject.AddComponent<Mask>().showMaskGraphic = true;
                face.color = Theme.Hex(0x2A1E3A);
                var art = ArtCatalog.BattleBackground(lv.Biome); // the biome's own battle art (owner 2026-12-04: the old board backgrounds are gone)
                if (art != null)
                {
                    var biome = Ui.Panel(face.transform, locked ? new Color(0.32f, 0.3f, 0.38f, 1) : Color.white, "Biome");
                    biome.sprite = art; biome.raycastTarget = false;
                    var brt = biome.rectTransform;
                    float aspect = art.rect.height / Mathf.Max(1, art.rect.width);
                    float bw = aspect >= 1 ? d : d / aspect, bh = aspect >= 1 ? d * aspect : d;
                    brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(0.5f, 0.5f);
                    brt.sizeDelta = new Vector2(bw * 1.15f, bh * 1.15f); // a close crop: the biome's middle fills the window
                    brt.anchoredPosition = Vector2.zero;
                }
                // the portal's energy: a swirl ring inside the rim, a soft dark edge so the window reads as depth
                var swirl = Ui.Panel(face.transform, locked ? new Color(0.25f, 0.2f, 0.3f, 0.9f) : new Color(0.62f, 0.42f, 1f, 0.85f), "Swirl");
                swirl.sprite = UiShapes.CircleRing; swirl.raycastTarget = false;
                Ui.Stretch(swirl.rectTransform);
                var inner = Ui.Panel(face.transform, new Color(0.05f, 0.02f, 0.1f, 0.45f), "Edge");
                inner.sprite = UiShapes.CircleRing; inner.raycastTarget = false;
                Ui.Stretch(inner.rectTransform, d * 0.1f, d * 0.1f, d * 0.1f, d * 0.1f);
                float sel = ring != null ? 32 : 20; // around the NEXT ring art, else the drawn medal
                if (selected) UiShapes.Outline(Ui.Stretch(Ui.Rect(root, "Selected"), -sel, -sel, -sel, -sel), Theme.Text, radius + sel, 4, "SelectedRing");

                var btn = root.gameObject.AddComponent<Button>();
                btn.targetGraphic = face;
                var colors = btn.colors;
                colors.disabledColor = Color.white; // locked portals are already drawn dimmed
                colors.pressedColor = new Color(0.8f, 0.8f, 0.8f);
                btn.colors = colors;
                btn.interactable = RunSystem.IsLevelUnlocked(_s.State, content, lv.Id, _mode);
                string id = lv.Id;
                btn.onClick.AddListener(() => _s.Select(id));

                // the level number on a badge at the portal's foot; the NEXT node: in its window, under the ring art, and
                // "NEXT" on the ring's ribbon
                string number = LevelNum(lv.Number > 0 ? lv.Number : lv.Index);
                if (ring != null) NextRing(root, ring, d, number);
                else
                {
                    var badge = Ui.RoundPanel(root, n.State == MapNode.Next ? Theme.Accent : locked ? Theme.Hex(0x2A2232) : Theme.Hex(0x3A2414), 28, "Badge");
                    badge.raycastTarget = false;
                    var bdr = badge.rectTransform;
                    bdr.anchorMin = bdr.anchorMax = new Vector2(0.5f, 0);
                    bdr.pivot = new Vector2(0.5f, 0.5f);
                    bdr.sizeDelta = new Vector2(Mathf.Max(96, 30 + 28 * number.Length), 58);
                    bdr.anchoredPosition = new Vector2(0, 2);
                    UiShapes.Outline(bdr, locked ? Theme.Border : Theme.Gold, 28, 4);
                    var num = SliceKit.Chunky(badge.transform, number, n.State == MapNode.Next ? 40 : 36, locked ? Theme.TextFaint : Color.white, TextAnchor.MiddleCenter, "Number");
                    Ui.Stretch(num.rectTransform);
                }

                // beside the portal, towards the middle of the map: the biome, the stars / NEXT, the milestone chip
                bool right = n.X <= 0.5f;
                var side = Ui.Rect(root, "Side");
                side.anchorMin = side.anchorMax = new Vector2(right ? 1 : 0, 0.5f);
                side.pivot = new Vector2(right ? 0 : 1, 0.5f);
                side.sizeDelta = new Vector2(360, d);
                side.anchoredPosition = new Vector2(right ? 26 : -26, 0);
                var align = right ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
                float y = 0;
                TMP_Text SideText(string text, int size, Color color, string name, float h)
                {
                    var t = SliceKit.Chunky(side, text, size, color, align, name);
                    var r = t.rectTransform;
                    r.anchorMin = new Vector2(0, 1); r.anchorMax = new Vector2(1, 1); r.pivot = new Vector2(0.5f, 1);
                    r.sizeDelta = new Vector2(0, h); r.anchoredPosition = new Vector2(0, -y);
                    y += h + 4;
                    return t;
                }
                string biomeName = dark ? "Dark Side" : lv.Name;
                SideText(biomeName, 30, locked ? Theme.TextFaint : Theme.Cream, "BiomeName", 38);
                // a row of biome chips under the side's lines (BiomeView.Row), aligned towards the portal like the text
                void SideChips(IEnumerable<BiomeChipSpec> specs, string name)
                {
                    var r = BiomeView.Row(side, specs, SideChipH, align, locked, name);
                    r.GetComponent<LayoutElement>().ignoreLayout = true;
                    r.anchorMin = new Vector2(0, 1); r.anchorMax = new Vector2(1, 1); r.pivot = new Vector2(0.5f, 1);
                    r.sizeDelta = new Vector2(0, SideChipH); r.anchoredPosition = new Vector2(0, -y - 2);
                    y += SideChipH + 8;
                }
                // biome identity on the portal: NEW BIOME on its first visit, then the chips "2× [Ore]" and "+25% [Heat] Dmg"
                // "−50% [Chill] Dmg" (main levels; dimmed while locked)
                if (!dark && _mode == RunMode.Normal && !string.IsNullOrEmpty(lv.Biome))
                {
                    if (lv.BiomeDebut) SideText("NEW BIOME", 24, locked ? Theme.TextFaint : BiomeView.NewColor, "NewBiome", 30);
                    var reward = BiomeView.Reward(content, lv);
                    if (reward != null) SideChips(new[] { reward }, "BiomeReward");
                    var w = content.Weather(lv);
                    if (w != null) SideChips(new[] { BiomeView.Boost(w), BiomeView.Weak(w) }, "Weather");
                }
                if (n.State == MapNode.Next)
                {
                    if (ring == null) SideText("NEXT", 26, Theme.AccentLight, "Tag", 32); // the ring's ribbon says NEXT
                    int longest = RunSystem.LongestRolls(_s.State, lv.Id);
                    if (longest > 0) SideText("best " + longest + " rolls", 22, Theme.TextDim, "Best", 28);
                }
                if (dark)
                {
                    long data = 0;
                    foreach (var r in lv.CompletionRewards) if (r.Id == Currencies.Data) data += (long)System.Math.Round(r.Amount * lv.RewardMultiplier);
                    SideText(prog.Cleared ? "cleared" : "+" + Fmt.Num(data) + " Data", 22, locked ? Theme.TextFaint : Theme.Premium, "Data", 28);
                }
                if (!locked && (n.State == MapNode.Cleared || prog.Feats.Exists(f => f)))
                {
                    string stars = "";
                    for (int i = 0; i < 3; i++) stars += i < prog.Feats.Count && prog.Feats[i] ? "★" : "☆";
                    SideText(stars, 30, Theme.Gold, "Stars", 34);
                }
                // milestone chest / bonus chest chip
                string marker = _mode == RunMode.Normal && content.Portal(lv.PortalId)?.Kind == PortalKind.Main ? MilestoneMarker(content, lv.Number) : null;
                if (marker != null)
                {
                    bool bonus = marker == "BONUS";
                    var chip = Ui.Chip(side, marker + (prog.Cleared ? " ✓" : ""), prog.Cleared ? Theme.PanelAlt : Theme.Hex(0x3B2A10),
                        prog.Cleared ? Theme.TextFaint : bonus ? Theme.Hex(0xFF9F43) : Theme.Cream, 22, 46, prog.Cleared ? Theme.Border : bonus ? Theme.Hex(0xFF9F43) : Theme.Gold, "Marker");
                    // the chapter chest's crate (open once taken) in front of the marker
                    var crateArt = Kit3Art.Get(ChestCrate(bonus, prog.Cleared));
                    if (crateArt != null)
                    {
                        var crate = Ui.Panel(chip, Color.white, "Crate");
                        crate.sprite = crateArt; crate.preserveAspect = true; crate.raycastTarget = false;
                        Ui.Size(crate, 58, 42, 0);
                        crate.transform.SetAsFirstSibling();
                        chip.GetComponent<HorizontalLayoutGroup>().spacing = 6;
                    }
                    chip.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                    chip.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
                    chip.anchorMin = chip.anchorMax = new Vector2(right ? 0 : 1, 1);
                    chip.pivot = new Vector2(right ? 0 : 1, 1);
                    chip.sizeDelta = new Vector2(0, 46);
                    chip.anchoredPosition = new Vector2(0, -y - 2);
                    y += 50;
                }
                // centre the side block's content vertically on the portal
                foreach (RectTransform c in side) c.anchoredPosition += new Vector2(0, -(d - y) / 2);
                if (ring != null) side.anchoredPosition += new Vector2(right ? 40 : -40, 0); // clear of the ribbon's tails
                return root;
            }

            /// <summary>
            /// The NEXT node's ring art over its window: scaled so the hole frames <see cref="NextHoleShare"/> of the node, the level
            /// number centred in the hole (under the ring), "NEXT" on the ribbon.
            /// </summary>
            private static void NextRing(RectTransform root, Sprite ring, float d, string number)
            {
                float px = ring.rect.width / NextRingW; // file px per spec px (a re-export at another size keeps the layout)
                float k = d * NextHoleShare / 2 / (NextRingHole * px);
                float w = ring.rect.width * k, h = ring.rect.height * k;
                var num = SliceKit.Chunky(root, number, (int)(d * 0.3f), Color.white, TextAnchor.MiddleCenter, "Number");
                var nrt = num.rectTransform;
                nrt.anchorMin = nrt.anchorMax = nrt.pivot = new Vector2(0.5f, 0.5f);
                nrt.sizeDelta = new Vector2(d * NextHoleShare, d * 0.4f);
                nrt.anchoredPosition = Vector2.zero;
                var img = Ui.Panel(root, Color.white, "NextRing");
                img.sprite = ring; img.raycastTarget = false;
                var rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.pivot = new Vector2(NextRingCx * px / ring.rect.width, 1 - NextRingCy * px / ring.rect.height);
                rt.sizeDelta = new Vector2(w, h);
                rt.anchoredPosition = Vector2.zero;
                var tag = SliceKit.Chunky(rt, "NEXT", (int)(d * 0.17f), Color.white, TextAnchor.MiddleCenter, "Tag");
                var trt = tag.rectTransform;
                trt.anchorMin = trt.anchorMax = new Vector2(NextRingCx * px / ring.rect.width, 1 - NextRibbonY * px / ring.rect.height);
                trt.pivot = new Vector2(0.5f, 0.5f);
                trt.sizeDelta = new Vector2(NextRibbonW * px * k, d * 0.22f);
                trt.anchoredPosition = Vector2.zero;
            }
        }

        // ---- The Loop (docs/design/looping-path-and-dark-side.md §2) ------------------------------------------------

        /// <summary>The Loop's tab: what it is, the keys, the stretch-by-stretch scaling (the card below enters it).</summary>
        private void LoopPanel(RectTransform body)
        {
            var t = Content.RunTuning;
            long keys = State.Wallet.Get(Currencies.LoopKeys);
            Part(body, "loop", K(keys, State.Counter(Requirements.MainLevelCounter), State.Counter("loop_depth_max")), b =>
            {
                var card = Ui.Card(b, Theme.Tint(Theme.Accent, 0.12f), Theme.Accent, Theme.RadiusCard, 24, 10);
                Ui.Display(card, "The Loop", Theme.FontTitle, Theme.Cream);
                Ui.Label(card, "One Loop Key takes the worm round the whole planet, starting at the strength of your highest level beaten. "
                    + "A boss waits at the far side and another back on the start. After each boss: push deeper — the worm keeps its HP, skills "
                    + "and coins, enemies grow ×" + t.LoopEnemyGrowth.ToString("0.#") + " — or return home with everything collected. A loss loses it all.",
                    Theme.FontSmall, Theme.Text);
                var rows = Ui.Column(card, 2, 0, null, "Stretches");
                for (int s = 1; s <= 5; s++)
                    KeyValue(rows, "Stretch " + s, "enemies ×" + RunSystem.LoopEnemyMult(Content, s - 1).ToString("0.##") + " · rewards ×" + RunSystem.LoopRewardMult(Content, s).ToString("0.#"));
                Ui.Label(card, "After " + t.LoopMaxPushes + " pushes the Loop dissolves. Keys: " + t.LoopKeysDaily + " in the last daily chest, "
                    + t.LoopKeysWeekly + " in the last weekly chest.", Theme.FontSmall, Theme.TextDim);
                KeyValue(card, "Loop Keys", keys.ToString(), keys > 0 ? Theme.Good : Theme.Bad);
            });
        }

        // ---- bottom level card ---------------------------------------------------------------------------------

        private void LevelCard(LevelDef level, RunMode mode)
        {
            if (Footer == null) return;
            if (level == null) { Part(Footer, "none", "", f => Note(f, "No level available.")); return; }
            var prog = RunSystem.Progress(State, Content, level.Id);
            var feats = new System.Text.StringBuilder();
            foreach (var f in prog.Feats) feats.Append(f ? '1' : '0');
            var cost = RunSystem.EntryCost(Content, level.Id, mode);
            string key = K(level.Id, mode, State.Run.Active != null, State.Counter("loop_depth_max"), State.Wallet.Get(Currencies.LoopKeys), feats.ToString(), RunSystem.IsLevelUnlocked(State, Content, level.Id, mode),
                mode == RunMode.Normal || Session.IsUnlocked(mode == RunMode.Overcharged ? Features.Overcharged : mode == RunMode.Loop ? Features.Loop : Features.DarkSide),
                cost.Amount, cost.Currency, State.Wallet.CanAfford(cost.Currency, cost.Amount));
            Part(Footer, "card", key, f => LevelCardBody(f, level, mode));
        }

        private void LevelCardBody(RectTransform footer, LevelDef level, RunMode mode)
        {
            var Footer = footer;
            var active = State.Run.Active;
            var portal = Content.Portal(level.PortalId);
            var prog = RunSystem.Progress(State, Content, level.Id);
            var head = Ui.Row(Footer, CardTitleH, 12);
            string name = LevelTitle(level);
            Ui.Display(head, name, 44, Theme.Text, TextAnchor.MiddleLeft, "LevelName").textWrappingMode = TextWrappingModes.NoWrap;
            var threat = Ui.Label(head, "Threat " + level.Threat + (mode == RunMode.Overcharged && portal != null ? " + " + portal.OverchargedThreatBonus : ""), Theme.FontSmall, Theme.TextDim, TextAnchor.MiddleRight);
            Ui.Size(threat, 220, -1, 0);
            // biome identity: [NEW BIOME] [×2 Ore] [Heat +25%] [Chill −50%] (an empty row keeps the card's height elsewhere)
            var chips = mode == RunMode.Normal || mode == RunMode.Overcharged ? BiomeView.ChipRow(Footer, Content, level, BiomeChipsH) : null;
            if (chips == null && mode == RunMode.DarkSide)
            {
                // the Dark Side: this player's three modifiers for this level (design §4.4: shown before the run)
                var mods = RunSystem.DarkSideModifierIds(State, Content, level.Id);
                var modRow = Ui.Label(Footer, string.Join("  ·  ", mods.ConvertAll(id => DarkSideModifiers.Get(id)?.Name ?? id)), Theme.FontSmall, Color.Lerp(DarkSideSwitch.Purple, Color.white, 0.35f), TextAnchor.MiddleLeft, "DarkModifiers");
                Ui.Size(modRow, -1, BiomeChipsH);
            }
            else if (chips == null) Ui.Size(Ui.Rect(Footer, "BiomeChips"), -1, BiomeChipsH);

            var goals = Ui.Column(Footer, 4, 0, null, "Goals");
            Ui.Size(goals, -1, 3 * GoalH + 8);
            if (mode == RunMode.Loop)
            {
                long deepest = State.Counter("loop_depth_max");
                Goal(goals, "Deepest Loop: " + deepest + (deepest == 1 ? " boss" : " bosses"), deepest > 0);
                Goal(goals, "Each push: enemies ×" + Content.RunTuning.LoopEnemyGrowth.ToString("0.#") + ", rewards up a step", false);
                Goal(goals, "A loss loses it all: go home in time", false);
            }
            else
            {
                string[] feats = { "Clear the level", "Finish with ≥ " + level.FeatHpPct + "% HP", "Beat the boss within " + level.FeatBossRounds + " rounds" };
                for (int i = 0; i < 3; i++) Goal(goals, feats[i], i < prog.Feats.Count && prog.Feats[i]);
            }

            var row = Ui.Row(Footer, StartH, 14);
            Ui.Button(row, "i", () => LevelModal(portal, level, mode), Theme.Button, 124, StartH, portal != null, Theme.FontTitle).name = "LevelDetails";
            if (active != null)
            {
                Ui.Button(row, "CONTINUE RUN", () => App.Router.Push(new RunScreen()), Theme.Accent, -1, StartH, true, 52).name = "StartRun";
                return;
            }
            var cost = RunSystem.EntryCost(Content, level.Id, mode);
            bool unlocked = RunSystem.IsLevelUnlocked(State, Content, level.Id, mode);
            bool gateOpen = mode == RunMode.Normal || Session.IsUnlocked(mode == RunMode.Overcharged ? Features.Overcharged : mode == RunMode.Loop ? Features.Loop : Features.DarkSide);
            var start = Ui.Button(row, unlocked ? (mode == RunMode.Loop ? "ENTER THE LOOP" : "START RUN") : "LOCKED", () => Start(portal, level, mode, cost),
                unlocked ? Theme.Accent : Theme.Button, -1, StartH, unlocked && gateOpen && portal != null, 52);
            start.name = "StartRun";
            var label = start.GetComponentInChildren<TMP_Text>();
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.rectTransform.offsetMin = new Vector2(40, label.rectTransform.offsetMin.y);
            bool afford = State.Wallet.CanAfford(cost.Currency, cost.Amount);
            var costChip = Ui.Chip(label.transform.parent, Fmt.Pay(cost.Amount, cost.Currency),
                new Color(0.16f, 0.07f, 0f, 0.16f), afford ? Theme.OnAccent : Theme.Bad, 28, 80, null, "Cost");
            costChip.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            costChip.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            costChip.anchorMin = costChip.anchorMax = new Vector2(1, 0.5f);
            costChip.pivot = new Vector2(1, 0.5f);
            costChip.sizeDelta = new Vector2(0, 80);
            costChip.anchoredPosition = new Vector2(-16, 0);
            if (!unlocked) costChip.gameObject.SetActive(false);
        }

        private static void Goal(Transform parent, string text, bool done)
        {
            var row = Ui.Row(parent, GoalH - 4, 14);
            var pip = Ui.Label(row, done ? "★" : "○", 34, done ? Theme.Gold : Theme.TextFaint, TextAnchor.MiddleCenter, "Pip");
            Ui.Size(pip, 44, -1, 0);
            Ui.Label(row, text, Theme.FontSmall, done ? Theme.Text : Theme.TextDim, TextAnchor.MiddleLeft, "Goal");
        }

        /// <summary>Full level details (threat, boss, dice, modifiers, feats, rewards, milestone chest) with a start button.</summary>
        public void LevelModal(PortalDef portal, LevelDef level, RunMode mode)
        {
            var cost = RunSystem.EntryCost(Content, level.Id, mode);
            var prog = RunSystem.Progress(State, Content, level.Id);
            var boss = level.BossId != null && Content.RunBosses.TryGetValue(level.BossId, out var bd) ? bd : null;
            bool unlocked = RunSystem.IsLevelUnlocked(State, Content, level.Id, mode);
            string title = LevelTitle(level); // "55. Gas Giant"
            Modal(title, b =>
            {
                KeyValue(b, "Threat", level.Threat + (mode == RunMode.Overcharged ? " + " + portal.OverchargedThreatBonus : ""));
                if (!string.IsNullOrEmpty(level.Biome))
                {
                    KeyValue(b, "Biome", level.Name + (level.BiomeDebut ? " (new)" : ""));
                    BiomeView.ChipRow(b, Content, level, BiomeChipsH, false); // 2× [Ore]  +25% [Heat] Dmg  −50% [Chill] Dmg
                }
                KeyValue(b, "Boss", boss?.Name ?? "—", Theme.ValenceColor(Valence.Boss));
                KeyValue(b, "Dice", DiceText(level));
                KeyValue(b, "Entry", Fmt.Pay(cost.Amount, cost.Currency), State.Wallet.CanAfford(cost.Currency, cost.Amount) ? Theme.Text : Theme.Bad);
                if (!string.IsNullOrEmpty(level.Modifiers?.Text)) Ui.Label(b, level.Modifiers.Text, Theme.FontSmall, Theme.Warn);
                if (mode == RunMode.DarkSide)
                    foreach (var id in RunSystem.DarkSideModifierIds(State, Content, level.Id))
                    {
                        var m = DarkSideModifiers.Get(id);
                        if (m != null) Ui.Label(b, m.Name + ": " + m.Effect, Theme.FontSmall, Color.Lerp(DarkSideSwitch.Purple, Color.white, 0.35f), TextAnchor.MiddleLeft, "DarkModifier:" + id);
                    }
                if (mode != RunMode.Loop)
                {
                    string[] feats = { "Clear the level", "Finish with ≥ " + level.FeatHpPct + "% HP", "Beat the boss within " + level.FeatBossRounds + " rounds" };
                    for (int i = 0; i < 3; i++)
                        Ui.Label(b, (i < prog.Feats.Count && prog.Feats[i] ? "★ " : "☆ ") + feats[i], Theme.FontSmall, i < prog.Feats.Count && prog.Feats[i] ? Theme.Good : Theme.TextDim);
                }
                // completion rewards once the level has been played (P3: "Completion: —" before)
                string completion = level.CompletionRewards.Count > 0 && (prog.Cleared || prog.Feats.Exists(f => f)) ? Fmt.Rewards(level.CompletionRewards, Content, State, Now) : null;
                if (!string.IsNullOrEmpty(completion) && completion != "—") Note(b, "Completion: " + completion);
                if (!unlocked) Ui.Label(b, LockedReason(level, mode), Theme.FontSmall, Theme.Bad, TextAnchor.MiddleCenter, "LockedReason");
                string marker = mode == RunMode.Normal && portal.Kind == PortalKind.Main ? MilestoneMarker(Content, level.Number) : null;
                if (marker != null && level.FirstClearRewards.Count > 0)
                    Ui.Label(b, (marker == "BONUS" ? "Bonus chest" : "Milestone chest") + " (first clear" + (prog.Cleared ? ", claimed" : "") + "): "
                                + Fmt.Rewards(level.FirstClearRewards, Content, State, Now), Theme.FontSmall, prog.Cleared ? Theme.TextDim : Theme.Premium);
                if (State.Run.Active != null) Ui.Label(b, "Finish or abandon your current run first.", Theme.FontSmall, Theme.Bad);
            },
            unlocked ? new[] { new ModalButton("Cancel", null),
                new ModalButton("Start (" + Fmt.Pay(cost.Amount, cost.Currency) + ")", () => Start(portal, level, mode, cost), Theme.Accent) } : new[] { new ModalButton("Close", null) });
        }

        /// <summary>"2 dice · 45 rolls" (P3: was "2d6").</summary>
        public static string DiceText(LevelDef level) => level.Dice + (level.Dice == 1 ? " die" : " dice") + " · " + level.MaxRolls + " rolls";

        /// <summary>Why a level cannot be started yet: "Clear level 9 first".</summary>
        public string LockedReason(LevelDef level, RunMode mode)
        {
            long n = level.Number > 0 ? level.Number : level.Index;
            if (mode == RunMode.Normal && n > 1) return "Clear level " + LevelNum(n - 1) + " first";
            if (mode == RunMode.Overcharged) return "Clear it normally first";
            return "Locked";
        }

        private void Start(PortalDef portal, LevelDef level, RunMode mode, Cost cost)
        {
            if (!State.Wallet.CanAfford(cost.Currency, cost.Amount) && cost.Currency == Currencies.Stamina)
            {
                StaminaModal.Show(this, App);
                return;
            }
            SignaturePick.StartRun(App, new RunStart { PortalId = portal.Id, LevelId = level.Id, Mode = mode }, r => { if (r.Ok) App.Router.Push(new RunScreen()); });
        }
    }

    /// <summary>Stamina refill options (daily free, ad, Diamonds with a rising price).</summary>
    public static class StaminaModal
    {
        public static void Show(UiScreen owner, ClientApp app)
        {
            var s = app.Session;
            var info = EconomySystem.GetStaminaRefillInfo(s.State, s.Content, s.NowMs);
            Ui.Modal(app.ModalLayer, "Refill stamina", b =>
            {
                Ui.Display(b, "+" + info.Amount + " Stamina per refill", Theme.FontLarge, Theme.CurrencyColor(Currencies.Stamina), TextAnchor.MiddleCenter);
                Ui.Button(b, "Daily free (" + info.FreeRefillsLeft + " left)", () => s.Run(new BuyStamina { Method = StaminaRefillMethod.DailyFree }), Theme.Good, -1, Theme.ButtonHeight, info.FreeRefillsLeft > 0);
                Ui.Button(b, (info.AdsInstant ? "Instant (No Ads)" : "Watch ad") + " (" + info.AdRefillsLeft + " left)", () => s.Ads.Show("stamina_refill", ad =>
                {
                    if (ad.Ok) s.Run(new BuyStamina { Method = StaminaRefillMethod.Ad, AdToken = ad.Value });
                }), Theme.Button, -1, Theme.ButtonHeight, info.AdRefillsLeft > 0);
                Ui.Button(b, info.NextDiamondPrice < 0 ? "Diamond refills used up" : Fmt.Pay(info.NextDiamondPrice, Currencies.Diamonds) + " (" + info.DiamondRefillsLeft + " left)",
                    () => s.Run(new BuyStamina { Method = StaminaRefillMethod.Diamonds }), Theme.Premium, -1, Theme.ButtonHeight,
                    info.NextDiamondPrice >= 0 && s.State.Wallet.CanAfford(Currencies.Diamonds, info.NextDiamondPrice));
            }, new ModalButton("Close", null));
        }
    }
}
