using System;
using RogueStars.Client.World.Anim;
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
    /// Owned aliens (aliens pass), a main tab (owner, 2026-12-01): squad selection and starring up, nothing else (breeding is the
    /// City's Breeding Pen, work the City's worker mode). The squad on its stage (tap a seat to choose who flies along: the
    /// Launch Pod's seats), the collection's bonus row and the collection grid; a tap on an alien opens its sub-menu
    /// (<see cref="ShowAlien"/>): the alien on its lit rarity pedestal, the ability of its star, what the next star changes, how
    /// often it acts, its synergies and traits; star up and join / leave the squad. No levels, no stats.
    /// </summary>
    public sealed class AliensScreen : UiScreen
    {
        public override string Title => "Aliens";
        /// <summary>A main tab (owner, 2026-12-01: in the Arena's place in the nav).</summary>
        protected override string ActiveMainTab => "aliens";

        private List<OwnedAlien> Sorted()
        {
            var list = new List<OwnedAlien>(State.Aliens.Owned.Values);
            list.Sort((a, b) =>
            {
                var ra = Content.AlienType(a.TypeId)?.Rarity ?? Rarity.Common;
                var rb = Content.AlienType(b.TypeId)?.Rarity ?? Rarity.Common;
                return ra != rb ? rb.CompareTo(ra) : string.CompareOrdinal(a.TypeId, b.TypeId);
            });
            return list;
        }

        /// <summary>The collection / summon chips sit at the bottom (kit chip tabs in the footer).</summary>

        private bool CanSummon => Features.IsUnlocked(State, Content, GachaSystem.FeatureFor(GachaType.Alien));

        /// <summary>In place: the stage, the bonus row and every collection card are keyed parts.</summary>
        protected override bool InPlace => true;

        /// <summary>The alien whose sub-menu is open, or null.</summary>
        public string OpenAlien { get; private set; }
        private UiModal _sheet;

        private RectTransform _rail;
        private bool _railShop;

        protected override void Build(RectTransform body)
        {
            // Collection / Shop as the side rail (owner playtest 2026-12-02); Shop opens the Shop's Aliens pulls
            bool canSummon = CanSummon;
            if (_rail == null || _railShop != canSummon)
            {
                _railShop = canSummon;
                var tabs = new List<SideTabs.Tab> { new SideTabs.Tab("collection", "Collection", SideTabs.Icon("icon_aliens", "alien")) };
                if (canSummon) tabs.Add(new SideTabs.Tab("shop", "Shop", SideTabs.Icon("icon_shop_portal", "portal")));
                _rail = SideTabs.Build(Root, body, tabs, "collection", id => { if (id == "shop") App.Router.Push(new ShopScreen(GachaType.Alien)); }, _rail);
            }
            int slots = CitySystem.SquadSlots(State, Content);
            var aliens = Sorted();

            var squadKey = new System.Text.StringBuilder().Append(slots).Append('|');
            foreach (var id in AlienSystem.ActiveSquad(State, Content))
                squadKey.Append(id).Append(State.Aliens.Owned.TryGetValue(id, out var sq) ? sq.Stars : 0).Append(',');
            squadKey.Append(State.Aliens.Squad.Count).Append('|').Append(SquadHint(Content, State.Aliens.Squad));
            Part(body, "stage", squadKey.ToString(), b => Stage(b, slots));

            // the bonus row: what the collection gives (squad seats, aliens owned, their work power)
            double work = 0;
            foreach (var o in aliens) work += AlienSystem.WorkPower(Content, o);
            var bonus = new List<StatsRow>
            {
                StatsSheet.Row(KitMeta.Icon("upgrade"), "Squad seats", State.Aliens.Squad.Count + "/" + Math.Max(0, slots), name: "Stat:Squad"),
                StatsSheet.Row(KitMeta.Icon("alien"), "Owned", aliens.Count + "/" + Content.AlienTypes.Count, name: "Stat:Owned"),
                StatsSheet.Row(KitMeta.Icon("energy"), "Work power", "+" + Fmt.Whole(work) + "%", name: "Stat:Work"),
            };
            Part(body, "bonus", K(bonus[0].Value, bonus[1].Value, bonus[2].Value), b => StatsSheet.Build(b, "Collection", bonus, name: "BonusBar")); // the shared stats sheet

            if (aliens.Count == 0) { Part(body, "empty", "", b => Note(b, "No aliens yet. Pull them in the Shop (Aliens) or find them in events.")); return; }
            Part(body, "ribbon", "", b => Kit.Ribbon(b, "Collection", new Color32(0x2E, 0x7A, 0x5A, 255), 76));
            var grid = Part(body, "grid", "", b =>
            {
                var g = Ui.Grid(b, new Vector2(CardW, CardH), 4, CardGap);
                g.GetComponent<UnityEngine.UI.GridLayoutGroup>().childAlignment = TextAnchor.UpperLeft;
            });
            foreach (var owned in aliens)
            {
                var a = owned;
                long shards = State.Wallet.Get(Currencies.AlienShards(a.TypeId));
                Part(grid, "alien:" + a.TypeId, K(a.Stars, shards, AlienSystem.StarCost(Content, a), State.Aliens.Squad.Contains(a.TypeId)), g => CollectionCard(g, a));
            }
        }

        public const float CardW = 223, CardH = 268, CardGap = 12;

        /// <summary>The alien's picture: its art, else the drawn critter in the alien's colour. <paramref name="spriteName"/> is the name when art exists.</summary>
        private Image Portrait(Transform parent, OwnedAlien a, string spriteName)
        {
            var art = ArtCatalog.Alien(a.TypeId);
            var portrait = Ui.Panel(parent, Color.white, art != null ? spriteName : "AlienCritter");
            portrait.sprite = art != null ? art : HudArt.AlienCritter(FallbackColor(a.TypeId)); // one colour per alien until its art exists
            portrait.preserveAspect = true;
            portrait.raycastTarget = false;
            return portrait;
        }

        /// <summary>The game rarity (0..4) of an alien, for its kit v3 look (<see cref="KitRarity"/>, <see cref="KitReveal"/>).</summary>
        private int RarityOf(string typeId) => (int)(Content.AlienType(typeId)?.Rarity ?? Rarity.Common);

        public const float StageHeight = 600, SeatWidth = 270;

        /// <summary>
        /// The stage (read-only): the squad's aliens (up to three) on their lit rarity pedestals (<c>04 pedestal_&lt;tier&gt;</c> +
        /// a breathing <c>aura_&lt;tier&gt;</c>, <see cref="KitReveal.Pedestal"/>) in a <c>05 frame_portal</c> window on the calm
        /// nebula; empty seats are dark, unlit pedestals. Seats are set at the Launch Pod in the City (said under the title).
        /// </summary>
        private void Stage(RectTransform body, int slots)
        {
            var stage = KitShop.Piece(body, Kit3Art.Panels + "frame_portal", "Stage");
            if (stage.sprite == null) stage.color = Theme.Hex(0x1E1838);
            Ui.Size(stage, -1, StageHeight);
            // the window: the nebula, dimmed and cooled so the pedestals carry the light, a soft violet floor under the seats
            var window = Ui.Panel(stage.transform, Theme.Hex(0x120E26), "StageWindow");
            window.raycastTarget = false;
            KitShop.Anchor(window.rectTransform, 0, 0, 1, 1);
            Ui.Stretch(window.rectTransform, 26, 30, 26, 30);
            window.transform.SetAsFirstSibling();
            var sky = Kit.CoverArt(window, "backdrop_menu", 0.35f);
            if (sky != null) sky.color = new Color(0.42f, 0.38f, 0.58f, 1);
            var floor = Ui.Panel(window.transform, new Color(0.55f, 0.42f, 1f, 0.2f), "FloorGlow");
            floor.sprite = UiShapes.Circle; floor.raycastTarget = false;
            KitShop.Anchor(floor.rectTransform, -0.1f, -0.22f, 1.1f, 0.3f);

            var title = Kit.Title(stage.transform, SquadTitle(State.Aliens.Squad.Count, slots), 38, Color.white, TextAnchor.UpperCenter, "SquadTitle");
            KitShop.Anchor(title.rectTransform, 0, 1, 1, 1);
            title.rectTransform.offsetMin = new Vector2(30, -92); title.rectTransform.offsetMax = new Vector2(-30, -42);
            KitFit.On(title, 20);
            var where = Ui.Label(stage.transform, SquadWhere, 22, Theme.Cream, TextAnchor.UpperCenter, "SquadWhere");
            KitShop.Anchor(where.rectTransform, 0, 1, 1, 1);
            where.rectTransform.offsetMin = new Vector2(30, -126); where.rectTransform.offsetMax = new Vector2(-30, -92);

            var squad = AlienSystem.ActiveSquad(State, Content);
            int shown = Math.Max(1, Math.Min(3, Math.Max(squad.Count, Math.Min(3, slots)))); // no seats yet: one dark pedestal
            float[] xs = { 0.2f, 0.5f, 0.8f };
            float[] ys = { 92, 112, 92 };
            for (int i = 0; i < shown; i++)
            {
                int k = shown == 1 ? 1 : shown == 2 ? (i == 0 ? 0 : 2) : i; // one: centred, two: left and right
                bool filled = i < squad.Count && State.Aliens.Owned.ContainsKey(squad[i]);
                var a = filled ? State.Aliens.Owned[squad[i]] : null;
                var st = KitReveal.Pedestal(stage.transform, filled ? RarityOf(a.TypeId) : 0, SeatWidth, "Seat:" + i);
                var seat = st.Root;
                seat.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                seat.anchorMin = seat.anchorMax = new Vector2(xs[k], 0);
                seat.pivot = new Vector2(0.5f, 0);
                seat.anchoredPosition = new Vector2(0, ys[k]);
                if (filled)
                {
                    // lit: the pedestal's own light and the aura at full strength, the alien standing on the disc
                    var pic = Portrait(seat, a, "StageSprite");
                    var rt = pic.rectTransform;
                    rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.17f); rt.pivot = new Vector2(0.5f, 0);
                    rt.sizeDelta = new Vector2(SeatWidth * 0.86f, SeatWidth * 0.9f); rt.anchoredPosition = Vector2.zero;
                    UiCreature.Attach(pic, true);
                    var nm = Kit.Title(seat, (Content.AlienType(a.TypeId)?.Name ?? a.TypeId) + " " + Fmt.Stars(a.Stars), 26, Color.white, TextAnchor.UpperCenter, "SeatName");
                    nm.rectTransform.anchorMin = new Vector2(-0.1f, 0); nm.rectTransform.anchorMax = new Vector2(1.1f, 0);
                    nm.rectTransform.pivot = new Vector2(0.5f, 1); nm.rectTransform.sizeDelta = new Vector2(0, 40); nm.rectTransform.anchoredPosition = new Vector2(0, -20);
                    KitFit.On(nm, 18);
                    string id = a.TypeId;
                    KitV2.Tap(seat, () => ShowAlien(id));
                }
                else
                {
                    // an empty seat: a dark, unlit pedestal
                    if (st.Aura != null) st.Aura.gameObject.SetActive(false);
                    if (st.Pedestal != null) st.Pedestal.color = new Color(0.45f, 0.45f, 0.55f, 0.55f);
                    bool open = i < slots && CitySystem.LaunchPod(State) != null;
                    var empty = Kit.Title(seat, open ? "+\nChoose" : "Empty\nseat", 28, new Color(1, 1, 1, open ? 0.85f : 0.55f), TextAnchor.MiddleCenter, "EmptySeat");
                    empty.rectTransform.anchorMin = empty.rectTransform.anchorMax = new Vector2(0.5f, 0.45f);
                    empty.rectTransform.sizeDelta = new Vector2(220, 120); empty.rectTransform.anchoredPosition = Vector2.zero;
                    if (open) KitV2.Tap(seat, SeatPicker);
                }
            }
            string hint = SquadHint(Content, State.Aliens.Squad);
            if (hint != null)
            {
                var h = Ui.Label(stage.transform, hint, Theme.FontSmall, Theme.Warn, TextAnchor.UpperCenter, "SquadHint");
                KitShop.Anchor(h.rectTransform, 0, 1, 1, 1);
                h.rectTransform.offsetMin = new Vector2(40, -170); h.rectTransform.offsetMax = new Vector2(-40, -126);
            }
        }

        /// <summary>How the squad is set (here: tap a seat; the seats come from the Launch Pod in the City).</summary>
        public const string SquadWhere = "Tap a seat to choose who flies with you.";

        /// <summary>
        /// Who takes a free seat: every owned alien not in the squad, best rarity and stars first, with where it works now (joining
        /// the squad takes it off that job: squad aliens work nowhere else).
        /// </summary>
        public void SeatPicker()
        {
            var pod = CitySystem.LaunchPod(State);
            if (pod == null) return;
            Ui.Clear(App.ModalLayer);
            Modal("Choose a squad member", b =>
            {
                int n = 0;
                foreach (var a in Sorted())
                {
                    if (State.Aliens.Squad.Contains(a.TypeId)) continue;
                    n++;
                    string id = a.TypeId;
                    var work = CitySystem.Building(State, a.WorkBuildingId);
                    string where = work != null ? " · leaves " + (Content.Blueprint(work.BlueprintId)?.Name ?? "its job") : "";
                    Ui.Button(b, (Content.AlienType(id)?.Name ?? id) + " " + Fmt.Stars(a.Stars) + where,
                        () => { Ui.Clear(App.ModalLayer); Run(new AlienAssign { AlienTypeId = id, BuildingUid = pod.Uid }); }, Theme.Button, -1, 84).name = "Seat:" + id;
                }
                if (n == 0) Note(b, "Every alien already flies with the squad.").name = "NoneLeft";
            }, new ModalButton("Close", null)).Root.name = "Modal:Seat";
        }

        /// <summary>A collection card: rarity colour, picture, stars, a star-up "!" when it can star up, a shard progress pill. Tap: its sub-menu.</summary>
        private void CollectionCard(Transform grid, OwnedAlien a)
        {
            var def = Content.AlienType(a.TypeId);
            var color = Theme.RarityColor(def?.Rarity ?? Rarity.Common);
            Kit.RarityCard(grid, "Alien:" + a.TypeId, color, () => ShowAlien(a.TypeId), out var c, 28, 10, 4, false, null, 0.42f);
            var pic = Portrait(c, a, "AlienSprite");
            Ui.Size(pic, -1, 132, 1);
            UiCreature.Attach(pic, true); // idle sway only on the cards
            var name = Ui.Display(c, def?.Name ?? a.TypeId, 24, Color.Lerp(color, Color.white, 0.6f), TextAnchor.MiddleCenter, "Name");
            Ui.Size(name, -1, 30, 1);
            KitFit.On(name, 14);
            bool inSquad = State.Aliens.Squad.Contains(a.TypeId);
            var row = Ui.Row(c, 34, 6, null, 0, "Stars");
            row.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
            Kit.LevelBadge(row, Fmt.Stars(a.Stars), Theme.Gold, 32);
            if (inSquad)
            {
                // a squad member: the Launch Pod's icon in the card's top-left corner (owner playtest 2026-12-02: the "SQUAD" pill
                // did not fit beside the stars and was cut)
                var mark = Ui.Rect(c.parent != null ? c.parent : c, "InSquad");
                mark.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().ignoreLayout = true;
                mark.anchorMin = mark.anchorMax = new Vector2(0, 1); mark.pivot = new Vector2(0, 1);
                mark.sizeDelta = new Vector2(52, 52); mark.anchoredPosition = new Vector2(6, -6);
                var mi = mark.gameObject.AddComponent<UnityEngine.UI.Image>();
                mi.sprite = KitArt.Get("icon_launch_pod") ?? HudArt.AlienCritter(Theme.Good); mi.preserveAspect = true; mi.raycastTarget = false;
            }
            long shards = State.Wallet.Get(Currencies.AlienShards(a.TypeId));
            long need = AlienSystem.StarCost(Content, a);
            bool max = a.Stars >= AlienSystem.MaxStars;
            Kit.ProgressPill(c, max ? 1 : need > 0 ? Mathf.Clamp01((float)shards / need) : 0, shards >= need && !max ? Theme.Good : Theme.Blue, max ? "MAX" : shards + "/" + need, 30);
            if (!max && shards >= need) KitV2.Badge((RectTransform)c.transform, "StarUpBadge");
        }

        // ---- the alien's sub-menu ------------------------------------------------------------------

        /// <summary>
        /// Open an alien's sub-menu (a sheet over the screen): its picture on its lit rarity pedestal, name, rarity tag, stars and
        /// synergies; the ability, next star, frequency and traits; Star up and the squad (join / leave). No breeding, no work
        /// (owner, 2026-12-01: the City's). <paramref name="celebrate"/>: a star-up just landed (<c>04 upgrade_effect</c> on the pedestal).
        /// </summary>
        public void ShowAlien(string typeId, bool celebrate = false)
        {
            if (typeId == null || !State.Aliens.Owned.TryGetValue(typeId, out var a)) return;
            Ui.Clear(App.ModalLayer); // one sheet at a time (its Work picker included)
            OpenAlien = typeId;
            var def = Content.AlienType(typeId);
            var sheet = Modal(def?.Name ?? typeId, b => AlienSheet(b, a, celebrate), new ModalButton("Close", null));
            sheet.Root.name = "Modal:Alien";
            sheet.Closed += () => { if (_sheet == sheet) { _sheet = null; OpenAlien = null; } };
            _sheet = sheet;
        }

        private void AlienSheet(RectTransform body, OwnedAlien a, bool celebrate)
        {
            var def = Content.AlienType(a.TypeId);
            int rarity = RarityOf(a.TypeId);
            var look = KitRarity.Of(rarity);
            var color = Theme.RarityColor(def?.Rarity ?? Rarity.Common);
            var card = Ui.Column(body, 14, 0, null, "AlienDetail");

            // the alien on its lit pedestal, and who it is
            var head = Ui.Row(card, 330, 16, null, 0, "Head");
            var holder = Ui.Rect(head, "StageHolder");
            Ui.Size(holder, 300, 330, 0, 0);
            var st = KitReveal.Pedestal(holder, rarity, 275, "DetailStage");
            st.Root.anchorMin = st.Root.anchorMax = new Vector2(0.5f, 0); st.Root.pivot = new Vector2(0.5f, 0);
            st.Root.anchoredPosition = Vector2.zero;
            var portrait = Portrait(st.Root, a, "DetailSprite");
            var prt = portrait.rectTransform;
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.17f); prt.pivot = new Vector2(0.5f, 0);
            prt.sizeDelta = new Vector2(240, 250); prt.anchoredPosition = Vector2.zero;
            UiCreature.Attach(portrait, true);
            if (celebrate) KitReveal.Flash(st.Root, Kit3Art.Rewards + "upgrade_effect", 1.1f, "StarUpFlash");

            var who = Ui.Column(head, 10, 0, null, "Who");
            Ui.Size(who, -1, -1, 1);
            who.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
            var tags = Ui.Row(who, 56, 10, null, 0, "Tags");
            tags.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            tags.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
            // no rarity ribbon: the frame colour shows it (owner playtest 2026-12-01); the stars are on the progression sheet
            var syn = Ui.Label(who, SynergyLine(def), 26, Color.Lerp(color, Color.white, 0.55f), TextAnchor.MiddleLeft, "Synergies");
            syn.textWrappingMode = TextWrappingModes.Normal;
            var workAt = CitySystem.Building(State, a.WorkBuildingId);
            bool inSquad = State.Aliens.Squad.Contains(a.TypeId);
            string work = inSquad ? "Flies with the squad" : workAt != null ? "Works at " + (Content.Blueprint(workAt.BlueprintId)?.Name ?? workAt.Uid) : "Idle";
            var wl = Ui.Label(who, work + " · work +" + Fmt.Whole(AlienSystem.WorkPower(Content, a)) + "%", 22, Theme.TextDim, TextAnchor.MiddleLeft, "WorkLine");
            wl.textWrappingMode = TextWrappingModes.Normal;

            // its one ability at its star, what the next star changes, and how often it acts (Speed)
            // the shared skill block: the numbers the next star changes in colour
            var ab = Ability(Content, a);
            var nx = NextStar(Content, a);
            SkillBlock.Build(card, ab.Title, ab.Text, nx?.Text, true, Fmt.Whole(a.Stars) + "★", "Ability");
            if (nx != null) SkillBlock.Build(card, nx.Value.Title, nx.Value.Text, ab.Text, false, null, "NextStar");
            var box = Kit.Card(card, KitTone.Raised, 34, 8, "AbilityBox"); // room inside the frame's rim (the text touched it)
            Note(box, ActsText(AlienSystem.ActsEvery(Content, a)) + " · numbers are % of the worm's ATK / max HP").name = "Acts";
            Note(box, TraitsLine(Content, a)).name = "Traits";

            long shards = State.Wallet.Get(Currencies.AlienShards(a.TypeId));
            long need = AlienSystem.StarCost(Content, a);
            bool maxed = a.Stars >= AlienSystem.MaxStars;
            // its stars on the shared progression sheet: 1★–10★ (tier stars marked), the shards for the next star
            ProgressionSheet.Build(card, "Stars", ProgressionSheet.Stars(a.Stars, AlienSystem.MaxStars, s => AlienSystem.IsTierStar(Content, s) ? "tier" : ""),
                maxed ? 1 : need > 0 ? Mathf.Clamp01((float)shards / need) : 0, maxed ? "MAX" : shards + " / " + need + " shards",
                maxed ? null : "Next star: " + (a.Stars + 1) + "★ for " + need + " " + (def?.Name ?? "") + " shards (from Alien pulls and duplicates).", "StarProgress", "ShardText");
            StarUpCompare(card, a);
            var row = Ui.Row(card, 90, 10, null, 0, "Actions");
            string id = a.TypeId;
            Kit.Button(row, a.Stars >= AlienSystem.MaxStars ? "Max ★" : "Star up\n<size=20>" + shards + "/" + need + " shards</size>",
                () => Run(new AlienStarUp { AlienTypeId = id }, r => { if (r == null || r.Ok) ShowAlien(id, true); }), KitButtonColor.Gold, -1, 90, a.Stars < AlienSystem.MaxStars && shards >= need, 26).name = "StarUp";
            // the squad (owner, 2026-12-01: squad selection lives here); joining takes the alien off its City job
            var pod = CitySystem.LaunchPod(State);
            int seats = CitySystem.SquadSlots(State, Content);
            bool full = AlienSystem.ActiveSquad(State, Content).Count >= seats;
            if (inSquad)
                Kit.Button(row, "Leave squad", () => Run(new AlienAssign { AlienTypeId = id, BuildingUid = null }, _ => ShowAlien(id)), KitButtonColor.Secondary, -1, 90, true, 26).name = "LeaveSquad";
            else
                Kit.Button(row, full ? "Squad full" : "Join squad", () => Run(new AlienAssign { AlienTypeId = id, BuildingUid = pod?.Uid }, _ => ShowAlien(id)), KitButtonColor.Positive, -1, 90, pod != null && !full, 26).name = "JoinSquad";
        }

        /// <summary>
        /// The star-up preview: the shared <see cref="StatsSheet"/> (now → next star): stars and work
        /// power at the next star, the gain in green. Nothing at max stars.
        /// </summary>
        private void StarUpCompare(Transform parent, OwnedAlien a)
        {
            if (a.Stars >= AlienSystem.MaxStars || Content.AlienType(a.TypeId) == null) return;
            var next = new OwnedAlien { TypeId = a.TypeId, Stars = a.Stars + 1, Traits = a.Traits };
            var rows = new List<StatsRow>
            {
                StatsSheet.Row(KitMeta.Icon("upgrade"), "Stars", a.Stars, next.Stars, v => Fmt.Whole(v) + "★"),
                StatsSheet.Row(KitMeta.Icon("alien"), "Work power", AlienSystem.WorkPower(Content, a), AlienSystem.WorkPower(Content, next), v => Fmt.Whole(v) + "%"),
            };
            StatsSheet.Build(parent, "Star up", rows, Fmt.Whole(a.Stars) + "★", Fmt.Whole(next.Stars) + "★", "StarCompare");
        }

        /// <summary>"Squad 2/3"; without housing slots (or fewer slots than members): "Squad 2 · build housing for slots" (AL1).</summary>
        public static string SquadTitle(int members, int slots) =>
            slots <= 0 || members > slots ? "Squad " + members + " · build the Launch Pod for seats" : "Squad " + members + "/" + slots;

        /// <summary>A stable colour per alien id for the drawn critter of an alien without art (no two aliens share the same face).</summary>
        public static Color FallbackColor(string typeId)
        {
            uint h = 2166136261;
            foreach (char ch in typeId ?? "") { h ^= ch; h *= 16777619; }
            return Color.HSVToRGB((h % 360) / 360f, 0.55f, 0.95f);
        }

        /// <summary>The ability of the alien's star: its name ("Stone Guard") and text ("Guard the worm: … 20% less.").</summary>
        public static (string Title, string Text) Ability(ContentDb content, OwnedAlien a)
        {
            var skill = content.Skill(AlienSystem.ArchetypeSkillId(content, a));
            if (skill == null) return ("Ability", "none");
            return (BattlePlaybackScreen.AbilityName(skill.Id, content.AlienType(a.TypeId)?.Name, content), SkillText.Full(skill));
        }

        /// <summary>
        /// What the next star brings ("Next: 4★" and its text) or, between tier stars of a small range, the next tier star that changes the
        /// ability ("Next: 3★ (tier star)"); null at 10★.
        /// </summary>
        public static (string Title, string Text)? NextStar(ContentDb content, OwnedAlien a)
        {
            if (a.Stars >= AlienSystem.MaxStars) return null;
            string now = SkillText.Full(content.Skill(AlienSystem.ArchetypeSkillId(content, a)));
            for (int star = a.Stars + 1; star <= AlienSystem.MaxStars; star++)
            {
                string text = SkillText.Full(content.Skill(AlienSystem.AbilityAt(content, a.TypeId, star)));
                if (text == now) continue;
                return ("Next: " + star + "★" + (AlienSystem.IsTierStar(content, star) ? " (tier star)" : ""), text);
            }
            return null;
        }

        /// <summary>"Bleed · Fire · Radiation · Combo" (the synergies its ability serves).</summary>
        public static string SynergyLine(AlienTypeDef def)
        {
            if (def == null) return "";
            var names = new List<string>();
            foreach (var f in def.Synergies) names.Add(SkillText.FamilyName(f));
            return string.Join(" · ", names);
        }

        /// <summary>"Traits: Swift (+15% Speed: acts more often.) · Twin (+1 stack on every 2nd action.)" or "Traits: none".</summary>
        public static string TraitsLine(ContentDb content, OwnedAlien a)
        {
            if (a.Traits.Count == 0) return "Traits: none";
            var parts = new List<string>();
            foreach (var t in a.Traits)
            {
                var tr = content.AlienTrait(t);
                parts.Add(tr == null ? t : tr.Name + " (" + TraitText(tr).TrimEnd('.') + ")");
            }
            return "Traits: " + string.Join(" · ", parts);
        }

        /// <summary>A trait's description with display names (work traits name the resources: "+15% Hero XP, Schematics and Signals production when working").</summary>
        public static string TraitText(AlienTraitDef tr)
        {
            if (tr.Kind != AlienTraitKind.Work) return tr.Description ?? "";
            var names = tr.WorkCurrencies.ConvertAll(c => Fmt.CurrencyName(c));
            string what = names.Count == 0 ? "" : names.Count == 1 ? names[0] + " " : string.Join(", ", names.GetRange(0, names.Count - 1)) + " and " + names[names.Count - 1] + " ";
            return "+" + Fmt.OneDecimal(tr.WorkPct) + "% " + what + "production when working.";
        }

        /// <summary>A squad hint (review: Freeze resets Chill, so Frostmite works against Shiverpup's Chill), or null.</summary>
        public static string SquadHint(ContentDb content, List<string> squad)
        {
            bool chill = false, freeze = false;
            foreach (var id in squad)
            {
                var s = content.Skill(AlienSystem.AbilityAt(content, id, 1));
                if (s == null) continue;
                foreach (var t in s.Triggers)
                {
                    if (t.Effect != EffectKind.ApplyStatus) continue;
                    if (t.Status == StatusId.Chill) chill = true;
                    if (t.Status == StatusId.Freeze) freeze = true;
                }
            }
            return chill && freeze ? "Heads-up: any Freeze resets Chill, so a Freeze alien works against a Chill alien." : null;
        }

        /// <summary>"acts about every 3 turns" / "every 2.5 turns" / "every turn" (halves).</summary>
        public static string ActsText(double every)
        {
            if (double.IsInfinity(every) || every <= 0) return "never acts";
            double r = Math.Max(1, Math.Round(every * 2) / 2);
            return r <= 1 ? "acts every turn" : "acts about every " + Fmt.OneDecimal(r) + " turns";
        }
    }
}
