using System;
using System.Collections.Generic;
using RogueStars.Client.App;
using RogueStars.Client.UiKit;
using RogueStars.Client.World;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Screens
{
    /// <summary>
    /// Shared base of the gear screens (Worm tab and Parts), parts v2 on the kit v2 board ("New · worm"): the dark
    /// inventory panel (header: sort toggle, "Parts · N", the yellow Feed button; a 5-column grid of rarity tiles,
    /// <see cref="PartTileView"/>), the part sheet (rarity header, Mythic ladder, stats now / at cap, skills with the
    /// locked ones greyed and the awakened texts, level up, equip either arm, climb, awaken, lock, runes, Forge, feed),
    /// the empty-slot sheet, the Climb / Replicator picker (needs with owned counts, material tiles, the rules'
    /// ValidateClimb / ValidateReplicate decide), the Feed spares sheet (Metal preview = the rules' ValidateFeed) with
    /// its Replicator tab, the awakening preview and the rune list. Queries: <see cref="GearGuide"/>, material logic:
    /// <see cref="PartPlanner"/>. Commands are local-first: the sheet reopens on the new state at once.
    /// </summary>
    public abstract class GearScreen : UiScreen
    {
        private GearSort _sort = GearSort.Best;

        // climb / Replicator picker
        private string _pickTarget;
        private bool _pickReplicate;
        private readonly List<string> _picked = new List<string>();

        // feed sheet
        private List<string> _feedSel;
        private int _feedTab;

        // part sheet
        private bool _sheetAwakened;

        public GearSort Sort => _sort;
        /// <summary>Uids of the tiles of the last built inventory, in display order (tests).</summary>
        public readonly List<string> ShownParts = new List<string>();

        public static Color RarityColor(int partRarity) => Theme.PartRarityColor(partRarity);
        public static string RarityName(ContentDb c, int r) => c.PartsConfig.RarityDef(r).Name;
        public static string PartName(ContentDb c, PartItem p) => Fmt.PartName(c, p);

        protected HashSet<string> Locks => PartLocks.For(State.PlayerId);

        /// <summary>The gear screens update in place: tiles, slots and sections are keyed parts.</summary>
        protected override bool InPlace => true;

        /// <summary>The inventory also lists equipped parts (the Parts screen; the Worm shows them on its slots instead).</summary>
        protected virtual bool InventoryIncludesEquipped => true;

        public void SetSort(GearSort sort) { _sort = sort; Refresh(); }

        /// <summary>A body slot tapped: its part's sheet, or (empty) the sheet of the spares that fit it.</summary>
        public void ShowSlot(PartSlot slot)
        {
            State.Parts.Equipped.TryGetValue(slot, out var uid);
            if (PartsSystem.Get(State, uid) != null) Detail(uid);
            else SlotSheet(slot);
        }

        // ---- inventory panel ------------------------------------------------------------------------

        public const int GridColumns = 5;
        public const float GridX = 43, GridY = 173, GridStepX = 203, GridStepY = 243, PanelMinHeight = 763;

        /// <summary>The parts the inventory lists (sorted).</summary>
        public List<PartItem> InventoryParts()
        {
            var list = GearGuide.Inventory(State, Content, GearSlotFilter.All, -1, _sort);
            if (!InventoryIncludesEquipped) list.RemoveAll(p => PartsSystem.IsEquipped(State, p.Uid));
            return list;
        }

        /// <summary>The dark inventory panel (board px, scaled to the width): header and the 5-column tile grid.</summary>
        protected void BuildInventory(Transform body, string title)
        {
            var list = InventoryParts();
            int rows = Mathf.Max(1, (list.Count + GridColumns - 1) / GridColumns);
            float designH = Mathf.Max(PanelMinHeight, GridY + rows * GridStepY + 24);
            var wrap = Part(body, "inv:panel", "", b =>
            {
                var d = KitV2.DesignBlock(b, "InventoryPanel", designH, out _);
                var bg = d.gameObject.AddComponent<Image>();
                bg.raycastTarget = false;
                if (!KitV2.Skin(bg, "grid_panel")) bg.color = KitV2.GridPanel;
            });
            wrap.GetComponent<KitDesignFit>().SetDesignHeight(designH);
            var design = (RectTransform)wrap.Find("Design");

            int spares = PartPlanner.Feedable(State, Content, Locks).Count;
            Part(design, "inv:head", K(title, list.Count, _sort, spares), d =>
            {
                KitV2.Box(d, "grid_edge", 0, 0, 1080, 8, KitV2.Ink, 1, 0, null, null, "PanelEdge");
                var head = KitV2.Box(d, "grid_header", 0, 8, 1080, 133, KitV2.GridHeader, 1, 0, null, null, "InventoryHead");
                KitV2.Box(head.rectTransform, "grid_header_edge", 0, 128, 1080, 5.3f, KitV2.Ink, 1, 0, null, null, "HeadEdge");
                KitV2.SmallButton(d, "button_small_blue", 27, 29, 213, 85, KitV2.Blue, GearGuide.SortLabel(_sort), () => SetSort(GearGuide.NextSort(_sort)), "SortToggle");
                // recycling spares into Metal (owner 2026-12-02: everyone, not only the Forge)
                var rec = KitV2.SmallButton(d, "button_small_blue", 840, 29, 213, 85, KitV2.Blue, "Recycle", OpenFeed, "RecycleSpares");
                rec.interactable = spares > 0;
                var t = KitV2.Text(d, title + " · " + list.Count, 250, 43, 580, 59, 53.3f, Color.white, TextAnchor.MiddleCenter, "InventoryTitle");
                KitFit.On(t, 28);
            });

            ShownParts.Clear();
            for (int i = 0; i < list.Count; i++)
            {
                var part = list[i];
                ShownParts.Add(part.Uid);
                var data = PartTileView.From(State, Content, part, Locks);
                var tile = Part(design, "tile:" + part.Uid, PartTileView.Key(data), g => PartTileView.Build(g, data, PartTileView.GridTile, () => Detail(part.Uid), "Part:" + part.Uid));
                KitV2.At(tile, GridX + (i % GridColumns) * GridStepX, GridY + (i / GridColumns) * GridStepY, PartTileView.GridTile, PartTileView.GridTile + PartTileView.StripHeight);
            }
            if (list.Count == 0)
            {
                string empty = State.Parts.Items.Count == 0 ? "No parts yet. Parts come from Parts pulls in the Shop and boss first clears."
                    : "Every part you own is equipped. Spares land here.";
                Part(design, "inv:empty", empty, d =>
                {
                    var t = KitV2.Text(d, empty, 80, 220, 920, 160, 38, Theme.Hex(0xD8C8B0), TextAnchor.MiddleCenter, "EmptyNote", false);
                    t.textWrappingMode = TextWrappingModes.Normal;
                });
            }
        }

        // ---- sheet helpers --------------------------------------------------------------------------

        private static readonly Color SheetText = Color.white, SheetDim = Theme.Hex(0xB8B0D8), SheetCard = Theme.Hex(0x3A3550);
        private static readonly Color BtnGreen = Theme.Hex(0x3FBF4A), BtnYellow = Theme.Hex(0xF7B52A), BtnPurple = Theme.Hex(0x7A5CE0),
            BtnRed = Theme.Hex(0xE0533A), BtnGrey = Theme.Hex(0x4A4466), BtnBlue = Theme.Hex(0x3C9EE6);

        /// <summary>A kit v2 sheet: navy box with a navy outline; build fills it (it closes itself on its buttons).</summary>
        protected UiModal KitSheet(string name, Action<RectTransform, UiModal> build) =>
            Ui.Sheet(App.ModalLayer, name, KitV2.Navy, KitV2.Ink, build, 960);

        private static RectTransform SheetSection(Transform parent, string title, string name)
        {
            var card = Ui.Card(parent, SheetCard, KitV2.Ink, 28, 22, 8, 3, name);
            if (title != null) Kit.Title(card, title, 30, Theme.Hex(0xFFE14D), TextAnchor.MiddleLeft, "SectionTitle");
            return card;
        }

        private static TMP_Text SheetLabel(Transform parent, string text, int size, Color color, string name = "Label", TextAnchor align = TextAnchor.MiddleLeft)
        {
            var t = Ui.Label(parent, text, size, color, align, name);
            t.richText = true;
            return t;
        }

        private static Button SheetButton(Transform parent, string label, string sub, Color color, Action onClick, bool interactable, float width, string name, float height = 104)
        {
            var b = Ui.Button(parent, label + (sub != null ? "\n<size=22>" + sub + "</size>" : ""), onClick, color, width, height, interactable, height < 70 ? 24 : 30);
            b.name = name;
            return b;
        }

        /// <summary>A part tile (no layout) inside a layout row: a holder of the tile's size.</summary>
        private RectTransform TileIn(Transform parent, PartTileView.Data d, float size, Action onClick, string name)
        {
            var holder = Ui.Rect(parent, name + "Holder");
            Ui.Size(holder, size, size + (d.Pips ? PartTileView.StripHeight : 0), 0, 0);
            var t = PartTileView.Build(holder, d, size, onClick, name);
            t.anchoredPosition = Vector2.zero;
            return t;
        }

        /// <summary>
        /// Lock / unlock (owner 2026-12-02): a small lock icon button left of the sheet's X, the exact same size; gold while locked,
        /// grey with a dim lock while not.
        /// </summary>
        private void LockButton(RectTransform box, PartItem p, bool locked)
        {
            string uid = p.Uid;
            Button b = null;
            b = Ui.Button(box, "", () =>
            {
                PartLocks.Set(State.PlayerId, uid, !locked);
                // only the button changes (owner 2026-12-03: the whole panel reloaded); the grid behind updates in place
                if (b != null) Ui.DestroyGo(b.gameObject);
                LockButton(box, p, !locked);
                Run(new PartLock { Uid = uid, Locked = !locked }, _ => Refresh());
            }, locked ? BtnYellow : BtnGrey, 84, 84, true, 36);
            b.name = "PartLock";
            var rt = (RectTransform)b.transform;
            var le = b.GetComponent<LayoutElement>() ?? b.gameObject.AddComponent<LayoutElement>();
            le.ignoreLayout = true;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1, 1);
            rt.sizeDelta = new Vector2(84, 84);
            rt.anchoredPosition = new Vector2(-22 - 84 - 12, -22);
            var icon = Ui.Panel(b.transform, locked ? Color.white : new Color(1, 1, 1, 0.55f), "LockIcon");
            icon.sprite = KitV2.LockSprite(); icon.preserveAspect = true; icon.raycastTarget = false;
            Ui.Stretch(icon.rectTransform, 18, 16, 18, 20);
        }

        private static void CloseButton(RectTransform box, Action onClose)
        {
            var b = Ui.Button(box, "X", onClose, BtnGrey, 84, 84, true, 36);
            b.name = "SheetClose";
            var rt = (RectTransform)b.transform;
            var le = b.GetComponent<LayoutElement>() ?? b.gameObject.AddComponent<LayoutElement>();
            le.ignoreLayout = true;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1, 1);
            rt.sizeDelta = new Vector2(84, 84);
            rt.anchoredPosition = new Vector2(-22, -22);
        }

        /// <summary>A grid of part tiles (no pips) in a scrolling area; 5 columns of 150.</summary>
        private void TileGrid(Transform parent, List<PartItem> parts, Func<PartItem, bool> selected, Action<PartItem> onTap, string prefix, float maxHeight = 640, bool pips = false)
        {
            int rows = Mathf.Max(1, (parts.Count + 4) / 5);
            float cell = 150, gap = 18;
            float h = Mathf.Min(maxHeight, rows * (cell + gap + (pips ? PartTileView.StripHeight : 0)) + 24);
            var frame = Ui.Rect(parent, prefix + "Grid");
            Ui.Size(frame, -1, h, 1, 0);
            var content = Ui.Scroll(frame, out _, 0, 0);
            var grid = Ui.Grid(content, new Vector2(cell, cell + (pips ? PartTileView.StripHeight : 0)), 5, gap);
            var gl = grid.GetComponent<GridLayoutGroup>();
            gl.padding = new RectOffset(12, 0, 22, 8);
            gl.childAlignment = TextAnchor.UpperLeft;
            foreach (var p in parts)
            {
                var part = p;
                var d = PartTileView.From(State, Content, p, Locks, false);
                d.Pips = pips; d.Selected = selected != null && selected(p);
                PartTileView.Build(grid, d, cell, () => onTap(part), prefix + part.Uid);
            }
        }

        // ---- part sheet -----------------------------------------------------------------------------

        /// <summary>Tallest the sheet's scrolling body gets (it scrolls beyond).</summary>
        public const float DetailMaxHeight = 1180;

        /// <summary>The sheet of a part: header, ladder, stats, skills, runes and the actions for its state.</summary>
        public void Detail(string uid)
        {
            var p = PartsSystem.Get(State, uid);
            if (p == null) return;
            Ui.Clear(App.ModalLayer);
            var def = PartsSystem.Def(Content, p);
            var slot = GearGuide.EquippedSlot(State, uid);
            bool locked = Locks.Contains(uid) || p.Locked;
            int cap = PartsSystem.LevelCap(Content, p);
            var modal = KitSheet("PartDetail", (box, m) =>
            {
                var scroll = Ui.ScrollingColumn(box, DetailMaxHeight, b =>
                {
                    SheetHeader(b, p, def, slot, cap);
                    RageSection(b, p);
                    Progression(b, p, def, cap);
                    StatsSection(b, p, cap);
                    SkillsSection(b, p, def);
                    RunesSection(b, p);
                }, 18, 888);
                Actions(box, p, def, slot, locked, cap);
                CloseButton(box, () => { _sheetAwakened = false; m.Close(); });
                LockButton(box, p, locked);
            });
            modal.Root.name = "Modal:PartDetail";
        }

        private void SheetHeader(Transform b, PartItem p, PartDef def, PartSlot? slot, int cap)
        {
            var colors = KitV2.TileColors(p.Rarity);
            var band = Ui.Card(b, Color.white, KitV2.Ink, 32, 20, 0, 5, "SheetHeader");
            var g = band.gameObject.AddComponent<KitGradient>();
            g.Set(Color.Lerp(colors.top, KitV2.Navy, 0.35f), Color.Lerp(colors.bottom, KitV2.Navy, 0.55f));
            var row = Ui.Row(band, 300, 22, null, 0, "HeaderRow");
            row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.UpperLeft;
            var d = PartTileView.From(State, Content, p, Locks, false);
            TileIn(row, d, 170, null, "SheetTile");
            var col = Ui.Column(row, 6, 0, null, "Who");
            Ui.Size(col, -1, -1, 1);
            var name = Kit.Title(col, PartName(Content, p), 44, Color.white, TextAnchor.MiddleLeft, "PartName");
            name.textWrappingMode = TextWrappingModes.Normal;
            Ui.Size(name, -1, 56, 1);
            KitFit.On(name, 26);
            string kind = def.Kind == PartKind.Arm ? "Arm (either arm)" : def.Kind.ToString();
            string family = def.IsMythic ? (def.Synergy ?? "General") : def.Role.ToString();
            var line = Kit.Title(col, RarityName(Content, p.Rarity) + "  ·  " + family + "  ·  " + kind, 28, KitV2.RankColor(p.Rarity), TextAnchor.MiddleLeft, "RarityLine");
            Ui.Size(line, -1, 38, 1);
            KitFit.On(line, 18);
            var chips = Ui.ChipRow(col, 40, 8);
            if (slot.HasValue) Ui.Chip(chips, "ON " + GearGuide.SlotName(slot.Value).ToUpperInvariant(), Theme.Good, Theme.OnAccent, 20, 38, null, "EquippedChip");
            if (p.Awaken > 0) Ui.Chip(chips, "AWAKENED", Theme.Hex(0xFFC23D), KitV2.Ink, 20, 38, null, "AwakenedChip");
            if (p.Locked || Locks.Contains(p.Uid)) Ui.Chip(chips, "LOCKED", Theme.Hex(0x5B5578), Color.white, 20, 38, null, "LockedChip");
            HeaderTools(col, p, Locks.Contains(p.Uid) || p.Locked);
            if (def.IsMythic && !string.IsNullOrEmpty(def.Identity)) SheetLabel(band, def.Identity, 22, Theme.Hex(0xF3E6C8), "Identity");
        }

        /// <summary>
        /// The helmet's rage attack (owner review "Rage Attacks" rev 2): a hex in the attack's colour, its name and what it does, right
        /// under the header; only on parts that carry one (Legendary and Mythic helmets). Tap: the same text as a tooltip.
        /// </summary>
        private void RageSection(Transform b, PartItem p)
        {
            var ra = PartsSystem.RageAttackOf(Content, p);
            if (ra == null) return;
            var col = Theme.Hex(Convert.ToInt32(ra.Color, 16));
            var sec = SheetSection(b, null, "RageAttack");
            var row = Ui.Row(sec, 120, 18, null, 0, "RageRow");
            row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
            var hex = Ui.Rect(row, "RageHex");
            Ui.Size(hex, 104, 104, 0, 0);
            var hi = hex.gameObject.AddComponent<Image>();
            hi.sprite = UiShapes.Hex; hi.color = col; hi.preserveAspect = true; hi.raycastTarget = false;
            var core = Ui.Panel(hex, Color.Lerp(col, Color.white, 0.55f), "Core");
            core.sprite = UiShapes.Circle; core.raycastTarget = false;
            Ui.Stretch(core.rectTransform, 34, 34, 34, 34);
            var col2 = Ui.Column(row, 4, 0, null, "RageText");
            Ui.Size(col2, -1, -1, 1);
            SheetLabel(col2, "RAGE ATTACK" + (ra.Synergy != null ? "  ·  " + ra.Synergy.ToUpperInvariant() : ""), 20, SheetDim, "RageLabel");
            var nm = Kit.Title(col2, ra.Name, 34, col, TextAnchor.MiddleLeft, "RageName");
            Ui.Size(nm, -1, 44, 1);
            var tx = SheetLabel(col2, ra.Text, 23, Theme.Hex(0xE8E4F8), "RageDesc");
            tx.textWrappingMode = TextWrappingModes.Normal;
        }

        /// <summary>
        /// The part's progression on the shared <see cref="ProgressionSheet"/>: a Mythic's ladder M (70) → +1 → +2 → S (skill 4) → S+1 →
        /// S+2 → SS (skill 5, final) with this part's step lit, the item level bar and what the next climb takes; a standard part: its
        /// level bar and that it never climbs.
        /// </summary>
        private void Progression(Transform b, PartItem p, PartDef def, int cap)
        {
            var cfg = Content.PartsConfig;
            var steps = new List<ProgressionStep>();
            string next;
            if (def.IsMythic)
            {
                for (int r = (int)PartRarity.Mythic; r <= (int)cfg.TopRarity; r++)
                {
                    bool skill = cfg.RarityDef(r).SkillCount > cfg.RarityDef(r - 1).SkillCount && r > (int)PartRarity.Mythic;
                    steps.Add(new ProgressionStep
                    {
                        Label = PartArt.Rank(r), Sub = "Lv " + cfg.RarityDef(r).LevelCap, Extra = skill ? "+skill " + cfg.RarityDef(r).SkillCount : "",
                        Done = p.Rarity > r, Now = p.Rarity == r, Name = "Step:" + PartArt.Rank(r),
                    });
                }
                var step = PartsSystem.NextClimb(Content, p);
                next = step == null ? "Mythic SS: the top of the ladder (level cap 100, all five skills)."
                    : "Next: " + RarityName(Content, p.Rarity + 1) + " (cap " + cfg.RarityDef(p.Rarity + 1).LevelCap + ") takes " + step.Copies + " cop" + (step.Copies == 1 ? "y" : "ies")
                      + (step.Others > 0 ? " + " + step.Others + " other " + def.Kind + " Mythics" : "") + ", " + Fmt.Pay(step.Metal, Currencies.Metal) + ", " + Fmt.Pay(step.Ore, Currencies.Ore) + ".";
            }
            else next = "Standard parts never merge or climb. In the Forge a spare one feeds into " + Fmt.Pay(PartsSystem.MetalValue(Content, p), Currencies.Metal) + " for the Mythic ladder.";
            ProgressionSheet.Build(b, def.IsMythic ? "Mythic ladder" : "Level", steps, cap > 0 ? p.Level / (float)cap : 1, "Lv " + p.Level + " / " + cap, next, def.IsMythic ? "Ladder" : "Progression");
        }

        /// <summary>
        /// The part's stats on the shared <see cref="StatsSheet"/> (owner playtest 2026-12-02: one table, now and the next level, no
        /// stats at max level): each stat now and at the next level with the gain in green; at the cap only "now".
        /// </summary>
        private void StatsSection(Transform b, PartItem p, int cap)
        {
            var now = PartsSystem.PartStats(State, Content, p);
            StatBlock next = null;
            if (p.Level < cap)
            {
                var nextItem = PartPlanner.CloneItem(p);
                nextItem.Level = p.Level + 1;
                next = PartsSystem.PartStats(State, Content, nextItem);
            }
            var rows = new List<StatsRow>();
            foreach (var kv in now.Flat)
            {
                var k = kv.Key;
                if (next == null) { rows.Add(StatsSheet.Row(KitMeta.StatIcon(k), Fmt.StatName(k), WormScreen.StatText(k, kv.Value), name: "Stat:" + k)); continue; }
                next.Flat.TryGetValue(k, out double n);
                var r = StatsSheet.Row(KitMeta.StatIcon(k), Fmt.StatName(k), kv.Value, n, v => WormScreen.StatText(k, v)); r.Name = "Stat:" + k; rows.Add(r);
            }
            foreach (var kv in now.Percent)
            {
                var k = kv.Key;
                if (next == null) { rows.Add(StatsSheet.Row(KitMeta.StatIcon(k), Fmt.StatName(k) + " %", "+" + Fmt.Pct(kv.Value), name: "Stat:" + k + "%")); continue; }
                next.Percent.TryGetValue(k, out double n);
                var r = StatsSheet.Row(KitMeta.StatIcon(k), Fmt.StatName(k) + " %", kv.Value, n, v => "+" + Fmt.Pct(v)); r.Name = "Stat:" + k + "%"; rows.Add(r);
            }
            StatsSheet.Build(b, "Stats", rows, "Lv " + p.Level, next != null ? "Next · Lv " + (p.Level + 1) : null, "Stats");
        }

        /// <summary>Short "at S" text of the step a Mythic skill unlocks at.</summary>
        public static string UnlockShort(PartRarity r) => r == PartRarity.MythicSS ? "at SS" : r == PartRarity.MythicS ? "at S" : "at " + PartArt.Rank((int)r);

        private void SkillsSection(Transform b, PartItem p, PartDef def)
        {
            if (def.SkillIds.Count == 0) return;
            bool aw = p.Awaken > 0 || _sheetAwakened;
            var lines = PartPlanner.SkillLines(Content, p, aw);
            int active = Math.Min(lines.Count, PartsSystem.SkillCount(Content, p.Rarity));
            var sec = SheetSection(b, null, "Skills");
            var head = Ui.Row(sec, 56, 10, null, 0, "SkillsHead");
            Ui.Size(Kit.Title(head, (aw && p.Awaken == 0 ? "Awakened skills" : "Skills") + "  " + active + "/" + lines.Count + " active", 30, Theme.Hex(0xFFE14D), TextAnchor.MiddleLeft, "SectionTitle"), -1, -1, 1);
            if (def.IsMythic && p.Awaken == 0 && def.AwakenedSkillIds.Count > 0)
            {
                string uid = p.Uid;
                Ui.Button(head, _sheetAwakened ? "Now" : "Awakened", () => { _sheetAwakened = !_sheetAwakened; Detail(uid); }, BtnPurple, 220, 56, true, 24).name = "ToggleAwakened";
            }
            // the shared skill block (a part's skills do not change with its level: no numbers to colour)
            foreach (var sk in lines)
                SkillBlock.Build(sec, sk.Name, Fmt.SkillFull(Content.Skill(sk.SkillId)), null, sk.Unlocked, sk.Unlocked ? null : UnlockShort(sk.UnlockRarity), sk.Unlocked ? "Skill:on" : "Skill:off");
        }

        /// <summary>Rune sockets as tile slots (owner playtest 2026-12-02): a socketed rune's stat icon and value on its rarity tile, an empty socket a "+" tile.</summary>
        private void RunesSection(Transform b, PartItem p)
        {
            int runeSlots = PartsSystem.RuneSlotCount(Content, p);
            if (runeSlots <= 0) return;
            string uid = p.Uid;
            var sec = SheetSection(b, "Rune sockets", "Runes");
            var runeRow = Ui.Row(sec, 140, 14, null, 0, "RuneRow");
            runeRow.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            bool unlocked = Session.IsUnlocked(Features.Runes);
            for (int i = 0; i < runeSlots; i++)
            {
                int ri = i;
                string runeUid = i < p.Runes.Count ? p.Runes[i] : "";
                var rune = !string.IsNullOrEmpty(runeUid) && State.Parts.Runes.TryGetValue(runeUid, out var r) ? r : null;
                var stat = rune != null ? PartsSystem.RuneStat(Content, rune) : null;
                string value = stat == null ? "" : stat.Percent != 0 ? "+" + Fmt.Pct(stat.Percent) : "+" + Fmt.Whole(stat.Flat);
                var icon = stat != null ? Kit3Art.Get(KitMeta.StatIcon(stat.Stat)) : null;
                var tile = KitV2.RewardSlot(runeRow, icon, value, 140, rune != null ? rune.Rarity : 0, !unlocked ? "locked" : "open", "Rune:" + i);
                if (rune == null && unlocked)
                {
                    var plus = Kit.Title(tile, "+", 64, Theme.Hex(0xB8B0D8), TextAnchor.MiddleCenter, "EmptySocket");
                    Ui.Stretch(plus.rectTransform);
                }
                if (!unlocked) continue;
                var btn = tile.gameObject.AddComponent<Button>();
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() =>
                {
                    if (rune != null) Run(new RuneUnsocket { PartUid = uid, SlotIndex = ri }, _ => Reopen(uid));
                    else SocketModal(uid, ri);
                });
            }
            SheetLabel(sec, unlocked ? "Tap an empty socket to add a rune, a rune to take it out." : "Runes unlock later.", 22, SheetDim, unlocked ? "RunesHint" : "RunesLocked");
        }

        /// <summary>
        /// The sheet's buttons below the scroll (owner playtest 2026-12-02: rework): Level up as the one big primary button
        /// (unaffordable: grey, a tap shows where Ore comes from; at the cap a note), then one row of equal secondary buttons
        /// for what this part can do (equip / unequip, climb, awaken, forge). Lock and Reset sit in the header.
        /// </summary>
        private void Actions(Transform box, PartItem p, PartDef def, PartSlot? slot, bool locked, int cap)
        {
            string uid = p.Uid;
            var cfg = Content.PartsConfig;
            var acts = Ui.Column(box, 12, 0, null, "Actions");

            var lvRow = Ui.Row(acts, 112, 12, null, 0, "LevelRow");
            if (GearGuide.NextLevelCost(Content, p, out long ore, out long cores))
            {
                bool afford = GearGuide.CanLevelUp(State, Content, p);
                string price = Fmt.Pay(ore, Currencies.Ore) + (cores > 0 ? " + " + Fmt.Pay(cores, Currencies.GearCores) : "");
                // owner 2026-12-04: without the Ore / Gear Cores it is disabled (the bar's pill tells where they come from)
                SheetButton(lvRow, "Level up", price, afford ? BtnGreen : BtnGrey, () =>
                {
                    if (GearGuide.CanLevelUp(State, Content, p)) Run(new PartLevelUp { Uid = uid }, r => { Reopen(uid); if (r == null || r.Ok) FlashSheetTile(); });
                }, afford, -1, "PartLevelUp", 112);
            }
            else
            {
                var step = PartsSystem.NextClimb(Content, p);
                var t = SheetLabel(lvRow, "Max level " + cap + "." + (step != null ? " Climb for a higher cap." : def.IsMythic ? "" : " Standard parts keep their rarity's cap."), 26, SheetDim, "LevelCapNote", TextAnchor.MiddleCenter);
                Ui.Size(t, -1, -1, 1);
            }

            var row = Ui.Row(acts, 96, 12, null, 0, "EquipRow");
            if (def.Kind == PartKind.Arm)
            {
                foreach (var arm in new[] { PartSlot.LeftArm, PartSlot.RightArm })
                {
                    var a = arm;
                    if (slot == a) continue;
                    string label = (slot.HasValue ? "Move " : "Equip ") + (a == PartSlot.LeftArm ? "left" : "right");
                    SheetButton(row, label, null, BtnBlue, () => Run(new PartEquip { Uid = uid, Slot = a }, _ => Reopen(uid)), true, -1, "Equip:" + a, 96);
                }
            }
            else if (!slot.HasValue)
            {
                var target = (PartSlot)(int)def.Kind;
                SheetButton(row, "Equip", null, BtnBlue, () => Run(new PartEquip { Uid = uid, Slot = target }, _ => Reopen(uid)), true, -1, "Equip:" + target, 96);
            }
            if (slot.HasValue)
            {
                var s = slot.Value;
                SheetButton(row, "Unequip", null, BtnGrey, () => Run(new PartUnequip { Slot = s }, _ => Reopen(uid)), true, -1, "Unequip", 96);
            }
            if (def.IsMythic)
            {
                var step = PartsSystem.NextClimb(Content, p);
                if (step != null)
                {
                    var plan = PartPlanner.AutoMerge(State, Content, p, Locks);
                    SheetButton(row, "Climb " + PartArt.Rank(p.Rarity + 1), null, plan.Valid ? BtnRed : BtnGrey, () => OpenMergePicker(uid, false), true, -1, "OpenClimb", 96);
                }
                if (GearGuide.CanAwaken(State, Content, p))
                    SheetButton(row, "Awaken", null, BtnPurple, () => AwakenModal(uid), true, -1, "OpenAwaken", 96);
            }
            if (PartsSystem.IsFeedable(State, Content, p) && !Locks.Contains(uid))
            {
                var one = new PartFeed(); one.Uids.Add(uid);
                SheetButton(row, "Recycle", "+" + Fmt.Pay(PartsSystem.MetalValue(Content, p), Currencies.Metal), BtnGrey, () => { Ui.Clear(App.ModalLayer); Run(one); }, true, -1, "Recycle", 96);
            }
            if (Session.IsUnlocked(Features.Forge) && p.Rarity >= (int)cfg.ForgeMinRarity && p.ForgedSlots < cfg.Forge.Count)
                SheetButton(row, "Forge", Fmt.Pay(cfg.Forge[p.ForgedSlots].Diamonds, Currencies.Diamonds), BtnPurple, () => Run(new PartForgeUnlock { Uid = uid }, _ => Reopen(uid)), true, -1, "Forge", 96);
        }

        /// <summary>Reset as a small button in the sheet's header (the lock is the icon beside the X).</summary>
        private void HeaderTools(Transform col, PartItem p, bool locked)
        {
            string uid = p.Uid;
            var tools = Ui.Row(col, 56, 10, null, 0, "HeaderTools");
            tools.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            // lock / unlock: the icon left of the sheet's X (LockButton)
            if (p.Level > 1 && p.SpentOre > 0)
                SheetButton(tools, "Reset  +" + Fmt.Pay(p.SpentOre, Currencies.Ore), null, BtnGrey, () => Run(new PartLevelDown { Uid = uid }, _ => Reopen(uid)), true, 300, "ResetLevel", 56);
        }

        /// <summary>A level up landed: kit v3's <c>04 upgrade_effect</c> flashes over the part's tile in its sheet (play mode only).</summary>
        private void FlashSheetTile()
        {
            foreach (var rt in App.ModalLayer.GetComponentsInChildren<RectTransform>(false))
                if (rt.name == "SheetTile") { KitReveal.Flash(rt, Kit3Art.Rewards + "upgrade_effect", 1.4f, "LevelUpFlash"); return; }
        }

        /// <summary>Close the open sheets and reopen the part sheet on the updated state.</summary>
        protected void Reopen(string uid)
        {
            Ui.Clear(App.ModalLayer);
            if (PartsSystem.Get(State, uid) != null) Detail(uid);
        }

        // ---- empty slot sheet -----------------------------------------------------------------------

        /// <summary>An empty body slot: the spares that fit it (best first); tap one to equip it there.</summary>
        public void SlotSheet(PartSlot slot)
        {
            Ui.Clear(App.ModalLayer);
            var spares = GearGuide.SparesFor(State, Content, slot);
            KitSheet("SlotSheet", (box, m) =>
            {
                Kit.Title(box, GearGuide.SlotName(slot) + " slot", 44, Color.white, TextAnchor.MiddleCenter, "Title");
                if (spares.Count == 0) SheetLabel(box, "No spare part fits here yet. Parts come from Parts pulls in the Shop and boss first clears.", 26, SheetDim, "NoSpares", TextAnchor.MiddleCenter);
                else
                {
                    SheetLabel(box, "Tap a part to equip it.", 24, SheetDim, "Hint", TextAnchor.MiddleCenter);
                    TileGrid(box, spares, null, p =>
                    {
                        m.Close();
                        Run(new PartEquip { Uid = p.Uid, Slot = slot });
                    }, "Spare:", 700, true);
                }
                SheetButton(box, "Close", null, BtnGrey, m.Close, true, -1, "SlotClose", 90);
            }).Root.name = "Modal:SlotSheet";
        }

        // ---- climb / Replicator picker ----------------------------------------------------------------

        /// <summary>The current picker selection evaluated by the rules (null when no picker is open).</summary>
        public MergePlan PickerPlan { get; private set; }

        /// <summary>Open the Climb (or Replicator) picker for a Mythic, pre-filled with the auto-selected materials.</summary>
        public void OpenMergePicker(string uid, bool replicate)
        {
            _pickTarget = uid;
            _pickReplicate = replicate;
            AutoPick();
        }

        public void AutoPick()
        {
            var t = PartsSystem.Get(State, _pickTarget);
            if (t == null) return;
            var auto = _pickReplicate ? PartPlanner.AutoReplicate(State, Content, t, Locks) : PartPlanner.AutoMerge(State, Content, t, Locks);
            _picked.Clear();
            _picked.AddRange(auto.Materials);
            ShowPicker();
        }

        public void TogglePick(string uid)
        {
            if (!_picked.Remove(uid)) _picked.Add(uid);
            ShowPicker();
        }

        public void ClearPick() { _picked.Clear(); ShowPicker(); }

        private void NeedRow(Transform parent, string what, string have, bool ok, string name)
        {
            var row = Ui.Row(parent, 46, 10, null, 0, name);
            Ui.Size(SheetLabel(row, what, 26, SheetDim, "What"), -1, -1, 1);
            Kit.Title(row, have, 30, ok ? Theme.Hex(0x8FE39A) : Theme.Hex(0xFF8F8F), TextAnchor.MiddleRight, "Have");
        }

        private void ShowPicker()
        {
            var t = PartsSystem.Get(State, _pickTarget);
            Ui.Clear(App.ModalLayer);
            if (t == null) { PickerPlan = null; return; }
            var plan = PartPlanner.Evaluate(State, Content, t, _picked, Locks, _pickReplicate);
            PickerPlan = plan;
            var def = PartsSystem.Def(Content, t);
            string title = _pickReplicate ? "Replicator: " + def.Name : "Climb " + PartName(Content, t) + (plan.NextRarity >= 0 ? " to " + RarityName(Content, plan.NextRarity) : "");
            var cands = PickerCandidates(t, plan);
            KitSheet("Picker", (box, m) =>
            {
                var head = Kit.Title(box, title, 40, Color.white, TextAnchor.MiddleCenter, "Title");
                head.textWrappingMode = TextWrappingModes.Normal;
                var needs = SheetSection(box, _pickReplicate ? "3 spare Mythics make 1 copy" : "This step needs", "Needs");
                int othersOwned = 0;
                foreach (var c in PartPlanner.Candidates(State, Content, t))
                    if (c.DefId != t.DefId && (_pickReplicate || PartsSystem.Def(Content, c).Kind == def.Kind)) othersOwned++;
                if (!_pickReplicate)
                {
                    NeedRow(needs, "Copies of " + def.Name + " (you have " + plan.CopiesOwned + ")", plan.Copies.Count + " / " + plan.CopiesNeeded, plan.Copies.Count == plan.CopiesNeeded, "NeedCopies");
                    if (plan.FodderNeeded > 0 || plan.Fodder.Count > 0)
                        NeedRow(needs, "Other " + def.Kind + " Mythics (you have " + othersOwned + ")", plan.FodderPoints + " / " + plan.FodderNeeded, plan.FodderPoints == plan.FodderNeeded, "NeedOthers");
                    long metal = State.Wallet.Get(Currencies.Metal);
                    NeedRow(needs, "Metal (you have " + Fmt.Num(metal) + ")", Fmt.Num(plan.Metal), metal >= plan.Metal, "NeedMetal");
                }
                else NeedRow(needs, "Spare Mythics, any slot (you have " + othersOwned + ")", plan.FodderPoints + " / " + plan.FodderNeeded, plan.FodderPoints == plan.FodderNeeded, "NeedSpares");
                long oreHave = State.Wallet.Get(Currencies.Ore);
                NeedRow(needs, "Ore (you have " + Fmt.Num(oreHave) + ")", Fmt.Num(plan.Ore), oreHave >= plan.Ore, "NeedOre");
                var status = SheetLabel(box, plan.Valid ? (plan.NeedsConfirmation ? "Ready: uses " + plan.Protected.Count + " protected part(s), you will be asked to confirm." : "Ready.") : Fmt.Humanize(plan.Error),
                    26, plan.Valid ? (plan.NeedsConfirmation ? Theme.Hex(0xFFE14D) : Theme.Hex(0x8FE39A)) : Theme.Hex(0xFF8F8F), "PickerStatus", TextAnchor.MiddleCenter);
                if (cands.Count == 0) SheetLabel(box, "No eligible Mythics: only base-step Mythics that are not equipped, awakened, locked or forged.", 24, SheetDim, "NoCandidates", TextAnchor.MiddleCenter);
                else TileGrid(box, cands, p => _picked.Contains(p.Uid), p => TogglePick(p.Uid), "Pick:", 520);
                var tools = Ui.Row(box, 90, 12, null, 0, "PickerTools");
                SheetButton(tools, "Auto-select", null, BtnBlue, AutoPick, true, -1, "PickAuto", 90);
                SheetButton(tools, "Clear", null, BtnGrey, ClearPick, true, 220, "PickClear", 90);
                var bottom = Ui.Row(box, 104, 12, null, 0, "PickerButtons");
                SheetButton(bottom, "Cancel", null, BtnGrey, () => { PickerPlan = null; Reopen(_pickTarget); }, true, 260, "PickCancel");
                SheetButton(bottom, _pickReplicate ? "Replicate" : "Climb", null, plan.Valid ? BtnRed : BtnGrey, ConfirmPick, plan.Valid, -1, "PickConfirm");
            }).Root.name = "Modal:Picker";
        }

        /// <summary>Eligible candidates: selected ones first, then copies / other Mythics by level.</summary>
        private List<PartItem> PickerCandidates(PartItem t, MergePlan plan)
        {
            var list = new List<PartItem>();
            var kind = PartsSystem.Def(Content, t).Kind;
            foreach (var p in PartPlanner.Candidates(State, Content, t))
            {
                bool copyOk = !_pickReplicate && plan.CopiesNeeded > 0 && p.DefId == t.DefId;
                bool otherOk = plan.FodderNeeded > 0 && p.DefId != t.DefId && (_pickReplicate || PartsSystem.Def(Content, p).Kind == kind);
                if (copyOk || otherOk || _picked.Contains(p.Uid)) list.Add(p);
            }
            list.Sort((a, b) =>
            {
                bool sa = _picked.Contains(a.Uid), sb = _picked.Contains(b.Uid);
                if (sa != sb) return sa ? -1 : 1;
                if (a.Level != b.Level) return a.Level.CompareTo(b.Level);
                return string.CompareOrdinal(a.Uid, b.Uid);
            });
            if (list.Count > 40) list.RemoveRange(40, list.Count - 40);
            return list;
        }

        /// <summary>Climb / replicate the selection; protected materials (locked, copies of an equipped Mythic) need a confirmation.</summary>
        public void ConfirmPick()
        {
            var plan = PickerPlan;
            if (plan == null || !plan.Valid) return;
            if (plan.NeedsConfirmation)
            {
                var names = new List<string>();
                foreach (var uid in plan.Protected)
                {
                    var p = PartsSystem.Get(State, uid);
                    if (p != null) names.Add(PartName(Content, p) + " (" + PartPlanner.ProtectReason(State, Content, p, Locks, plan.Replicate ? null : PartsSystem.Get(State, _pickTarget)) + ")");
                }
                Modal("Use protected parts?", b => Note(b, "This consumes: " + string.Join(", ", names) + "."),
                    new ModalButton("Cancel", null), new ModalButton("Use them", ExecutePick, Theme.Bad)).Root.name = "Modal:ConfirmProtected";
                return;
            }
            ExecutePick();
        }

        private void ExecutePick()
        {
            var plan = PickerPlan;
            string target = _pickTarget;
            if (plan == null || target == null) return;
            GameCommand cmd;
            if (plan.Replicate) { var r = new PartReplicate { TargetUid = target }; r.MaterialUids.AddRange(plan.Materials); cmd = r; }
            else { var m = new PartClimb { TargetUid = target }; m.MaterialUids.AddRange(plan.Materials); cmd = m; }
            foreach (var uid in plan.Materials) PartLocks.Set(State.PlayerId, uid, false);
            PickerPlan = null;
            _picked.Clear();
            Run(cmd, res => { if (res.Ok) Reopen(target); });
        }

        /// <summary>Auto-selected ladder materials for the next step (null + reason when not possible).</summary>
        public List<string> FindMergeMaterials(PartItem target, out string why)
        {
            var plan = PartPlanner.AutoMerge(State, Content, target, Locks);
            why = plan.Error;
            return plan.Valid ? plan.Materials : null;
        }

        // ---- Feed spares / Replicator sheet --------------------------------------------------------------

        /// <summary>The feed selection (uids) of the open Feed sheet.</summary>
        public IReadOnlyList<string> FeedSelection => _feedSel ?? (IReadOnlyList<string>)Array.Empty<string>();

        /// <summary>Metal the selection turns into (the rules' ValidateFeed; 0 for an empty selection).</summary>
        public long FeedPreviewMetal => _feedSel == null || _feedSel.Count == 0 ? 0 : PartsSystem.ValidateFeed(State, Content, _feedSel);

        /// <summary>Open the Feed sheet with every spare Common and Rare selected.</summary>
        public void OpenFeed()
        {
            _feedTab = 0;
            _feedSel = new List<string>();
            foreach (var p in PartPlanner.Feedable(State, Content, Locks)) if (p.Rarity <= (int)PartRarity.Rare) _feedSel.Add(p.Uid);
            ShowFeed();
        }

        /// <summary>The Replicator tab of the Feed sheet.</summary>
        public void OpenReplicator()
        {
            _feedTab = 1;
            _feedSel = _feedSel ?? new List<string>();
            ShowFeed();
        }

        public void ToggleFeed(string uid)
        {
            if (_feedSel == null) _feedSel = new List<string>();
            if (!_feedSel.Remove(uid)) _feedSel.Add(uid);
            ShowFeed();
        }

        /// <summary>Select (or, when all are selected, clear) every feedable spare of a rarity.</summary>
        public void ToggleFeedRarity(int rarity)
        {
            if (_feedSel == null) _feedSel = new List<string>();
            var of = PartPlanner.Feedable(State, Content, Locks).FindAll(p => p.Rarity == rarity);
            bool all = of.Count > 0 && of.TrueForAll(p => _feedSel.Contains(p.Uid));
            foreach (var p in of)
            {
                if (all) _feedSel.Remove(p.Uid);
                else if (!_feedSel.Contains(p.Uid)) _feedSel.Add(p.Uid);
            }
            ShowFeed();
        }

        public void ConfirmFeed()
        {
            if (_feedSel == null || _feedSel.Count == 0) return;
            var cmd = new PartFeed();
            cmd.Uids.AddRange(_feedSel);
            _feedSel = null;
            Ui.Clear(App.ModalLayer);
            Run(cmd);
        }

        private void ShowFeed()
        {
            Ui.Clear(App.ModalLayer);
            var feedable = PartPlanner.Feedable(State, Content, Locks);
            feedable.Sort((a, b) => a.Rarity != b.Rarity ? a.Rarity.CompareTo(b.Rarity) : string.CompareOrdinal(a.Uid, b.Uid));
            _feedSel.RemoveAll(u => !feedable.Exists(p => p.Uid == u));
            // two sheets (owner 2026-12-02): recycling spares (the Parts screen, everyone) and the Replicator (the Forge only)
            KitSheet("Feed", (box, m) =>
            {
                Kit.Title(box, _feedTab == 0 ? "Recycle spares" : "Replicator", 44, Color.white, TextAnchor.MiddleCenter, "SheetTitle");
                if (_feedTab == 0) FeedTab(box, feedable);
                else ReplicatorTab(box);
                SheetButton(box, "Close", null, BtnGrey, () => { _feedSel = null; m.Close(); }, true, -1, "FeedClose", 90);
            }).Root.name = "Modal:Feed";
        }

        private void FeedTab(Transform box, List<PartItem> feedable)
        {
            SheetLabel(box, "Recycle spare standard parts (not equipped, locked or forged; never Mythics) into Metal for the Mythic ladder: Common 1, Rare 2, Epic 6, Legendary 20. Their level Ore and runes come back.",
                23, SheetDim, "FeedRule");
            var chips = Ui.Row(box, 76, 10, null, 0, "FeedRarities");
            for (int r = 0; r <= (int)PartRarity.Legendary; r++)
            {
                int rr = r;
                int n = feedable.FindAll(p => p.Rarity == rr).Count;
                int sel = feedable.FindAll(p => p.Rarity == rr && _feedSel.Contains(p.Uid)).Count;
                var b = SheetButton(chips, PartArt.Rank(r) + " " + sel + "/" + n, null, sel > 0 ? Color.Lerp(KitV2.TileColors(r).bottom, KitV2.Navy, 0.2f) : BtnGrey,
                    () => ToggleFeedRarity(rr), n > 0, -1, "FeedRarity:" + r, 76);
            }
            if (feedable.Count == 0) SheetLabel(box, "No spare standard parts to recycle.", 26, SheetDim, "NothingToFeed", TextAnchor.MiddleCenter);
            else TileGrid(box, feedable, p => _feedSel.Contains(p.Uid), p => ToggleFeed(p.Uid), "FeedPart:", 600);
            long metal = FeedPreviewMetal;
            var sum = Ui.Row(box, 70, 10, null, 0, "FeedSummary");
            Ui.Size(SheetLabel(sum, _feedSel.Count + " part" + (_feedSel.Count == 1 ? "" : "s") + " selected", 28, Color.white, "FeedCount"), -1, -1, 1);
            var icon = Ui.Rect(sum, "MetalIcon");
            Ui.Size(icon, 60, 60, 0, 0);
            var ii = icon.gameObject.AddComponent<Image>(); ii.sprite = SummonArt.CurrencyIcon(Currencies.Metal); ii.preserveAspect = true; ii.raycastTarget = false;
            Kit.Title(sum, "+" + Fmt.Pay(metal, Currencies.Metal), 40, Theme.Hex(0xFFE14D), TextAnchor.MiddleRight, "FeedMetal");
            SheetButton(box, "Recycle " + _feedSel.Count, "+" + Fmt.Pay(metal, Currencies.Metal) + " (have " + Fmt.Num(State.Wallet.Get(Currencies.Metal)) + ")", _feedSel.Count > 0 ? BtnYellow : BtnGrey, ConfirmFeed, _feedSel.Count > 0, -1, "FeedConfirm");
        }

        private void ReplicatorTab(Transform box)
        {
            var cfg = Content.PartsConfig;
            int spare = PartPlanner.Candidates(State, Content, null).Count;
            SheetLabel(box, cfg.ReplicateMythics + " spare Mythics (any slot, base step, not awakened) + " + Fmt.Pay(cfg.ReplicateOre, Currencies.Ore) + " make 1 copy of a Mythic you own, for its ladder. You have "
                + spare + " spare Mythic" + (spare == 1 ? "" : "s") + ".", 23, SheetDim, "ReplicatorRule");
            // one tile per owned Mythic item (the equipped one first): tap → pick the 3 spares
            var reps = new List<PartItem>();
            var seen = new HashSet<string>();
            var all = new List<PartItem>(State.Parts.Items.Values);
            all.Sort((a, b) =>
            {
                int ea = PartsSystem.IsEquipped(State, a.Uid) ? 0 : 1, eb = PartsSystem.IsEquipped(State, b.Uid) ? 0 : 1;
                if (ea != eb) return ea.CompareTo(eb);
                return a.Rarity != b.Rarity ? b.Rarity.CompareTo(a.Rarity) : string.CompareOrdinal(a.Uid, b.Uid);
            });
            foreach (var p in all) if (PartsSystem.Def(Content, p).IsMythic && seen.Add(p.DefId)) reps.Add(p);
            if (reps.Count == 0) { SheetLabel(box, "You own no Mythic yet.", 26, SheetDim, "NoMythics", TextAnchor.MiddleCenter); return; }
            SheetLabel(box, "Which Mythic do you want a copy of?", 26, Color.white, "ReplicatorAsk", TextAnchor.MiddleCenter);
            TileGrid(box, reps, null, p => OpenMergePicker(p.Uid, true), "Replicate:", 600);
        }

        // ---- awakening ---------------------------------------------------------------------------

        /// <summary>Before/after preview of the one-time awakening (name, stats, the five skills swapped).</summary>
        public void AwakenModal(string uid)
        {
            var p = PartsSystem.Get(State, uid);
            if (p == null) return;
            var pv = PartPlanner.Awaken(State, Content, p);
            Ui.Clear(App.ModalLayer);
            Modal("Awaken " + pv.NameBefore, b =>
            {
                Ui.Label(b, pv.NameBefore + "  →  " + pv.NameAfter, Theme.FontLarge, Theme.Warn, TextAnchor.MiddleCenter).name = "AwakenNames";
                Note(b, "Once per part. Level, ladder step, runes and Forge are kept; level-1 stats ×2 and all five skills become their awakened versions.");
                // the shared stats sheet (now → awakened) and skill blocks (the numbers awakening raises in colour)
                var rows = new List<StatsRow>();
                var keys = new List<StatId>();
                foreach (var k in pv.StatsAfter.Flat.Keys) if (!keys.Contains(k)) keys.Add(k);
                foreach (var k in pv.StatsBefore.Flat.Keys) if (!keys.Contains(k)) keys.Add(k);
                foreach (var k in keys)
                {
                    var key = k;
                    pv.StatsBefore.Flat.TryGetValue(k, out double before);
                    pv.StatsAfter.Flat.TryGetValue(k, out double after);
                    rows.Add(StatsSheet.Row(KitMeta.StatIcon(k), Fmt.StatName(k), before, after, v => WormScreen.StatText(key, v)));
                }
                var pkeys = new List<StatId>();
                foreach (var k in pv.StatsAfter.Percent.Keys) if (!pkeys.Contains(k)) pkeys.Add(k);
                foreach (var k in pv.StatsBefore.Percent.Keys) if (!pkeys.Contains(k)) pkeys.Add(k);
                foreach (var k in pkeys)
                {
                    pv.StatsBefore.Percent.TryGetValue(k, out double before);
                    pv.StatsAfter.Percent.TryGetValue(k, out double after);
                    rows.Add(StatsSheet.Row(KitMeta.StatIcon(k), Fmt.StatName(k) + " %", before, after, v => "+" + Fmt.Pct(v)));
                }
                StatsSheet.Build(b, "Stats", rows, "Now", "Awakened", "AwakenStats");
                for (int i = 0; i < pv.SkillsAfter.Count; i++)
                {
                    var after = pv.SkillsAfter[i];
                    string before = i < pv.SkillsBefore.Count ? Fmt.SkillFull(Content.Skill(pv.SkillsBefore[i].SkillId)) : null;
                    SkillBlock.Build(b, after.Name, Fmt.SkillFull(Content.Skill(after.SkillId)), before, after.Unlocked, after.Unlocked ? null : UnlockShort(after.UnlockRarity), "AwakenSkill:" + i);
                }
                Ui.Label(b, pv.BlockReason == null ? "Cost: " + Fmt.Pay(pv.Cost, ProgressionCurrencies.PartAwakenCores) + " (have " + pv.Have + ")" : Fmt.Humanize(pv.BlockReason), Theme.FontSmall,
                    pv.BlockReason == null ? Theme.Good : Theme.Bad, TextAnchor.MiddleCenter).name = "AwakenCost";
            },
            new ModalButton("Cancel", () => Reopen(uid)),
            new ModalButton("Awaken (" + pv.Cost + ")", () => { if (pv.BlockReason == null) Run(new PartAwaken { Uid = uid }, _ => Reopen(uid)); else Reopen(uid); },
                pv.BlockReason == null ? Theme.Warn : Theme.Locked) { Enabled = pv.BlockReason == null });
        }

        private void SocketModal(string partUid, int slot)
        {
            Modal("Socket a rune", b =>
            {
                int n = 0;
                foreach (var r in SortedRunes())
                {
                    if (!string.IsNullOrEmpty(r.SocketedIn)) continue;
                    var rune = r;
                    n++;
                    Ui.Button(b, RuneShort(rune), () => Run(new RuneSocket { RuneUid = rune.Uid, PartUid = partUid, SlotIndex = slot }, _ => Reopen(partUid)),
                        Theme.RarityColor((Rarity)rune.Rarity), -1, 70);
                    if (n >= 8) break;
                }
                if (n == 0) Note(b, "No free runes.");
            }, new ModalButton("Close", () => Reopen(partUid)));
        }

        // ---- runes -------------------------------------------------------------------------------

        protected List<RuneItem> SortedRunes()
        {
            var list = new List<RuneItem>(State.Parts.Runes.Values);
            list.Sort((a, b) => a.Rarity != b.Rarity ? b.Rarity.CompareTo(a.Rarity) : string.CompareOrdinal(a.DefId + a.Uid, b.DefId + b.Uid));
            return list;
        }

        protected string RuneShort(RuneItem r)
        {
            var def = Content.PartsConfig.Runes.TryGetValue(r.DefId, out var d) ? d : null;
            var stat = PartsSystem.RuneStat(Content, r);
            string v = stat == null ? "" : stat.Percent != 0 ? "+" + Fmt.Pct(stat.Percent) : "+" + Fmt.Whole(stat.Flat);
            return (def?.Name ?? r.DefId) + " " + v;
        }

        /// <summary>
        /// Runes of the same kind and rarity, free to merge (not locked, not socketed), in groups of RuneMergeCount (a rune at the
        /// top rarity never merges): every full group, in inventory order.
        /// </summary>
        protected List<List<string>> RuneMergeGroups()
        {
            var cfg = Content.PartsConfig;
            var groups = new List<List<string>>();
            var open = new Dictionary<string, List<string>>();
            foreach (var r in SortedRunes())
            {
                if (r.Locked || !string.IsNullOrEmpty(r.SocketedIn) || r.Rarity >= (int)cfg.RuneMaxRarity) continue;
                string key = r.DefId + "|" + r.Rarity;
                if (!open.TryGetValue(key, out var g)) open[key] = g = new List<string>();
                g.Add(r.Uid);
                if (g.Count == cfg.RuneMergeCount) { groups.Add(new List<string>(g)); g.Clear(); }
            }
            return groups;
        }

        /// <summary>
        /// The rune inventory (owner, 2026-12-01: the parts inventory's look): the dark panel with its header ("Runes · N", Merge
        /// for every full group of three) and a 5-column grid of rarity tiles (the stat's icon, its value, a lock mark, a
        /// "socketed" mark), each opening the rune's sheet (lock, merge 3).
        /// </summary>
        protected void Runes(RectTransform body)
        {
            bool unlocked = Session.IsUnlocked(Features.Runes);
            if (!unlocked) Part(body, "runes:locked", "", b => Note(b, "Runes unlock later (" + Requirements.Describe(Content, Content.Feature(Features.Runes)?.Requires ?? new RequirementSet()) + ")."));
            var runes = SortedRunes();
            int rows = Mathf.Max(1, (runes.Count + GridColumns - 1) / GridColumns);
            float designH = Mathf.Max(PanelMinHeight, GridY + rows * GridStepY + 24);
            var wrap = Part(body, "runes:panel", "", b =>
            {
                var d = KitV2.DesignBlock(b, "RunePanel", designH, out _);
                var bg = d.gameObject.AddComponent<Image>();
                bg.raycastTarget = false;
                if (!KitV2.Skin(bg, "grid_panel")) bg.color = KitV2.GridPanel;
            });
            wrap.GetComponent<KitDesignFit>().SetDesignHeight(designH);
            var design = (RectTransform)wrap.Find("Design");
            var groups = RuneMergeGroups();
            Part(design, "runes:head", K(runes.Count, groups.Count), d =>
            {
                KitV2.Box(d, "grid_edge", 0, 0, 1080, 8, KitV2.Ink, 1, 0, null, null, "PanelEdge");
                var head = KitV2.Box(d, "grid_header", 0, 8, 1080, 133, KitV2.GridHeader, 1, 0, null, null, "InventoryHead");
                KitV2.Box(head.rectTransform, "grid_header_edge", 0, 128, 1080, 5.3f, KitV2.Ink, 1, 0, null, null, "HeadEdge");
                var t = KitV2.Text(d, "Runes · " + runes.Count, 250, 43, 600, 59, 53.3f, Color.white, TextAnchor.MiddleCenter, "RuneTitle");
                KitFit.On(t, 28);
                var merge = KitV2.SmallButton(d, "button_small_yellow", 874, 29, 179, 85, KitV2.Yellow, "Merge", MergeAllRunes, "MergeRunes");
                merge.interactable = groups.Count > 0;
                if (groups.Count > 0) KitV2.Badge((RectTransform)merge.transform, "MergeBadge");
            });
            const float tile = 180;
            for (int i = 0; i < runes.Count; i++)
            {
                var rune = runes[i];
                var stat = PartsSystem.RuneStat(Content, rune);
                string value = stat == null ? "" : stat.Percent != 0 ? "+" + Fmt.Pct(stat.Percent) : "+" + Fmt.Whole(stat.Flat);
                var cell = Part(design, "rune:" + rune.Uid, K(rune.Rarity, rune.Locked, rune.SocketedIn ?? "", value), g =>
                {
                    var icon = stat != null ? Kit3Art.Get(KitMeta.StatIcon(stat.Stat)) : null;
                    var slot = KitV2.RewardSlot(g, icon, value, tile, rune.Rarity, "open", "Rune:" + rune.Uid);
                    Ui.Stretch(slot);
                    // small corner marks (owner 2026-12-02: the "IN PART" chip covered the icon): the lock top-right, "in a part" top-left
                    if (rune.Locked) CornerMark(slot, KitV2.LockSprite(), new Vector2(1, 1), "LockMark");
                    if (!string.IsNullOrEmpty(rune.SocketedIn)) CornerMark(slot, Kit3Art.Get(Kit3Art.Icons + "equip"), new Vector2(0, 1), "SocketedMark");
                    KitV2.Tap(slot, () => RuneSheet(rune.Uid)); // the slot's art takes no taps: the kit's hit area (a tap did nothing)
                });
                KitV2.At(cell, GridX + (i % GridColumns) * GridStepX + (PartTileView.GridTile - tile) / 2, GridY + (i / GridColumns) * GridStepY + 10, tile, tile);
            }
            if (runes.Count == 0)
                Part(design, "runes:empty", "", d => KitV2.Text(d, "No runes yet. Runes come from loot and the Shop.", 80, 220, 920, 160, 38, Theme.Hex(0xD8C8B0), TextAnchor.MiddleCenter, "EmptyNote", false));
        }

        /// <summary>A small icon mark in a corner of a rune tile (the lock, "in a part").</summary>
        private static void CornerMark(RectTransform slot, Sprite sprite, Vector2 corner, string name)
        {
            if (sprite == null) return;
            var img = Ui.Panel(slot, Color.white, name);
            img.sprite = sprite; img.preserveAspect = true; img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            rt.anchorMin = rt.anchorMax = rt.pivot = corner;
            rt.sizeDelta = new Vector2(52, 52);
            rt.anchoredPosition = new Vector2(corner.x > 0.5f ? -8 : 8, -8);
        }

        /// <summary>The name of the part a rune sits in.</summary>
        private string SocketedName(string partUid) => State.Parts.Items.TryGetValue(partUid, out var p) ? PartsSystem.DisplayName(Content, p) : "a part";

        /// <summary>Merges every full group of three (one RuneMerge each, in order).</summary>
        public void MergeAllRunes()
        {
            var groups = RuneMergeGroups();
            void Next(int k)
            {
                if (k >= groups.Count) return;
                var cmd = new RuneMerge();
                cmd.RuneUids.AddRange(groups[k]);
                Run(cmd, r => { if (r != null && r.Ok) Next(k + 1); });
            }
            Next(0);
        }

        /// <summary>A rune's sheet ("Modal:Rune"): its stat, rarity and socket; Lock / Unlock and Merge 3 (with two free twins).</summary>
        public void RuneSheet(string uid)
        {
            if (!State.Parts.Runes.TryGetValue(uid, out var rune)) return;
            var def = Content.PartsConfig.Runes.TryGetValue(rune.DefId, out var d) ? d : null;
            List<string> group = null;
            foreach (var g in RuneMergeGroups()) if (g.Contains(uid)) { group = g; break; }
            KitSheet("Modal:Rune", (b, modal) =>
            {
                Kit.Title(b, RuneShort(rune), 46, Color.white, TextAnchor.MiddleCenter, "RuneName");
                // what it does (owner 2026-12-02: "no idea what they do"): the stat it adds to the worm while socketed in a part
                var stat = PartsSystem.RuneStat(Content, rune);
                string where = string.IsNullOrEmpty(rune.SocketedIn) ? "Socket it into a part: while it sits there, the worm gets this." : "Socketed in " + SocketedName(rune.SocketedIn) + ": the worm gets this.";
                SkillBlock.Build(b, "Rune", (stat != null ? SkillText.Stat(stat) : "") + " for the worm. " + where, null, true, ((Rarity)rune.Rarity).ToString(), "RuneEffect");
                SheetLabel(b, (Rarity)rune.Rarity + " rune" + (string.IsNullOrEmpty(rune.SocketedIn) ? "" : " · socketed in a part"), 28, SheetDim, "RuneInfo", TextAnchor.MiddleCenter);
                SheetLabel(b, "Three identical runes of the same rarity merge into one of the next rarity.", 24, SheetDim, "RuneHint", TextAnchor.MiddleCenter);
                var row = Ui.Row(b, 104, 16, null, 0, "Buttons");
                SheetButton(row, rune.Locked ? "Unlock" : "Lock", null, rune.Locked ? BtnRed : BtnBlue,
                    () => { modal.Close(); Run(new RuneLock { RuneUid = rune.Uid, Locked = !rune.Locked }, _ => RuneSheet(uid)); }, true, -1, "RuneLock");
                SheetButton(row, "Merge " + Content.PartsConfig.RuneMergeCount, null, BtnYellow,
                    () => { modal.Close(); var cmd = new RuneMerge(); cmd.RuneUids.AddRange(group); Run(cmd); }, group != null, -1, "RuneMerge");
                SheetButton(b, "Close", null, BtnGrey, () => modal.Close(), true, -1, "Close", 90);
            });
        }
    }
}
