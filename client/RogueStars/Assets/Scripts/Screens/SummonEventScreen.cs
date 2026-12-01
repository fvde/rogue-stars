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
        public override float HeaderHeight => 0;
        public override bool CoversResourceBar => true;
        public override float FooterHeight => 400;

        private SummonEventTypeDef Def => Content.SummonType(Type);

        protected override void Build(RectTransform body)
        {
            var def = Def;
            var ev = SummonEventSystem.CurrentEvent(State, Content, Type, Now);
            var prog = SummonEventSystem.Progress(State, Content, Type, Now);
            if (Footer != null) { var fi = Footer.GetComponent<Image>(); if (fi != null) fi.color = SummonKit.Night; }
            SummonKit.Background(Root);
            if (def == null || ev == null)
            {
                SummonKit.TopBar(body, "Summon", OnBack);
                Note(body, "Summon events start with the Heroes unlock.");
                BuildFooter(null, null);
                return;
            }
            string featuredName = SummonView.FeaturedName(Content, Type, ev.FeaturedId);
            // the event's own name (owner, 2026-12-01: every hero has its event) and its pull currencies as the home's pills
            var bar = SummonKit.TopBar(body, Content.SummonEventName(ev.FeaturedId, featuredName), null);
            CurrencyPills(bar, def);
            float stageH = Mathf.Max(1150, BodyFrame.rect.height - 112 - 18 - 48);
            float stageW = Mathf.Max(640, BodyFrame.rect.width - 48);
            Stage(body, def, ev, prog, stageW, stageH);
            BuildFooter(def, ev);
        }

        private void Stage(RectTransform body, SummonEventTypeDef def, SummonEventInfo ev, SummonEventProgress prog, float width, float height)
        {
            var stage = Ui.RoundPanel(body, SummonKit.Night, 36, "Stage");
            Ui.Size(stage, -1, height, 1, 0);
            var mask = stage.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = true;
            var back = SummonKit.Img(stage.transform, SummonArt.Backdrop(Type), "Backdrop", false);
            Ui.Stretch(back.rectTransform);
            var spot = SummonKit.Img(stage.transform, SummonArt.Icon("spotlight"), "Spotlight", false);
            SummonKit.Place(spot, new Vector2(0.5f, 1), Vector2.zero, new Vector2(820, height * 0.82f));

            // the featured one, big, centre stage
            float art = Mathf.Min(Type == SummonEventType.Hero ? 820 : 640, Mathf.Min(width - 260, height * 0.56f) + (Type == SummonEventType.Hero ? 120 : 0));
            var featured = SummonKit.FeaturedArt(stage.transform, Type, ev.FeaturedId);
            SummonKit.Place(featured, new Vector2(0.5f, 1), new Vector2(-90, Type == SummonEventType.Hero ? -150 : -260), new Vector2(art, art));
            UiBob.On(featured, 10, 2.6f);

            // time left + what the player owns of it
            var time = SummonKit.Chunky(stage.transform, "", 34, Color.white, TextAnchor.MiddleLeft, "TimeLeft");
            SummonKit.Place(time, new Vector2(0, 1), new Vector2(30, -24), new Vector2(620, 50));
            Live(time, () => SummonView.TimeLeft(ev.EndMs, Now));
            var owned = SummonKit.Chunky(stage.transform, SummonView.FeaturedName(Content, Type, ev.FeaturedId) + " · " + OwnedLine(ev.FeaturedId), 28, Theme.Hex(0xE8DAFF), TextAnchor.MiddleLeft, "Owned");
            SummonKit.Place(owned, new Vector2(0, 1), new Vector2(30, -74), new Vector2(620, 44));

            // the home's side rail (owner, 2026-12-01: the same look and feel): Exchange, Packs, Pass, Tasks with red "!" badges
            var entries = new List<KitV2.RailEntry>
            {
                new KitV2.RailEntry { Name = "Side:exchange", Label = "Exchange", Icon = SummonArt.Icon("exchange"), OnClick = () => App.Router.Push(new SummonExchangeScreen(Type)) },
                new KitV2.RailEntry { Name = "Side:packs", Label = "Packs", Icon = SummonArt.Icon("packs"), Badge = SummonView.PacksBadge(State, Content, Type, Now) > 0, OnClick = () => PacksSheet() },
                new KitV2.RailEntry { Name = "Side:pass", Label = "Pass", Icon = SummonArt.Icon("pass"), Badge = SummonView.PassBadge(State, Content, Type, Now) > 0, OnClick = () => App.Router.Push(new SummonPassScreen(Type)) },
                new KitV2.RailEntry { Name = "Side:tasks", Label = "Tasks", Icon = SummonArt.Icon("tasks"), Badge = SummonView.TaskBadge(State, Content, Type, Now) > 0, OnClick = () => TasksSheet() },
            };
            var railHolder = Ui.Rect(stage.transform, "SideRail");
            railHolder.anchorMin = railHolder.anchorMax = railHolder.pivot = new Vector2(1, 1);
            railHolder.sizeDelta = new Vector2(KitV2.RailWidth, KitV2.RailHeight(entries));
            railHolder.anchoredPosition = new Vector2(-22, -170);
            KitV2.SideRail(railHolder, "Rail", 0, 0, entries, null);

            // Luck gem, meter and rule
            float luckY = 330;
            var gem = SummonKit.Img(stage.transform, SummonArt.Icon("luck_gem"), "LuckGem");
            SummonKit.Place(gem, new Vector2(0.5f, 0), new Vector2(0, luckY + 120), new Vector2(170, 200));
            UiPulse.On(gem, 0.05f, 1.6f, 1);
            var luckRow = Ui.Row(stage.transform, 64, 14, null, 0, "LuckRow");
            SummonKit.Place(luckRow, new Vector2(0.5f, 0), new Vector2(0, luckY + 50), new Vector2(700, 64));
            var lh = luckRow.GetComponent<HorizontalLayoutGroup>();
            lh.childAlignment = TextAnchor.MiddleCenter; lh.childForceExpandWidth = false;
            Ui.Button(luckRow, "?", LuckInfo, Theme.Hex(0xD8D2F0), 60, 60, true, 36).name = "LuckInfo";
            int luck = SummonEventSystem.Luck(State, Type), max = SummonEventSystem.LuckMax(Content, Type);
            var luckText = SummonKit.Chunky(luckRow, "Luck <color=#FFD24A>" + luck + "</color>/" + max, 50, Color.white, TextAnchor.MiddleLeft, "Luck");
            luckText.richText = true;
            luckText.textWrappingMode = TextWrappingModes.NoWrap;
            Ui.Size(luckText, -1, 64, 0);
            var rule = SummonKit.Chunky(stage.transform, SummonView.LuckRule(Type), 30, Color.white, TextAnchor.MiddleCenter, "LuckRule");
            SummonKit.Place(rule, new Vector2(0.5f, 0), new Vector2(0, luckY - 50), new Vector2(width - 60, 96));

            // milestone track
            Milestones(stage.transform, def, prog, width);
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

        private void Milestones(Transform stage, SummonEventTypeDef def, SummonEventProgress prog, float width)
        {
            var row = Ui.Row(stage, 170, 0, null, 0, "Milestones");
            SummonKit.Place(row, new Vector2(0.5f, 0), new Vector2(0, 26), new Vector2(width - 40, 170));
            float tileSize = Mathf.Min(110, (width - 40) / Mathf.Max(1, def.Milestones.Count) - 50);
            var hl = row.GetComponent<HorizontalLayoutGroup>();
            hl.childAlignment = TextAnchor.MiddleCenter; hl.childForceExpandWidth = true; hl.childControlWidth = false;
            int pulls = prog?.Pulls ?? 0;
            for (int i = 0; i < def.Milestones.Count; i++)
            {
                var m = def.Milestones[i];
                var reward = SummonEventSystem.Resolve(m.Rewards[0], prog?.FeaturedId);
                bool claimed = prog != null && prog.Claimed.Contains(SummonEventSystem.MilestoneKey(m.Pulls));
                bool ready = SummonEventSystem.MilestoneClaimable(prog, m);
                var tile = SummonKit.RewardTile(row, reward, tileSize, System.Math.Min(pulls, m.Pulls) + "/" + m.Pulls, claimed, claimed ? "claimed" : null,
                    ready ? Theme.Hex(0x7BE08A) : (Color?)null);
                tile.name = "Milestone:" + m.Pulls;
                if (ready)
                {
                    var b = tile.gameObject.AddComponent<Button>();
                    var mm = m;
                    b.onClick.AddListener(() => Run(new SummonMilestoneClaim { EventType = Type, Pulls = mm.Pulls }));
                    UiPulse.On(tile, 0.06f, 1.2f, 1);
                }
            }
        }

        // ---- footer: skip animation, draws, back ------------------------------------------------------------------

        private void BuildFooter(SummonEventTypeDef def, SummonEventInfo ev)
        {
            if (Footer == null) return;
            var skip = Ui.Row(Footer, 60, 14, null, 0, "SkipRow");
            var sh = skip.GetComponent<HorizontalLayoutGroup>();
            sh.childAlignment = TextAnchor.MiddleCenter; sh.childForceExpandWidth = false;
            // SM5: a framed checkbox — dark well with a light frame, a check mark when on
            var box = Ui.Button(skip, "", () => { SkipAnimation = !SkipAnimation; Rebuild(); }, SkipAnimation ? SummonKit.Lime : SummonKit.Deep, 56, 56, true);
            box.name = "SkipAnimation";
            UiShapes.Outline((RectTransform)box.targetGraphic.transform, Theme.Hex(0xF4F0FF), 14, 4);
            if (SkipAnimation) SummonKit.Place(SummonKit.Img(box.targetGraphic.transform, SummonArt.Icon("check"), "Check"), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(50, 50));
            var st = SummonKit.Chunky(skip, "Skip Animation", 40, Color.white, TextAnchor.MiddleLeft, "SkipLabel");
            st.textWrappingMode = TextWrappingModes.NoWrap;
            Ui.Size(st, -1, 60, 0);

            var draws = Ui.Row(Footer, 150, 30, null, 0, "Draws");
            draws.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(60, 60, 0, 0);
            if (def != null && ev != null)
            {
                DrawButton(draws, def, ev, 1);
                DrawButton(draws, def, ev, 10);
            }

            var bottom = Ui.Row(Footer, 110, 20, null, 0, "BackRow");
            bottom.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            Ui.Button(bottom, "<", OnBack, SummonKit.Plum, 130, 110, true, 64).name = "BackButton";
            if (ev != null)
            {
                var next = SummonEventSystem.NextEvent(State, Content, Type, Now);
                var nt = Ui.Label(bottom, next == null ? "" : "Next: " + Content.SummonEventName(next.FeaturedId, SummonView.FeaturedName(Content, Type, next.FeaturedId)), Theme.FontSmall, Theme.Hex(0xB8A8E0), TextAnchor.MiddleRight, "Next");
                Ui.Size(nt, -1, 110, 1);
            }
        }

        private void DrawButton(Transform row, SummonEventTypeDef def, SummonEventInfo ev, int count)
        {
            // the event's pull currency only (owner, 2026-12-01: never Diamonds); short = disabled, the cost in red
            bool can = SummonView.PaysWithTickets(State, def, count);
            long need = count == 10 ? def.Gacha.TokenCost10 : def.Gacha.TokenCost1;
            var b = SummonKit.ActionButton(row, count + "× Draw", SummonArt.IconOfCurrency(def.TicketCurrency), TicketCost(need, def.TicketCurrency),
                () => Pull(count, ev.Id), SummonKit.Lime, -1, 150, can, "Draw:" + count);
            if (!can) MarkShort(b);
        }

        /// <summary>The event's pull currencies as the home's pills: its tickets (the green "+" opens its Packs) and its exchange tokens.</summary>
        private void CurrencyPills(RectTransform bar, SummonEventTypeDef def)
        {
            const float w = 230, gap = 14;
            var holder = Ui.Rect(bar, "Pills");
            Ui.Size(holder, 2 * w + gap, 69, 0, 0);
            KitV2.CurrencyPill(holder, 0, 0, w, KitV2.CurrencyIcon(def.TicketCurrency), Fmt.Num(State.Wallet.Get(def.TicketCurrency)), () => PacksSheet(), "Pill:tickets");
            KitV2.CurrencyPill(holder, w + gap, 0, w, KitV2.CurrencyIcon(def.TokenCurrency), Fmt.Num(State.Wallet.Get(def.TokenCurrency)),
                () => App.Router.Push(new SummonExchangeScreen(Type)), "Pill:tokens");
        }

        /// <summary>"1 Crest" / "10 Crests" (the event type's pull currency).</summary>
        public static string TicketCost(long n, string currency) => Fmt.Amount(n, currency);

        private static void MarkShort(Button b)
        {
            foreach (var t in b.GetComponentsInChildren<TMP_Text>(true)) if (t.name == "Count") t.color = Theme.Bad;
        }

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
                Accent = SummonArt.Accent(Type),
                InfoName = "LuckAfter",
                Info = (result.LuckTriggered ? "Luck full — guaranteed! · " : "") + "Luck " + result.Luck + "/" + result.LuckMax
                    + "   +" + Fmt.Num(result.Tokens) + " " + Fmt.CurrencyName(def?.TokenCurrency, Content),
            };
            if (def != null)
            {
                foreach (int n in new[] { 1, 10 })
                {
                    int count = n;
                    o.Again.Add(new RevealAction
                    {
                        Caption = "Draw ×" + n, Name = "Again:" + n,
                        Icon = SummonArt.IconOfCurrency(def.TicketCurrency),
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

        private void LuckInfo()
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
