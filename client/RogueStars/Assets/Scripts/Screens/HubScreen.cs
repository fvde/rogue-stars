using System.Collections.Generic;
using RogueStars.Client.World.Anim;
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
    /// Home on the owner-approved board "New · home" (UI kit v2, board px scaled to the width; tools/art/kit_layouts.json
    /// screen "home"): the navy top bar (the app's <see cref="ResourceBar"/> hosted in the kit bar: avatar in its gold frame,
    /// name, power, stamina / Diamonds / Ore pills), the season bar (level hex, progress or "Completed!", chest), the
    /// translucent side rails (left: pass, live events; right: quests, summon event, mail, invasions,
    /// More) with badges and timer chips, the next level's title and "Longest survived: N rolls", the worm on the home planet
    /// (art by growth stage) with the crash site and the squad, the guide card (the mascot's tip in <c>05 speech_worm</c>), the quick band
    /// (Portal Map, Gather, Dark Side; always all three, locked ones dimmed; the chapter rewards live on the portal map), the Guild edge tab, the big START (starts the next level directly, <see cref="StartNextLevel"/>)
    /// with its stamina cost, the Modes edge tab and the board nav. The sky by state gets the calm treatment
    /// (<see cref="HubBackdrop"/>). Rail entries and edge tabs appear as features unlock (HubLayout, Features); the
    /// quick band and the nav keep every slot and show the locked ones locked. Pending unlock celebrations open the full-screen <see cref="UnlockScreen"/>. Updates in place.
    /// </summary>
    public sealed partial class HubScreen : UiScreen
    {
        public override string Title => "Planet";
        public override bool ShowBack => false;
        public override float HeaderHeight => KitV2.TopBarDesign;
        public override bool CoversResourceBar => true;
        protected override bool KitTopBar => true;
        protected override string ActiveMainTab => HubLayout.PlanetTab;

        /// <summary>The app's resource bar is built into the kit top bar (<see cref="ResourceBar"/>).</summary>
        public override RectTransform ResourceBarHost => KitTopDesign;

        /// <summary>The frame everything is placed in (frame px = board px × scale), its planet layer and the 1080-wide design.</summary>
        private RectTransform _frame, _centre, _design;
        private float _s, _h;
        /// <summary>The body frame size the layout was built for (zero: built on the fallback size, before the first layout).</summary>
        private Vector2 _builtFrame;
        private readonly WalkerSim _squadSim = new WalkerSim(5);
        /// <summary>The squad walking around the worm (C4), null without a squad.</summary>
        public HubSquad Squad { get; private set; }
        /// <summary>The worm's tap target (celebrate + hearts, 1.5 s cooldown).</summary>
        public HubCreatureTap WormTap { get; private set; }

        /// <summary>Total City building levels (placed buildings) from which planet stage 2, 3 … 10 shows.</summary>
        public static readonly int[] PlanetStageLevels = { 1, 6, 12, 20, 30, 45, 65, 90, 120 };

        /// <summary>
        /// The home planet's growth stage 1–10 (owner, 2026-11-30: the planet follows the City's development): stage 1 the bare
        /// crash site, then one stage per threshold of total building levels of the placed City buildings
        /// (<see cref="PlanetStageLevels"/>).
        /// </summary>
        public static int PlanetStage(GameState s)
        {
            int total = 0;
            if (s?.City?.Buildings != null) foreach (var b in s.City.Buildings) if (b.Placed) total += System.Math.Max(1, b.Level);
            int stage = 1;
            foreach (int need in PlanetStageLevels) if (total >= need) stage++;
            return stage;
        }

        /// <summary>The sky state the hub shows (ArtCatalog.SkyStates), set on every build.</summary>
        public string Sky { get; private set; }

        /// <summary>Forces the sky state (tests, screenshots); null = <see cref="SkyState"/> from the live events and the local hour.</summary>
        public static string SkyOverride;

        /// <summary>Night from 19:00 to 06:00 local time.</summary>
        public const int NightFrom = 19, NightUntil = 6;

        /// <summary>
        /// The home sky: an invasion running → "invasion", another live event → "event", else "night" (19–6 h local) or "day".
        /// </summary>
        public static string SkyState(IList<ActiveLiveEvent> live, int localHour)
        {
            if (live != null)
            {
                foreach (var e in live) if (e.Kind == LiveOpsKind.Invasion) return ArtCatalog.SkyInvasion;
                if (live.Count > 0) return ArtCatalog.SkyEvent;
            }
            return localHour >= NightFrom || localHour < NightUntil ? ArtCatalog.SkyNight : ArtCatalog.SkyDay;
        }

        private string CurrentSky()
        {
            if (SkyOverride != null) return SkyOverride;
            if (State == null) return ArtCatalog.SkyDay;
            if (DarkSideSwitch.Active(Session)) return ArtCatalog.SkyInvasion; // the Dark Side: the dark invasion sky (design §4.3)
            int hour = System.DateTimeOffset.FromUnixTimeMilliseconds(Now).ToLocalTime().Hour;
            return SkyState(HubLayout.LiveEvents(State, Content, Now), hour);
        }

        // ---- board layout (px at 1080 wide; body y = board y − the 237 px top bar) ----------------------------------

        /// <summary>Season label and bar (board y 267 / 323), the rails (448), the title (496) and "Longest survived" (under the title banner).</summary>
        public const float SeasonLabelY = 30, SeasonBarY = 86, RailY = 211, TitleY = 259, LongestY = 360;
        /// <summary>
        /// The season bar's x: the bar (643 wide) with the tier badge over its left end centred on 540 as one group (owner 2026-11-29:
        /// "not centred"); the badge's width follows its art (the remastered ranks differ in shape), the level hex reaches 32 left.
        /// </summary>
        public static float SeasonBarX(Sprite badge)
        {
            float reach = badge != null && badge.rect.height > 0 ? KitV2.SeasonTierHeight * badge.rect.width / badge.rect.height / 2 - KitV2.SeasonTierCx : 32;
            return 540 - (643 - reach) / 2;
        }
        /// <summary>The level title on <c>01 banner_planet</c>: its width and the centre y of its text face (body px).</summary>
        public const float TitleBannerWidth = 560, TitleFaceY = 300;
        /// <summary>Everything above the planet moves up by this while the season pass is locked (no season bar).</summary>
        public const float NoSeasonShift = 170;
        /// <summary>Distance from the body's bottom edge (the nav's top, board y 2163) of the quick band (1659) and the START row (1867).</summary>
        public const float QuickFromBottom = 504, StartFromBottom = 296, EdgeFromBottom = 270;
        /// <summary>The worm-on-planet group of the board: worm 325,629 427², planet 165,880 747² (bbox 998 tall from body y 392).</summary>
        public const float GroupHeight = 998, PlanetSize = 747, WormSize = 427, WormDrop = 251;
        /// <summary>The worm's drawn size on the planet (owner, 2026-11-30: a little smaller than the board's <see cref="WormSize"/>).</summary>
        public const float WormShown = 370;

        /// <summary>The shortest body (board px) the layout gets: shorter frames scale the board down by their height.</summary>
        public const float MinBodyHeight = 1300;

        /// <summary>Width of a guide card (between the rails).</summary>
        public const float GuideWidth = 660;

        private RectTransform _skyBox;

        protected override void Build(RectTransform body)
        {
            var bl = body.GetComponent<VerticalLayoutGroup>();
            if (bl != null) { bl.padding = new RectOffset(0, 0, 0, 0); bl.spacing = 0; }
            var scroll = Root.GetComponentInChildren<ScrollRect>(true);
            if (scroll != null) scroll.vertical = false;
            App.Bar.Rebuild(); // the bar lives in this screen's top bar
            bool laidOut = BodyFrame != null && BodyFrame.rect.height > 100 && BodyFrame.rect.width > 100;
            float frameH = laidOut ? BodyFrame.rect.height : 1926;
            float frameW = laidOut ? BodyFrame.rect.width : 1080;
            // the layout is absolute in frame units: Frame rebuilds it when the frame size changes (canvas resize, safe area)
            _builtFrame = laidOut ? new Vector2(frameW, frameH) : Vector2.zero;
            // board px scale with the width; a frame shorter than MinBodyHeight board px (tablet / landscape) scales by its
            // height instead and centres the 1080-wide layout
            _s = Mathf.Min(frameW / 1080f, frameH / MinBodyHeight);
            _h = frameH / _s;
            float ox = (frameW - 1080 * _s) / 2, s = _s, dh = _h;
            Sky = CurrentSky();
            int stage = PlanetStage(State);
            // how far the screen goes on under the frame (the nav bar's band): the sky reaches the screen's bottom (owner 2026-12-04)
            float below = 0;
            if (laidOut && Root != null)
            {
                var fc = new Vector3[4]; var rc = new Vector3[4];
                BodyFrame.GetWorldCorners(fc); Root.GetWorldCorners(rc);
                float k = Mathf.Max(1e-4f, BodyFrame.lossyScale.y);
                below = Mathf.Max(0, (fc[0].y - rc[0].y) / k);
            }
            bool calm = HubBackdrop.Enabled;
            // the holder (sky + the frame everything is placed in) and each block in it are keyed parts: a state change
            // rebuilds only the blocks whose content changed (in place)
            var holder = Part(body, "holder", K(frameW, frameH, Sky, stage, calm, Mathf.RoundToInt(below)), b =>
            {
                var h = Ui.Rect(b, "HomeHolder");
                Ui.Size(h, -1, frameH);
                // the space backdrop by state (day / night / event / invasion), covering the frame and the band under it down to the
                // screen's bottom (behind the nav bar) at its own aspect, clipped to that box
                // on the screen's root, behind everything (the body's scroll viewport would clip it at the nav bar)
                if (_skyBox != null) Ui.DestroyGo(_skyBox.gameObject);
                var skyBox = Ui.Rect(Root != null ? Root : h, "SkyBox");
                _skyBox = skyBox;
                skyBox.SetAsFirstSibling();
                skyBox.anchorMin = Vector2.zero; skyBox.anchorMax = Vector2.one;
                skyBox.offsetMin = Vector2.zero;
                skyBox.offsetMax = Root != null && BodyFrame != null ? new Vector2(0, BodyFrame.offsetMax.y) : Vector2.zero;
                skyBox.gameObject.AddComponent<RectMask2D>();
                var sky = Ui.Panel(skyBox, Color.white, "Sky");
                sky.sprite = ScreenArt.Sky(Sky, stage); sky.raycastTarget = false;
                Ui.Stretch(sky.rectTransform);
                if (sky.sprite != null && sky.sprite.rect.height > 0)
                {
                    var fit = sky.gameObject.AddComponent<AspectRatioFitter>();
                    fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
                    fit.aspectRatio = sky.sprite.rect.width / sky.sprite.rect.height;
                }
                // the calm treatment: graded sky + vignette and rail bands (the sky layer only)
                if (calm) { HubBackdrop.Grade(sky); HubBackdrop.Overlay(h); }
                var home = Ui.Stretch(Ui.Rect(h, "Home"));
                Ui.Stretch(Ui.Rect(home, "Centre"), ox, 0, ox, 0);
                var design = Ui.Rect(home, "Design");
                design.anchorMin = design.anchorMax = design.pivot = new Vector2(0, 1);
                design.anchoredPosition = new Vector2(ox, 0);
                design.sizeDelta = new Vector2(1080, dh);
                design.localScale = new Vector3(s, s, 1);
            });
            _frame = (RectTransform)holder.Find("Home");
            _centre = (RectTransform)_frame.Find("Centre");
            _design = (RectTransform)_frame.Find("Design");
            Part(_centre, "centre", CentreKey(), f => BuildCentre());
            Part(_design, "top", TopKey(), f => BuildTop());
            Part(_design, "rails", RailsKey(), f => BuildRails());
            Part(_design, "title", TitleKey(), f => BuildTitle());
            var quick = QuickEntries();
            var quickIds = new System.Text.StringBuilder();
            foreach (var q in quick) quickIds.Append(q.Name).Append(q.Locked).Append(q.Badge).Append(',');
            Part(_design, "quick", K(quickIds.ToString(), _h), f => BuildQuick(quick));
            Part(_design, "guide", GuideKey(), f => BuildGuide());
            var run = State.Run.Active;
            var nextLevel = RunSystem.NextMainLevel(State, Content);
            Part(_design, "start", K(run?.LevelId, nextLevel?.Id, nextLevel != null ? RunSystem.EntryCost(Content, nextLevel.Id, RunMode.Normal).Amount : 0, _h,
                ModesUnlocked(), Session.IsUnlocked(Features.Guilds), Session.IsUnlocked(Features.DarkSide), DarkSideSwitch.Active(Session),
                PortalsScreen.DarkSideFrontier(State)), f => BuildStart());
        }

        /// <summary>In place: sky, season bar, rails, title, planet, quick band, guide and START are keyed parts.</summary>
        protected override bool InPlace => true;

        private float Shift => Session.IsUnlocked(Features.SeasonPass) ? 0 : NoSeasonShift;

        private string TopKey() => !Session.IsUnlocked(Features.SeasonPass) ? "locked"
            : K(ShopSystem.SeasonLevel(State, Content), ShopSystem.SeasonXp(State, Content), ShopSystem.SeasonIndex(Content, Now));

        private string TitleKey()
        {
            var next = RunSystem.NextMainLevel(State, Content);
            return K(Shift, Session.IsUnlocked(Features.Parts), next?.Id, next != null ? RunSystem.LongestRolls(State, next.Id) : 0);
        }

        // ---- top: season bar ---------------------------------------------------------------------------------------

        private void BuildTop()
        {
            if (!Session.IsUnlocked(Features.SeasonPass)) return;
            int tier = ShopSystem.SeasonLevel(State, Content);
            long xp = ShopSystem.SeasonXp(State, Content);
            long per = System.Math.Max(1, Content.SeasonPass.XpPerLevel);
            bool done = tier >= Content.SeasonPass.Levels.Count;
            KitV2.Text(_design, "Season " + (ShopSystem.SeasonIndex(Content, Now) + 1), 340, SeasonLabelY, 400, 51, 42.7f, Color.white, TextAnchor.MiddleCenter, "SeasonLabel");
            var badge = Kit3Art.Get(Kit3Art.Banners + SeasonRank(tier, Content.SeasonPass.Levels.Count));
            var bar = KitV2.SeasonBar(_design, SeasonBarX(badge), SeasonBarY, done ? 1 : (xp % per) / (float)per, tier.ToString(), done ? "Completed!" : (xp % per) + " / " + per,
                KitArt.Get("icon_season_chest") ?? ScreenArt.Prop("chest_mythic"), "SeasonBar", badge);
            KitV2.Tap(bar, () => App.Open("passes"));
        }

        /// <summary>The season tier badges, lowest first (<c>01 rank_*</c>).</summary>
        public static readonly string[] SeasonRanks = { "rank_bronze", "rank_silver", "rank_gold", "rank_blue", "rank_purple", "rank_cosmic" };

        /// <summary>The rank badge of season tier <paramref name="tier"/> of <paramref name="levels"/>: the tiers split evenly over the six badges (pure).</summary>
        public static string SeasonRank(int tier, int levels)
        {
            int i = levels <= 0 ? 0 : (int)((long)System.Math.Max(0, tier) * SeasonRanks.Length / levels);
            return SeasonRanks[System.Math.Min(SeasonRanks.Length - 1, i)];
        }

        // ---- the side rails ------------------------------------------------------------------------------------------

        /// <summary>Everything the rails show except their live timers.</summary>
        private string RailsKey()
        {
            var k = new System.Text.StringBuilder().Append(_h).Append('|').Append(Shift).Append('|');
            foreach (var e in HubLayout.LeftRail(State, Content, Now)) k.Append(e.Id).Append(e.Label).Append(',');
            foreach (var e in HubLayout.RightRail(State, Content, Now)) k.Append(e.Id).Append(e.Label).Append(',');
            k.Append(QuestCount()).Append('|').Append(SummonView.HubBadge(State, Content, Now, SummonEventType.Hero)).Append(SummonView.HubBadge(State, Content, Now, SummonEventType.Mount)).Append('|');
            foreach (var ev in HubLayout.LiveEvents(State, Content, Now)) k.Append(ev.OccurrenceId).Append(ev.Kind).Append(ev.Name).Append(ev.EndMs).Append(',');
            k.Append(Session.IsUnlocked(Features.Invasions)).Append('|').Append(OfferTimer().Length > 0).Append('|');
            k.Append(ShopSystem.PassClaimables(State, Content, Now).Count).Append('|').Append(MailSystem.UnreadCount(State));
            return k.ToString();
        }

        /// <summary>The rail entries (left, right) in board order with their art, badges and timers.</summary>
        public (List<KitV2.RailEntry> left, List<KitV2.RailEntry> right) RailEntries()
        {
            var left = new List<KitV2.RailEntry>();
            var right = new List<KitV2.RailEntry>();
            var events = HubLayout.LiveEvents(State, Content, Now);
            var shown = new List<ActiveLiveEvent>();
            for (int i = 0; i < events.Count && i < HubLayout.MaxLiveIcons; i++) shown.Add(events[i]);
            foreach (var entry in HubLayout.LeftRail(State, Content, Now))
            {
                var e = entry;
                var r = Rail(e);
                if (e.Id == "offer") { string t = OfferTimer(); if (t.Length > 0) r.Timer = OfferTimer; }
                else if (e.Id == "pass") r.Badge = ShopSystem.PassClaimables(State, Content, Now).Count > 0;
                left.Add(r);
            }
            AddEvents(left, shown, false);
            foreach (var entry in HubLayout.RightRail(State, Content, Now))
            {
                var e = entry;
                var r = Rail(e);
                // one marker for "something to do here": the red "!" (owner, 2026-11-28), never a count
                if (e.Id == "quests") r.Badge = QuestCount() > 0;
                else if (e.Id == "summon") r.Badge = SummonView.HubBadge(State, Content, Now, SummonEventType.Hero) > 0;
                else if (e.Id == "summon_mount") r.Badge = SummonView.HubBadge(State, Content, Now, SummonEventType.Mount) > 0;
                else if (e.Id == "mail") r.Badge = MailSystem.UnreadCount(State) > 0;
                right.Add(r);
            }
            AddEvents(right, shown, true);
            if (Session.IsUnlocked(Features.Invasions) && (events.Count == 0 || events.Count > HubLayout.MaxLiveIcons))
                right.Add(new KitV2.RailEntry { Name = "Side:observatory", Label = "Events", Icon = ArtCatalog.HubIcon("observatory") ?? KitArt.Get("icon_invasion") ?? HudArt.Icon("skull"), OnClick = () => App.Open("observatory") });
            return (left, right);
        }

        /// <summary>The live events of one kind as rail entries: other events on the left, invasions ("!") on the right; each with its timer.</summary>
        private void AddEvents(List<KitV2.RailEntry> rail, List<ActiveLiveEvent> events, bool invasions)
        {
            foreach (var live in events)
            {
                var ev = live;
                bool invasion = ev.Kind == LiveOpsKind.Invasion;
                if (invasion != invasions) continue;
                rail.Add(new KitV2.RailEntry
                {
                    Name = "Live:" + ev.OccurrenceId, Label = invasion ? "Invasion" : Short(ev.Name), Badge = invasion,
                    Icon = invasion ? KitArt.Get("icon_invasion") ?? ArtCatalog.HubIcon("invasion") ?? HudArt.Icon("skull") : KitArt.Get("icon_event") ?? ScreenArt.HubIcon("event"),
                    Timer = () => Fmt.Duration(System.Math.Max(0, ev.EndMs - Now)), OnClick = () => App.Open("observatory"),
                });
            }
        }

        private KitV2.RailEntry Rail(HubLayout.Entry e) => new KitV2.RailEntry
        {
            Name = "Side:" + e.Id, Label = e.Label, Icon = RailIcon(e.Id), OnClick = () => OpenEntry(e),
        };

        /// <summary>A rail icon: the kit's <c>icon_*</c> when present, else today's hub art (or its stand-in).</summary>
        private Sprite RailIcon(string id)
        {
            switch (id)
            {
                case "offer": return KitArt.Get("icon_starter_pack") ?? ScreenArt.HubIcon("offer");
                case "pass": return KitArt.Get("icon_pass") ?? ScreenArt.HubIcon("pass");
                case "fund": return KitArt.Get("icon_growth_fund") ?? HudArt.Icon("coin");
                case "quests": return KitArt.Get("icon_quests") ?? ScreenArt.HubIcon("quests");
                case "summon": return KitArt.Get("icon_hero_event") ?? SummonArt.Featured(SummonEventType.Hero, "");
                case "summon_mount": return KitArt.Get("icon_mounts") ?? SummonArt.Featured(SummonEventType.Mount, "");
                case "mail": return KitArt.Get("icon_mail") ?? ScreenArt.HubIcon("mail");
                default: return KitArt.Get("icon_" + id) ?? ScreenArt.HubIcon(id);
            }
        }

        private void BuildRails()
        {
            var (left, right) = RailEntries();
            // the rails end above the quick band (scaled down when a long rail would reach it)
            float top = RailY - Shift, bottom = _h - QuickFromBottom - 24;
            Rail(left, "LeftColumn", 16, top, bottom);
            Rail(right, "RightColumn", 883, top, bottom);
        }

        private void Rail(List<KitV2.RailEntry> entries, string name, float x, float top, float bottom)
        {
            if (entries.Count == 0) return;
            var rail = KitV2.SideRail(_design, name, x, top, entries, (t, f) => Live(t, f), true);
            float h = KitV2.RailHeight(entries);
            float k = Mathf.Min(1, (bottom - top) / Mathf.Max(1, h));
            if (k < 1)
            {
                rail.localScale = new Vector3(k, k, 1);
                if (x > 540) rail.anchoredPosition = new Vector2(x + KitV2.RailWidth * (1 - k), -top);
            }
        }

        /// <summary>Claimable daily/weekly quests (the Quests icon's "!" while any).</summary>
        private int QuestCount()
        {
            int n = 0;
            foreach (var q in Content.Quests.Values) if (QuestSystem.CanClaim(State, Content, q, Now)) n++;
            return n;
        }

        private static string Short(string name) => string.IsNullOrEmpty(name) ? "Event" : name.Length <= 14 ? name : name.Substring(0, 13) + "…";

        private string OfferTimer()
        {
            var offer = HubLayout.LimitedOffer(State, Content, Now);
            if (offer?.Schedule != null && offer.Schedule.TryActive(Now, out _, out long end)) return Fmt.Duration(System.Math.Max(0, end - Now));
            return "";
        }

        private void OpenEntry(HubLayout.Entry e)
        {
            if (e.Id == "offer") { App.Router.Push(new ShopScreen(ShopScreen.OffersTab)); return; } // the Shop's Offers section
            if (e.ScreenId != null) App.Open(e.ScreenId);
        }

        // ---- title ---------------------------------------------------------------------------------------------------

        /// <summary>
        /// The next level's title on <c>01 banner_planet</c> (the screen's anchor; the planet ornament above the text face), else
        /// plain text; "Longest survived" under it. A new player sees "AN EMPTY PLANET" under the title.
        /// </summary>
        private void BuildTitle()
        {
            float top = TitleY - Shift;
            var next = RunSystem.NextMainLevel(State, Content);
            if (!Session.IsUnlocked(Features.Parts))
                KitV2.Text(_design, "AN EMPTY PLANET", 207, LongestY - Shift, 666, 50, 40, new Color(1, 1, 1, 0.7f), TextAnchor.MiddleCenter, "Kicker");
            if (next == null) return;
            string name = PortalsScreen.LevelNum(next.Number) + ". " + next.Name;
            if (Kit3Art.Get(KitRun.Planet) != null)
            {
                float bw = TitleBannerWidth, bh = KitRun.Height(KitRun.Planet, bw);
                float faceY = 1 - KitRun.Face(KitRun.Planet).center.y; // from the top
                var banner = KitV2.Place(_design, "TitleBanner", 540 - bw / 2, TitleFaceY - Shift - faceY * bh, bw, bh);
                var art = banner.gameObject.AddComponent<Image>();
                art.raycastTarget = false;
                var label = KitV2.Text(banner, name, 0, 0, bw, bh, 64, Color.white, TextAnchor.MiddleCenter, "LevelTitle");
                KitRun.Banner(art, KitRun.Planet, label, 34);
            }
            else
            {
                var title = KitV2.Text(_design, name, 207, top, 666, 83, 72, Color.white, TextAnchor.MiddleCenter, "LevelTitle");
                KitFit.On(title, 40);
            }
            int longest = RunSystem.LongestRolls(State, next.Id);
            if (longest > 0)
                KitV2.Text(_design, "Longest survived: <color=#FFE14D>" + longest + "</color> rolls", 207, LongestY - Shift, 666, 51, 42.7f, Color.white, TextAnchor.MiddleCenter, "Longest");
        }

        // ---- centre: the worm on the planet ----------------------------------------------------------------------------

        /// <summary>Everything the planet block shows (planet, worm, crash site, squad, story).</summary>
        private string CentreKey()
        {
            var squad = new System.Text.StringBuilder();
            foreach (var id in AlienSystem.ActiveSquad(State, Content)) squad.Append(id).Append(',');
            var pod = CrashSiteVisible(State) ? CitySystem.LaunchPod(State) : null;
            return K(_s, _h, Shift, Session.IsUnlocked(Features.Parts), PlanetStage(State), GuideHeight(), squad.ToString(), pod?.BlueprintId, DarkSideSwitch.Active(Session));
        }

        /// <summary>Places by centre and size in frame px (board px at 1080).</summary>
        private RectTransform At(RectTransform rt, float x, float y, float w, float h) => SliceKit.Place(rt, _s, x, y, w, h);

        /// <summary>The worm-on-planet group's scale and top (body px): the board's group fitted between the title and the guide / quick band.</summary>
        public (float scale, float top) PlanetGroup()
        {
            float zoneTop = LongestY - Shift + 51, zoneBottom = _h - QuickFromBottom - GuideHeight() - 12;
            float k = Mathf.Clamp((zoneBottom - zoneTop) / GroupHeight, 0.05f, 1f); // short frames (tablets, landscape) shrink it to fit
            float top = zoneTop + Mathf.Max(0, (zoneBottom - zoneTop - GroupHeight * k) / 2);
            return (k, top);
        }

        private static readonly Dictionary<Sprite, float> OpaqueCentres = new Dictionary<Sprite, float>();

        /// <summary>The horizontal centre of a sprite's opaque pixels (0..1 of its width; 0.5 when unknown), cached per sprite.</summary>
        public static float OpaqueCentreX(Sprite s)
        {
            if (s == null) return 0.5f;
            if (OpaqueCentres.TryGetValue(s, out float c)) return c;
            var r = KitArt.OpaqueRect(s);
            c = r.width > 0 && s.textureRect.width > 0 ? r.center.x / s.textureRect.width : 0.5f;
            OpaqueCentres[s] = c;
            return c;
        }

        private void BuildCentre()
        {
            bool parts = Session.IsUnlocked(Features.Parts);
            var (k, top) = PlanetGroup();
            float size = PlanetSize * k;
            float cy = top + (WormDrop + PlanetSize / 2) * k;
            // the sky's life (2026-11-30): comets, landing ships, invasion portals; behind the planet and just over it
            var spaceBack = Ui.Stretch(Ui.Rect(_centre, "SpaceBack"));
            var planet = Ui.Panel(_centre, Color.white, "Planet");
            planet.sprite = ScreenArt.Planet(PlanetStage(State)); planet.preserveAspect = true; planet.raycastTarget = false;
            // owner 2026-11-29 ("not centred"): the planet art's opaque centre (not its canvas) sits on 540
            At(planet.rectTransform, 540 - (OpaqueCentreX(planet.sprite) - 0.5f) * size, cy, size, size);
            // the Dark Side (design §4.3): the planet shows its dark side, its night face up
            if (DarkSideSwitch.Active(Session)) { planet.rectTransform.localEulerAngles = new Vector3(0, 0, 180); planet.color = DarkPlanetTint; }
            _planet = planet;
            var spaceFront = Ui.Stretch(Ui.Rect(_centre, "SpaceFront"));
            if (parts)
            {
                var life = spaceBack.gameObject.AddComponent<HubSpaceLife>(); // rebuilt with the centre
                life.Back = spaceBack; life.Front = spaceFront; life.Scale = _s; life.Height = _h;
                life.Planet = new Vector2(540, cy); life.Radius = size / 2; life.Invasion = Sky == ArtCatalog.SkyInvasion;
                // the worm's body (its art is square, the figure about the middle 60% of its width)
                float wy = top + (WormSize - WormShown / 2) * k, ws = WormShown * k;
                life.Worm = new Rect(538.5f - ws * 0.3f, wy - ws / 2, ws * 0.6f, ws);
            }
            if (parts) PlanetAmbient(cy, size);
            // no crash site on the planet (owner playtest 2026-12-02): the camp / City is the nav tab
            var worm = Ui.Panel(_centre, Color.white, "Worm");
            worm.sprite = ArtCatalog.Hero(State?.Heroes?.Equipped) ?? HudArt.AlienCritter(HubKit.Pink); worm.preserveAspect = true; worm.raycastTarget = false;
            // a little smaller than the board's 427 (owner, 2026-11-30), standing on the same spot (its feet where they were)
            At(worm.rectTransform, 538.5f, top + (WormSize - WormShown / 2) * k, WormShown * k, WormShown * k);
            // the rigged worm idles on the planet (its own breathing, in the hero's costume; a skin without a rig costume keeps its sprite, the bob and the code spine)
            var wormRig = worm.sprite != null && UiWormRig.ShowsRig(State?.Heroes?.Equipped) ? UiWormRig.Attach(worm, State?.Heroes?.Equipped) : null;
            if (wormRig == null) UiBob.On(worm.rectTransform, 6 * _s, 1.8f);
            var wormAnim = wormRig == null ? UiCreature.Attach(worm) : null; // the worm breathes and sways (code spine)
            WormTap = HubCreatureTap.Add(worm, wormAnim, _frame, _s, 0.4f); // tap: celebrate + hearts (a body-sized target, clear of the crash-site props)
            WormTap.Rig = wormRig;
            // the rigged worm answers a tap even while the code animation is deferred (owner 2026-12-02: tap → its happy jump)
            if (wormRig != null && WormTap.TryGetComponent<Image>(out var hitImg)) hitImg.raycastTarget = true;
            // C4: the squad wanders around the worm (the City's walkers and social events)
            Squad = null; // no aliens walking on the planet (owner, 2026-11-30: it doesn't work)
            // no "Just you, a worm with no arms…" line at the start (owner 2026-12-02)
        }

        /// <summary>
        /// The live planet (mockup 3, kit v3 <c>02 satellite</c>): the satellite floating by the planet's upper right (slow bob).
        /// Ambient only (no taps). No <c>flag_planet</c>: every level is its own biome, so a "biome cleared" flag would always stand
        /// and only crowd the crash site on the planet's top.
        /// </summary>
        private void PlanetAmbient(float cy, float size)
        {
            var sat = ArtCatalog.HubSpace("orbit_satellite") ?? Kit3Art.Get(Kit3Art.Shop + "satellite");
            if (sat != null)
            {
                var img = Ui.Panel(_centre, Color.white, "Satellite");
                img.sprite = sat; img.preserveAspect = true; img.raycastTarget = false;
                At(img.rectTransform, 540 + size * 0.47f, cy - size * 0.37f, size * 0.2f, size * 0.2f);
                UiBob.On(img.rectTransform, 7 * _s, 3.4f);
            }
        }

        // ---- quick band ------------------------------------------------------------------------------------------------

        /// <summary>
        /// The quick band: Portal Map · Gather · Patrol (2026-11-30: Portal Patrol back as its own idle reward, the Dark Side
        /// shortcut removed for now; was Portal Map · Gather · Dark Side, owner 2026-11-29: the chapter rewards are part of the portal map, so
        /// no separate Chapter shortcut; "Patrol" is the City's gather, so it is called Gather). The Portal Map opens the level /
        /// portal selection with its chapter rewards, Gather the City's production, Dark Side the portals' other modes. Always
        /// all three in the same places (owner, 2026-11-28: menus stay the same, future entries locked): a slot whose feature is
        /// not unlocked yet is dimmed with the lock and tells when it unlocks.
        /// </summary>
        private List<KitV2.QuickEntry> QuickEntries()
        {
            var list = new List<KitV2.QuickEntry>();
            Quick(list, "map", "Portal Map", KitArt.Get("icon_portal_map") ?? ScreenArt.HubIcon("map"), Features.Parts, "portals");
            // Gather collects every City store right here (owner playtest 2026-12-02: no trip into the City), then pops the chances
            Quick(list, "gather", "Gather", KitArt.Get("icon_gather") ?? ScreenArt.HubIcon("patrol"), Features.BiomassFarm, null, GatherAll);
            // Portal Patrol (owner, 2026-11-30): idle rewards for clearing portals; the Dark Side shortcut is gone for now
            Quick(list, "patrol", "Patrol", KitArt.Get("icon_portal_patrol") ?? ScreenArt.HubIcon("patrol"), Features.Patrol, null,
                () => PatrolPanel.Show(App));
            // red "!" (owner 2026-12-02): Gather when any City store holds 20% of its room, Patrol at 20% of its haul (or a patrol can go)
            list[1].Badge = !list[1].Locked && CityStoreFull();
            list[2].Badge = !list[2].Locked && PatrolWaiting();
            return list;
        }

        /// <summary>
        /// The quick band's Gather: collects every City building's goods (they fly to the bar) and pops every ready pull chance
        /// (the reveal), without leaving the home; a tip when nothing waits.
        /// </summary>
        private void GatherAll()
        {
            bool goods = false, chances = false;
            foreach (var b in State.City.Buildings)
            {
                var def = Content.Blueprint(b.BlueprintId);
                if (def == null || !b.Placed || !CitySystem.IsBuilt(b)) continue;
                if (def.ProduceCurrency != null && b.Stored >= 1) goods = true;
                if (def.Pull != null && CitySystem.ChancesReady(b) > 0) chances = true;
            }
            if (!goods && !chances) { App.Feedback.Tip("Nothing to gather yet: the City is still producing"); return; }
            // everything gathered in one reward sheet (owner playtest 2026-12-02: otherwise it is unclear what you just got)
            var events = new List<GameEvent>();
            void Done() { RewardSheet.Show(App, "Gathered", RewardSheet.FromEvents(events)); }
            void Pop()
            {
                if (!chances) { Done(); return; }
                Run(new CityPop { Uid = null, All = true }, r => { if (r != null && r.Ok) events.AddRange(r.Events); Done(); });
            }
            if (goods) Run(new CityCollect(), r => { if (r != null && r.Ok) events.AddRange(r.Events); Pop(); });
            else Pop();
        }

        /// <summary>The share of a store at which Gather / Patrol show their red "!".</summary>
        public const double GatherBadgeShare = 0.2;

        /// <summary>A City building's store holds <see cref="GatherBadgeShare"/> of its room (goods or pull chances, at least 1): worth gathering.</summary>
        private bool CityStoreFull()
        {
            foreach (var b in State.City.Buildings)
            {
                var def = Content.Blueprint(b.BlueprintId);
                if (def == null || !b.Placed || !CitySystem.IsBuilt(b)) continue;
                if (def.Pull != null) { if (CitySystem.ChancesReady(b) >= System.Math.Max(1, CitySystem.ChanceStorage(Content, def, b.Level) * GatherBadgeShare)) return true; }
                else if (def.ProduceCurrency != null && RewardGate.CurrencyHasUse(State, Content, def.ProduceCurrency, Now)
                         && b.Stored >= 1 && b.Stored >= CitySystem.StorageCap(State, Content, b) * GatherBadgeShare) return true;
            }
            return false;
        }

        /// <summary>A quick patrol is left today (and the stamina for it), or the patrol's haul reached its cap.</summary>
        private bool PatrolWaiting()
        {
            var info = PatrolSystem.Info(State, Content, Now);
            bool quick = info.QuickLeft > 0 && State.Wallet.CanAfford(Currencies.Stamina, info.QuickStamina);
            return info.Unlocked && (quick || info.ElapsedMs >= info.CapMs * GatherBadgeShare);
        }

        private void Quick(List<KitV2.QuickEntry> list, string id, string label, Sprite icon, string feature, string screen, System.Action open = null)
        {
            bool locked = !Session.IsUnlocked(feature);
            list.Add(new KitV2.QuickEntry
            {
                Name = "Feature:" + id, Label = label, Icon = icon, Locked = locked,
                OnClick = locked ? (System.Action)(() => App.Feedback.Tip(HubLayout.LockedHint(Content, label, feature))) : open ?? (() => App.Open(screen)),
            });
        }

        private void BuildQuick(List<KitV2.QuickEntry> entries)
        {
            if (entries.Count == 0) return;
            KitV2.QuickBand(_design, _h - QuickFromBottom, entries);
        }

        // ---- guide -----------------------------------------------------------------------------------------------------

        private string GuideKey()
        {
            var goal = Tutorial.Next(State, Content, Now);
            var next = Features.Next(State, Content, Now);
            return K(_h, GuideExpanded, goal?.StepId, goal?.Text, goal?.ScreenId, next != null ? TeaserText(next) : null, QuickEntries().Count);
        }

        private int GuideItems() => GuideExpanded ? GuideCount() : System.Math.Min(1, GuideCount());

        /// <summary>The goal card's height: the mascot's speech bubble (<c>05 speech_worm</c>), else the plain card.</summary>
        public const float GoalBubbleHeight = 150, GoalCardHeight = 120, GuideGap = 12;

        private static Sprite GoalBubble() => Kit3Art.Get(Kit3Art.Panels + "speech_worm");

        private bool GoalShown()
        {
            var goal = Tutorial.Next(State, Content, Now);
            return goal != null && goal.ScreenId != "portals" && goal.ScreenId != null;
        }

        /// <summary>Height (board px) of the guide stack above the quick band, gaps included (0 without cards).</summary>
        private float GuideHeight()
        {
            int left = GuideItems();
            float h = 0;
            if (left > 0 && GoalShown()) { h += (GoalBubble() != null ? GoalBubbleHeight : GoalCardHeight) + GuideGap; left--; }
            if (left > 0 && Features.Next(State, Content, Now) != null) h += KitV2.BannerHeight + GuideGap;
            return h;
        }

        /// <summary>Guide cards available (goal, next unlock); only the first shows unless expanded (H3).</summary>
        private int GuideCount()
        {
            int n = GoalShown() ? 1 : 0;
            if (Features.Next(State, Content, Now) != null) n++;
            return n;
        }

        /// <summary>The goal text's colour on the light speech bubble (deep navy).</summary>
        public static readonly Color GoalInk = Theme.Hex(0x1E2452);

        /// <summary>The guide shows all its cards (the "+N" chip was tapped; tap "–" to collapse).</summary>
        public bool GuideExpanded;

        /// <summary>The guide cards (goal with "Go", the next-unlock teaser), stacked above the quick band between the rails.</summary>
        private void BuildGuide()
        {
            int total = GuideCount();
            if (total == 0) return;
            float bottom = _h - (QuickEntries().Count > 0 ? QuickFromBottom : StartFromBottom) - 12;
            var col = Ui.Column(_design, 12, 0, null, "Guide");
            col.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            col.anchorMin = col.anchorMax = new Vector2(0, 1);
            col.pivot = new Vector2(0.5f, 0);
            col.sizeDelta = new Vector2(GuideWidth, GuideHeight() - GuideGap);
            col.anchoredPosition = new Vector2(540, -bottom);
            var vl = col.GetComponent<VerticalLayoutGroup>();
            vl.childAlignment = TextAnchor.LowerCenter; vl.childForceExpandHeight = false;
            var cards = new List<GameObject>();
            var goal = Tutorial.Next(State, Content, Now);
            var bubble = GoalBubble();
            if (GoalShown() && bubble != null)
            {
                // the mascot says the next step (mockup 3: guidance, not an ad): the text in the bubble right of the worm's
                // portrait, the green Go at the bubble's right end
                var g = Ui.Rect(col, "Goal");
                Ui.Size(g, -1, GoalBubbleHeight);
                var art = Ui.Panel(g, Color.white, "Art");
                art.raycastTarget = false;
                Ui.Stretch(art.rectTransform);
                Kit3Art.Apply(art, bubble);
                var label = Ui.Label(g, goal.Text, 28, GoalInk, TextAnchor.MiddleLeft, "GoalText");
                label.fontStyle = FontStyles.Bold;
                label.textWrappingMode = TextWrappingModes.Normal;
                label.enableAutoSizing = true; label.fontSizeMin = 20; label.fontSizeMax = 28;
                Ui.Stretch(label.rectTransform, 178, 36, 160, 30);
                var go = HubKit.RoundButton(g, "Go", () => App.Open(goal.ScreenId), HubKit.EventGreen, HubKit.EventGreenBg, 118, 72);
                go.name = "GoalGo";
                var grt = (RectTransform)go.transform;
                grt.anchorMin = grt.anchorMax = grt.pivot = new Vector2(1, 0.5f);
                grt.sizeDelta = new Vector2(118, 72);
                grt.anchoredPosition = new Vector2(-28, -2);
                cards.Add(g.gameObject);
            }
            else if (GoalShown())
            {
                var g = HubKit.RoundPanel(col, new Color(0.11f, 0.1f, 0.2f, 0.88f), "Goal");
                Ui.Size(g, -1, 120);
                var row = Ui.Row(g.transform, -1, 16, null, 0, "Row");
                Ui.Stretch(row, 30, 12, 16, 12);
                var label = Ui.Label(row, (goal.StepId != null ? "GOAL  " : "") + goal.Text, 30, HubKit.Gold, TextAnchor.MiddleLeft, "GoalText");
                label.fontStyle = FontStyles.Bold;
                HubKit.RoundButton(row, "Go", () => App.Open(goal.ScreenId), HubKit.EventGreen, HubKit.EventGreenBg, 150, 90).name = "GoalGo";
                cards.Add(g.gameObject);
            }
            var next = Features.Next(State, Content, Now);
            if (next != null)
            {
                // the kit banner of the picked option (TeaserStyle); A and B keep the surprise (no name), C names the feature
                var teaser = KitV2.UnlockBannerView(col, TeaserStyleOverride ?? TeaserStyle, TeaserInfo(next), "Teaser");
                cards.Add(teaser.gameObject);
            }
            // one card at a time (highest priority first); the rest behind a "+N" chip that expands the stack (H3)
            for (int i = 1; i < cards.Count; i++) cards[i].SetActive(GuideExpanded);
            if (total > 1 && cards.Count > 0)
            {
                var chipBtn = Ui.Button(cards[0].transform, GuideExpanded ? "–" : "+" + (total - 1), () => { GuideExpanded = !GuideExpanded; Refresh(); },
                    HubKit.Orange, 76, 52, true, 26);
                chipBtn.name = "GuideMore";
                var crt = (RectTransform)chipBtn.transform;
                crt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(1, 1);
                crt.sizeDelta = new Vector2(76, 52); crt.anchoredPosition = new Vector2(10, 22);
            }
        }

        /// <summary>
        /// THE switch of the next-feature banner (owner, 2026-11-28: redesign it with the kit, three options to pick from):
        /// <see cref="KitV2.UnlockBanner.Pill"/> (A, the owner's pick: the locked feature's dimmed icon + "New feature in N levels"), <see cref="KitV2.UnlockBanner.Band"/> (B: a level hex counting
        /// down and a mini progress bar, no name or art, so the surprise stays) or <see cref="KitV2.UnlockBanner.Tile"/> (C).
        /// </summary>
        public const KitV2.UnlockBanner TeaserStyle = KitV2.UnlockBanner.Pill; // owner picked A (2026-11-28)

        /// <summary>Forces a banner option (showcase screenshots); null = <see cref="TeaserStyle"/>.</summary>
        public static KitV2.UnlockBanner? TeaserStyleOverride;

        /// <summary>Forces the levels still to clear on the banner (showcase screenshots); null = the real count.</summary>
        public static long? TeaserLevelsOverride;

        /// <summary>
        /// The banner's values of the next unlock: levels to go, its level, the levels cleared, the progress (cleared / level),
        /// the feature's name and its unlock art (<see cref="IntroArt"/>).
        /// </summary>
        public KitV2.UnlockBannerInfo TeaserInfo(NextUnlock n)
        {
            long toGo = TeaserLevelsOverride ?? n.LevelsToGo;
            long cleared = n.CurrentLevel, level = TeaserLevelsOverride.HasValue ? cleared + toGo : n.Level;
            string id = n.Ids.Count > 0 ? n.Ids[0] : null;
            var def = Content.Feature(id);
            return new KitV2.UnlockBannerInfo
            {
                LevelsToGo = toGo, Level = level, Cleared = cleared, Name = n.Name,
                Progress = level > 0 ? Mathf.Clamp01(cleared / (float)level) : 1,
                Icon = IntroArt.Sprite(def?.Art ?? id),
            };
        }

        /// <summary>"3 more levels to the next feature": the hub never names what unlocks next (a surprise).</summary>
        public static string TeaserText(NextUnlock n)
        {
            if (n.LevelsToGo <= 0) return "A new feature is unlocking";
            return n.LevelsToGo == 1 ? "1 more level to the next feature" : n.LevelsToGo + " more levels to the next feature";
        }

        // ---- START row: Guild, START, Modes --------------------------------------------------------------------------------

        private bool ModesUnlocked() => Session.IsUnlocked(Features.Overcharged) || Session.IsUnlocked(Features.Loop) || Session.IsUnlocked(Features.DarkSide);

        /// <summary>
        /// The big yellow START (CONTINUE during a run) with the stamina cost of the next level, the Guild edge tab (once guilds
        /// unlock) and the Modes edge tab (the portal map's other modes, once one unlocks).
        /// </summary>
        private void BuildStart()
        {
            var run = State.Run.Active;
            bool dark = DarkSideSwitch.Active(Session);
            var next = dark ? DarkSideSwitch.NextLevel(State, Content) : RunSystem.NextMainLevel(State, Content);
            float y = _h - StartFromBottom;
            // the Dark Side (design §4.3): the START turns purple and shows the Dark Side's 15 stamina
            var b = KitV2.StartButton(_design, 272, y, 533, 208, run != null ? "ContinueButton" : "PlayButton", dark && run == null);
            var face = (RectTransform)b.Find("Face");
            if (run != null)
                KitV2.Text(face, "CONTINUE", 20, 40, 493, 101, 84, Color.white, TextAnchor.MiddleCenter, "Title");
            else
            {
                KitV2.Text(face, dark ? "DARK SIDE" : "START", 20, next != null ? 26 : 50, 493, 101, dark ? 80f : 101.3f, Color.white, TextAnchor.MiddleCenter, "Title");
                if (next != null)
                {
                    var cost = RunSystem.EntryCost(Content, next.Id, dark ? RunMode.DarkSide : RunMode.Normal);
                    KitV2.Icon(face, ResourceBar.KitCurrencyIcon(cost.Currency), 203, 127, 53, 54, "Stamina");
                    KitV2.Text(face, "x" + cost.Amount, 262, 128, 120, 51, 42.7f, Color.white, TextAnchor.MiddleLeft, "PillText");
                }
            }
            KitV2.Tap(b, StartNextLevel);
            if (Session.IsUnlocked(Features.DarkSide))
                KitV2.EdgeTab(_design, false, _h - EdgeFromBottom, KitArt.Get("icon_dark_side") ?? ScreenArt.HubIcon("map"), dark ? "Main" : "Dark Side", "DarkSideSwitch", FlipDarkSide);
            if (Session.IsUnlocked(Features.Guilds))
                KitV2.EdgeTab(_design, true, _h - EdgeFromBottom, KitArt.Get("icon_guild") ?? ScreenArt.HubIcon("guild"), "Guild", "GuildButton", () => App.Open("guild"));
            // no "Modes" button (owner 2026-12-02: it only opened the portal map)
        }

        /// <summary>
        /// START: continue the run in progress, else start the next main level directly (the usual RunStart with the on-board
        /// signature pick, <see cref="SignaturePick.StartRun"/>); not enough stamina opens the refill; no next level (all
        /// cleared) opens the portal map. The one place the hub starts a run (the campaign rework slots in here).
        /// </summary>
        public void StartNextLevel()
        {
            if (State.Run.Active != null) { App.Router.Push(new RunScreen()); return; }
            if (DarkSideSwitch.Active(Session)) { StartDarkSideLevel(); return; }
            var next = RunSystem.NextMainLevel(State, Content);
            if (next == null || !RunSystem.IsLevelUnlocked(State, Content, next.Id, RunMode.Normal)) { App.Open("portals"); return; }
            var cost = RunSystem.EntryCost(Content, next.Id, RunMode.Normal);
            if (!State.Wallet.CanAfford(cost.Currency, cost.Amount))
            {
                if (cost.Currency == Currencies.Stamina) StaminaModal.Show(this, App);
                else App.Bar.ShowCurrency(cost.Currency);
                return;
            }
            SignaturePick.StartRun(App, new RunStart { PortalId = next.PortalId, LevelId = next.Id, Mode = RunMode.Normal }, r => { if (r.Ok) App.Router.Push(new RunScreen()); });
        }

        /// <summary>The Dark Side's START: the next Dark Side level (15 stamina; not enough opens the refill).</summary>
        private void StartDarkSideLevel()
        {
            var next = DarkSideSwitch.NextLevel(State, Content);
            if (next == null || !RunSystem.IsLevelUnlocked(State, Content, next.Id, RunMode.DarkSide)) { App.Open("portals"); return; }
            var cost = RunSystem.EntryCost(Content, next.Id, RunMode.DarkSide);
            if (!State.Wallet.CanAfford(cost.Currency, cost.Amount)) { StaminaModal.Show(this, App); return; }
            SignaturePick.StartRun(App, new RunStart { PortalId = next.PortalId, LevelId = next.Id, Mode = RunMode.DarkSide }, r => { if (r.Ok) App.Router.Push(new RunScreen()); });
        }

        private static readonly Color DarkPlanetTint = new Color(0.55f, 0.42f, 0.85f);
        private Image _planet;

        /// <summary>
        /// The switch (design §4.3), animated: the planet rolls over a half turn to its dark side (or back), the sky crossfades to the
        /// dark invasion sky (or back), then the hub rebuilds with the purple START.
        /// </summary>
        public void FlipDarkSide()
        {
            bool to = !DarkSideSwitch.On;
            DarkSideSwitch.On = to;
            var planet = _planet;
            var fade = _skyBox != null ? Ui.Panel(_skyBox, Color.white, "SkyFade") : null;
            if (fade != null)
            {
                fade.sprite = ScreenArt.Sky(to ? ArtCatalog.SkyInvasion : CurrentSky(), PlanetStage(State));
                fade.raycastTarget = false;
                Ui.Stretch(fade.rectTransform);
                fade.color = new Color(1, 1, 1, 0);
            }
            var host = planet != null ? planet.gameObject : Root.gameObject;
            float from = planet != null ? planet.rectTransform.localEulerAngles.z : 0;
            Color c0 = planet != null ? planet.color : Color.white, c1 = to ? DarkPlanetTint : Color.white;
            UiTweens.Play(host, "dark_flip", 0.7f, t =>
            {
                float e = t * t * (3 - 2 * t);
                if (planet != null) { planet.rectTransform.localEulerAngles = new Vector3(0, 0, from + 180 * e); planet.color = Color.Lerp(c0, c1, e); }
                if (fade != null) fade.color = new Color(1, 1, 1, e);
            }, () => Refresh());
        }

        // ---- nav badges ----------------------------------------------------------------------------------------------------

        /// <summary>Whether a bottom tab shows the red "!" (<see cref="HubLayout.TabBadge"/>).</summary>
        public bool TabBadge(string tabId) => HubLayout.TabBadge(State, Content, Now, tabId);

        // ---- unlock moment ----------------------------------------------------------------------------

        /// <summary>Every frame while the hub is on top (never from a rebuild): open a pending unlock moment.</summary>
        public override void Frame(float dt)
        {
            if (FrameSizeChanged()) Rebuild();
            ShowPendingUnlock();
        }

        /// <summary>
        /// The body frame no longer has the size the layout was built for: the hub was built before the canvas took its size
        /// (first frame, a resolution or safe-area change), so the bottom block would sit below the screen edge or float above it.
        /// </summary>
        public bool FrameSizeChanged()
        {
            if (BodyFrame == null) return false;
            var r = BodyFrame.rect;
            if (r.height <= 100 || r.width <= 100) return false;
            return Mathf.Abs(r.width - _builtFrame.x) > 1 || Mathf.Abs(r.height - _builtFrame.y) > 1;
        }

        /// <summary>
        /// Opens the full-screen unlock moment for the first pending celebration group while the hub is on top and no modal
        /// is open (never during a run). Returns true when it opened one. Backing out of / skipping the moment claims it
        /// (Q7: counts as seen), so it never comes back; the "?" on the feature's screen replays the intro.
        /// </summary>
        public bool ShowPendingUnlock()
        {
            if (State == null || App.Router.Current != this || App.ModalLayer.childCount > 0) return false;
            var group = HubLayout.PendingGroup(State, Content);
            if (group == null) return false;
            // the Parts unlock is told as a story (owner, 2026-12-01: the parts discovery), its last panel's button claims it
            if (group.Contains(Features.Parts)) App.Router.Push(new StoryScreen(StoryKind.Parts, group));
            else if (group.Contains(Features.WormLevel)) App.Router.Push(new StoryScreen(StoryKind.Biomass, group)); // the Biomass story
            else if (group.Contains(Features.Aliens) || group.Contains(Features.AlienSquad)) App.Router.Push(new StoryScreen(StoryKind.Aliens, group)); // the squad story
            else if (group.Contains(Features.BiomassFarm)) App.Router.Push(new StoryScreen(StoryKind.City, group)); // the City story
            else App.Router.Push(new UnlockScreen(group));
            return true;
        }
    }

    /// <summary>Clean placeholder for screens whose rules workstream is not merged yet.</summary>
    public sealed class PlaceholderScreen : UiScreen
    {
        private readonly string _title;
        private readonly string _workstream;
        private readonly string _description;

        public PlaceholderScreen(string title, string workstream, string description)
        {
            _title = title; _workstream = workstream; _description = description;
        }

        public override string Title => _title;

        protected override void Build(RectTransform body)
        {
            var card = Card(body, Theme.PanelAlt);
            Ui.Label(card, _description, Theme.FontNormal);
            Note(card, "TODO(merge " + _workstream + "): this screen is wired into navigation; its rules system is still a stub on this branch.");
        }
    }
}
