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
    /// The whole laboratory as one research tree (L1). Rows = dependency depth (a node sits one row below its deepest
    /// prerequisite, across branches); columns = one lane per branch (offense, defense, vitality, elements, command),
    /// each lane as wide as its fullest row. Nodes snap to a grid, so the gaps between grid columns and rows are free
    /// channels for the connecting lines. Inside a lane, rows are ordered by the barycentre of their prerequisites and
    /// dependants (a few sweeps) to cut crossings. Coordinates: top-left origin, y down, in UI units.
    /// </summary>
    public sealed class LabTreeLayout
    {
        public const float NodeWidth = 370, NodeHeight = 236, ColGap = 40, RowGap = 96, LaneGap = 56, HeaderHeight = 150, Margin = 28;
        public float Width, Height;
        public readonly Dictionary<string, Rect> Nodes = new Dictionary<string, Rect>();
        /// <summary>Dependency depth per node (0 = no prerequisites).</summary>
        public readonly Dictionary<string, int> Depth = new Dictionary<string, int>();
        /// <summary>Lane per branch: x range in the tree (header + background).</summary>
        public readonly Dictionary<string, Rect> Lanes = new Dictionary<string, Rect>();
        /// <summary>Every prerequisite edge (from prerequisite to node), across branches too.</summary>
        public readonly List<KeyValuePair<string, string>> Edges = new List<KeyValuePair<string, string>>();

        private static readonly string[] BranchOrder = { "offense", "defense", "vitality", "elements", "command" };

        /// <summary>Branches in the GDD order (offense, defense, vitality, elements, command), unknown ones after them (no package lane: signatures unlock by level).</summary>
        public static List<string> Branches(ContentDb c)
        {
            var list = new List<string>();
            foreach (var b in BranchOrder)
                foreach (var d in c.LabResearch.Values) if (d.Branch == b) { list.Add(b); break; }
            foreach (var d in SortedDefs(c)) if (!list.Contains(d.Branch)) list.Add(d.Branch);
            return list;
        }

        private static List<LabResearchDef> SortedDefs(ContentDb c)
        {
            var list = new List<LabResearchDef>(c.LabResearch.Values);
            list.Sort((a, b) => a.Tier != b.Tier ? a.Tier.CompareTo(b.Tier) : string.CompareOrdinal(a.Id, b.Id));
            return list;
        }

        private static int DepthOf(ContentDb c, string id, Dictionary<string, int> memo, HashSet<string> visiting)
        {
            if (memo.TryGetValue(id, out int d)) return d;
            var def = c.LabNode(id);
            int depth = 0;
            if (def != null && visiting.Add(id))
            {
                foreach (var r in def.Requires)
                    if (c.LabNode(r.ResearchId) != null) depth = Mathf.Max(depth, DepthOf(c, r.ResearchId, memo, visiting) + 1);
                visiting.Remove(id);
            }
            memo[id] = depth;
            return depth;
        }

        public static LabTreeLayout Build(ContentDb c)
        {
            var layout = new LabTreeLayout();
            var defs = SortedDefs(c);
            var visiting = new HashSet<string>();
            foreach (var d in defs) DepthOf(c, d.Id, layout.Depth, visiting);
            foreach (var d in defs)
                foreach (var r in d.Requires)
                    if (c.LabNode(r.ResearchId) != null) layout.Edges.Add(new KeyValuePair<string, string>(r.ResearchId, d.Id));

            // cells: branch × depth
            var branches = Branches(c);
            int maxDepth = 0;
            var cells = new Dictionary<string, Dictionary<int, List<string>>>();
            foreach (var b in branches) cells[b] = new Dictionary<int, List<string>>();
            foreach (var d in defs)
            {
                int dep = layout.Depth[d.Id];
                maxDepth = Mathf.Max(maxDepth, dep);
                var lane = cells[d.Branch];
                if (!lane.TryGetValue(dep, out var l)) lane[dep] = l = new List<string>();
                l.Add(d.Id);
            }

            // lanes: as wide as their fullest cell
            var laneX = new Dictionary<string, float>();
            var laneCols = new Dictionary<string, int>();
            float x = Margin;
            foreach (var b in branches)
            {
                int cols = 1;
                foreach (var l in cells[b].Values) cols = Mathf.Max(cols, l.Count);
                laneCols[b] = cols;
                laneX[b] = x;
                float w = cols * NodeWidth + (cols - 1) * ColGap;
                layout.Lanes[b] = new Rect(x - LaneGap / 2 + 4, 0, w + LaneGap - 8, 0);
                x += w + LaneGap;
            }
            layout.Width = x - LaneGap + Margin;
            layout.Height = HeaderHeight + (maxDepth + 1) * NodeHeight + maxDepth * RowGap + Margin;
            foreach (var b in branches) { var r = layout.Lanes[b]; r.height = layout.Height; layout.Lanes[b] = r; }

            // place: cells centred on the lane's grid columns, then barycentre sweeps (down by prerequisites, up by dependants)
            var parents = new Dictionary<string, List<string>>();
            var children = new Dictionary<string, List<string>>();
            foreach (var d in defs) { parents[d.Id] = new List<string>(); children[d.Id] = new List<string>(); }
            foreach (var e in layout.Edges) { parents[e.Value].Add(e.Key); children[e.Key].Add(e.Value); }
            void Place()
            {
                foreach (var b in branches)
                    foreach (var kv in cells[b])
                    {
                        int offset = (laneCols[b] - kv.Value.Count) / 2;
                        for (int i = 0; i < kv.Value.Count; i++)
                            layout.Nodes[kv.Value[i]] = new Rect(laneX[b] + (offset + i) * (NodeWidth + ColGap),
                                HeaderHeight + kv.Key * (NodeHeight + RowGap), NodeWidth, NodeHeight);
                    }
            }
            Place();
            for (int sweep = 0; sweep < 4; sweep++)
            {
                var by = sweep % 2 == 0 ? parents : children;
                foreach (var b in branches)
                    foreach (var kv in cells[b])
                    {
                        var key = new Dictionary<string, float>();
                        foreach (var id in kv.Value)
                        {
                            float sum = 0; int n = 0;
                            foreach (var o in by[id]) { sum += layout.Nodes[o].center.x; n++; }
                            key[id] = n > 0 ? sum / n : layout.Nodes[id].center.x;
                        }
                        kv.Value.Sort((p, q) => key[p] != key[q] ? key[p].CompareTo(key[q]) : string.CompareOrdinal(p, q));
                    }
                Place();
            }
            return layout;
        }

        /// <summary>
        /// The connecting line from <paramref name="from"/> to <paramref name="to"/> as points: straight down through the row gap
        /// for neighbouring rows; else down into the prerequisite's row gap, across to the free column channel left of the
        /// node, down that channel to the node's row gap, across and down into the node. <paramref name="lane"/> shifts
        /// parallel lines apart a little.
        /// </summary>
        public List<Vector2> Route(string from, string to, float lane = 0)
        {
            var a = Nodes[from]; var b = Nodes[to];
            var pts = new List<Vector2>();
            var start = new Vector2(a.center.x + lane, a.yMax);
            var end = new Vector2(b.center.x + lane, b.yMin);
            float gapBelowA = a.yMax + RowGap / 2 + lane;
            float gapAboveB = b.yMin - RowGap / 2 + lane;
            pts.Add(start);
            if (b.yMin - a.yMax <= RowGap + 1)
            {
                pts.Add(new Vector2(start.x, gapBelowA));
                pts.Add(new Vector2(end.x, gapBelowA));
            }
            else
            {
                float channel = b.xMin - ColGap / 2 + lane * 0.5f;
                pts.Add(new Vector2(start.x, gapBelowA));
                pts.Add(new Vector2(channel, gapBelowA));
                pts.Add(new Vector2(channel, gapAboveB));
                pts.Add(new Vector2(end.x, gapAboveB));
            }
            pts.Add(end);
            return pts;
        }
    }

    /// <summary>Research state of one laboratory node, as the tree draws it.</summary>
    public enum LabNodeState { Locked, Available, Researching, Researched, Maxed }

    /// <summary>
    /// Laboratory (L1): header (Data, slots, building), active research slots (timers, speed-ups,
    /// collect) and the whole research tree in a pannable view (both directions) over the lab wall, dimmed (owner review
    /// 2026-11-29: "noisy, background too stark"). Each branch lane has its ribbon (Offense red, Defense blue, Vitality pink,
    /// Elements green, Command purple). Nodes are kit v3 cards, large and readable without shortcuts: a kit icon in a hexagon, the
    /// full name, the next effect in words and a state line ("Locked", "Available · Level 0/5 · 10 Data", "Researching" + timer, "Researched",
    /// "Maxed"); the frame says the state too (locked: dark plain; available: blue with a gold glow; researching: blue with a purple
    /// pulse and progress; researched / maxed: steel with a green / gold check). Lines connect every prerequisite (gold = all
    /// needed, thin = any one; outlined, dim until met). Tapping a node opens its detail (effect now/next, requirement rows,
    /// Research with a disabled reason, timer controls, draft-pool toggle).
    /// </summary>
    public sealed class LaboratoryScreen : UiScreen
    {
        public const float ViewportHeight = 1500;
        private int _mode; // 0 = Tree, 1 = Status
        private static readonly Color StatColor = Theme.Hex(0x3E5C76);
        private Vector2 _pan;
        private bool _panSet;
        private string _pendingDone;

        public override string Title => "Laboratory";

        /// <summary>No top header: the graph owns the screen; the bottom bar has the back button and the two mode chips.</summary>
        public override float HeaderHeight => 0;
        public override float FooterHeight => 136;

        /// <summary>G1 T35: a collected research pops its node in the tree.</summary>
        public override bool OnFeedback(GameEvent e)
        {
            if (e.Type != "lab_collected" || e.Args.Count < 1) return false;
            PlayResearchDone(e.Args[0]);
            return true;
        }
        public override string[] IntroFeatures => new[] { Features.Laboratory };

        /// <summary>Last built layout (tests).</summary>
        public LabTreeLayout Layout { get; private set; }
        /// <summary>The tree's pan view (tests).</summary>
        public ScrollRect TreeScroll { get; private set; }

        private readonly Dictionary<string, RectTransform> _nodes = new Dictionary<string, RectTransform>();
        private readonly Dictionary<string, RectTransform> _hexes = new Dictionary<string, RectTransform>();
        public const float HexSize = 112;

        /// <summary>In place: header, active slots, tree lanes / edges and every node are keyed parts.</summary>
        protected override bool InPlace => true;

        protected override void Build(RectTransform body)
        {
            BuildBottomBar();
            Part(body, "ribbon", "", b => Kit.Ribbon(b, "Laboratory", new Color32(0x5A, 0x4A, 0x9C, 255), 76));
            Part(body, "header", HeaderKey(_mode == 1), b => Header(b, _mode == 1));
            ActiveSlots(body);
            if (Content.LabResearch.Count == 0) { Part(body, "empty", "", b => Note(b, "No research available.")); return; }
            if (_mode == 1)
            {
                Part(body, "legend", "", Legend);
                var progress = new System.Text.StringBuilder();
                foreach (var br in LabTreeLayout.Branches(Content)) progress.Append(BranchProgress(br)).Append(',');
                Part(body, "status", progress.ToString(), StatusDetails);
                return;
            }
            Tree(body);
            if (_pendingDone != null) { var id = _pendingDone; _pendingDone = null; PlayResearchDone(id); }
        }

        /// <summary>Bottom bar: the back button and the two mode chips (the tree, the status page).</summary>
        private void BuildBottomBar()
        {
            if (Footer == null) return;
            Part(Footer, "bar", K(_mode), f =>
            {
                var row = Ui.Row(f, 96, 14, null, 0, "BottomBar");
                var back = Kit.BackButton(row, BackLabel, OnBack);
                Ui.Size(back, 96, 96, 0, 0);
                var chips = Kit.TabChips(row, new[] { "Tree", "Status" }, _mode, i => { _mode = i; Refresh(); }, 84);
                Ui.Size(chips.Buttons[0].transform.parent, -1, 84, 1);
            });
        }

        /// <summary>Pans the tree to a branch's lane ("offense", "defense" …; tests and deep links).</summary>
        public void ShowBranch(string branch)
        {
            var layout = Layout ?? LabTreeLayout.Build(Content);
            if (!layout.Lanes.TryGetValue(branch, out var lane)) return;
            _pan = new Vector2(-Mathf.Max(0, lane.x - LabTreeLayout.Margin), 0);
            _panSet = true;
            Refresh();
        }

        /// <summary>The node's state for the tree.</summary>
        public static LabNodeState NodeState(GameState s, ContentDb c, LabResearchDef def)
        {
            var e = LaboratorySystem.Entry(s, def.Id);
            if (e.ResearchingLevel > 0) return LabNodeState.Researching;
            if (e.Level >= def.Levels.Count) return LabNodeState.Maxed;
            if (e.Level > 0) return LabNodeState.Researched;
            return LaboratorySystem.PrerequisitesMet(s, c, def) ? LabNodeState.Available : LabNodeState.Locked;
        }

        // ---- header and slots ----------------------------------------------------------------------

        /// <summary>Everything the header shows except the Data balance (a live chip).</summary>
        private string HeaderKey(bool full)
        {
            var st = BuildingStatus(State, Content, out bool active);
            return K(full, LaboratorySystem.Slots(State, Content), LaboratorySystem.Running(State), st, active,
                full ? K(CitySystem.ResearchSpeedPct(State, Content), LaboratorySystem.ActiveSkillIds(State, Content).Count) : "");
        }

        private void Header(RectTransform body, bool full)
        {
            var card = Kit.Card(body, KitTone.Raised, 20, 8, "LabStatus");
            int slots = LaboratorySystem.Slots(State, Content), running = LaboratorySystem.Running(State);
            var top = Ui.Row(card, 64, 14, null, 0, "StatusRow");
            LiveCurrencyChip(top, Currencies.Data, () => App.Bar.ShowCurrency(Currencies.Data), "DataChip");
            Kit.Pill(top, "Slots " + running + "/" + slots, running >= slots ? Theme.Warn : Theme.Good, Theme.OnAccent, "SlotsPill", 44);
            Ui.Spacer(top);
            // research cost by node (owner 2026-11-30): deeper nodes and higher levels cost more Data and time
            KeyValue(card, "Research", running >= slots ? "all slots busy" : "deeper nodes and higher levels cost more", Theme.Text).name = "NextResearch";
            if (full) KeyValue(card, "Slots", running + "/" + slots + " busy · speed +" + Fmt.Pct(CitySystem.ResearchSpeedPct(State, Content)) + " · draft skills " + LaboratorySystem.ActiveSkillIds(State, Content).Count);
            var st = BuildingStatus(State, Content, out bool active);
            Ui.Label(card, st, Theme.FontSmall, active ? Theme.Good : Theme.Warn).name = "LabBuilding";
        }

        private void StatusDetails(RectTransform body)
        {
            var card = Kit.Card(body, KitTone.Card, 20, 8, "BranchProgress");
            foreach (var b in LabTreeLayout.Branches(Content))
            {
                var row = Ui.Row(card, 56, 12, null, 0, "Branch:" + b);
                Ui.Label(row, LaneName(b), Theme.FontNormal, Theme.Gold);
                Kit.LevelBadge(row, BranchProgress(b), Color.white, 40);
            }
        }

        /// <summary>
        /// The Laboratory building (City): research is locked until it is placed; its slots (1, +1 at 5★ and 10★) need an alien
        /// working in it; its levels speed research up.
        /// </summary>
        public static string BuildingStatus(GameState s, ContentDb c, out bool active)
        {
            active = false;
            var def = c.Blueprint(ContentDb.LaboratoryId);
            if (def == null) return "No Laboratory building in this content.";
            if (CitySystem.Owned(s, def.Id) == null) return def.Name + " (" + def.Rarity + " blueprint): not owned — research is locked until it is built.";
            var b = CitySystem.Laboratory(s);
            if (b == null) return def.Name + ": build it in the City to research.";
            if (!CitySystem.IsActive(s, c, b)) return def.Name + ": needs an alien worker (no research slots while empty).";
            active = true;
            return def.Name + ": " + CitySystem.ResearchSlots(s, c) + " research slot(s) (+1 at 5★ and 10★) · Lv " + b.Level + " speed +" + Fmt.Pct(CitySystem.ResearchSpeedPct(s, c)) + ".";
        }

        private void ActiveSlots(RectTransform body)
        {
            var ids = new List<string>(State.Lab.Entries.Keys);
            ids.Sort(string.CompareOrdinal);
            foreach (var id in ids)
            {
                var e = State.Lab.Entries[id];
                if (e.ResearchingLevel <= 0) continue;
                var def = Content.LabNode(id);
                bool ready = Now >= LaboratorySystem.ReadyAtMs(State, id);
                Part(body, "active:" + id, K(e.ResearchingLevel, e.InAnnex, ready, TimerKey(ready ? null : e.TimerId)), b =>
                {
                    var card = Card(b, Color.Lerp(NodeColor(def), Theme.Panel, 0.78f), 6);
                    card.name = "ActiveResearch:" + id;
                    Ui.Label(card, (def?.Name ?? id) + " → Lv " + e.ResearchingLevel + "  <size=22>" + (e.InAnnex ? "Annex slot" : "Main slot") + "</size>", Theme.FontNormal);
                    if (!ready && e.TimerId != null) TimerControls(card, e.TimerId, "Researching");
                    Ui.Button(card, ready ? "Collect" : "Researching…", () => Collect(id), Theme.Good, -1, 76, ready).name = "Collect:" + id;
                });
            }
        }

        private void Collect(string id) => Run(new LabCollect { ResearchId = id }, r => { if (r == null || r.Ok) { _pendingDone = id; Refresh(); } });

        // ---- tree ----------------------------------------------------------------------------------

        private Color NodeColor(LabResearchDef def)
        {
            if (def == null) return Theme.Panel;
            if (def.Kind == LabNodeKind.Stat) return StatColor;
            var sk = def.Levels.Count > 0 ? Content.Skill(def.Levels[0].SkillId) : null;
            return Theme.FamilyColor(sk?.Family ?? SkillFamily.None);
        }

        private static string LaneName(string branch) => Fmt.Humanize(branch);

        /// <summary>The scrim over the lab wall: deep navy, so the tree reads first.</summary>
        public static readonly Color Scrim = new Color(0.05f, 0.04f, 0.13f, 0.74f);

        /// <summary>A branch's ribbon colour (01 ribbon_&lt;colour&gt;): Offense red, Defense blue, Vitality pink, Elements green, Command purple.</summary>
        public static string LaneRibbon(string branch)
        {
            switch (branch)
            {
                case "offense": return "red";
                case "defense": return "blue";
                case "vitality": return "pink";
                case "elements": return "green";
                case "command": return "purple";
                default: return "cyan";
            }
        }

        private string BranchProgress(string branch)
        {
            int have = 0, max = 0;
            foreach (var d in Content.LabResearch.Values)
            {
                if (d.Branch != branch) continue;
                max += d.Levels.Count;
                have += LaboratorySystem.Entry(State, d.Id).Level;
            }
            return have + "/" + max;
        }

        private void Tree(RectTransform body)
        {
            var layout = LabTreeLayout.Build(Content);
            Layout = layout;
            if (!Refreshing) { _nodes.Clear(); _hexes.Clear(); } // kept nodes keep their entries on a refresh

            // the pan view: a fixed-height window, the tree scrolls both ways inside it
            var view = Part(body, "tree", K(layout.Width, layout.Height), b =>
            {
                var v = Kit.Surface(b, Theme.Hex(0x2A2250), Theme.RadiusCard, Theme.Border, name: "LabTree");
                Ui.Size(v, -1, ViewportHeight);
                var wall = Kit.CoverArt(v, "backdrop_lab"); // the lab wall behind the scrolling tree, calmed by a deep scrim
                if (wall != null) wall.color = new Color(0.62f, 0.6f, 0.78f, 1);
                var scrim = Ui.Panel(v.transform, Scrim, "Scrim");
                scrim.raycastTarget = false;
                scrim.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                Ui.Stretch(scrim.rectTransform);
                scrim.transform.SetSiblingIndex(wall != null ? 1 : 0);
                v.gameObject.AddComponent<RectMask2D>();
                var c = Ui.Rect(v.transform, "TreeCanvas");
                c.anchorMin = c.anchorMax = new Vector2(0, 1);
                c.pivot = new Vector2(0, 1);
                c.sizeDelta = new Vector2(layout.Width, layout.Height);
                var sr = v.gameObject.AddComponent<ScrollRect>();
                sr.content = c; sr.viewport = v.rectTransform;
                sr.horizontal = true; sr.vertical = true;
                sr.movementType = ScrollRect.MovementType.Clamped;
                sr.inertia = true; sr.scrollSensitivity = 40;
                c.anchoredPosition = _panSet ? _pan : Vector2.zero;
                sr.onValueChanged.AddListener(_ => { _pan = c.anchoredPosition; _panSet = true; });
            });
            TreeScroll = view.GetComponent<ScrollRect>();
            var canvas = (RectTransform)view.Find("TreeCanvas");
            if (_panSet && canvas.anchoredPosition != _pan) canvas.anchoredPosition = _pan; // ShowBranch on a kept tree

            // lanes: faint stripe + header with the branch's progress
            var lanesKey = new System.Text.StringBuilder();
            foreach (var kv in layout.Lanes) lanesKey.Append(kv.Key).Append(BranchProgress(kv.Key)).Append(',');
            Part(canvas, "lanes", lanesKey.ToString(), cv =>
            {
                int li = 0;
                foreach (var kv in layout.Lanes)
                {
                    var stripe = Ui.Panel(cv, new Color(1, 1, 1, li++ % 2 == 0 ? 0.035f : 0.015f), "Lane:" + kv.Key);
                    stripe.raycastTarget = false;
                    Place(stripe.rectTransform, kv.Value);
                    // the branch on its ribbon (01 ribbon_<colour>), its progress beside it in plain words
                    var ribbon = KitShop.Tag(stripe.transform, LaneRibbon(kv.Key), LaneName(kv.Key), 330, 139, "LaneHeader");
                    ribbon.anchorMin = ribbon.anchorMax = new Vector2(0.5f, 1); ribbon.pivot = new Vector2(1, 1);
                    ribbon.sizeDelta = new Vector2(330, 139); ribbon.anchoredPosition = new Vector2(40, -6); // the ribbon's aspect (2.4:1)
                    var prog = Ui.Display(stripe.transform, BranchProgress(kv.Key) + " levels", 28, Theme.Cream, TextAnchor.MiddleLeft, "LaneProgress");
                    var prt = prog.rectTransform;
                    prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 1); prt.pivot = new Vector2(0, 1);
                    prt.sizeDelta = new Vector2(260, 80); prt.anchoredPosition = new Vector2(52, -36);
                }
            });

            // lines first (under the nodes); their colour shows which prerequisites are met
            var edgesKey = new System.Text.StringBuilder();
            foreach (var e in layout.Edges) edgesKey.Append(LaboratorySystem.Entry(State, e.Key).Level >= RequiredLevel(Content.LabNode(e.Value), e.Key) ? '1' : '0');
            Part(canvas, "edges", edgesKey.ToString(), cv => Edges(cv, layout));
            foreach (var kv in layout.Nodes)
            {
                var def = Content.LabNode(kv.Key);
                var r = kv.Value;
                Part(canvas, "node:" + kv.Key, NodeKey(def), cv => Node(cv, def, r));
            }
        }

        /// <summary>Everything a tree node shows (its part key).</summary>
        private string NodeKey(LabResearchDef def)
        {
            var e = LaboratorySystem.Entry(State, def.Id);
            return K(NodeState(State, Content, def), e.Level, e.TimerId, FaceLine(def), CostLine(def));
        }

        private void Edges(RectTransform canvas, LabTreeLayout layout)
        {
            var lines = Ui.Rect(canvas, "Edges");
            lines.anchorMin = lines.anchorMax = new Vector2(0, 1); lines.pivot = new Vector2(0, 1);
            lines.sizeDelta = new Vector2(layout.Width, layout.Height);
            var fanIn = new Dictionary<string, int>();
            foreach (var e in layout.Edges)
            {
                var def = Content.LabNode(e.Value);
                fanIn.TryGetValue(e.Value, out int k);
                fanIn[e.Value] = k + 1;
                int n = def.Requires.Count;
                float lane = n <= 1 ? 0 : (k - (n - 1) / 2f) * 7f;
                bool met = LaboratorySystem.Entry(State, e.Key).Level >= RequiredLevel(def, e.Key);
                var col = def.RequireAll ? Theme.Gold : Theme.Cream;
                col = met ? col : new Color(0.55f, 0.58f, 0.75f, 0.75f);
                var edge = Ui.Rect(lines, "Edge:" + e.Key + ">" + e.Value);
                edge.anchorMin = edge.anchorMax = new Vector2(0, 1); edge.pivot = new Vector2(0, 1);
                edge.sizeDelta = Vector2.zero;
                float thick = def.RequireAll ? 8 : 5;
                var route = layout.Route(e.Key, e.Value, lane);
                Polyline(edge, route, EdgeOutline, thick + 6); // a dark outline, so a line reads on every part of the wall
                Polyline(edge, route, col, thick);
                var tip = layout.Nodes[e.Value];
                float tipSize = def.RequireAll ? 22 : 18;
                var rim = Ui.Dot(edge, EdgeOutline, tipSize + 6, "TipRim");
                rim.rectTransform.anchorMin = rim.rectTransform.anchorMax = new Vector2(0, 1);
                rim.rectTransform.sizeDelta = Vector2.one * (tipSize + 6);
                rim.rectTransform.anchoredPosition = new Vector2(tip.center.x + lane, -tip.yMin);
                var dot = Ui.Dot(edge, col, tipSize, "Tip");
                dot.rectTransform.anchorMin = dot.rectTransform.anchorMax = new Vector2(0, 1);
                dot.rectTransform.sizeDelta = Vector2.one * tipSize;
                dot.rectTransform.anchoredPosition = new Vector2(tip.center.x + lane, -tip.yMin);
            }
        }

        /// <summary>The dark rim under every connector line.</summary>
        public static readonly Color EdgeOutline = new Color(0.04f, 0.03f, 0.1f, 0.85f);

        private static void Place(RectTransform rt, Rect r)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(r.x, -r.y);
            rt.sizeDelta = new Vector2(r.width, r.height);
        }

        private static void Polyline(RectTransform parent, List<Vector2> pts, Color color, float thickness)
        {
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                var a = pts[i]; var b = pts[i + 1];
                var img = Ui.Panel(parent, color, "Segment");
                img.raycastTarget = false;
                var rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
                rt.pivot = new Vector2(0.5f, 0.5f);
                // axis-aligned segments, extended by half the thickness so corners join
                float x0 = Mathf.Min(a.x, b.x), x1 = Mathf.Max(a.x, b.x), y0 = Mathf.Min(a.y, b.y), y1 = Mathf.Max(a.y, b.y);
                rt.sizeDelta = new Vector2(x1 - x0 + thickness, y1 - y0 + thickness);
                rt.anchoredPosition = new Vector2((x0 + x1) / 2, -(y0 + y1) / 2);
            }
        }

        private static int RequiredLevel(LabResearchDef def, string prereq)
        {
            foreach (var r in def.Requires) if (r.ResearchId == prereq) return r.Level;
            return 1;
        }

        /// <summary>The short effect on a node's face: the next level's (or, when maxed, the current) effect in words.</summary>
        public string FaceLine(LabResearchDef def)
        {
            var e = LaboratorySystem.Entry(State, def.Id);
            int lv = Mathf.Clamp(e.Level + 1, 1, def.Levels.Count);
            if (def.Levels.Count == 0) return "";
            var level = def.Levels[lv - 1];
            if (def.Kind == LabNodeKind.Skill) return Content.Skill(level.SkillId)?.Rarity == Rarity.Mythic ? "Mythic skill" : "Draft skill"; // Plague, Shatter: miniboss Mythic choice
            if (level.Stats.Count == 0) return "";
            var first = StatLine(level.Stats[0]);
            return level.Stats.Count <= 2 ? StatsText(level.Stats) : first + " +" + (level.Stats.Count - 1) + " more";
        }

        /// <summary>A stat's full name, never its shortcut (owner review 2026-11-29): "Attack", "Defense", "Health", then <see cref="Fmt.StatName"/>.</summary>
        public static string FullStatName(StatId stat) =>
            stat == StatId.Atk ? "Attack" : stat == StatId.Def ? "Defense" : stat == StatId.Hp ? "Health" : Fmt.StatName(stat);

        private static string StatLine(StatMod m) =>
            FullStatName(m.Stat) + " +" + (m.Percent != 0 ? Fmt.Pct(m.Percent) : WormScreen.StatText(m.Stat, m.Flat));

        private static string StatsText(List<StatMod> stats)
        {
            var parts = new List<string>();
            foreach (var m in stats) parts.Add(StatLine(m));
            return string.Join(", ", parts);
        }

        /// <summary>
        /// The kit v3 icon of a node (<c>03 icons</c>): its first stat's family (attack, defense, health, speed, critical, dodge,
        /// energy, alien, ufo, chest, upgrade), <c>skills</c> for a skill node. No initials: the node says its full name.
        /// </summary>
        public static string NodeIcon(LabResearchDef def)
        {
            if (def == null || def.Kind == LabNodeKind.Skill || def.Levels.Count == 0 || def.Levels[0].Stats.Count == 0) return Kit3Art.Icons + "skills";
            switch (def.Levels[0].Stats[0].Stat)
            {
                case StatId.Hp: case StatId.Regen: case StatId.HealPower: case StatId.LifeSteal: return Kit3Art.Icons + "health";
                case StatId.Def: case StatId.DamageReduction: case StatId.ShieldPower: case StatId.CritResist: case StatId.StatusResist: return Kit3Art.Icons + "defense";
                case StatId.Speed: return Kit3Art.Icons + "speed";
                case StatId.CritChance: case StatId.CritDamage: return Kit3Art.Icons + "critical";
                case StatId.Dodge: case StatId.DodgeIgnore: return Kit3Art.Icons + "dodge";
                case StatId.RageGain: case StatId.ComboChance: case StatId.CounterChance: return Kit3Art.Icons + "energy";
                case StatId.AlienPower: return Kit3Art.Icons + "alien";
                case StatId.MountPower: return Kit3Art.Icons + "ufo";
                case StatId.LootLuck: return Kit3Art.Icons + "chest";
                case StatId.XpGain: return Kit3Art.Icons + "upgrade";
                default: return Kit3Art.Icons + "attack";
            }
        }

        /// <summary>
        /// The kit v3 frame of a node in a state (frames without a top ornament, so the name stays clear): locked the dark plain
        /// frame, available / researching the bright blue one (plus a gold / purple pulse), researched / maxed the steel octagon.
        /// </summary>
        public static string NodeFrame(LabNodeState state)
        {
            switch (state)
            {
                case LabNodeState.Available:
                case LabNodeState.Researching: return Kit3Art.Panels + "frame_blue";
                case LabNodeState.Researched:
                case LabNodeState.Maxed: return Kit3Art.Panels + "frame_octagonal";
                default: return Kit3Art.Panels + "frame_plain";
            }
        }

        /// <summary>The Data cost of the node's next level ("40 Data"), or "" when maxed.</summary>
        public string CostLine(LabResearchDef def) =>
            LaboratorySystem.Entry(State, def.Id).Level >= def.Levels.Count ? "" : Fmt.Num(LaboratorySystem.NextDataCost(State, Content, def)) + " Data";

        /// <summary>A node's state line in words: "Locked", "Available · Level 0/5", "Researching Level 2", "Researched · Level 1/5", "Maxed · Level 5/5".</summary>
        public static string StateLine(LabNodeState state, int level, int max, int researching)
        {
            switch (state)
            {
                case LabNodeState.Locked: return "Locked · Level " + level + "/" + max;
                case LabNodeState.Available: return "Available · Level " + level + "/" + max;
                case LabNodeState.Researching: return "Researching Level " + researching;
                case LabNodeState.Maxed: return "Maxed · Level " + level + "/" + max;
                default: return "Researched · Level " + level + "/" + max;
            }
        }

        private static Color StateColor(LabNodeState state)
        {
            switch (state)
            {
                case LabNodeState.Locked: return new Color(0.66f, 0.66f, 0.78f, 1);
                case LabNodeState.Available: return Theme.Gold;
                case LabNodeState.Researching: return Theme.Premium;
                case LabNodeState.Maxed: return Theme.Gold;
                default: return Theme.Good;
            }
        }

        private static Image Glow(RectTransform node, Color color, string name)
        {
            var ring = UiShapes.Outline(node, color, 30, 6, name);
            ring.raycastTarget = false;
            var rt = ring.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(-7, -7); rt.offsetMax = new Vector2(7, 7);
            var le = ring.GetComponent<LayoutElement>() ?? ring.gameObject.AddComponent<LayoutElement>();
            le.ignoreLayout = true;
            return ring;
        }

        private static TMP_Text NodeText(RectTransform node, string text, float size, Color color, string name, float x0, float y0, float x1, float y1, TextAlignmentOptions align)
        {
            var t = KitLabel.Label(node, text, size, color, align, false, KitLabelStyle.Plain, name, false);
            var rt = t.rectTransform;
            var le = t.GetComponent<LayoutElement>() ?? t.gameObject.AddComponent<LayoutElement>();
            le.ignoreLayout = true;
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(x0, -y0); rt.sizeDelta = new Vector2(x1 - x0, y1 - y0);
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Ellipsis;
            return t;
        }

        /// <summary>
        /// One node, a kit v3 card filling its grid cell (<see cref="NodeFrame"/> by state): the kit icon in a
        /// <c>frame_hexagon</c> top-left, the full name beside it, the next effect in words under them and the state line at the
        /// bottom (a progress bar and the time left while researching); a padlock / check in the top-right corner. The whole
        /// card is the button.
        /// </summary>
        private void Node(RectTransform canvas, LabResearchDef def, Rect r)
        {
            var e = LaboratorySystem.Entry(State, def.Id);
            var state = NodeState(State, Content, def);
            bool locked = state == LabNodeState.Locked;
            var btn = Ui.Button(canvas, "", () => NodeModal(def.Id), new Color(0, 0, 0, 0), -1, -1, true, 21);
            btn.name = "LabNode:" + def.Id;
            var rt = (RectTransform)btn.transform;
            Object.DestroyImmediate(btn.GetComponent<LayoutElement>());
            Place(rt, r);
            _nodes[def.Id] = rt;
            foreach (var t in btn.GetComponentsInChildren<TMP_Text>(true)) Ui.DestroyGo(t.gameObject);
            Ui.Rect(rt, "State:" + state).gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

            // the card
            var frame = KitShop.Piece(rt, NodeFrame(state), "Frame");
            if (frame.sprite == null) { frame.sprite = UiShapes.Fill; frame.type = Image.Type.Sliced; frame.color = Theme.Panel; }
            KitShop.Anchor(frame.rectTransform, 0, 0, 1, 1);
            if (locked) frame.color = new Color(0.5f, 0.5f, 0.6f, 1);
            var face = Ui.Panel(rt, locked ? new Color(0.05f, 0.05f, 0.1f, 0.5f) : new Color(0.06f, 0.05f, 0.16f, 0.35f), "Face");
            face.raycastTarget = false;
            KitShop.Anchor(face.rectTransform, 0, 0, 1, 1);
            face.rectTransform.offsetMin = new Vector2(16, 16); face.rectTransform.offsetMax = new Vector2(-16, -16);

            // the kit icon in a hexagon
            const float hexSize = 96;
            var hex = Ui.Rect(rt, "Hex");
            hex.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            hex.anchorMin = hex.anchorMax = new Vector2(0, 1); hex.pivot = new Vector2(0, 1);
            hex.sizeDelta = new Vector2(hexSize, hexSize * 0.875f); hex.anchoredPosition = new Vector2(20, -20);
            var hexArt = KitShop.Piece(hex, Kit3Art.Panels + "frame_hexagon", "HexFrame");
            KitShop.Anchor(hexArt.rectTransform, 0, 0, 1, 1);
            if (hexArt.sprite == null) { hexArt.sprite = UiShapes.Hex; hexArt.color = NodeColor(def); }
            var icon = KitShop.Piece(hex, NodeIcon(def), "Icon");
            KitShop.Anchor(icon.rectTransform, 0.2f, 0.18f, 0.8f, 0.82f);
            if (locked) { hexArt.color = new Color(0.55f, 0.55f, 0.65f, 1); if (icon.sprite != null) icon.color = new Color(0.6f, 0.6f, 0.68f, 0.85f); }
            _hexes[def.Id] = hex;

            float w = r.width, h = r.height;
            var textCol = locked ? new Color(0.78f, 0.78f, 0.88f, 1) : Color.white;
            var name = NodeText(rt, def.Name, 30, textCol, "Name", 20 + hexSize + 12, 20, w - 58, 22 + hexSize * 0.875f, TextAlignmentOptions.MidlineLeft);
            KitLabel.SetFont(name, true);
            KitLabel.SetStyle(name, KitLabelStyle.Outlined);
            KitLabel.Fit(name, 22);
            name.maxVisibleLines = 2;
            var effect = NodeText(rt, FaceLine(def), 25, locked ? new Color(0.7f, 0.72f, 0.82f, 1) : Theme.Cream, "Effect", 24, 22 + hexSize * 0.875f + 8, w - 24, h - 66, TextAlignmentOptions.TopLeft);
            KitLabel.Fit(effect, 19);
            string stateText = StateLine(state, e.Level, def.Levels.Count, e.ResearchingLevel);
            if (state == LabNodeState.Available || state == LabNodeState.Researched) stateText += " · " + CostLine(def);
            var line = NodeText(rt, stateText, 23, StateColor(state), "StateLine", 24, h - 62, w - 24, h - 24, TextAlignmentOptions.MidlineLeft);
            KitLabel.Fit(line, 18);

            switch (state)
            {
                case LabNodeState.Locked:
                    LockIcon(rt);
                    break;
                case LabNodeState.Available:
                {
                    var ring = Glow(rt, new Color(1f, 0.82f, 0.3f, 0.9f), "AvailableRing");
                    if (Application.isPlaying) UiPulse.On(ring, 0.0f, 1.8f, 0.45f);
                    break;
                }
                case LabNodeState.Researching:
                {
                    var ring = Glow(rt, Theme.Premium, "ResearchingRing");
                    UiPulse.On(ring, 0.0f, 1.2f, 0.4f);
                    ResearchProgress(rt, def.Id, line);
                    break;
                }
                case LabNodeState.Researched:
                    CheckBadge(rt, Theme.Good);
                    break;
                case LabNodeState.Maxed:
                    CheckBadge(rt, Theme.Gold);
                    break;
            }
        }

        private static RectTransform Corner(RectTransform node, string name, float size)
        {
            var c = Ui.Rect(node, name);
            c.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            c.anchorMin = c.anchorMax = new Vector2(1, 1); c.pivot = new Vector2(0.5f, 0.5f);
            c.sizeDelta = new Vector2(size, size); c.anchoredPosition = new Vector2(-34, -34);
            return c;
        }

        /// <summary>A small padlock (shackle ring over a body) at the node's top-right corner.</summary>
        private static void LockIcon(RectTransform node)
        {
            var c = Corner(node, "LockIcon", 48);
            var bg = Ui.Dot(c, Theme.Background, 48, "LockBack");
            bg.rectTransform.anchoredPosition = Vector2.zero; bg.rectTransform.sizeDelta = new Vector2(48, 48);
            if (KitArt.Get(KitV2.LockId) != null)
            {
                // the kit padlock (KitV2.LockIcon), else the drawn one below
                var lk = Ui.Panel(c, Color.white, "LockGlyph");
                lk.sprite = KitV2.LockSprite(); lk.preserveAspect = true; lk.raycastTarget = false;
                lk.rectTransform.sizeDelta = new Vector2(34, 34); lk.rectTransform.anchoredPosition = Vector2.zero;
                return;
            }
            var shackle = Ui.Panel(c, Theme.TextDim, "Shackle");
            shackle.sprite = UiShapes.CircleRing; shackle.raycastTarget = false;
            shackle.rectTransform.sizeDelta = new Vector2(22, 24); shackle.rectTransform.anchoredPosition = new Vector2(0, 7);
            var body = Ui.RoundPanel(c, Theme.TextDim, 4, "LockBody");
            body.raycastTarget = false;
            body.rectTransform.sizeDelta = new Vector2(28, 20); body.rectTransform.anchoredPosition = new Vector2(0, -6);
        }

        private static void CheckBadge(RectTransform node, Color color)
        {
            var c = Corner(node, "CheckBadge", 44);
            var dot = Ui.Dot(c, color, 44, "CheckDot");
            dot.rectTransform.anchoredPosition = Vector2.zero; dot.rectTransform.sizeDelta = new Vector2(44, 44);
            var t = Ui.Label(c, "✓", 30, Theme.OnAccent, TextAnchor.MiddleCenter, "Check");
            t.fontStyle = FontStyles.Bold;
            Ui.Stretch(t.rectTransform);
        }

        /// <summary>A progress bar in the node's bottom row plus the time left on it (live); the state line keeps "Researching Level N".</summary>
        private void ResearchProgress(RectTransform node, string id, TMP_Text stateLine)
        {
            var track = Ui.RoundPanel(node, new Color(0, 0, 0, 0.55f), 10, "ResearchBar");
            track.raycastTarget = false;
            var trt = track.rectTransform;
            trt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            trt.anchorMin = new Vector2(0.55f, 0); trt.anchorMax = new Vector2(1, 0); trt.pivot = new Vector2(0.5f, 0);
            trt.offsetMin = new Vector2(0, 28); trt.offsetMax = new Vector2(-24, 58);
            var fill = Ui.RoundPanel(track.transform, Theme.Premium, 10, "Fill");
            fill.raycastTarget = false;
            var frt = fill.rectTransform;
            frt.anchorMin = Vector2.zero; frt.offsetMin = frt.offsetMax = Vector2.zero;
            var left = Ui.Label(track.transform, "", 20, Color.white, TextAnchor.MiddleCenter, "TimeLeft");
            Ui.Stretch(left.rectTransform);
            if (stateLine != null) { var srt = stateLine.rectTransform; srt.sizeDelta = new Vector2(node.rect.width * 0.55f - 30, srt.sizeDelta.y); stateLine.text = "Researching"; }
            System.Func<string> update = () =>
            {
                var e = LaboratorySystem.Entry(State, id);
                var t = e.TimerId != null ? TimerSystem.Get(State, e.TimerId) : null;
                long ready = LaboratorySystem.ReadyAtMs(State, id);
                long rem = System.Math.Max(0, ready - Now);
                float p = t != null && t.DurationMs > 0 ? 1f - (float)rem / t.DurationMs : rem <= 0 ? 1f : 0f;
                if (frt != null) frt.anchorMax = new Vector2(Mathf.Clamp01(p), 1);
                return rem > 0 ? Fmt.Duration(rem) : "Ready!";
            };
            left.text = update();
            Live(left, update);
        }

        /// <summary>Research done (collected): the node pops and flashes a gold ring (inline, no toast). Block 4 / G1 T35 hook.</summary>
        public void PlayResearchDone(string nodeId)
        {
            if (nodeId == null || !_nodes.TryGetValue(nodeId, out var node) || node == null) return;
            var flash = Glow(node, Theme.Gold, "DoneFlash");
            KitReveal.Flash(_hexes.TryGetValue(nodeId, out var hx) && hx != null ? hx : node, Kit3Art.Rewards + "unlock_effect", 1.6f, "UnlockFlash");
            var go = node.gameObject;
            UiTweens.Play(go, "lab_done", 0.6f, t =>
            {
                if (node == null) return;
                float k = t < 0.35f ? Mathf.Lerp(1f, 1.18f, t / 0.35f) : Mathf.Lerp(1.18f, 1f, (t - 0.35f) / 0.65f);
                node.localScale = new Vector3(k, k, 1);
                if (flash != null) { var c = Theme.Gold; c.a = 1f - t; flash.color = c; }
            }, () =>
            {
                if (node != null) node.localScale = Vector3.one;
                if (flash != null) Ui.DestroyGo(flash.gameObject);
            });
        }

        private void Legend(RectTransform body)
        {
            var row = Ui.ChipRow(body, 44, 8);
            row.name = "LabLegend";
            Ui.Chip(row, "Researched", Theme.Good, Theme.OnAccent, 20, 40);
            Ui.Chip(row, "Available", null, Theme.Accent, 20, 40);
            Ui.Chip(row, "Researching", null, Theme.Premium, 20, 40);
            Ui.Chip(row, "Locked", Theme.Locked, Theme.TextDim, 20, 40);
            Note(body, "Drag to explore. A node opens once a linked node has level 1 (gold lines: every link needed · thin lines: any one). Deeper nodes give more and cost more. Tap a node for details.");
        }

        // ---- node detail ---------------------------------------------------------------------------

        public void NodeModal(string id)
        {
            var def = Content.LabNode(id);
            if (def == null) return;
            var e = LaboratorySystem.Entry(State, id);
            string block = LaboratorySystem.BlockReason(State, Content, def);
            long cost = LaboratorySystem.NextDataCost(State, Content, def);
            bool afford = State.Wallet.CanAfford(Currencies.Data, cost);
            Modal(def.Name, b =>
            {
                Ui.Label(b, (def.Kind == LabNodeKind.Skill ? "Skill node" : "Stat node") + " · " + LaneName(def.Branch) + " · Tier " + def.Tier + " · Lv " + e.Level + "/" + def.Levels.Count,
                    Theme.FontSmall, NodeColor(def));
                if (!string.IsNullOrEmpty(def.Description)) Note(b, def.Description);
                if (e.Level > 0) Ui.Label(b, "Now: " + LevelText(def, e.Level), 24, Theme.Good).name = "EffectNow";
                if (e.Level < def.Levels.Count) Ui.Label(b, "Next: " + LevelText(def, e.Level + 1), 24, Theme.Text).name = "EffectNext";
                // requirements, each on its own row
                if (def.Requires.Count > 0 && e.Level == 0)
                {
                    Ui.Label(b, def.Requires.Count == 1 ? "Requires:" : def.RequireAll ? "Requires ALL of:" : "Requires ANY one of:", Theme.FontSmall, def.RequireAll ? Theme.Warn : Theme.Text).name = "Prereqs";
                    foreach (var r in def.Requires)
                    {
                        var rd = Content.LabNode(r.ResearchId);
                        bool met = LaboratorySystem.Entry(State, r.ResearchId).Level >= r.Level;
                        Ui.Label(b, (met ? "✓ " : "✗ ") + (rd?.Name ?? r.ResearchId) + " Lv " + r.Level, 22, met ? Theme.Good : Theme.Bad).name = "Requirement";
                    }
                }
                if (def.RequiresFeature != null && !Session.IsUnlocked(def.RequiresFeature))
                    Ui.Label(b, "✗ Needs " + (Content.Feature(def.RequiresFeature)?.Name ?? def.RequiresFeature) + " unlocked", 22, Theme.Bad).name = "Requirement";
                if (e.ResearchingLevel > 0)
                {
                    bool ready = Now >= LaboratorySystem.ReadyAtMs(State, id);
                    if (!ready && e.TimerId != null) TimerControls(b, e.TimerId, "Researching Lv " + e.ResearchingLevel);
                    Ui.Button(b, ready ? "Collect" : "Researching…", () => Run(new LabCollect { ResearchId = id }, r => { Ui.Clear(App.ModalLayer); if (r == null || r.Ok) { _pendingDone = id; Refresh(); } }), Theme.Good, -1, 80, ready).name = "Collect";
                }
                else if (e.Level < def.Levels.Count)
                {
                    string when = Fmt.Duration(LaboratorySystem.NextDurationMs(State, Content, def));
                    string reason = block != null ? BlockText(block, def) : !afford ? "Needs " + Fmt.Num(cost - State.Wallet.Get(Currencies.Data)) + " more Data" : null;
                    var btn = Ui.ButtonWithReason(b, "Research Lv " + (e.Level + 1) + "\n<size=22>" + Fmt.Num(cost) + " Data · " + when + "</size>",
                        () => Run(new LabResearch { ResearchId = id }, _ => Reopen(id)), Theme.Accent, -1, 90, reason == null, reason, 28);
                    btn.name = "Research";
                }
                if (def.Kind == LabNodeKind.Skill && e.Level > 0)
                {
                    bool on = e.Enabled;
                    Ui.Button(b, on ? "In draft pool (tap to remove)" : "Not in draft pool (tap to add)", () => Run(new LabToggle { ResearchId = id, Enabled = !on }, _ => Reopen(id)),
                        on ? Theme.Good : Theme.Locked, -1, 76, true, 26).name = "Toggle";
                }
            }, new ModalButton("Close", null));
        }

        /// <summary>Player words for the rules' block reasons.</summary>
        private string BlockText(string block, LabResearchDef def)
        {
            switch (block)
            {
                case "prerequisites missing": return "Research the linked nodes first";
                case "laboratory busy": return "All research slots are busy";
                case "already researching": return "Already researching";
                case "research maxed": return "Maxed";
                default: return Fmt.Humanize(block);
            }
        }

        private void Reopen(string id)
        {
            Ui.Clear(App.ModalLayer);
            NodeModal(id);
        }

        private string LevelText(LabResearchDef def, int level)
        {
            var lv = def.Levels[Mathf.Clamp(level, 1, def.Levels.Count) - 1];
            if (def.Kind == LabNodeKind.Skill)
            {
                var sk = Content.Skill(lv.SkillId);
                return sk == null ? "" : sk.Name + " (" + sk.Rarity + ") — " + Fmt.SkillFull(sk);
            }
            return StatsText(lv.Stats);
        }
    }
}
