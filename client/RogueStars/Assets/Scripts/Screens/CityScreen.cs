using System;
using RogueStars.Client.World.Anim;
using System.Collections.Generic;
using System.Linq;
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
    /// The City (City design, version A): the whole screen is a living iso diorama (<see cref="CityWorld"/> in a RenderTexture under
    /// the HUD) with a slim dock — Build, Workers, Output and a big COLLECT ALL. Tapping a building opens its card in place (level,
    /// stars, placement bonus and its reason, worker slots, output or boon, upgrade with its cost type); tapping a rubble patch opens
    /// the dig pop-up; pull buildings show their stored chances and pop through the shared pull reveal. Build (or a long press on a
    /// building) enters edit mode (<c>CityScreen.Edit.cs</c>): C's side rail, every edit applied at once, undo up to 50 steps.
    /// Workers: drag an alien from the strip onto a building. Ready goods float over buildings as bubbles; unstaffed ones sleep (Zz).
    /// </summary>
    public sealed partial class CityScreen : UiScreen
    {
        public override string Title => "City";
        /// <summary>The board nav along the bottom (shared by every main tab).</summary>
        protected override string ActiveMainTab => "city";
        public override float HeaderHeight => 0;
        /// <summary>Build and worker mode are full-screen (owner, 2026-12-01): no resource bar, no nav, only the mode's UI.</summary>
        protected override bool HidesChrome => _edit || _workersOpen;

        /// <summary>
        /// The camera of the last City visit (owner, 2026-12-01: the zoom stays, no snapping back to a default): kept for the
        /// session's player, restored when the City opens again.
        /// </summary>
        private static string _viewOwner;
        private static Vector2 _savedCam;
        private static float _savedWidth;

        private CityWorld _world;
        private RectTransform _holder, _overlay, _pinLayer;
        private Vector2 _size;
        private Vector2 _cam = new Vector2(float.NaN, float.NaN);
        private float _width = CityWorld.OverviewWidth, _targetWidth = CityWorld.OverviewWidth;
        private string _selected;
        private string _digPatch;
        private bool _workersOpen;
        private readonly Queue<GameEvent> _events = new Queue<GameEvent>();
        private bool _subscribed;
        private bool _popping;
        private readonly Dictionary<string, long> _popFly = new Dictionary<string, long>();
        private float _deliveredTick;

        private struct Pin
        {
            public RectTransform Rt;
            public Vector2 World;
            public Vector2 Offset;
            /// <summary>Bounce amplitude (px): full storage, Zz (pins move with the camera, so the bounce lives here).</summary>
            public float Bob;
            public float Phase;
            /// <summary>Keep the whole rect inside the view (left of the rail): the ghost's chip.</summary>
            public bool Clamp;
        }

        private readonly List<Pin> _pins = new List<Pin>();

        /// <summary>The diorama (tests, showcase).</summary>
        public CityWorld World => _world;
        /// <summary>Phones show the build rail in edit mode only; tablets always (tests force either).</summary>
        public bool? ForceTablet;
        public bool IsTablet => ForceTablet ?? (_size.x > 0 && _size.y > 0 && _size.x / _size.y > 0.62f);
        public string Selected => _selected;
        public string DigPatch => _digPatch;
        public bool WorkersOpen => _workersOpen;

        /// <summary>
        /// Camp mode (levels 6-14, before the City feature): only the crash-site plaza with the fireplace, the saucer and the Launch Pod on
        /// the start land. No digging, building, streets, workers on other buildings or output; the pod's card shows only its seats.
        /// </summary>
        public bool CampMode => Session != null && !Session.IsUnlocked(Features.BiomassFarm);

        // ---- building ----------------------------------------------------------------------------------------------------

        protected override void Build(RectTransform body)
        {
            var bl = body.GetComponent<VerticalLayoutGroup>();
            if (bl != null) { bl.padding = new RectOffset(0, 0, 0, 0); bl.spacing = 0; }
            var scroll = Root.GetComponentInChildren<ScrollRect>(true);
            if (scroll != null) scroll.vertical = false;
            float frameH = BodyFrame != null && BodyFrame.rect.height > 100 ? BodyFrame.rect.height : 1750;
            float frameW = BodyFrame != null && BodyFrame.rect.width > 100 ? BodyFrame.rect.width : 1080;
            _size = new Vector2(frameW, frameH);
            _pins.RemoveAll(p => p.Rt == null); // pins of kept parts stay, rebuilt parts add theirs again

            if (_world == null || _world.Disposed)
            {
                _world = new CityWorld(Content);
                var life = Root.gameObject.GetComponent<WorldLifetime>(); if (life == null) life = Root.gameObject.AddComponent<WorldLifetime>();
                var w = _world;
                life.OnGone = () => w.Dispose();
                _world.Delivered += OnDelivered;
            }
            var canvas = Root.GetComponentInParent<Canvas>();
            float scale = canvas != null && canvas.rootCanvas != null ? canvas.rootCanvas.scaleFactor : 1;
            if (scale <= 0) scale = 1;
            var rt = _world.EnsureTarget(Mathf.RoundToInt(frameW * scale), Mathf.RoundToInt(frameH * scale));
            // the holder (input, the diorama's view, the overlay and its pin layer) is a part: kept across state changes
            _holder = Part(body, "holder", K(frameW, frameH), b =>
            {
                var h = Ui.Rect(b, "CityHolder");
                Ui.Size(h, -1, frameH);
                var input = h.gameObject.AddComponent<CityInput>();
                input.Screen = this;
                input.Space = h;
                var view = Ui.Rect(h, "CityView");
                Ui.Stretch(view);
                var img = view.gameObject.AddComponent<RawImage>();
                img.color = Color.white;
                var overlay = Ui.Rect(h, "CityOverlay");
                Ui.Stretch(overlay);
                Ui.Stretch(Ui.Rect(overlay, "Pins"));
            });
            var raw = _holder.Find("CityView").GetComponent<RawImage>();
            if (raw.texture != rt) raw.texture = rt;
            _overlay = (RectTransform)_holder.Find("CityOverlay");
            _pinLayer = (RectTransform)_overlay.Find("Pins");

            _world.Sync(State, Content, Now, _edit);
            if (float.IsNaN(_cam.x))
            {
                if (_viewOwner == State.PlayerId && _savedWidth > 0) { _cam = _savedCam; _width = _targetWidth = _savedWidth; }
                else
                {
                    var t = Content.CityTuning;
                    _cam = _world.Pos(t.FireX, t.FireY) + new Vector2(0, -0.6f);
                }
            }
            ApplyCamera();

            BuildingPins();
            Part(_overlay, "hud", HudKey(), o => Hud());
            if (_edit) Part(_overlay, "edit", VersionKey(Now), o => BuildEdit()); // edit mode rebuilds in full (InPlace)
            else
            {
                if (CampMode)
                {
                    if (_selected != null) Part(_overlay, "card", CardKey(), o => Card());
                }
                else
                {
                    if (_workersOpen) Part(_overlay, "workers", K(IdleCount()), o => WorkersBar()); // the mode's own bar only
                    else
                    {
                        Part(_overlay, "dock", DockKey(), o => Dock());
                        if (IsTablet) Part(_overlay, "rail", VersionKey(_selected, _digPatch), o => Rail(false));
                        if (_selected != null) Part(_overlay, "card", CardKey(), o => Card());
                        if (_digPatch != null) Part(_overlay, "dig", VersionKey(_digPatch), o => DigPopup());
                    }
                }
            }
            // the pins (goods bubbles, timers, chips) belong to the diorama: under every overlay part (bars, rails, the card),
            // which Part() orders from the overlay's first child up (owner, 2026-12-01: bubbles showed over the card and the rail)
            _pinLayer.SetAsFirstSibling();
            UpdatePins();
        }

        /// <summary>In place (not in edit mode): the diorama's holder, every building's pins and the overlay blocks are keyed parts.</summary>
        protected override bool InPlace => !_edit;

        private string HudKey()
        {
            var k = new System.Text.StringBuilder(K(_edit, _workersOpen, CampMode, CityDayNight.Phase(Now), IdleCount(), StoreFull()));
            if (!CampMode) foreach (var kv in Rates(State, Content, Now)) k.Append(kv.Key).Append(Fmt.Num(kv.Value)).Append(',');
            return k.ToString();
        }

        private string DockKey()
        {
            var k = new System.Text.StringBuilder();
            foreach (var m in Menus) k.Append(m.Blueprint).Append(MenuState(m.Blueprint)).Append(',');
            return k.ToString();
        }

        /// <summary>The building card: any command, the selection, and what the selected building shows that time changes.</summary>
        private string CardKey()
        {
            var b = CitySystem.Building(State, _selected);
            if (b == null) return K(_selected, "gone");
            var anchor = b.Placed ? _world.PinAnchor(b.Uid) : null;
            return VersionKey(_selected, CampMode, anchor, Math.Floor(b.Stored), CitySystem.ChancesReady(b), b.TimerId,
                CitySystem.IsBuilt(b) && Content.Blueprint(b.BlueprintId)?.ProduceCurrency != null ? Fmt.Num(CitySystem.ProductionPerHour(State, Content, b, Now)) : "");
        }

        public override void OnShow()
        {
            ApplyChrome();
            _world?.SetActive(true);
            if (!_subscribed && Session != null) { Session.EventRaised += OnEvent; _subscribed = true; }
        }

        public override void OnHide()
        {
            RestoreChrome();
            _world?.SetActive(false);
            if (_subscribed) { Session.EventRaised -= OnEvent; _subscribed = false; }
        }

        // ---- camera ------------------------------------------------------------------------------------------------------

        private void ApplyCamera()
        {
            if (_world == null) return;
            _cam = _world.ClampCentre(_cam);
            _world.SetView(_cam, _width);
            if (State != null) { _viewOwner = State.PlayerId; _savedCam = _cam; _savedWidth = _targetWidth; }
        }

        /// <summary>Pans / zooms: the world point under <paramref name="from"/> goes under <paramref name="to"/> (holder px), <paramref name="zoom"/>× closer.</summary>
        internal void MoveView(Vector2 from, Vector2 to, float zoom)
        {
            if (_world == null) return;
            var before = _world.FromOverlay(from, _size);
            _width = Mathf.Clamp(_width / Mathf.Max(0.05f, zoom), CityWorld.MinWidth, CityWorld.MaxWidth);
            _targetWidth = _width;
            _world.SetView(_cam, _width);
            var after = _world.FromOverlay(to, _size);
            _cam += before - after;
            ApplyCamera();
            UpdatePins();
        }

        /// <summary>A pinch ends: the zoom stays where the fingers left it (owner, 2026-12-01: no snapping to a stop).</summary>
        internal void SettleZoom()
        {
            _targetWidth = _width;
            if (State != null) _savedWidth = _width;
        }

        /// <summary>Centres the camera on map point (x, y), optionally at a zoom width (showcase, "find" buttons).</summary>
        public void Focus(float x, float y, float width = 0)
        {
            if (_world == null) return;
            _cam = _world.Pos(x, y);
            if (width > 0) { _width = _targetWidth = width; }
            ApplyCamera();
            UpdatePins();
        }

        /// <summary>Double tap: centre there and switch zoom stop.</summary>
        internal void DoubleTap(Vector2 px)
        {
            _cam = _world.FromOverlay(px, _size);
            _targetWidth = _targetWidth > (CityWorld.EditWidth + CityWorld.OverviewWidth) / 2 ? CityWorld.EditWidth : CityWorld.OverviewWidth;
            ApplyCamera();
        }

        public override void Frame(float dt)
        {
            if (_world == null || _world.Disposed) return;
            if (Mathf.Abs(_width - _targetWidth) > 0.01f)
            {
                _width = Mathf.Lerp(_width, _targetWidth, 1 - Mathf.Exp(-10 * dt));
                ApplyCamera();
            }
            _world.SetTime(Now);
            while (_events.Count > 0) Play(_events.Dequeue());
            UpdatePins();
            _deliveredTick -= dt;
        }

        // ---- pins (uGUI over the diorama) ---------------------------------------------------------------------------------

        private RectTransform PinRect(string name, Vector2 world, Vector2 offset, Vector2 size, Transform parent = null)
        {
            var rt = Ui.Rect(parent ?? _pinLayer, name);
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            _pins.Add(new Pin { Rt = rt, World = world, Offset = offset });
            return rt;
        }

        /// <summary>Where a crowded pin may go instead (in half widths / heights): beside, then up a little.</summary>
        private static readonly Vector2[] PinNudges =
        {
            new Vector2(0, 0), new Vector2(1, 0), new Vector2(-1, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(-1, 1),
            new Vector2(2, 0), new Vector2(-2, 0), new Vector2(0, 2),
        };

        private readonly List<int> _pinOrder = new List<int>();
        private readonly List<Rect> _pinPlaced = new List<Rect>();
        private Vector2[] _pinAt = new Vector2[0];

        /// <summary>
        /// Places the pins over their buildings (owner playtest 2026-12-02: bubbles, level and worker pins overlapped and were cut at
        /// the edges): every pin stays inside the view, and a pin that would cover one placed before it (front to back, from the
        /// bottom of the view) moves up until it is clear.
        /// </summary>
        private void UpdatePins()
        {
            if (_world == null) return;
            if (_pinAt.Length < _pins.Count) _pinAt = new Vector2[_pins.Count * 2];
            _pinOrder.Clear();
            float right = _size.x - ((_edit || IsTablet) ? 240 : 12);
            for (int i = 0; i < _pins.Count; i++)
            {
                var p = _pins[i];
                if (p.Rt == null) continue;
                var at = _world.ToOverlay(p.World, _size) + p.Offset;
                // worker mode (owner 2026-12-02): only the slots of buildings in view; off-screen ones hide instead of sticking to the edge
                if (p.Rt.name.StartsWith("WorkerSlots:", StringComparison.Ordinal))
                {
                    bool inView = at.x >= 0 && at.x <= _size.x && at.y <= 0 && at.y >= -_size.y;
                    if (p.Rt.gameObject.activeSelf != inView) p.Rt.gameObject.SetActive(inView);
                    if (!inView) continue;
                }
                float hw = p.Rt.rect.width * p.Rt.pivot.x;
                at.x = Mathf.Clamp(at.x, hw + 8, Mathf.Max(hw + 8, right - (p.Rt.rect.width - hw)));
                _pinAt[i] = at;
                if (p.Rt.gameObject.activeInHierarchy) _pinOrder.Add(i);
            }
            // front pins first (lowest on screen: y grows upwards, so the smallest y)
            _pinOrder.Sort((x, y) => _pinAt[x].y.CompareTo(_pinAt[y].y));
            _pinPlaced.Clear();
            foreach (int i in _pinOrder)
            {
                var rt = _pins[i].Rt;
                var size = rt.rect.size;
                var home = _pinAt[i];
                // the nearest free spot: where it belongs, beside it, a little above (never far from its building); else it stays
                var at = home;
                float dx = size.x * 0.55f + 4, dy = size.y * 0.6f + 4;
                foreach (var d in PinNudges)
                {
                    var c = home + new Vector2(d.x * dx, d.y * dy);
                    c.x = Mathf.Clamp(c.x, size.x * rt.pivot.x + 8, Mathf.Max(size.x * rt.pivot.x + 8, right - size.x * (1 - rt.pivot.x)));
                    var r = new Rect(c - Vector2.Scale(rt.pivot, size), size);
                    bool clear = true;
                    foreach (var q in _pinPlaced) if (r.Overlaps(q)) { clear = false; break; }
                    if (clear) { at = c; break; }
                }
                _pinAt[i] = at;
                _pinPlaced.Add(new Rect(at - Vector2.Scale(rt.pivot, size), size));
            }
            for (int i = 0; i < _pins.Count; i++)
            {
                var p = _pins[i];
                if (p.Rt == null) continue;
                var at = _pinAt[i];
                if (p.Bob > 0 && Application.isPlaying) at.y += Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3.2f + p.Phase)) * p.Bob;
                p.Rt.anchoredPosition = at;
            }
        }

        /// <summary>A holder px (top-left origin, y down) as a canvas world position (fly-to sources).</summary>
        private Vector3 HolderToWorld(Vector2 px)
        {
            var r = _holder.rect;
            return _holder.TransformPoint(new Vector3(r.xMin + px.x, r.yMax + px.y, 0));
        }

        /// <summary>
        /// Per building: a tap target "Building:uid" (tests; players tap the diorama), the status over it: a timer while building or
        /// upgrading, stored chances on pull buildings (tap = pop), a goods bubble when something is ready (bouncing when full, tap =
        /// collect), Zz when nobody works there; the level in edit mode.
        /// </summary>
        private void BuildingPins()
        {
            foreach (var bld in State.City.Buildings)
            {
                if (!bld.Placed) continue;
                var at = _world.PinAnchor(bld.Uid);
                if (!at.HasValue) continue;
                var building = bld;
                Part(_pinLayer, "pins:" + bld.Uid, PinKey(bld, at.Value), p => Pins(building, at));
            }
        }

        /// <summary>Everything a building's pins show (their part key).</summary>
        private string PinKey(CityBuilding b, Vector2 anchor)
        {
            var def = Content.Blueprint(b.BlueprintId);
            bool built = CitySystem.IsBuilt(b);
            string status = "";
            if (b.TimerId == null && !_edit && built)
            {
                if (def?.Pull != null) status = K(CitySystem.ChancesReady(b), CitySystem.ChanceStorage(Content, def, b.Level));
                else if (def?.ProduceCurrency != null && b.Stored >= 1 && RewardGate.CurrencyHasUse(State, Content, def.ProduceCurrency, Now))
                    status = K(Math.Floor(b.Stored), b.Stored >= CitySystem.StorageCap(State, Content, b) - 1e-6);
            }
            string workers = "";
            if (_workersOpen) { foreach (var a in CitySystem.Workers(State, b.Uid)) workers += a.TypeId + a.Stars + ","; workers += CitySystem.WorkerSlots(State, Content, b); }
            string place = _edit ? Fmt.Num(Math.Round(CityLayout.PlacementPct(State, Content, b.Uid))) : "";
            return K(anchor.x, anchor.y, b.TimerId, b.Level, _edit, _workersOpen, workers, place, built, status, built && !CitySystem.IsActive(State, Content, b));
        }

        /// <summary>A building's pins: its tap target, the timer / chances / goods bubble, Zz (edit mode: its level).</summary>
        private void Pins(CityBuilding b, Vector2? anchor)
        {
            {
                var def = Content.Blueprint(b.BlueprintId);
                string uid = b.Uid;
                var pin = PinRect("Building:" + uid, anchor.Value, Vector2.zero, new Vector2(10, 10));
                var tap = pin.gameObject.AddComponent<Button>();
                tap.transition = Selectable.Transition.None;
                tap.onClick.AddListener(() => Select(uid));
                if (_workersOpen) { if (HasWorkerSlots(b)) WorkerPins(b, anchor.Value); return; } // worker mode: only the slots

                if (b.TimerId != null)
                {
                    var t = TimerSystem.Get(State, b.TimerId);
                    var chip = Ui.RoundPanel(_pinLayer, new Color(0.1f, 0.07f, 0.18f, 0.88f), 22, "Timer:" + uid);
                    chip.raycastTarget = false;
                    var crt = chip.rectTransform;
                    crt.anchorMin = crt.anchorMax = new Vector2(0, 1); crt.sizeDelta = new Vector2(150, 44);
                    _pins.Add(new Pin { Rt = crt, World = anchor.Value, Offset = new Vector2(0, 10) });
                    var label = SliceKit.Chunky(chip.transform, "", 26, Theme.Gold, TextAnchor.MiddleCenter, "Text");
                    Ui.Stretch(label.rectTransform);
                    Live(label, () =>
                    {
                        var cur = TimerSystem.Get(State, b.TimerId);
                        return cur == null ? "" : (b.Level == 0 ? "⚒ " : "▲ ") + Fmt.Duration(TimerSystem.Remaining(cur, Now));
                    });
                    return;
                }
                if (_edit) { LevelPin(b, anchor.Value); return; }
                if (def?.Pull != null && CitySystem.IsBuilt(b))
                {
                    int ready = CitySystem.ChancesReady(b), cap = CitySystem.ChanceStorage(Content, def, b.Level);
                    if (ready >= 1)
                    {
                        var btn = StatusButton("Chance:" + uid, anchor.Value, SummonArt.CurrencyIcon(def.Pull.TokenCurrency), ready + "/" + cap,
                            Theme.RarityColor(Rarity.Legendary), () => PopChances(uid, false), ready >= cap);
                        btn.name = "Chance:" + uid;
                    }
                }
                else if (def?.ProduceCurrency != null && CitySystem.IsBuilt(b) && b.Stored >= 1 && RewardGate.CurrencyHasUse(State, Content, def.ProduceCurrency, Now))
                {
                    bool full = b.Stored >= CitySystem.StorageCap(State, Content, b) - 1e-6;
                    StatusButton("Bubble:" + uid, anchor.Value, SummonArt.CurrencyIcon(def.ProduceCurrency), Fmt.Num(Math.Floor(b.Stored)),
                        Theme.CurrencyColor(def.ProduceCurrency), () => Run(new CityCollect { Uid = uid }), full);
                }
                if (CitySystem.IsBuilt(b) && !CitySystem.IsActive(State, Content, b))
                {
                    var zz = SliceKit.Chunky(_pinLayer, "Zz", 40, new Color(0.85f, 0.9f, 1f), TextAnchor.MiddleCenter, "Zz:" + uid);
                    var zrt = zz.rectTransform;
                    zrt.anchorMin = zrt.anchorMax = new Vector2(0, 1); zrt.sizeDelta = new Vector2(90, 60);
                    _pins.Add(new Pin { Rt = zrt, World = anchor.Value, Offset = new Vector2(46, 18), Bob = 5, Phase = _pins.Count });
                }
            }
        }

        /// <summary>Edit mode: just the level over each building (no goods, no Zz).</summary>
        private void LevelPin(CityBuilding b, Vector2 anchor)
        {
            // one chip per building: its level and, in green, its placement bonus (owner, 2026-12-01: build mode shows it)
            double place = CityLayout.PlacementPct(State, Content, b.Uid), flat = CityLayout.PlacementFlat(State, Content, b.Uid);
            string bonus = place > 0 ? "+" + Fmt.Pct(Math.Round(place)) : flat > 0 ? "+" + Fmt.Num(flat) : null;
            if (b.Level < 1 && bonus == null) return;
            string text = (b.Level >= 1 ? "Lv " + b.Level : "") + (bonus != null ? (b.Level >= 1 ? " · " : "") + "<color=#8FE39A>" + bonus + "</color>" : "");
            var lv = Ui.RoundPanel(_pinLayer, new Color(0.1f, 0.07f, 0.18f, 0.85f), 18, "Level:" + b.Uid);
            lv.raycastTarget = false;
            var lrt = lv.rectTransform;
            lrt.anchorMin = lrt.anchorMax = new Vector2(0, 1); lrt.sizeDelta = new Vector2(bonus != null ? 190 : 96, 40);
            _pins.Add(new Pin { Rt = lrt, World = anchor, Offset = new Vector2(0, 4) });
            var lt = SliceKit.Chunky(lv.transform, text, 24, Color.white, TextAnchor.MiddleCenter, "Text");
            lt.richText = true;
            Ui.Stretch(lt.rectTransform);
            if (bonus != null) lv.name = "Placement:" + b.Uid; // tests: the bonus chip
        }

        /// <summary>A round status bubble over a building: icon + count; bounces when full.</summary>
        private Button StatusButton(string name, Vector2 world, Sprite icon, string count, Color ring, Action onClick, bool full)
        {
            var btn = Ui.Button(_pinLayer, "", onClick, new Color(1, 1, 1, 0.96f), 104, 104, true, 20);
            btn.name = name;
            var brt = (RectTransform)btn.transform;
            brt.anchorMin = brt.anchorMax = new Vector2(0, 1);
            brt.pivot = new Vector2(0.5f, 0);
            brt.sizeDelta = new Vector2(104, 104);
            _pins.Add(new Pin { Rt = brt, World = world, Offset = new Vector2(0, 6), Bob = full ? 16 : 0, Phase = _pins.Count });
            UiShapes.Outline(brt, ring, 26, 6);
            var img = SummonKit.Img(btn.transform, icon, "Icon");
            SummonKit.Place(img, new Vector2(0.5f, 0.5f), new Vector2(0, 8), new Vector2(64, 64));
            var t = SliceKit.Chunky(btn.transform, count, 26, Color.white, TextAnchor.MiddleCenter, "Count");
            SummonKit.Place(t, new Vector2(0.5f, 0), new Vector2(0, 2), new Vector2(104, 34));
            return btn;
        }

        // ---- HUD and dock ------------------------------------------------------------------------------------------------

        /// <summary>Production per hour of every running building, per currency (the HUD's "City +6.2k/h").</summary>
        public static SortedDictionary<string, double> Rates(GameState s, ContentDb c, long now)
        {
            var rates = new SortedDictionary<string, double>(StringComparer.Ordinal);
            foreach (var b in s.City.Buildings)
            {
                var def = c.Blueprint(b.BlueprintId);
                if (def?.ProduceCurrency == null || !CitySystem.IsActive(s, c, b)) continue;
                rates[def.ProduceCurrency] = (rates.TryGetValue(def.ProduceCurrency, out var r) ? r : 0) + CitySystem.ProductionPerHour(s, c, b, now);
            }
            return rates;
        }

        /// <summary>
        /// The City's top (owner, 2026-12-01): no title, back button or stats (the nav covers it); the right rail holds Build,
        /// Workers and Production (the output sheet: rates, storage).
        /// </summary>
        private void Hud()
        {
            if (_edit || _workersOpen) return; // the modes have their own top bar
            if (CampMode) return;
            // the modes on the right rail (owner, 2026-12-01: the home's side rail, the same control): Build and Workers
            var modes = new List<KitV2.RailEntry>
            {
                new KitV2.RailEntry { Name = "Dock:Build", Label = "Build", Icon = KitArt.Get("icon_build") ?? DockIcon("build"), OnClick = EnterEdit },
                new KitV2.RailEntry { Name = "Dock:Workers", Label = "Workers", Icon = KitArt.Get("icon_workers") ?? DockIcon("workers"), Badge = IdleCount() > 0, OnClick = OpenWorkers },
                new KitV2.RailEntry { Name = "Dock:Output", Label = "Production", Icon = KitArt.Get("icon_city_statistics") ?? DockIcon("output"), Badge = StoreFull(), OnClick = OutputSheet },
            };
            SideRail(modes, "ModesRail", false);
        }

        /// <summary>A City rail (the home's <see cref="KitV2.SideRail"/>) on the overlay: left under the rates pill, or right.</summary>
        private void SideRail(List<KitV2.RailEntry> entries, string name, bool left)
        {
            if (entries.Count == 0) return;
            // the one rail primitive; "Entries" (not "Rail": that is the edit mode's build rail)
            ScreenRail.Place(_overlay, name, entries, left, null, null, "Entries");
        }

        /// <summary>A production building's store is full (the Production entry's red "!").</summary>
        private bool StoreFull()
        {
            foreach (var b in State.City.Buildings)
            {
                var def = Content.Blueprint(b.BlueprintId);
                if (def?.ProduceCurrency != null && CitySystem.IsBuilt(b) && b.Stored >= CitySystem.StorageCap(State, Content, b) - 1e-6) return true;
            }
            return false;
        }

        /// <summary>Aliens not working anywhere and not in the squad.</summary>
        private int IdleCount()
        {
            int idle = 0;
            foreach (var a in State.Aliens.Owned.Values) if (string.IsNullOrEmpty(a.WorkBuildingId)) idle++;
            return idle;
        }

        /// <summary>The City's building menus along the bottom (owner, 2026-12-01), each open once its building is placed.</summary>
        private static readonly (string Blueprint, string Label, string Screen)[] Menus =
        {
            (ContentDb.LaboratoryId, "Laboratory", "laboratory"), (ContentDb.ForgeId, "Forge", "forge"),
            (ContentDb.LaunchPodId, "Launch Pod", "aliens"), ("bp_breeding_pen", "Breeding Pen", "breeding"),
        };

        /// <summary>A menu's state: 0 = blueprint not owned (hidden), 1 = owned but not placed (locked), 2 = placed (open).</summary>
        private int MenuState(string blueprint)
        {
            if (CitySystem.Owned(State, blueprint) == null) return 0;
            foreach (var b in State.City.Buildings) if (b.BlueprintId == blueprint && b.Placed) return 2;
            return 1;
        }

        /// <summary>The building menus on the left rail (owner, 2026-12-01), each open once its building is placed (locked before).</summary>
        private void Dock()
        {
            var entries = new List<KitV2.RailEntry>();
            foreach (var m in Menus)
            {
                int state = MenuState(m.Blueprint);
                if (state == 0) continue;
                var menu = m;
                entries.Add(new KitV2.RailEntry
                {
                    Name = "Menu:" + menu.Screen, Label = menu.Label, Icon = MenuIcon(menu.Blueprint),
                    // the Launch Pod opens its building (owner playtest 2026-12-02): its card with the squad seats per star
                    OnClick = state != 2 ? (Action)(() => App.Feedback.Tip("Place the " + menu.Label + " in the City first"))
                        : menu.Blueprint == ContentDb.LaunchPodId ? () => { var pod = CitySystem.LaunchPod(State); if (pod != null) { _selected = null; Select(pod.Uid); } }
                        : (Action)(() => App.Open(menu.Screen)),
                });
            }
            SideRail(entries, "MenusRail", true);
            // a menu whose building is not placed yet: dimmed with the lock, like a locked nav tab
            var rail = _overlay.Find("MenusRail");
            if (rail == null) return;
            foreach (var m in Menus)
            {
                if (MenuState(m.Blueprint) != 1) continue;
                var hit = rail.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(t => t.name == "Menu:" + m.Screen);
                var icon = hit != null ? hit.GetComponentsInChildren<Image>(true).FirstOrDefault(i => i.name == "Icon") : null;
                if (icon != null) KitV2.LockedIcon(hit, icon);
            }
        }

        /// <summary>A building menu's icon: the kit icon when it exists, else the building's own picture.</summary>
        private Sprite MenuIcon(string blueprint)
        {
            string kit = blueprint == ContentDb.LaboratoryId ? "icon_laboratory" : blueprint == ContentDb.ForgeId ? "icon_forge"
                : blueprint == ContentDb.LaunchPodId ? "icon_launch_pod" : "icon_breeding_pen";
            return KitArt.Get(kit) ?? CityArt.Building(Content.Blueprint(blueprint));
        }

        private void DockButton(Transform row, string caption, string icon, Action onClick, string name, int badge, bool active = false, Sprite sprite = null, bool open = true)
        {
            var b = Ui.Button(row, "", onClick, active ? Theme.Hex(0x7C5CE0) : new Color(0.16f, 0.12f, 0.3f, 0.95f), 150, 150, true, 20);
            b.name = name;
            var img = SummonKit.Img(b.transform, sprite ?? DockIcon(icon), "Icon");
            if (!open)
            {
                img.color = KitV2.LockedTint;
                var lk = SummonKit.Img(b.transform, KitV2.LockSprite(), "Lock");
                SummonKit.Place(lk, new Vector2(0.5f, 1), new Vector2(0, -33), new Vector2(40, 40));
            }
            SummonKit.Place(img, new Vector2(0.5f, 1), new Vector2(0, -14), new Vector2(76, 76));
            var t = SliceKit.Chunky(b.transform, caption, 28, Color.white, TextAnchor.MiddleCenter, "Caption");
            SummonKit.Place(t, new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(150, 40));
            if (badge > 0) SummonKit.Badge(b.transform, badge, 52);
        }

        private static Sprite DockIcon(string id)
        {
            switch (id)
            {
                case "build": return ScreenArt.HubIcon("tab_city");
                case "workers": return ArtCatalog.Alien("alien_blorp") ?? HudArt.AlienCritter(Theme.Good);
                case "output": return SummonArt.CurrencyIcon(Currencies.Biomass);
                default: return ScreenArt.HubIcon(id);
            }
        }

        // ---- selection / hit testing ---------------------------------------------------------------------------------------

        /// <summary>Select a placed building (its card in place), as a tap on it does; null closes the card.</summary>
        public void Select(string uid)
        {
            if (_edit) { SelectEdit(uid); return; }
            _selected = _selected == uid ? null : uid;
            _digPatch = null;
            // the card opens above the building: bring the building into the lower part of the view
            var foot = _selected != null && _world != null ? _world.FootOf(uid) : null;
            if (foot.HasValue) { _cam = foot.Value + new Vector2(0, _world.ViewHeight * 0.16f); ApplyCamera(); }
            Refresh();
        }

        /// <summary>The map cell under a holder point.</summary>
        internal Vector2Int CellAt(Vector2 px) => CityWorld.CellOf(_world.ToGrid(_world.FromOverlay(px, _size)));

        internal int CellIndex(Vector2Int c) => c.x < 0 || c.y < 0 || c.x >= Content.CityTuning.GridWidth || c.y >= Content.CityTuning.GridHeight ? -1 : CityLayout.Cell(Content, c.x, c.y);

        /// <summary>The placed building on a cell, or null.</summary>
        public string BuildingAt(int x, int y)
        {
            foreach (var b in State.City.Buildings)
            {
                if (!b.Placed) continue;
                var def = Content.Blueprint(b.BlueprintId);
                if (def == null) continue;
                CityLayout.Footprint(def, b.Rotated, out int w, out int h);
                if (x >= b.X && x < b.X + w && y >= b.Y && y < b.Y + h) return b.Uid;
            }
            return null;
        }

        /// <summary>The undug patch on a cell, or null.</summary>
        public CityPatchDef PatchAt(int x, int y)
        {
            int cell = CityLayout.Cell(Content, x, y);
            if (x < 0 || y < 0 || x >= Content.CityTuning.GridWidth || y >= Content.CityTuning.GridHeight || CityLayout.IsLand(State, Content, cell)) return null;
            foreach (var p in Content.CityPatches) if (p.Cells.Contains(cell)) return p;
            return null;
        }

        /// <summary>A tap on the diorama (normal mode): a building opens its card, rubble its dig pop-up, anything else closes them.</summary>
        internal void Tap(Vector2 px)
        {
            var c = CellAt(px);
            if (_edit) { EditTap(c); return; }
            if (_workersOpen) return; // worker mode: the slots over the buildings are the targets; Done leaves
            // a building's card or a dig patch open: a tap on the city closes it, never opens the next one right away (owner
            // playtest 2026-12-03); buttons and menus are UI and work as always
            if (_selected != null || _digPatch != null) { _selected = null; _digPatch = null; Refresh(); return; }
            // the building's sprite stands above its footprint: test the tile under the finger and the one below it
            string uid = BuildingAt(c.x, c.y) ?? BuildingAt(c.x + 1, c.y + 1);
            if (uid != null) { Select(uid); return; }
            var patch = CampMode ? null : PatchAt(c.x, c.y);
            if (patch != null) { OpenDig(patch.Id); return; }
            if (_selected != null || _digPatch != null || _workersOpen) { _selected = null; _digPatch = null; _workersOpen = false; Refresh(); }
        }

        internal void LongPress(Vector2 px)
        {
            if (_edit || CampMode) return;
            var c = CellAt(px);
            string uid = BuildingAt(c.x, c.y) ?? BuildingAt(c.x + 1, c.y + 1);
            if (uid == null) return;
            EnterEdit();
            StartMove(uid);
        }

        // ---- the building card ------------------------------------------------------------------------------------------------

        /// <summary>The placement line of a building: its bonus with the reason, or what it needs.</summary>
        public static string PlacementLine(GameState s, ContentDb c, CityBuilding b, out bool active)
        {
            var def = c.Blueprint(b.BlueprintId);
            active = false;
            if (def?.Placement == null) return null;
            double pct = CityLayout.PlacementPct(s, c, b.Uid), flat = CityLayout.PlacementFlat(s, c, b.Uid);
            if (def.Placement.Kind == PlacementKind.Aura) return def.Placement.Text;
            if (pct > 0 || flat > 0)
            {
                active = true;
                string chip = CityGhost.BonusChip(def, pct, flat);
                CityLayout.Bonuses(s, c).TryGetValue(b.Uid, out var bonus);
                bool aura = bonus != null && bonus.AuraFrom.Count > 0 && bonus.OwnPct <= 0;
                return chip + (aura ? " (aura)" : "") + "\n<size=22>" + def.Placement.Text + "</size>";
            }
            return "No bonus here\n<size=22>" + def.Placement.Text + "</size>";
        }

        /// <summary>A boon's value as the card shows it ("Max Stamina +6", "Stamina regen +12%").</summary>
        public static string BoonLine(BoonKind kind, double v)
        {
            string w = Fmt.Whole(Math.Floor(v + 1e-9)), p = Fmt.Pct(Math.Round(v, 1));
            switch (kind)
            {
                case BoonKind.StaminaCap: return "Max Stamina +" + w;
                case BoonKind.StaminaRegenPct: return "Stamina regen +" + p;
                case BoonKind.DraftRerolls: return "Draft rerolls +" + w;
                case BoonKind.SquadSlots: return "Squad slots " + w;
                case BoonKind.BreedingSlots: return "Breeding slots " + w;
                case BoonKind.BreedingSpeedPct: return "Breeding speed +" + p;
                case BoonKind.BreedingQualityPct: return "Gene quality +" + w;
                case BoonKind.ResearchSpeedPct: return "Research speed +" + p;
                case BoonKind.ResearchSlots: return "Research slots " + w;
                case BoonKind.ProductionPct: return "Production everywhere +" + p;
                case BoonKind.RunXpPct: return "Run XP +" + p;
                case BoonKind.RunStartCoins: return "Run coins at start +" + w;
                case BoonKind.SkipNegativeEvents: return "Bad outcomes skipped " + w;
                case BoonKind.AwakeningSlowPct: return "Boss awakening slower " + p;
                case BoonKind.AlienDamagePct: return "Alien damage +" + p;
                default: return Fmt.Humanize(kind.ToString()) + " " + w;
            }
        }

        /// <summary>A boon's name without its value ("Alien damage", "Stamina regen"): the label of an upgrade row.</summary>
        public static string BoonName(BoonKind kind)
        {
            string line = BoonLine(kind, 0);
            int cut = line.LastIndexOf(' ');
            return cut > 0 ? line.Substring(0, cut) : line;
        }

        /// <summary>The upgrade's cost type in words: Biomass, Ore or both.</summary>
        public static string CostTypeName(BuildingCostType t) => t == BuildingCostType.Ore ? "Ore" : "Biomass";

        private void Card()
        {
            var b = CitySystem.Building(State, _selected);
            var anchor = b != null && b.Placed ? _world.PinAnchor(b.Uid) : null;
            if (b == null || !b.Placed || !anchor.HasValue) { _selected = null; return; }
            var def = Content.Blueprint(b.BlueprintId);
            int stars = CitySystem.Stars(State, def.Id);
            float w = 640;
            var card = Ui.Card(_overlay, new Color(0.1f, 0.07f, 0.2f, 1f), Color.Lerp(Theme.RarityColor(def.Rarity), Color.white, 0.15f), 36, 22, 8, 4, "BuildingCard");
            card.anchorMin = card.anchorMax = new Vector2(0, 1);
            card.pivot = new Vector2(0.5f, 0);
            card.sizeDelta = new Vector2(w, 0);
            card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var head = Ui.Row(card, 84, 8, null, 0, "Head");
            var art = SummonKit.Img(head, CityArt.Building(def), "BuildingArt");
            Ui.Size(art, 84, 84, 0);
            var name = SliceKit.Chunky(head, def.Name, 38, Color.white, TextAnchor.MiddleLeft, "Name");
            Ui.Size(name, -1, 64, 1);
            name.textWrappingMode = TextWrappingModes.Normal; name.enableAutoSizing = true; name.fontSizeMin = 24; name.fontSizeMax = 38;
            // the copies built (no rarity label: the colour shows it, owner playtest 2026-12-01)
            var tag = Ui.Chip(head, CampMode ? "Camp" : CitySystem.CopiesBuilt(State, def.Id) + "/" + def.Copies, Theme.RarityColor(def.Rarity), Color.white, 22, 44);
            tag.name = "CopiesTag";
            Ui.Button(head, "✕", () => { _selected = null; Refresh(); }, new Color(0.25f, 0.2f, 0.4f, 1), 56, 56, true, 28).name = "CloseCard";

            if (!CampMode)
            {
                Ui.Label(card, "Lv " + b.Level + "/" + CitySystem.MaxLevel(Content) + "   " + def.Category, Theme.FontSmall, Theme.Gold, TextAnchor.MiddleLeft, "LevelLine");
                // the blueprint's stars on the shared progression sheet: the current star and the next, the copies for it
                long bcopies = State.Wallet.Get(Currencies.BlueprintCopies(def.Id));
                var bowned = CitySystem.Owned(State, def.Id);
                long bneed = bowned != null ? CitySystem.StarCost(Content, bowned) : 0;
                bool bmax = stars >= CitySystem.MaxStars;
                ProgressionSheet.Build(card, "Blueprint stars", ProgressionSheet.Stars(stars, CitySystem.MaxStars), bmax ? 1 : bneed > 0 ? Mathf.Clamp01((float)bcopies / bneed) : 0,
                    ProgressionSheet.CopiesLabel(bcopies, bneed, bmax), null, "StarProgress", "CopyText", w - 72);
            }

            if (CampMode) CampSeats(card, b, def);
            else FullCardBody(card, b, def, stars);

            // place the card above the building (under it when there is no room), inside the view
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(card);
            float ch = card.rect.height;
            var at = _world.ToOverlay(anchor.Value, _size);
            float x = CardX(at.x, w);
            float y = at.y + 24;
            float top = -150, bottom = -_size.y + 200;
            if (y + ch > top) y = Mathf.Min(top - ch, at.y - 260 - ch);
            y = Mathf.Max(y, bottom);
            card.anchoredPosition = new Vector2(x, y);
            ScaleIn(card);
        }

        /// <summary>
        /// A card's centre x: over its building but between the side rails (owner playtest 2026-12-02: the card covered the
        /// rails' labels); centred when the gap between the rails is too narrow.
        /// </summary>
        private float CardX(float want, float w)
        {
            const float rail = 160; // each side rail's width with its margin
            float lo = rail + w / 2 + 8, hi = _size.x - rail - w / 2 - 8;
            if (hi < lo) { lo = w / 2 + 16; hi = _size.x - w / 2 - 16; }
            return hi < lo ? _size.x / 2 : Mathf.Clamp(want, lo, hi);
        }

        /// <summary>The City card's body: placement, workers, output / chances / boons, upgrade, Move / Store / star-up, building screens.</summary>
        private void FullCardBody(RectTransform card, CityBuilding b, BlueprintDef def, int stars)
        {
            var placement = PlacementLine(State, Content, b, out bool met);
            if (placement != null)
            {
                var pl = Ui.Label(card, placement, 24, met ? Theme.Good : Theme.TextDim, TextAnchor.MiddleLeft, "PlacementSkill");
                pl.textWrappingMode = TextWrappingModes.Normal;
            }

            if (def.Id == ContentDb.LaunchPodId) SquadSeats(card, b, def);
            else
            {
                // workers: one slot per worker seat; empty slots pulse, a tap on an alien sends it home
                int slots = CitySystem.WorkerSlots(State, Content, b);
                var workers = CitySystem.Workers(State, b.Uid);
                var wrow = Ui.Row(card, 84, 10, null, 0, "Workers");
                var wl = SliceKit.Chunky(wrow, def.Id == ContentDb.LaunchPodId ? "Squad" : "Workers", 26, Theme.TextDim, TextAnchor.MiddleLeft, "Label");
                Ui.Size(wl, 120, 84, 0);
                for (int i = 0; i < slots; i++)
                {
                    if (i < workers.Count)
                    {
                        var a = workers[i];
                        string id = a.TypeId;
                        var sb = Ui.Button(wrow, "", () => Run(new AlienAssign { AlienTypeId = id, BuildingUid = null }), new Color(0.22f, 0.4f, 0.3f, 1), 80, 80, true, 20);
                        sb.name = "Worker:" + id;
                        var img = SummonKit.Img(sb.transform, ArtCatalog.Alien(id) ?? HudArt.AlienCritter(Theme.Good), "Alien");
                        Ui.Stretch(img.rectTransform, 6, 6, 6, 6);
                        UiCreature.Attach(img, true);
                    }
                    else
                    {
                        string buid = b.Uid;
                        var eb = Ui.Button(wrow, "+", () => { if (def.Id == ContentDb.LaunchPodId) App.Open("aliens"); else WorkerPicker(buid); }, new Color(0.3f, 0.26f, 0.5f, 1), 80, 80, true, 40);
                        eb.name = "EmptySlot";
                        if (Application.isPlaying) UiPulse.On(eb.GetComponentInChildren<Image>(), 0.06f, 1.2f, 0.6f);
                    }
                }
                if (def.ProduceCurrency != null && workers.Count > 0)
                {
                    var bonus = SliceKit.Chunky(wrow, "+" + Fmt.Pct(Math.Round(CitySystem.WorkerBonusPct(State, Content, b))), 26, Theme.Good, TextAnchor.MiddleLeft, "WorkBonus");
                    Ui.Size(bonus, 110, 84, 0);
                }
                if (CitySystem.IsBuilt(b) && !CitySystem.IsActive(State, Content, b))
                    Ui.Label(card, "Zz: no alien works here, so it does nothing.", 24, new Color(0.75f, 0.8f, 1f), TextAnchor.MiddleLeft, "Unstaffed");

            }

            // output / chances / boons
            if (def.ProduceCurrency != null && CitySystem.IsBuilt(b))
            {
                double rate = CitySystem.ProductionPerHour(State, Content, b, Now);
                double cap = CitySystem.StorageCap(State, Content, b);
                var orow = Ui.Row(card, 64, 8, null, 0, "Output");
                var oi = SummonKit.Img(orow, SummonArt.CurrencyIcon(def.ProduceCurrency), "Icon");
                Ui.Size(oi, 48, 48, 0);
                var ot = Ui.Label(orow, "+" + Fmt.Num(rate) + "/h · " + Fmt.Num(Math.Floor(b.Stored)) + "/" + Fmt.Num(cap), Theme.FontSmall, Theme.Text, TextAnchor.MiddleLeft, "OutputText");
                Ui.Size(ot, -1, 64, 1);
                Ui.Button(orow, "Collect", () => Run(new CityCollect { Uid = b.Uid }), Theme.Good, 170, 64, b.Stored >= 1, 26).name = "Collect";
            }
            if (def.Pull != null && CitySystem.IsBuilt(b))
            {
                int ready = CitySystem.ChancesReady(b), cap = CitySystem.ChanceStorage(Content, def, b.Level);
                var prow = Ui.Row(card, 64, 8, null, 0, "Chances");
                var pi = SummonKit.Img(prow, SummonArt.CurrencyIcon(def.Pull.TokenCurrency), "Icon");
                Ui.Size(pi, 48, 48, 0);
                var pt = Ui.Label(prow, def.Pull.ChanceName + "s " + ready + "/" + cap + " · " + Fmt.OneDecimal(CitySystem.ChancesPerDay(State, Content, b)) + " a day · up to "
                    + CitySystem.MaxPullsPerPop(Content, stars) + " pulls", 22, Theme.Text, TextAnchor.MiddleLeft, "ChanceText");
                pt.textWrappingMode = TextWrappingModes.Normal;
                Ui.Size(pt, -1, 64, 1);
                var pops = Ui.Row(card, 70, 10, null, 0, "PopRow");
                Ui.Button(pops, "Open", () => PopChances(b.Uid, false), Theme.Purple, -1, 70, ready >= 1, 28).name = "PopOne";
                Ui.Button(pops, "Open all", () => PopChances(b.Uid, true), Theme.Purple, -1, 70, ready >= 2, 28).name = "PopAll";
            }
            // the boons on the shared skill block: the numbers the next level raises in colour
            foreach (var boon in def.Boons)
            {
                if (boon.Kind == BoonKind.SquadSlots) continue;
                string now = BoonLine(boon.Kind, CitySystem.BoonValue(State, Content, b, boon.Kind)), next = null;
                if (b.Level >= 1 && b.Level < CitySystem.MaxLevel(Content))
                {
                    int lv = b.Level;
                    try { b.Level = lv + 1; next = BoonLine(boon.Kind, CitySystem.BoonValue(State, Content, b, boon.Kind)); }
                    finally { b.Level = lv; }
                }
                SkillBlock.Build(card, "Boon", now, next, true, null, "Boon:" + boon.Kind);
            }

            // upgrade (cost type) / timers
            if (b.TimerId != null) TimerControls(card, b.TimerId, b.Level == 0 ? "Construction" : "Upgrade");
            else
            {
                bool max = b.Level >= CitySystem.MaxLevel(Content);
                var urow = Ui.Row(card, 96, 10, null, 0, "UpgradeRow");
                if (max) Ui.Button(urow, "Max level", null, Theme.Button, -1, 90, false, 28).name = "Upgrade";
                else
                {
                    var cost = CitySystem.UpgradeCost(Content, def, b.Level);
                    int needStars = CitySystem.StarsNeeded(Content, b.Level + 1);
                    bool starsOk = stars >= needStars; // owner 2026-12-04: levels 4–7 need 4★, 8–10 need 8★
                    bool can = starsOk && State.Wallet.CanAfford(cost);
                    UpgradeCompare(card, urow, b, def, stars);
                    var ub = Ui.Button(urow, starsOk ? "Upgrade" : "Needs " + needStars + "★", () => Run(new CityUpgrade { Uid = b.Uid }, r => { if (r != null && r.Ok) UpgradeFlash(); }), Theme.Hex(0xF6C94A), 230, 90, can, 30);
                    ub.name = "Upgrade";
                    var costs = Ui.Column(urow, 2, 0, null, "UpgradeCost");
                    Ui.Size(costs, -1, 90, 1);
                    var crow = Ui.Row(costs, 46, 6, null, 0, "Costs");
                    crow.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
                    foreach (var c in cost)
                    {
                        var ci = SummonKit.Img(crow, SummonArt.CurrencyIcon(c.Currency), "CostIcon:" + c.Currency);
                        Ui.Size(ci, 40, 40, 0);
                        var ct = Ui.Label(crow, Fmt.CostNum(c.Amount), 26, State.Wallet.Get(c.Currency) >= c.Amount ? Theme.Text : Theme.Bad, TextAnchor.MiddleLeft, "Cost:" + c.Currency);
                        Ui.Size(ct, 90, 46, 0);
                    }
                    Ui.Label(costs, "Lv " + b.Level + " → " + (b.Level + 1) + " · " + CostTypeName(def.CostType) + " · " + Fmt.Duration(CitySystem.UpgradeDurationMs(State, Content, def, b.Level, Now)),
                        20, Theme.TextDim, TextAnchor.MiddleLeft, "CostType");
                }
            }
            var arow = Ui.Row(card, 76, 10, null, 0, "Actions");
            Ui.Button(arow, "Move", () => { EnterEdit(); StartMove(b.Uid); }, Theme.Button, -1, 72, true, 26).name = "Move";
            bool cancel = b.Level == 0;
            Ui.Button(arow, cancel ? "Cancel" : "Store", () => Apply(new CityStore { Uid = b.Uid }), Theme.Bad, -1, 72, cancel || b.TimerId == null, 26).name = "Store";
            long copies = State.Wallet.Get(Currencies.BlueprintCopies(def.Id));
            var owned = CitySystem.Owned(State, def.Id);
            long need = CitySystem.StarCost(Content, owned);
            if (owned.Stars < CitySystem.MaxStars)
                Ui.Button(arow, "★ " + copies + "/" + need, () => Run(new BlueprintStarUp { BlueprintId = def.Id }), Theme.Warn, -1, 72, copies >= need, 24).name = "StarUp";
            if (def.Id == ContentDb.ShardReactorId)
                Ui.Button(card, "Open the Fusion Reactor", () => App.Router.Push(new ReactorScreen()), Theme.Purple, -1, 72, CitySystem.IsActive(State, Content, b), 26).name = "OpenReactor";
            if (def.Id == ContentDb.ForgeId) // feeding and the Replicator: open from the moment the blueprint is owned (owner, 2026-12-01)
                Ui.Button(card, "Open the Forge", () => App.Open("forge"), Theme.Purple, -1, 72, true, 26).name = "OpenForge";
            if (def.Id == ContentDb.LaboratoryId)
                Ui.Button(card, "Open the Laboratory", () => App.Open("laboratory"), Theme.Purple, -1, 72, CitySystem.IsActive(State, Content, b), 26).name = "OpenLaboratory";
        }

        /// <summary>
        /// The building upgrade preview: the shared <see cref="StatsSheet"/> (now → next level) of what
        /// the next level changes (output per hour and storage, chances per day and storage, boons), the gain in green; placed just
        /// above the upgrade row. Reads the rules at both levels, changes nothing.
        /// </summary>
        private void UpgradeCompare(RectTransform card, RectTransform urow, CityBuilding b, BlueprintDef def, int stars)
        {
            if (b.Level < 1) return;
            var rows = UpgradeRows(State, Content, b, def, stars, Now);
            if (rows.Count == 0) return;
            var panel = StatsSheet.Build(card, "Upgrade", rows, "Lv " + b.Level, "Lv " + (b.Level + 1), "UpgradeCompare", 104);
            panel.SetSiblingIndex(urow.GetSiblingIndex());
        }

        /// <summary>The upgrade preview's rows: each value at the building's level and the next (pure: the level is put back).</summary>
        public static List<StatsRow> UpgradeRows(GameState s, ContentDb c, CityBuilding b, BlueprintDef def, int stars, long now)
        {
            var rows = new List<StatsRow>();
            int level = b.Level;
            double rate0 = 0, rate1 = 0, cap0 = 0, cap1 = 0;
            var boons0 = new List<double>();
            var boons1 = new List<double>();
            try
            {
                if (def.ProduceCurrency != null) { rate0 = CitySystem.ProductionPerHour(s, c, b, now); cap0 = CitySystem.StorageCap(s, c, b); }
                foreach (var boon in def.Boons) boons0.Add(CitySystem.BoonValue(s, c, b, boon.Kind));
                b.Level = level + 1;
                if (def.ProduceCurrency != null) { rate1 = CitySystem.ProductionPerHour(s, c, b, now); cap1 = CitySystem.StorageCap(s, c, b); }
                foreach (var boon in def.Boons) boons1.Add(CitySystem.BoonValue(s, c, b, boon.Kind));
            }
            finally { b.Level = level; }
            if (def.ProduceCurrency != null)
            {
                rows.Add(StatsSheet.Row(KitMeta.Icon("clock"), "Per hour", rate0, rate1, v => Fmt.Num(Math.Round(v))));
                rows.Add(StatsSheet.Row(KitMeta.Icon("inventory"), "Storage", cap0, cap1, v => Fmt.Num(Math.Floor(v))));
            }
            if (def.Pull != null)
            {
                rows.Add(StatsSheet.Row(KitMeta.Icon("clock"), "A day", CitySystem.NominalChancesPerDay(c, def, level, stars), CitySystem.NominalChancesPerDay(c, def, level + 1, stars), v => Fmt.OneDecimal(v)));
                rows.Add(StatsSheet.Row(KitMeta.Icon("inventory"), "Storage", CitySystem.ChanceStorage(c, def, level), CitySystem.ChanceStorage(c, def, level + 1), v => Fmt.Num(v)));
            }
            for (int i = 0; i < def.Boons.Count; i++)
            {
                var kind = def.Boons[i].Kind;
                if (kind == BoonKind.SquadSlots || Math.Abs(boons1[i] - boons0[i]) < 1e-9) continue;
                bool pct = kind.ToString().EndsWith("Pct");
                var r = StatsSheet.Row(KitMeta.Icon("upgrade"), BoonName(kind), boons0[i], boons1[i], v => pct ? Fmt.Pct(Math.Round(v, 1)) : Fmt.OneDecimal(v));
                rows.Add(r);
            }
            rows.RemoveAll(r => string.IsNullOrEmpty(r.Gain));
            return rows;
        }

        /// <summary>The upgrade moment on the building's card: <c>04 upgrade_effect</c>.</summary>
        private void UpgradeFlash()
        {
            var card = _overlay != null ? _overlay.Find("BuildingCard") as RectTransform : null;
            if (card != null) KitReveal.Flash(card, Kit3Art.Rewards + "upgrade_effect", 0.9f, "UpgradeFlash");
        }

        private static void ScaleIn(RectTransform rt)
        {
            if (!Application.isPlaying) return;
            UiTweens.Play(rt.gameObject, "pop", 0.18f, k => { if (rt != null) rt.localScale = Vector3.one * Mathf.Lerp(0.85f, 1, 1 - (1 - k) * (1 - k)); });
        }

        // ---- digging ----------------------------------------------------------------------------------------------------------

        /// <summary>Frames a rubble patch and opens its dig pop-up (what is inside, the dig's cost and timer).</summary>
        public void OpenDig(string patchId)
        {
            if (CampMode) return;
            _digPatch = patchId;
            _selected = null;
            _workersOpen = false;
            Refresh();
        }

        private void DigPopup()
        {
            var patch = Content.CityPatch(_digPatch);
            if (patch == null) { _digPatch = null; return; }
            // the frame: every tile of the patch outlined
            var marks = new List<CityWorld.Mark>();
            foreach (var cell in patch.Cells) marks.Add(new CityWorld.Mark { X = cell % Content.CityTuning.GridWidth, Y = cell / Content.CityTuning.GridWidth, Color = Theme.Gold, Ring = true });
            _world.SetMarks(marks);

            string block = CitySystem.DigBlockReason(State, Content, patch.Id);
            int n = CitySystem.NextDigNumber(State);
            var dig = CitySystem.DigDef(Content, n);
            var cost = CitySystem.DigCost(Content, n);
            bool free = State.City.FreeDigs > 0;
            bool running = State.City.DigPatchId == patch.Id;
            float w = 640;
            var card = Ui.Card(_overlay, new Color(0.1f, 0.07f, 0.2f, 0.97f), Theme.Gold, 36, 22, 8, 4, "DigPopup");
            card.anchorMin = card.anchorMax = new Vector2(0, 1);
            card.pivot = new Vector2(0.5f, 0);
            card.sizeDelta = new Vector2(w, 0);
            card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var head = Ui.Row(card, 60, 8, null, 0, "Head");
            var title = SliceKit.Chunky(head, patch.Name, 38, Color.white, TextAnchor.MiddleLeft, "Name");
            Ui.Size(title, -1, 60, 1);
            Ui.Button(head, "✕", () => { _digPatch = null; _world.SetMarks(null); Rebuild(); }, new Color(0.25f, 0.2f, 0.4f, 1), 56, 56, true, 28).name = "CloseDig";
            var inside = new List<string>();
            var kinds = new Dictionary<string, int>();
            foreach (var f in patch.Features) kinds[f.Kind] = (kinds.TryGetValue(f.Kind, out var k) ? k : 0) + 1;
            foreach (var kv in kinds) inside.Add((kv.Value > 1 ? kv.Value + " " : "a ") + CityArt.FeatureName(kv.Key) + (kv.Value > 1 ? "s" : ""));
            Ui.Label(card, patch.Cells.Count + " tiles" + (inside.Count > 0 ? " · inside: " + string.Join(", ", inside) : ""), Theme.FontSmall, Theme.Text, TextAnchor.MiddleLeft, "DigTiles");
            if (running)
            {
                TimerControls(card, State.City.DigTimerId, "Digging");
            }
            else if (dig != null)
            {
                var crow = Ui.Row(card, 52, 8, null, 0, "DigCost");
                crow.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
                var dl = SliceKit.Chunky(crow, "Dig #" + n, 28, Theme.Gold, TextAnchor.MiddleLeft, "DigNumber");
                Ui.Size(dl, 130, 52, 0);
                if (free) Ui.Label(crow, "free · instant", Theme.FontSmall, Theme.Good, TextAnchor.MiddleLeft, "Free");
                else
                {
                    foreach (var c in cost)
                    {
                        var ci = SummonKit.Img(crow, SummonArt.CurrencyIcon(c.Currency), "CostIcon:" + c.Currency);
                        Ui.Size(ci, 40, 40, 0);
                        var ct = Ui.Label(crow, Fmt.CostNum(c.Amount), 26, State.Wallet.Get(c.Currency) >= c.Amount ? Theme.Text : Theme.Bad, TextAnchor.MiddleLeft, "Cost:" + c.Currency);
                        Ui.Size(ct, 96, 52, 0);
                    }
                    Ui.Label(crow, "· " + Fmt.Duration(dig.Ms), 26, Theme.TextDim, TextAnchor.MiddleLeft, "DigTime");
                }
                bool can = block == null && (free || State.Wallet.CanAfford(cost));
                string reason = block != null ? Fmt.Humanize(block) : !can ? "Not enough resources" : null;
                if (block == "a dig is running") reason = "One dig at a time";
                else if (block != null && block.Contains("touch")) reason = "Dig a patch that touches your land first";
                Ui.ButtonWithReason(card, free ? "Dig (free)" : "Dig", () => { var id = patch.Id; Run(new CityDig { PatchId = id }, r => { if (r.Ok) { _digPatch = null; _world.SetMarks(null); Rebuild(); } }); },
                    Theme.Hex(0xF6C94A), -1, 84, can, reason, 32).name = "Dig";
            }
            else Ui.Label(card, "No digs left.", Theme.FontSmall, Theme.TextDim, TextAnchor.MiddleLeft, "NoDigs");
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(card);
            var at = _world.ToOverlay(_world.PatchCentre(patch), _size);
            float ch = card.rect.height;
            float x = CardX(at.x, w);
            float y = at.y + 80;
            if (y + ch > -150) y = at.y - 80 - ch;
            y = Mathf.Max(y, -_size.y + 210);
            card.anchoredPosition = new Vector2(x, y);
            ScaleIn(card);
        }

        // ---- pull buildings: pop with the shared reveal ------------------------------------------------------------------------

        /// <summary>Pops one (or every) chance of a pull building, or of all of them (uid null), through the shared pull reveal.</summary>
        public void PopChances(string uid, bool all)
        {
            _popping = true;
            _popFly.Clear();
            Run(new CityPop { Uid = uid, All = all }, r =>
            {
                _popping = false;
                _popFly.Clear();
                if (!r.Ok) return;
                // no ceremony (owner playtest 2026-12-02): what the chances gave floats up from the building and flies to the bar
                var from = uid != null && _world != null && _world.PinAnchor(uid).HasValue ? HolderToWorld(_world.ToOverlay(_world.PinAnchor(uid).Value, _size)) : FeedbackFx.Centre(_holder);
                LastPopText = FloatPops(App, PopResults(r.Payload), from);
            });
        }

        /// <summary>The last pop's float text ("+3 Alien pulls"; tests).</summary>
        public string LastPopText { get; private set; }

        /// <summary>
        /// Pull chances popped (City buildings, the home's Gather): "+N &lt;pull currency&gt;" floats up at <paramref name="from"/>
        /// for each currency, its icons fly to the bar. No reveal. Returns the text shown.
        /// </summary>
        public static string FloatPops(ClientApp app, IList<CityPopResult> results, Vector3 from)
        {
            var sums = new Dictionary<string, int>();
            foreach (var p in results) sums[p.Currency] = (sums.TryGetValue(p.Currency, out var n) ? n : 0) + p.Pulls;
            var parts = new List<string>();
            foreach (var kv in sums)
            {
                parts.Add("+" + Fmt.Pay(kv.Value, kv.Key));
                var target = app.Bar.ChipOf(kv.Key) ?? app.Bar.Wallet;
                if (target != null) FeedbackFx.FlyTo(app.Feedback.Layer, SummonArt.CurrencyIcon(kv.Key), from, target, Math.Min(6, 2 + kv.Value));
            }
            string text = string.Join("   ", parts);
            if (text.Length > 0) app.Feedback.FloatAt(from, text, Theme.Gold);
            return text;
        }

        public static List<CityPopResult> PopResults(object payload)
        {
            if (payload is List<CityPopResult> list) return list;
            if (payload is Newtonsoft.Json.Linq.JToken t) return t.ToObject<List<CityPopResult>>(RogueStars.Client.Services.ClientJson.WireSerializer) ?? new List<CityPopResult>();
            return new List<CityPopResult>();
        }

        // ---- output sheet ----------------------------------------------------------------------------------------------------

        private void OutputSheet()
        {
            Ui.Sheet(App.ModalLayer, "Output", new Color(0.1f, 0.07f, 0.2f, 0.98f), Theme.Gold, (box, modal) =>
            {
                SliceKit.Chunky(box, "Output", 46, Color.white, TextAnchor.MiddleLeft, "Title");
                var rates = Rates(State, Content, Now);
                var stored = new Dictionary<string, double>();
                var caps = new Dictionary<string, double>();
                var counts = new Dictionary<string, int>();
                foreach (var b in State.City.Buildings)
                {
                    var def = Content.Blueprint(b.BlueprintId);
                    if (def?.ProduceCurrency == null || !CitySystem.IsBuilt(b)) continue;
                    string cur = def.ProduceCurrency;
                    stored[cur] = (stored.TryGetValue(cur, out var s) ? s : 0) + Math.Floor(b.Stored);
                    caps[cur] = (caps.TryGetValue(cur, out var cp) ? cp : 0) + CitySystem.StorageCap(State, Content, b);
                    counts[cur] = (counts.TryGetValue(cur, out var n) ? n : 0) + 1;
                }
                if (counts.Count == 0) Ui.Label(box, "Nothing produces yet: build a farm or a mine and put an alien in it.", Theme.FontSmall, Theme.TextDim);
                foreach (var kv in counts)
                {
                    string cur = kv.Key;
                    var row = Ui.Row(box, 70, 10, null, 0, "OutputRow:" + cur);
                    var icon = SummonKit.Img(row, SummonArt.CurrencyIcon(cur), "Icon");
                    Ui.Size(icon, 56, 56, 0);
                    var t = Ui.Label(row, "+" + Fmt.Num(rates.TryGetValue(cur, out var r) ? r : 0) + "/h", Theme.FontSmall, Theme.Text);
                    Ui.Size(t, 380, 70, 0);
                    float fill = caps[cur] > 0 ? (float)(stored[cur] / caps[cur]) : 0;
                    Ui.Bar(row, fill, Theme.CurrencyColor(cur), Fmt.Num(stored[cur]) + "/" + Fmt.Num(caps[cur]), 44);
                }
                int chances = 0;
                foreach (var b in State.City.Buildings) chances += CitySystem.ChancesReady(b);
                var row2 = Ui.Row(box, 90, 12, null, 0, "Buttons");
                Ui.Button(row2, "Close", () => modal.Close(), Theme.Button, -1, 84).name = "Close";
                Ui.Button(row2, "Pop all (" + chances + ")", () => { modal.Close(); PopChances(null, true); }, Theme.Purple, -1, 84, chances > 0).name = "PopAll";
            });
        }

        // ---- workers ----------------------------------------------------------------------------------------------------------

        /// <summary>Worker mode (owner, 2026-12-01): slots with the aliens over every building, a tap on a slot picks who works there.</summary>
        public void OpenWorkers()
        {
            if (CampMode) return;
            _workersOpen = true;
            _selected = null;
            _digPatch = null;
            Rebuild();
        }

        /// <summary>Leaves worker mode.</summary>
        public void CloseWorkers()
        {
            _workersOpen = false;
            Rebuild();
        }

        /// <summary>
        /// A mode bar's hint: from the title's left edge to just before Done, one line shrunk to fit (owner playtest 2026-12-02:
        /// "pick one from the rail to buil" ran under Done).
        /// </summary>
        private static void HintBeforeDone(TMPro.TMP_Text hint)
        {
            var r = hint.rectTransform;
            r.anchorMin = new Vector2(0, 0.5f); r.anchorMax = new Vector2(1, 0.5f); r.pivot = new Vector2(0, 0.5f);
            r.offsetMin = new Vector2(28, -47); r.offsetMax = new Vector2(-(20 + 190 + 16), -13);
            hint.textWrappingMode = TextWrappingModes.NoWrap; hint.enableAutoSizing = true; hint.fontSizeMin = 15; hint.fontSizeMax = 22;
        }

        /// <summary>Worker mode's own top bar (the only UI besides the slots): title, the idle count, Done.</summary>
        private void WorkersBar()
        {
            var top = Ui.RoundPanel(_overlay, new Color(0.1f, 0.07f, 0.2f, 0.94f), 32, "WorkersBar");
            var trt = top.rectTransform;
            trt.anchorMin = new Vector2(0, 1); trt.anchorMax = new Vector2(1, 1); trt.pivot = new Vector2(0.5f, 1);
            trt.sizeDelta = new Vector2(-28, 112); trt.anchoredPosition = new Vector2(0, -14);
            var title = SliceKit.Chunky(top.transform, "Workers", 44, Color.white, TextAnchor.MiddleLeft, "Title");
            SummonKit.Place(title, new Vector2(0, 0.5f), new Vector2(28, 14), new Vector2(420, 60));
            int idle = IdleCount();
            var hint = Ui.Label(top.transform, "Tap a slot to choose who works there · " + idle + " idle", 22, Theme.Cream, TextAnchor.MiddleLeft, "Hint");
            HintBeforeDone(hint);
            var done = Ui.Button(top.transform, "Done", CloseWorkers, Theme.Hex(0xF6C94A), 190, 84, true, 34);
            done.name = "WorkersDone";
            SummonKit.Place((RectTransform)done.transform, new Vector2(1, 0.5f), new Vector2(-20, 0), new Vector2(190, 84)); // right-aligned
        }

        /// <summary>Buildings with worker slots in worker mode (the Launch Pod's seats are the squad: the Aliens screen).</summary>
        private bool HasWorkerSlots(CityBuilding b) =>
            b.BlueprintId != ContentDb.LaunchPodId && CitySystem.IsBuilt(b) && CitySystem.WorkerSlots(State, Content, b) > 0;

        /// <summary>
        /// A building's worker pins: one round slot per worker seat (the alien's face, or "+" when free; tap = pick who works there)
        /// and under them the bonus its workers give (production buildings: +% output; others: running or asleep).
        /// </summary>
        private void WorkerPins(CityBuilding b, Vector2 anchor)
        {
            string uid = b.Uid;
            var def = Content.Blueprint(b.BlueprintId);
            int slots = CitySystem.WorkerSlots(State, Content, b);
            var workers = CitySystem.Workers(State, uid);
            const float slot = 72, gap = 8; // compact: a busy City fits its slots without covering each other
            float w = slots * slot + (slots - 1) * gap;
            var row = Ui.Rect(_pinLayer, "WorkerSlots:" + uid);
            row.anchorMin = row.anchorMax = new Vector2(0, 1);
            row.pivot = new Vector2(0.5f, 0);
            row.sizeDelta = new Vector2(w, slot + 46);
            _pins.Add(new Pin { Rt = row, World = anchor, Offset = new Vector2(0, 6) });
            for (int i = 0; i < slots; i++)
            {
                bool filled = i < workers.Count;
                var btn = Ui.Button(row, filled ? "" : "+", () => WorkerPicker(uid), filled ? new Color(0.22f, 0.4f, 0.3f, 0.96f) : new Color(0.3f, 0.26f, 0.5f, 0.96f), slot, slot, true, 44);
                btn.name = filled ? "WorkerSlot:" + uid + ":" + workers[i].TypeId : "WorkerSlot:" + uid + ":empty";
                var brt = (RectTransform)btn.transform;
                brt.anchorMin = brt.anchorMax = new Vector2(0, 1); brt.pivot = new Vector2(0, 1);
                brt.anchoredPosition = new Vector2(i * (slot + gap), 0);
                brt.sizeDelta = new Vector2(slot, slot);
                UiShapes.Outline(brt, filled ? Theme.Good : Theme.Cream, 26, 4);
                if (filled)
                {
                    var img = SummonKit.Img(btn.transform, ArtCatalog.Alien(workers[i].TypeId) ?? HudArt.AlienCritter(Theme.Good), "Alien");
                    Ui.Stretch(img.rectTransform, 6, 6, 6, 6);
                }
                else if (Application.isPlaying) UiPulse.On(btn.GetComponentInChildren<Image>(), 0.06f, 1.2f, 0.6f);
            }
            string bonus = def?.ProduceCurrency != null
                ? (workers.Count > 0 ? "+" + Fmt.Pct(Math.Round(CitySystem.WorkerBonusPct(State, Content, b))) + " " + (Fmt.Icon(def.ProduceCurrency) ?? Fmt.CurrencyName(def.ProduceCurrency)) : "Zz: needs a worker")
                : CitySystem.IsActive(State, Content, b) ? "Working" : "Zz: needs a worker";
            var chip = Ui.RoundPanel(row, new Color(0.1f, 0.07f, 0.18f, 0.9f), 18, "WorkerBonus:" + uid);
            chip.raycastTarget = false;
            var crt = chip.rectTransform;
            crt.anchorMin = new Vector2(0.5f, 0); crt.anchorMax = new Vector2(0.5f, 0); crt.pivot = new Vector2(0.5f, 0);
            crt.sizeDelta = new Vector2(Mathf.Max(w, 230), 40); crt.anchoredPosition = Vector2.zero;
            var t = SliceKit.Chunky(chip.transform, bonus, 24, workers.Count > 0 ? Theme.Good : new Color(0.75f, 0.8f, 1f), TextAnchor.MiddleCenter, "Text");
            Ui.Stretch(t.rectTransform);
        }

        /// <summary>
        /// Who works in a building (owner playtest 2026-12-02: short and scrollable): the workers here (tap Remove to send one
        /// home), then the idle aliens (Assign) while a slot is free; aliens busy elsewhere or in the squad are not listed. A
        /// producing building shows each alien's bonus on its output.
        /// </summary>
        public void WorkerPicker(string uid)
        {
            var b = CitySystem.Building(State, uid);
            var def = Content.Blueprint(b?.BlueprintId);
            if (b == null || def == null) return;
            int slots = CitySystem.WorkerSlots(State, Content, b);
            var here = CitySystem.Workers(State, uid);
            bool full = here.Count >= slots;
            var idle = new List<OwnedAlien>();
            foreach (var a in State.Aliens.Owned.Values)
                if (string.IsNullOrEmpty(a.WorkBuildingId) && !State.Aliens.Squad.Contains(a.TypeId)) idle.Add(a);
            idle.Sort((x, y) => { double bx = WorkerBonusHere(x, def), by = WorkerBonusHere(y, def); return bx != by ? by.CompareTo(bx) : string.CompareOrdinal(x.TypeId, y.TypeId); });
            Ui.Clear(App.ModalLayer);
            Modal(def.Name + " · " + here.Count + "/" + slots, box =>
            {
                Ui.ScrollingColumn(box, 900, col =>
                {
                    if (here.Count > 0) Ui.Label(col, "Working here", 24, Theme.TextDim, TextAnchor.MiddleLeft, "HereHead");
                    foreach (var a in here) WorkerRow(col, a, def, uid, true, true);
                    if (!full)
                    {
                        if (idle.Count > 0) Ui.Label(col, "Idle", 24, Theme.TextDim, TextAnchor.MiddleLeft, "IdleHead");
                        foreach (var a in idle) WorkerRow(col, a, def, uid, false, true);
                        if (idle.Count == 0) Note(col, State.Aliens.Owned.Count == 0 ? "No aliens yet: pull them in the Shop." : "No idle aliens: free one from another building first.").name = "NoIdle";
                    }
                    else Note(col, "All slots taken: remove a worker to swap.").name = "Full";
                }, 10);
            }, new ModalButton("Close", () => Ui.Clear(App.ModalLayer)));
        }

        /// <summary>One alien in the worker picker: portrait, name and stars, its bonus here (producing buildings), Remove / Assign.</summary>
        private void WorkerRow(Transform parent, OwnedAlien a, BlueprintDef def, string uid, bool here, bool enabled)
        {
            var row = Ui.Row(parent, 96, 12, new Color(0.16f, 0.12f, 0.3f, 0.95f), 10, "Pick:" + a.TypeId);
            row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
            var img = SummonKit.Img(row, ArtCatalog.Alien(a.TypeId) ?? HudArt.AlienCritter(Theme.Good), "Alien");
            Ui.Size(img, 76, 76, 0);
            var name = Ui.Label(row, (Content.AlienType(a.TypeId)?.Name ?? a.TypeId) + "  " + Fmt.Stars(a.Stars), 26, Color.white, TextAnchor.MiddleLeft, "Name");
            Ui.Size(name, -1, 96, 1);
            if (def.ProduceCurrency != null)
            {
                var chip = Ui.Row(row, 96, 6, null, 0, "Bonus");
                chip.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleRight;
                Ui.Size(chip, 150, 96, 0);
                var bt = SliceKit.Chunky(chip, "+" + Fmt.Pct(Math.Round(WorkerBonusHere(a, def))), 26, Theme.Good, TextAnchor.MiddleRight, "Text");
                Ui.Size(bt, 96, 96, 0);
                var ic = SummonKit.Img(chip, KitV2.CurrencyIcon(def.ProduceCurrency), "Icon");
                Ui.Size(ic, 40, 40, 0);
            }
            string id = a.TypeId;
            var go = Ui.Button(row, here ? "Remove" : "Assign", () =>
            {
                Ui.Clear(App.ModalLayer);
                Run(new AlienAssign { AlienTypeId = id, BuildingUid = here ? null : uid });
            }, here ? Theme.Bad : Theme.Good, 160, 76, enabled, 26);
            go.name = (here ? "Remove:" : "Assign:") + id;
        }

        /// <summary>
        /// The Launch Pod's squad (owner playtest 2026-12-02: "the point of the launch pod"): every seat up to the maximum, the
        /// aliens flying in the open ones (tap = leave), an empty open seat "+" (the picker), each locked seat with the star
        /// that opens it (its star milestones).
        /// </summary>
        private void SquadSeats(RectTransform card, CityBuilding b, BlueprintDef def)
        {
            int open = CitySystem.SquadSlots(State, Content);
            var squad = CitySystem.Workers(State, b.Uid);
            var locks = new List<int>();
            foreach (var m in def.Milestones) if (m.Kind == BoonKind.SquadSlots) locks.Add(m.Stars);
            locks.Sort();
            int total = Math.Max(open, Math.Min(Content.CityTuning.MaxSquadSlots, open + locks.FindAll(st => st > CitySystem.Stars(State, def.Id)).Count));
            Ui.Label(card, "Squad " + squad.Count + "/" + open + " · flies into every run", 24, Theme.TextDim, TextAnchor.MiddleLeft, "SquadLine");
            var row = Ui.Row(card, 120, 14, null, 0, "Seats");
            row.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
            row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            int lockIdx = 0;
            var pending = locks.FindAll(st => st > CitySystem.Stars(State, def.Id));
            for (int i = 0; i < total; i++)
            {
                if (i < squad.Count && i < open)
                {
                    string id = squad[i].TypeId;
                    var sb = Ui.Button(row, "", () => Run(new AlienAssign { AlienTypeId = id, BuildingUid = null }), new Color(0.22f, 0.4f, 0.3f, 1), 110, 110, true, 20);
                    sb.name = "Seat:" + id;
                    var img = SummonKit.Img(sb.transform, ArtCatalog.Alien(id) ?? HudArt.AlienCritter(Theme.Good), "Alien");
                    Ui.Stretch(img.rectTransform, 8, 8, 8, 8);
                    UiCreature.Attach(img, true);
                }
                else if (i < open)
                {
                    string buid = b.Uid;
                    var eb = Ui.Button(row, "+", () => SquadPicker.Show(App.ModalLayer, State, Content, id => Run(new AlienAssign { AlienTypeId = id, BuildingUid = buid })), new Color(0.3f, 0.26f, 0.5f, 1), 110, 110, true, 44);
                    eb.name = "Seat:empty";
                    if (Application.isPlaying) UiPulse.On(eb.GetComponentInChildren<Image>(), 0.06f, 1.2f, 0.6f);
                }
                else
                {
                    int star = lockIdx < pending.Count ? pending[lockIdx++] : 0;
                    var lk = Ui.RoundPanel(row, new Color(0.14f, 0.11f, 0.24f, 1), 16, "Seat:locked");
                    Ui.Size(lk, 110, 110, 0, 0);
                    var ic = SummonKit.Img(lk.transform, KitV2.LockSprite(), "Lock");
                    SummonKit.Place(ic, new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(44, 52));
                    var t = SliceKit.Chunky(lk.transform, star > 0 ? Fmt.Stars(star).Length > 0 ? star + "★" : "" : "", 26, Theme.Gold, TextAnchor.MiddleCenter, "Star");
                    SummonKit.Place(t, new Vector2(0.5f, 0.18f), Vector2.zero, new Vector2(100, 34));
                }
            }
        }

        private double WorkerBonusHere(OwnedAlien a, BlueprintDef def) =>
            def.ProduceCurrency != null ? AlienSystem.WorkBonusPct(State, Content, a, def.ProduceCurrency) : 0;

        /// <summary>Drops an alien on a building (the Launch Pod = the squad).</summary>
        public void AssignAlien(string alienId, string uid)
        {
            if (alienId == null || uid == null) return;
            Run(new AlienAssign { AlienTypeId = alienId, BuildingUid = uid });
        }

        // ---- feedback (G1 toast map T05–T10, T18) ------------------------------------------------------------------------------

        private void OnEvent(GameEvent e)
        {
            switch (e.Type)
            {
                case "building_built": case "building_upgraded": case "building_stored": case "blueprint_star_up":
                case "city_dug": case "city_dig_started":
                    _events.Enqueue(e);
                    break;
            }
        }

        /// <summary>Plays one city moment on the diorama (after the state change was synced).</summary>
        private void Play(GameEvent e)
        {
            string A(int i) => i < e.Args.Count ? e.Args[i] : "";
            switch (e.Type)
            {
                case "building_built": _world.Built(A(0)); break; // T06
                case "building_upgraded": // T07: the level badge pops, a party
                    _world.Party(A(0));
                    LevelBadgePop(A(0), A(1));
                    break;
                case "blueprint_star_up":
                    foreach (var b in CitySystem.Copies(State, A(0))) if (b.Placed) _world.Party(b.Uid, true);
                    break;
                case "building_stored": // T09: shrinks and flies into the tray
                {
                    var at = _world.Stored(A(0));
                    var def = Content.Blueprint(A(0).Contains("#") ? A(0).Substring(0, A(0).IndexOf('#')) : A(0));
                    var target = FindRect(_overlay, IsTablet || _edit ? "Rail" : "Dock:Build");
                    if (at.HasValue && target != null && def != null)
                        FeedbackFx.FlyTo(App.Feedback.Layer, CityArt.Building(def), HolderToWorld(_world.ToOverlay(at.Value, _size)), target, 1, 140);
                    break;
                }
                case "city_dug": _world.Crumble(Content.CityPatch(A(0)), State, Content); break; // T10 (the banner comes from GameFeedback)
                case "city_dig_started": _world.DriveDrill(Content.CityPatch(A(0))); break;
            }
        }

        private void LevelBadgePop(string uid, string level)
        {
            var anchor = _world.PinAnchor(uid);
            if (!anchor.HasValue) return;
            var badge = Ui.RoundPanel(_pinLayer, Theme.Gold, 24, "LevelPop:" + uid);
            badge.raycastTarget = false;
            var rt = badge.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.sizeDelta = new Vector2(140, 56);
            _pins.Add(new Pin { Rt = rt, World = anchor.Value, Offset = new Vector2(0, 40) });
            var t = SliceKit.Chunky(badge.transform, "Lv " + level, 32, Color.white, TextAnchor.MiddleCenter, "Text");
            Ui.Stretch(t.rectTransform);
            FeedbackFx.StarPop(rt, Theme.Gold);
            var go = badge.gameObject;
            UiTweens.Play(go, "life", 2.2f, null, () => Ui.DestroyGo(go));
        }

        /// <summary>
        /// G1 hooks: collected goods fly from their building (T01 from the diorama), built / upgraded / stored play on the diorama
        /// (T06 / T07 / T09); a pop's token rewards wait for the reveal to close.
        /// </summary>
        public override bool OnFeedback(GameEvent e)
        {
            string A(int i) => i < e.Args.Count ? e.Args[i] : "";
            switch (e.Type)
            {
                case "reward":
                    if (!_popping || A(0) != RewardKinds.Currency) return false;
                    long.TryParse(A(2), out var amount);
                    _popFly[A(1)] = (_popFly.TryGetValue(A(1), out var have) ? have : 0) + amount;
                    return true;
                case "city_collected":
                {
                    var anchor = _world != null ? _world.PinAnchor(A(0)) : null;
                    if (!anchor.HasValue) return false;
                    var target = App.Bar.ChipOf(A(1)) ?? App.Bar.Wallet;
                    if (target == null) return true;
                    long.TryParse(A(2), out var n);
                    FeedbackFx.FlyTo(App.Feedback.Layer, SummonArt.CurrencyIcon(A(1)), HolderToWorld(_world.ToOverlay(anchor.Value, _size)), target, n >= 100 ? 4 : 3);
                    return true;
                }
                case "building_built": case "building_upgraded": case "building_stored":
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>A walker popped goods at the fire: the bar pill ticks (at most every 2 s).</summary>
        private void OnDelivered(string currency)
        {
            if (_deliveredTick > 0 || currency == null || App?.Bar == null) return;
            _deliveredTick = 2;
            var chip = App.Bar.ChipOf(currency);
            if (chip != null) FeedbackFx.Pop(chip, 0.08f, 0.2f);
        }

        private static RectTransform FindRect(Transform root, string name)
        {
            if (root == null) return null;
            foreach (var rt in root.GetComponentsInChildren<RectTransform>(true)) if (rt.name == name) return rt;
            return null;
        }
    }
}
