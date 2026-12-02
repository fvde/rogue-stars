using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using RogueStars.Client.App;
using RogueStars.Client.Services;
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
    /// Summon event hub (docs/design/summon-events.md): the featured hero / mount centre stage under a spotlight, time left,
    /// the event's name (each hero / mount has its own), its pull currencies as the home's pills, the Luck meter with its rule,
    /// the pull-count milestone track, Skip Animation, 1× / 10× Draw (the event's tickets only, never Diamonds) and the home's
    /// side rail: Exchange, Packs, Pass, Tasks with badges. Hero and mount events are separate screens (owner, 2026-12-01),
    /// each with its own entry on the hub.
    /// </summary>
    public sealed class SummonEventScreen : UiScreen
    {
        /// <summary>Skip the card-by-card reveal of draws (kept for the app session).</summary>
        public static bool SkipAnimation;

        public SummonEventType Type = SummonEventType.Hero;

        public SummonEventScreen() { }
        public SummonEventScreen(SummonEventType type) { Type = type; }

        public override string Title => "Summon";
        // the Shop's look (owner playtest 2026-12-02: "it looks completely different"): the app's top bar with the event's own
        // currencies, the bottom nav, the Shop rail's size and place, a banner card like the Portal's, the progress track under it
        public override float HeaderHeight => 0;
        protected override string ActiveMainTab => "planet";

        private SummonEventTypeDef Def => Content.SummonType(Type);
        private RectTransform _rail;

        protected override void Build(RectTransform body)
        {
            var def = Def;
            var ev = SummonEventSystem.CurrentEvent(State, Content, Type, Now);
            var prog = SummonEventSystem.Progress(State, Content, Type, Now);
            Rail();
            ShopRail.KeepClear(body);
            if (def == null || ev == null) { Note(body, "Summon events start with the Heroes unlock.").name = "NoEvent"; return; }
            Part(body, "banner", K(ev.Id, State.Wallet.Get(def.TicketCurrency), SummonEventSystem.Luck(State, Type), SkipAnimation, Owned(ev.FeaturedId)), b => Banner(b, def, ev));
            Part(body, "progress", K(prog?.Pulls ?? 0, prog?.Claimed.Count ?? 0), b => ProgressTrack(b, def, prog));
            var next = SummonEventSystem.NextEvent(State, Content, Type, Now);
            if (next != null)
                Ui.Label(body, "Next: " + Content.SummonEventName(next.FeaturedId, SummonView.FeaturedName(Content, Type, next.FeaturedId)), Theme.FontSmall, Theme.TextDim, TextAnchor.MiddleCenter, "Next");
        }

        /// <summary>The Shop rail's twin (same size and place): Exchange, Packs, Pass, Tasks with their red "!".</summary>
        private void Rail()
        {
            var entries = new List<KitV2.RailEntry>
            {
                new KitV2.RailEntry { Name = "Side:exchange", Label = "Exchange", Icon = SummonArt.Icon("exchange"), OnClick = () => App.Router.Push(new SummonExchangeScreen(Type)) },
                new KitV2.RailEntry { Name = "Side:packs", Label = "Packs", Icon = SummonArt.Icon("packs"), Badge = SummonView.PacksBadge(State, Content, Type, Now) > 0, OnClick = () => PacksSheet() },
                new KitV2.RailEntry { Name = "Side:pass", Label = "Pass", Icon = SummonArt.Icon("pass"), Badge = SummonView.PassBadge(State, Content, Type, Now) > 0, OnClick = () => App.Router.Push(new SummonPassScreen(Type)) },
                new KitV2.RailEntry { Name = "Side:tasks", Label = "Tasks", Icon = SummonArt.Icon("tasks"), Badge = SummonView.TaskBadge(State, Content, Type, Now) > 0, OnClick = () => TasksSheet() },
            };
            if (_rail != null) Ui.DestroyGo(_rail.gameObject);
            var holder = Ui.Rect(BodyFrame, "SideRail");
            holder.anchorMin = holder.anchorMax = holder.pivot = new Vector2(0, 1);
            holder.sizeDelta = new Vector2(KitV2.RailWidth, KitV2.RailHeight(entries));
            holder.anchoredPosition = new Vector2(12, -16);
            KitV2.SideRail(holder, "Rail", 0, 0, entries, null);
            holder.SetAsLastSibling();
            _rail = holder;
        }

        private string Owned(string id) => OwnedLine(id);

        /// <summary>The event as a Portal banner card: its name, time left and "?", the featured one on the Mythic pedestal (a tap: its tooltip), what you own of it, Luck, the pull buttons.</summary>
        private void Banner(RectTransform b, SummonEventTypeDef def, SummonEventInfo ev)
        {
            const float h = 860;
            var card = Ui.Rect(b, "EventCard");
            Ui.Size(card, -1, h, 1, 0);
            var frame = card.gameObject.AddComponent<Image>();
            if (!Kit3Art.Apply(frame, Kit3Art.Get(Kit3Art.Panels + "modal_reward"))) frame.color = Theme.PanelAlt;
            string featuredName = SummonView.FeaturedName(Content, Type, ev.FeaturedId);
            var title = KitLabel.Label(card, Content.SummonEventName(ev.FeaturedId, featuredName), 44, Color.white, TextAlignmentOptions.Center, true, KitLabelStyle.Outlined, "EventName", false);
            At(title.rectTransform, 0.5f, 1, 0, -64, 600, 58);
            KitLabel.Fit(title, 26);
            var ends = KitLabel.Label(card, "", 26, Theme.Cream, TextAlignmentOptions.Center, false, KitLabelStyle.Outlined, "TimeLeft", false);
            At(ends.rectTransform, 0.5f, 1, 0, -112, 560, 34);
            Live(ends, () => SummonView.TimeLeft(ev.EndMs, Now));
            var help = KitV2.HelpButton(card, Info, 72);
            help.name = "LuckInfo";
            At((RectTransform)help.transform, 1, 1, -70, -60, 72, 72);

            // the featured one on the Mythic pedestal: what it is on a tap
            var st = KitReveal.Pedestal(card, (int)Rarity.Mythic, 330, "FeaturedStage");
            At(st.Root, 0.5f, 0, 0, 300, 330, 400);
            var art = SummonKit.FeaturedArt(st.Root, Type, ev.FeaturedId);
            SummonKit.Place(art, new Vector2(0.5f, 0), new Vector2(0, 110), new Vector2(330, 330));
            if (Application.isPlaying) UiBob.On(art, 6, 2.4f);
            ItemTip.Tappable(art, () => App.ModalLayer, Type == SummonEventType.Hero ? RewardKinds.Hero : RewardKinds.Mount, ev.FeaturedId, featuredName, Rarity.Mythic, () => Content, () => State);
            var owned = KitLabel.Label(card, featuredName + " · " + OwnedLine(ev.FeaturedId), 26, Theme.Hex(0xE8DAFF), TextAlignmentOptions.Center, false, KitLabelStyle.Outlined, "Owned", false);
            At(owned.rectTransform, 0.5f, 0, 0, 262, 600, 34);

            // Luck: the Mythic pity as a bar (the rule behind the "?")
            int luck = SummonEventSystem.Luck(State, Type), max = SummonEventSystem.LuckMax(Content, Type);
            var luckRow = Ui.Rect(card, "LuckRow");
            At(luckRow, 0.5f, 0, 0, 196, 520, 52);
            var bar = Kit.ProgressPill(luckRow, max > 0 ? (float)luck / max : 0, Theme.Gold, "Luck " + luck + "/" + max, 44);
            Ui.Stretch(bar.Holder);

            // the pull buttons (the Portal's): "1 ×" / "10 ×" with the event's pull currency; short = disabled (never Diamonds)
            var row = Ui.Rect(card, "PullButtons");
            At(row, 0.5f, 0, 0, 70, 600, 112);
            var rl = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            rl.spacing = 24; rl.childAlignment = TextAnchor.MiddleCenter;
            rl.childControlWidth = rl.childControlHeight = true; rl.childForceExpandWidth = rl.childForceExpandHeight = false;
            foreach (int n in new[] { 1, 10 })
            {
                int count = n;
                bool can = SummonView.PaysWithTickets(State, def, count);
                PullRevealPlayer.FitButton(row, n + " ×", def.TicketCurrency, can ? Theme.Accent : Theme.Button, can, "Draw:" + n, () => Pull(count, ev.Id));
            }
            var skip = Ui.Button(card, SkipAnimation ? "✓ Skip animation" : "Skip animation", () => { SkipAnimation = !SkipAnimation; Rebuild(); }, new Color(0, 0, 0, 0), 300, 44, true, 24);
            skip.name = "SkipAnimation";
            At((RectTransform)skip.transform, 0.5f, 0, 0, 22, 300, 44);
        }

        /// <summary>
        /// The pull progress (owner playtest 2026-12-02): this event's pulls from 10 to 300 in a strip that scrolls sideways (snapping),
        /// each step its reward tile (a tap: its tooltip; a ready one claims) with its count; 300 = another copy of the featured one.
        /// </summary>
        private void ProgressTrack(RectTransform b, SummonEventTypeDef def, SummonEventProgress prog)
        {
            int pulls = prog?.Pulls ?? 0;
            Kit.Ribbon(b, "Pull progress · " + pulls + " pulls").name = "ProgressRibbon";
            const float cell = 150, gap = 10, tile = 120;
            var view = Ui.Rect(b, "Track");
            Ui.Size(view, -1, 210, 1, 0);
            view.gameObject.AddComponent<RectMask2D>();
            var strip = Ui.Rect(view, "Strip");
            strip.anchorMin = new Vector2(0, 0); strip.anchorMax = new Vector2(0, 1); strip.pivot = new Vector2(0, 0.5f);
            var hl = strip.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = gap; hl.childControlWidth = false; hl.childControlHeight = false; hl.childForceExpandWidth = false; hl.childAlignment = TextAnchor.MiddleLeft;
            hl.padding = new RectOffset(10, 10, 0, 0);
            strip.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            var sr = view.gameObject.AddComponent<LockedScrollRect>();
            sr.content = strip; sr.viewport = view; sr.horizontal = true; sr.vertical = false; sr.movementType = ScrollRect.MovementType.Clamped;
            sr.SnapStep = cell + gap; sr.inertia = false;
            int firstOpen = -1, prev = 0;
            for (int i = 0; i < def.Milestones.Count; i++)
            {
                var m = def.Milestones[i];
                var reward = SummonEventSystem.Resolve(m.Rewards[0], prog?.FeaturedId);
                bool claimed = prog != null && prog.Claimed.Contains(SummonEventSystem.MilestoneKey(m.Pulls));
                bool ready = SummonEventSystem.MilestoneClaimable(prog, m);
                if (firstOpen < 0 && !claimed) firstOpen = i;
                var col = Ui.Rect(strip, "Milestone:" + m.Pulls);
                col.sizeDelta = new Vector2(cell, 200);
                // the segment of the bar up to this step
                float fill = m.Pulls <= prev ? 1 : Mathf.Clamp01((float)(pulls - prev) / (m.Pulls - prev));
                var seg = Kit.ProgressPill(col, fill, ready || claimed ? Theme.Good : Theme.Blue, null, 16);
                seg.Holder.anchorMin = new Vector2(0, 0); seg.Holder.anchorMax = new Vector2(1, 0); seg.Holder.pivot = new Vector2(0.5f, 0);
                seg.Holder.sizeDelta = new Vector2(gap, 16); seg.Holder.anchoredPosition = new Vector2(0, 44);
                prev = m.Pulls;
                var t = RewardTiles.Tile(col, reward, Content, tile, claimed ? "claimed" : ready ? "ready" : "open");
                t.anchorMin = t.anchorMax = new Vector2(0.5f, 1); t.pivot = new Vector2(0.5f, 1); t.anchoredPosition = new Vector2(0, -4);
                if (ready)
                {
                    var btn = t.GetComponent<Button>();
                    btn.onClick.RemoveAllListeners();
                    int pullsAt = m.Pulls;
                    btn.onClick.AddListener(() => Run(new SummonMilestoneClaim { EventType = Type, Pulls = pullsAt }, r => RewardSheet.Show(App, pullsAt + " pulls", r)));
                    KitV2.Badge(t, "Ready");
                }
                var label = KitLabel.Label(col, m.Pulls + (m.Pulls == def.Milestones[def.Milestones.Count - 1].Pulls ? " · copy!" : ""), 24, ready ? Theme.Good : Color.white, TextAlignmentOptions.Center, false, KitLabelStyle.Outlined, "Pulls", false);
                var lr = label.rectTransform;
                lr.anchorMin = new Vector2(0, 0); lr.anchorMax = new Vector2(1, 0); lr.pivot = new Vector2(0.5f, 0);
                lr.sizeDelta = new Vector2(0, 34); lr.anchoredPosition = new Vector2(0, 4);
            }
            // open on the next step to take
            if (firstOpen > 0)
            {
                Canvas.ForceUpdateCanvases();
                strip.anchoredPosition = new Vector2(-Mathf.Max(0, firstOpen - 1) * (cell + gap), 0);
            }
        }

        /// <summary>Placement outside any layout: anchor (<paramref name="ax"/>, <paramref name="ay"/>), pivot (0.5, ay), offset and size.</summary>
        private static void At(RectTransform rt, float ax, float ay, float x, float y, float w, float h)
        {
            var le = rt.GetComponent<LayoutElement>();
            if (le != null) le.ignoreLayout = true;
            rt.anchorMin = rt.anchorMax = new Vector2(ax, ay);
            rt.pivot = new Vector2(0.5f, ay);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }

        private string OwnedLine(string id)
        {
            if (Type == SummonEventType.Hero)
            {
                var h = HeroSystem.Get(State, id);
                return h == null ? "Not in your crew yet" : "Yours · " + Fmt.Stars(h.Stars);
            }
            var m = MountSystem.Get(State, id);
            return m == null ? "Not in your hangar yet" : "Yours · " + Fmt.Stars(m.Stars) + (m.Awaken > 0 ? " · Awakened " + m.Awaken : "");
        }

        /// <summary>"1 Crest" / "10 Crests" (the event type's pull currency).</summary>
        public static string TicketCost(long n, string currency) => Fmt.Amount(n, currency);

        public void Pull(int count, string eventId)
        {
            Run(new SummonPull { EventType = Type, Count = count, EventId = eventId }, r =>
            {
                if (!r.Ok) return;
                var result = r.Payload as SummonPullResult ?? (r.Payload as JToken)?.ToObject<SummonPullResult>(ClientJson.WireSerializer);
                if (result != null) Reveal(result);
            });
        }

        // ---- draw result ------------------------------------------------------------------------------------------

        /// <summary>
        /// The draw result through the shared pull reveal (SG1): one card per pull (rarity frame, art, amount, NEW ribbon,
        /// "+50 SHARDS" / FEATURED badge), the Luck line, OK and Draw ×1 / ×10 again. Skip Animation opens it in the end state.
        /// </summary>
        public UiModal Reveal(SummonPullResult result)
        {
            var def = Def;
            var o = new RevealOptions
            {
                Title = result.Items.Count > 1 ? "Summon ×" + result.Items.Count : "Summon",
                Name = "SummonResult",
                Skip = SkipAnimation,
                Chamber = true, // the Portal's pull animation (owner playtest 2026-12-02): the featured one is the Mythic
                Accent = SummonArt.Accent(Type),
                InfoName = "LuckAfter",
                Info = (result.LuckTriggered ? "Luck full — guaranteed! · " : "") + "Luck " + result.Luck + "/" + result.LuckMax
                    + "   +" + Fmt.Pay(result.Tokens, def?.TokenCurrency),
            };
            if (def != null)
            {
                foreach (int n in new[] { 1, 10 })
                {
                    int count = n;
                    o.Again.Add(new RevealAction
                    {
                        Caption = n + " ×", Name = "Again:" + n, Plain = true,
                        Icon = def.TicketCurrency,
                        Cost = TicketCost(count == 10 ? def.Gacha.TokenCost10 : def.Gacha.TokenCost1, def.TicketCurrency),
                        Can = SummonView.PaysWithTickets(State, def, count),
                        Face = SummonKit.Lime,
                        OnClick = () => Pull(count, result.EventId),
                    });
                }
            }
            return PullReveal.Show(App.ModalLayer, PullReveal.FromSummon(result, Content), o);
        }

        // ---- luck info ------------------------------------------------------------------------------------------------

        /// <summary>The "?": Luck (the pity) and its rule, the odds of every tier.</summary>
        private void Info()
        {
            var def = Def;
            Modal("Luck", b =>
            {
                int max = SummonEventSystem.LuckMax(Content, Type);
                Ui.Label(b, "Every draw adds 1 Luck. The featured " + SummonView.TypeNoun(Type) + " drops at a flat 1.2% per draw; when Luck reaches "
                    + max + ", that draw is the featured " + SummonView.TypeNoun(Type) + ". Luck is fixed: nothing else changes the odds. It is kept until the next "
                    + SummonView.TypeNoun(Type) + " summon event, so you can save up across events.", Theme.FontSmall, Theme.Text).name = "LuckRuleText";
                long batch = Content.ShardStars.BatchShards;
                Ui.Label(b, "A drop is " + batch + " shards of the featured " + SummonView.TypeNoun(Type) + ": the first unlocks it, then shards raise its stars (up to "
                    + Content.ShardStars.MaxStars + "★, " + Fmt.Num(Content.ShardStars.TotalTo(Content.ShardStars.MaxStars)) + " shards in all).", Theme.FontSmall, Theme.Text);
                if (def == null) return;
                double total = 0;
                foreach (var t in def.Gacha.Tiers) total += t.Weight;
                foreach (var t in def.Gacha.Tiers)
                {
                    var names = new List<string>();
                    foreach (var e in t.Pool)
                    {
                        if (names.Count >= 3) { names.Add("…"); break; }
                        var ev = SummonEventSystem.CurrentEvent(State, Content, Type, Now);
                        names.Add(SummonView.RewardName(SummonEventSystem.Resolve(new Reward(e.Kind, e.Id, e.Amount), ev?.FeaturedId), Content));
                    }
                    Ui.Label(b, t.Tier + " " + Fmt.Odds(t.Weight / total * 100) + ": " + string.Join(", ", names), 22, Theme.RarityColor(t.Tier));
                }
                if (def.Gacha.TenPullGuarantee) Note(b, "10× Draw: at least one " + def.Gacha.TenPullMinTier + " or better.");
            });
        }

        // ---- packs --------------------------------------------------------------------------------------------------

        public UiModal PacksSheet()
        {
            var def = Def;
            var ev = SummonEventSystem.CurrentEvent(State, Content, Type, Now);
            return Ui.Sheet(App.ModalLayer, "Packs", SummonKit.Plum, Theme.Hex(0x4A3A78), (box, m) =>
            {
                SummonKit.Banner(box, "Event Packs", "packs");
                var t = SummonKit.Chunky(box, "", 34, Color.white, TextAnchor.MiddleCenter, "TimeLeft");
                if (ev != null) Live(t, () => SummonView.TimeLeft(ev.EndMs, Now));
                SummonKit.CreamList(box, 1150, list =>
                {
                    if (def == null) return;
                    // the daily ad ticket (instant while ads are disabled or with No Ads)
                    var ad = Content.AdPlacement(def.AdPlacementId);
                    if (ad != null)
                    {
                        SummonKit.CreamCard(list, ad.Name, out var b);
                        int left = ShopSystem.AdViewsLeft(State, Content, ad.Id, Now);
                        PackRow(b, ad.Rewards, "Daily limit " + (ad.DailyCap - left) + "/" + ad.DailyCap, row =>
                        {
                            if (Session.IsAdPending(ad.Id)) { ShopScreen.AdPending(row); return; } // T51
                            var btn = SummonKit.ActionButton(row, Session.NoAds ? "Free" : "", Session.NoAds ? null : "ad", null,
                                () => Session.WatchAd(ad.Id, _ => { m.Close(); PacksSheet(); }), Theme.Hex(0xF2C23C), 240, 96, left > 0, "Pack:" + ad.Id);
                            SummonKit.Badge(btn.transform, left);
                        });
                    }
                    foreach (var id in def.PackProductIds)
                    {
                        var p = Content.Product(id);
                        if (p == null) continue;
                        SummonKit.CreamCard(list, p.Name, out var b);
                        string block = ShopSystem.PurchaseBlockReason(State, Content, p, Now);
                        PackRow(b, p.Contents, "Daily limit " + ShopSystem.DailyPurchaseCount(State, Content, p.Id, Now) + "/" + p.DailyLimit, row =>
                        {
                            if (!Session.IsOffered(p.Id)) Ui.Button(row, "Soon", null, Theme.Button, 240, 96, false, 30).name = "ComingSoon:" + p.Id;
                            else if (Session.PendingPayments.Contains(p.Id)) Ui.Button(row, "PENDING", null, Theme.Button, 240, 96, false, 30).name = "Pending:" + p.Id; // T52
                            else SummonKit.ActionButton(row, Fmt.Price(p.PriceUsdCents), null, null, () => Session.Purchase(p.Id, _ => { m.Close(); PacksSheet(); }), SummonKit.Lime, 240, 96, block == null, "Pack:" + p.Id);
                        });
                    }
                });
                Ui.Button(box, "X", m.Close, SummonKit.PlumLight, -1, 100, true, 48).name = "Close";
            }, 980);
        }

        private void PackRow(RectTransform body, List<Reward> rewards, string limit, System.Action<RectTransform> button)
        {
            var row = Ui.Row(body, 150, 14, null, 0, "PackRow");
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            foreach (var r in rewards) SummonKit.RewardTile(row, r, 120);
            Ui.Size(Ui.Rect(row, "Spacer"), -1, 10, 1);
            var col = Ui.Column(row, 4, 0, null, "Buy");
            Ui.Size(col, 260, 150, 0);
            Ui.Label(col, limit, 24, SummonKit.Brown, TextAnchor.MiddleCenter, "Limit");
            button(col);
        }

        // ---- tasks --------------------------------------------------------------------------------------------------

        public UiModal TasksSheet()
        {
            var def = Def;
            return Ui.Sheet(App.ModalLayer, "Tasks", SummonKit.Plum, Theme.Hex(0x4A3A78), (box, m) =>
            {
                SummonKit.Banner(box, "Tasks", "tasks");
                SummonKit.CreamList(box, 1150, list =>
                {
                    if (def == null) return;
                    foreach (var st in SummonEventSystem.Tasks(State, Content, Type, Now))
                    {
                        var s = st;
                        var line = def.Tasks.Find(l => l.Id == s.LineId);
                        SummonKit.CreamCard(list, s.Text, out var b);
                        Ui.Bar(b, s.Target > 0 ? (float)System.Math.Min(s.Progress, s.Target) / s.Target : 1, SummonKit.Lime,
                            Fmt.Num(System.Math.Min(s.Progress, s.Target)) + "/" + Fmt.Num(s.Target), 44);
                        var row = Ui.Row(b, 130, 14, null, 0, "TaskRow");
                        row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
                        SummonKit.RewardTile(row, s.Reward, 112);
                        Ui.Size(Ui.Rect(row, "Spacer"), -1, 10, 1);
                        if (s.Done) Ui.Label(row, "Done", Theme.FontNormal, SummonKit.Brown, TextAnchor.MiddleRight, "Done");
                        else if (s.Claimable)
                            SummonKit.ActionButton(row, "CLAIM", null, null, () => Run(new SummonTaskClaim { EventType = Type, LineId = s.LineId }, _ => { m.Close(); TasksSheet(); }), SummonKit.Lime, 220, 96, true, "Claim:" + s.LineId);
                        else
                            SummonKit.ActionButton(row, "GO", null, null, () => { m.Close(); App.Open(SummonView.GoScreen(line)); }, Theme.Hex(0xF2C23C), 220, 96, true, "Go:" + s.LineId);
                    }
                });
                var bottom = Ui.Row(box, 100, 20, null, 0, "TaskButtons");
                Ui.Button(bottom, "X", m.Close, SummonKit.PlumLight, -1, 100, true, 48).name = "Close";
                Ui.Button(bottom, "Claim all", () => Run(new SummonTaskClaimAll { EventType = Type }, _ => { m.Close(); TasksSheet(); }), SummonKit.Lime, -1, 100,
                    SummonEventSystem.ClaimableTasks(State, Content, Type, Now) > 0, 36).name = "ClaimAll";
            }, 980);
        }
    }
}
