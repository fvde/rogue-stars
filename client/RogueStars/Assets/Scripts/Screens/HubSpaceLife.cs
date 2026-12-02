using System;
using System.Collections.Generic;
using RogueStars.Client.UiKit;
using RogueStars.Client.World;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Screens
{
    /// <summary>
    /// Life in the home planet's sky (owner, 2026-11-30), never in the way and not overdone:
    /// <list type="bullet">
    /// <item>a comet streaks across now and then (every 25–55 s);</item>
    /// <item>a spaceship flies in on a random curve, lands on the planet, waits, and takes off on another curve (every 14–30 s),
    /// its engines leaving a glowing trail;</item>
    /// <item>during an invasion, dark portals hang in the sky and fighters fly out of them (every 3–6 s), with a magenta trail.</item>
    /// </list>
    /// Works in the hub's centre layer (board px, y down, × the hub scale): <see cref="Back"/> behind the planet (comets, portals,
    /// trails), <see cref="Front"/> just over it (ships, which land on its face). Unscaled time; every sprite comes from
    /// <c>Art/Hub/Space</c> and is skipped when missing.
    /// </summary>
    public sealed class HubSpaceLife : MonoBehaviour
    {
        public RectTransform Back, Front;
        public float Scale = 1, Width = 1080, Height = 1926;
        public Vector2 Planet;
        public float Radius = 370;
        public bool Invasion;
        /// <summary>
        /// The worm standing on the planet (same units as <see cref="Planet"/>): no ship flies or lands across it (owner,
        /// 2026-12-01: ships in front of the planet passed behind the worm), so every path keeps clear of it.
        /// </summary>
        public Rect Worm;

        private System.Random _rng;
        private float _nextComet, _nextShip, _nextInvader, _time;
        private bool _shipBusy;
        private readonly List<Mover> _movers = new List<Mover>();
        private readonly List<RectTransform> _portals = new List<RectTransform>();

        private static readonly string[] Ships =
        {
            "ship_shuttle", "ship_courier", "ship_scout_ship", "ship_cargo_ship", "ship_mining_ship", "ship_repair_craft",
            "ship_passenger_transport", "ship_colony_module", "ship_alt_freighter", "ship_alt_passenger_shuttle", "ship_alt_supply_ship",
            "ship_alt_transport", "ship_alt_repair_drone", "ship_alt_mining_ship",
        };
        private static readonly string[] Invaders = { "ship_fighter", "ship_alt_fighter", "ship_alt_interceptor", "ship_alt_patrol_fighter" };

        /// <summary>Ship art faces left (its nose at the left, engines at the right).</summary>
        private static readonly Vector2 ArtNose = new Vector2(-1, 0.25f);
        /// <summary>The meteor art flies down-left (its fire trails up-right).</summary>
        private static readonly Vector2 MeteorNose = new Vector2(-1, 0.8f);

        private sealed class Mover
        {
            public RectTransform Rt;
            public Image Img;
            public Vector2 P0, P1, P2, P3;
            public float Duration, T, Size0, Size1, PuffEvery, PuffClock;
            public Color Trail;
            public Vector2 Nose;
            public bool Rotate;
            public Action Done;
            public ParticleSystem Engine;
            public float Hold; // seconds to stay at P3 before Done
        }


        private void Start()
        {
            _rng = new System.Random(Environment.TickCount);
            _nextComet = R(6, 14);
            _nextShip = R(3, 8);
            _nextInvader = R(1, 3);
            if (Invasion) PlacePortals();
        }

        private float R(float a, float b) => a + (float)_rng.NextDouble() * (b - a);

        private void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            _time += dt;
            if (_time >= _nextComet) { Comet(); _nextComet = _time + R(25, 55); }
            if (_time >= _nextShip && !_shipBusy) { Lander(); _nextShip = _time + R(14, 30); }
            if (Invasion && _portals.Count > 0 && _time >= _nextInvader) { Invader(); _nextInvader = _time + R(3, 6); }
            for (int i = _movers.Count - 1; i >= 0; i--) Step(_movers[i], dt, i);
            foreach (var portal in _portals)
                if (portal != null) portal.localRotation = Quaternion.Euler(0, 0, -_time * 12);
        }

        // ---- spawns -----------------------------------------------------------------------------------------------

        /// <summary>Spawns now (showcases): a comet, a landing ship, an invader.</summary>
        public void SpawnComet() => Comet();
        public void SpawnLander() { _shipBusy = false; Lander(); }
        public void SpawnInvader() { if (_portals.Count > 0) Invader(); }
        public int Portals => _portals.Count;

        private void Comet()
        {
            var art = ArtCatalog.HubSpace("orbit_incoming_meteor");
            if (art == null) return;
            bool fromRight = _rng.NextDouble() < 0.5;
            float y0 = R(Height * 0.05f, Height * 0.35f), y1 = y0 + R(250, 600);
            var a = new Vector2(fromRight ? Width + 140 : -140, y0);
            var d = new Vector2(fromRight ? -140 : Width + 140, y1);
            var m = NewMover(Back, art, "Comet", a, Vector2.Lerp(a, d, 0.35f) + new Vector2(0, R(-60, 60)), Vector2.Lerp(a, d, 0.7f), d,
                R(2.6f, 3.8f), 120, 120, new Color(1f, 0.62f, 0.25f, 0.55f), 0.05f, MeteorNose);
            m.Rotate = true;
        }

        private void Lander()
        {
            var art = ArtCatalog.HubSpace(Ships[_rng.Next(Ships.Length)]);
            if (art == null) return;
            // a landing spot on the planet's upper face, beside the worm, reached on a curve that never crosses it
            Vector2 spot = default, from = default, c1 = default, c2 = default;
            bool found = false;
            for (int attempt = 0; attempt < 24 && !found; attempt++)
            {
                float ang = R(-55, 55) * Mathf.Deg2Rad;
                spot = Planet + new Vector2(Mathf.Sin(ang) * Radius * 0.55f, -Mathf.Cos(ang) * Radius * 0.42f);
                from = Offscreen();
                c1 = Bend(from, spot, 0.3f);
                c2 = Bend(from, spot, 0.75f) + new Vector2(0, -R(60, 140));
                found = Clear(from, c1, c2, spot, 190);
            }
            if (!found) return; // no clear way this time: the next ship tries again
            _shipBusy = true;
            var land = NewMover(Front, art, "Ship", from, c1, c2, spot, R(4.5f, 6.5f), 190, 70, new Color(0.55f, 0.95f, 1f, 0.7f), 0.035f, ArtNose);
            land.Hold = R(2f, 4f);
            land.Done = () =>
            {
                Vector2 to = default, u1 = default, u2 = default;
                bool ok = false;
                for (int attempt = 0; attempt < 24 && !ok; attempt++)
                {
                    to = Offscreen();
                    u1 = spot + new Vector2(0, -R(120, 220));
                    u2 = Bend(spot, to, 0.6f);
                    ok = Clear(spot, u1, u2, to, 200);
                }
                if (!ok) { u1 = spot + new Vector2(spot.x < Worm.center.x ? -200 : 200, -60); to = new Vector2(spot.x < Worm.center.x ? -220 : Width + 220, spot.y - 300); u2 = Vector2.Lerp(u1, to, 0.5f); }
                var up = NewMover(Front, art, "Ship", spot, u1, u2, to, R(3.5f, 5f), 70, 200, new Color(0.55f, 0.95f, 1f, 0.75f), 0.03f, ArtNose);
                up.Rt.SetSiblingIndex(0);
                up.Done = () => _shipBusy = false;
            };
        }

        private void Invader()
        {
            var portal = _portals[_rng.Next(_portals.Count)];
            var art = ArtCatalog.HubSpace(Invaders[_rng.Next(Invaders.Length)]);
            if (art == null || portal == null) return;
            var from = Pos(portal);
            for (int attempt = 0; attempt < 24; attempt++)
            {
                var near = Planet + new Vector2(R(-Radius, Radius) * 0.8f, R(-Radius * 0.6f, Radius * 0.2f));
                var to = Offscreen();
                var c1 = Vector2.Lerp(from, near, 0.5f) + new Vector2(R(-120, 120), R(-80, 80));
                if (!Clear(from, c1, near, to, 150)) continue;
                NewMover(Front, art, "Invader", from, c1, near, to, R(3.5f, 5f), 20, 150, new Color(1f, 0.35f, 0.85f, 0.7f), 0.035f, ArtNose);
                return;
            }
        }

        /// <summary>A flight curve keeps the ship (of <paramref name="size"/>) clear of the worm all the way.</summary>
        public bool Clear(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float size)
        {
            if (Worm.width <= 0) return true;
            var keep = new Rect(Worm.xMin - size * 0.45f, Worm.yMin - size * 0.45f, Worm.width + size * 0.9f, Worm.height + size * 0.9f);
            for (int i = 0; i <= 48; i++)
            {
                float t = i / 48f, u = 1 - t;
                var p = u * u * u * p0 + 3 * u * u * t * p1 + 3 * u * t * t * p2 + t * t * t * p3;
                if (keep.Contains(p)) return false;
            }
            return true;
        }

        private void PlacePortals()
        {
            int n = 2;
            for (int i = 0; i < n; i++)
            {
                var art = ArtCatalog.HubSpace("portal_" + _rng.Next(6, 11).ToString("00"));
                if (art == null) continue;
                var rt = NewImage(Back, art, "Portal");
                bool left = i == 0;
                // in the open sky beside the planet's shoulders (clear of the side rails, x ~195 / ~885)
                var at = new Vector2(left ? R(285, 320) : R(760, 795), Planet.y - Radius * R(0.82f, 0.98f));
                Place(rt, at, R(160, 190));
                _portals.Add(rt);
            }
        }

        // ---- movers -----------------------------------------------------------------------------------------------

        private Mover NewMover(RectTransform layer, Sprite art, string name, Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float duration,
            float size0, float size1, Color trail, float puffEvery, Vector2 nose)
        {
            var rt = NewImage(layer, art, name);
            var m = new Mover
            {
                Rt = rt, Img = rt.GetComponent<Image>(), P0 = p0, P1 = p1, P2 = p2, P3 = p3, Duration = duration, Size0 = size0, Size1 = size1,
                Trail = trail, PuffEvery = puffEvery, Nose = nose,
            };
            Place(rt, p0, size0);
            // a real particle trail (UI Particle package) at the engines: a child behind the art's tail
            var eng = new GameObject("EngineMount", typeof(RectTransform));
            eng.transform.SetParent(rt, false);
            var er = (RectTransform)eng.transform;
            er.anchorMin = er.anchorMax = new Vector2(0.5f, 0.5f);
            er.anchoredPosition = new Vector2(-nose.x, nose.y).normalized * size0 * Scale * 0.38f;
            eng.transform.SetAsFirstSibling();
            m.Engine = UiParticles.Trail(eng.transform, trail, Mathf.Max(18, size0 * 0.2f) * Scale, 0.7f, 50);
            _movers.Add(m);
            return m;
        }

        private void Step(Mover m, float dt, int index)
        {
            if (m.Rt == null) { _movers.RemoveAt(index); return; }
            if (m.T >= 1)
            {
                m.Hold -= dt;
                if (m.Hold > 0) return;
                _movers.RemoveAt(index);
                UiParticles.StopAndRelease(m.Engine, Back);
                Destroy(m.Rt.gameObject);
                m.Done?.Invoke();
                return;
            }
            m.T = Mathf.Min(1, m.T + dt / m.Duration);
            float e = Mathf.SmoothStep(0, 1, m.T);
            var p = Bezier(m, e);
            var ahead = Bezier(m, Mathf.Min(1, e + 0.01f)) - p;
            if (ahead.sqrMagnitude < 1e-6f) ahead = m.P3 - m.P2;
            float size = Mathf.Lerp(m.Size0, m.Size1, e);
            Place(m.Rt, p, size);
            // face the way it flies: mirror the art to the travel side, tilt it a little (the comet turns fully)
            var dir = ahead.normalized;
            bool flip = (dir.x > 0) != (m.Nose.x > 0);
            var nose = flip ? new Vector2(-m.Nose.x, m.Nose.y) : m.Nose;
            float turn = Vector2.SignedAngle(new Vector2(nose.x, -nose.y), new Vector2(dir.x, -dir.y));
            if (!m.Rotate) turn = Mathf.Clamp(turn, -25, 25);
            // the mirror (scale) applies before the rotation: the mirrored nose turns by the same angle (owner playtest
            // 2026-12-02: negating it tilted every left-to-right meteor and ship the wrong way)
            m.Rt.localScale = new Vector3(flip ? -1 : 1, 1, 1);
            m.Rt.localRotation = Quaternion.Euler(0, 0, turn);
            // engines off while landed (the trail stops emitting at the end of a leg)
            if (m.Engine != null && m.T >= 1 && m.Engine.isEmitting) m.Engine.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        private static Vector2 Bezier(Mover m, float t)
        {
            float u = 1 - t;
            return u * u * u * m.P0 + 3 * u * u * t * m.P1 + 3 * u * t * t * m.P2 + t * t * t * m.P3;
        }

        private Vector2 Offscreen()
        {
            switch (_rng.Next(3))
            {
                case 0: return new Vector2(-220, R(Height * 0.05f, Height * 0.5f));
                case 1: return new Vector2(Width + 220, R(Height * 0.05f, Height * 0.5f));
                default: return new Vector2(R(0, Width), -220);
            }
        }

        /// <summary>A control point a fraction along a → b, pushed sideways by a random amount (random curved flights).</summary>
        private Vector2 Bend(Vector2 a, Vector2 b, float f)
        {
            var d = b - a;
            var side = new Vector2(-d.y, d.x).normalized;
            return Vector2.Lerp(a, b, f) + side * R(-0.35f, 0.35f) * d.magnitude;
        }

        // ---- ui helpers -------------------------------------------------------------------------------------------

        private static RectTransform NewImage(RectTransform layer, Sprite sprite, string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(layer, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite; img.preserveAspect = true; img.raycastTarget = false;
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0.5f, 0.5f);
            return rt;
        }

        private void Place(RectTransform rt, Vector2 at, float size)
        {
            rt.sizeDelta = new Vector2(size, size) * Scale;
            rt.anchoredPosition = new Vector2(at.x * Scale, -at.y * Scale);
        }

        private Vector2 Pos(RectTransform rt) => new Vector2(rt.anchoredPosition.x / Scale, -rt.anchoredPosition.y / Scale);
    }
}
