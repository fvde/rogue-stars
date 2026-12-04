using System;
using UnityEngine;

namespace RogueStars.Client.World.Terrain
{
    /// <summary>How a critter moves (its rhythm and its body's animation).</summary>
    public enum CritterGait
    {
        /// <summary>A steady trot with a bounce and a rocking body; now and then a charge.</summary>
        Trot,
        /// <summary>Quick little steps, a slight jitter.</summary>
        Scuttle,
        /// <summary>Short scurries and stops (crabs).</summary>
        Bursts,
        /// <summary>Slow, heavy steps that lift and land (the golem).</summary>
        Stomp,
        /// <summary>Lightning darts, then long still pauses (lizards).</summary>
        Darts,
        /// <summary>Flying with flapping wings, swooping arcs (bats).</summary>
        Flap,
        /// <summary>Hovering and buzzing from spot to spot (insects).</summary>
        Buzz,
    }

    /// <summary>How a critter's art shows it: from the side with its nose to the right, or from the front.</summary>
    public enum CritterView { Side, Front }

    /// <summary>A critter species of a biome (PlanetScenery.SceneSet.Critters).</summary>
    public sealed class CritterKind
    {
        public string Id;
        /// <summary>World height of the critter's visible part; walking and dashing speed (world units / s).</summary>
        public float Size, Speed, DashSpeed;
        public CritterGait Gait;
        /// <summary>Steps (or wing beats) per second, and how far the body bounces with them.</summary>
        public float StepHz, Bob;
        /// <summary>Flyers: the height band they keep above the ground (0 = walks).</summary>
        public float MinAlt, MaxAlt;
        /// <summary>How many roam a map (spread along the path).</summary>
        public int Count;
        /// <summary>The art's view (its shadow follows it): side (nose right) or front.</summary>
        public CritterView View = CritterView.Front;
        /// <summary>The art looks left (most look right): mirrored the other way round.</summary>
        public bool FacesLeft;
        /// <summary>The zone types it lives in (owner 2026-12-04; null: anywhere beside the path) and whether it gathers in its clearing (3–4 resting together).</summary>
        public string[] Zones; public bool Gathers;
        public bool Flies => MaxAlt > 0;
    }

    /// <summary>What a critter needs to know about the ground (the map's ground, PlanetSurfaceGen.Result).</summary>
    public sealed class CritterGround
    {
        public Func<float, float, float> Height, Lava, Slope, PathDistance;
        /// <summary>A prop (or a lava pool) stands there: walkers go round it (null: nothing blocks).</summary>
        public Func<float, float, float, bool> Blocked;
        /// <summary>Another walker is within reach of that spot (null: alone).</summary>
        public Func<Critter, Vector2, bool> Crowded;
        /// <summary>The highest ground under a footprint of that radius (walkers never sink into a slope).</summary>
        public float Footing(float s, float t, float r)
        {
            float h = Height(s, t);
            h = Mathf.Max(h, Height(s + r, t)); h = Mathf.Max(h, Height(s - r, t));
            h = Mathf.Max(h, Height(s, t + r)); h = Mathf.Max(h, Height(s, t - r));
            return h;
        }
    }

    /// <summary>
    /// One roaming critter (pure; tested): it lives around its home, picks spots it can reach (off the path's bed, out of the lava,
    /// not up a cliff) and goes there in its own rhythm — trots and charges, scurries and stops, darts and freezes, heavy stomps,
    /// swooping flight, buzzing hovers — rests a while, and goes on. Out: its place (strip s / t), height above the ground, the
    /// way it faces and its body's animation (bounce, squash, tilt).
    /// </summary>
    public sealed class Critter
    {
        public readonly CritterKind Kind;
        public Vector2 Pos, Home, Target;
        /// <summary>Flyers: height above the ground now.</summary>
        public float Alt;
        /// <summary>Direction of travel (strip s / t), unit.</summary>
        public Vector2 Heading = Vector2.right;
        public bool Moving;
        public float Speed;
        /// <summary>Animation out: lift along the ground's normal, scale x / y, tilt (degrees, + = nose up).</summary>
        public float Lift, ScaleX = 1, ScaleY = 1, Tilt;

        private readonly System.Random _rng;
        private float _timer, _phase, _age, _altTarget;
        private bool _dash;

        /// <summary>Wander radius around home; nothing walks closer to a tile centre than <see cref="PathClear"/>.</summary>
        public const float Range = 12f, PathClear = 2.4f;

        public Critter(CritterKind kind, Vector2 home, int seed)
        {
            Kind = kind; Home = Pos = Target = home;
            _rng = new System.Random(seed);
            _timer = (float)_rng.NextDouble() * 2;
            _phase = (float)_rng.NextDouble() * 6.28f;
            Alt = _altTarget = kind.Flies ? Mathf.Lerp(kind.MinAlt, kind.MaxAlt, (float)_rng.NextDouble()) : 0;
            float a = (float)_rng.NextDouble() * 6.28f;
            Heading = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        }

        private float R(float a, float b) => a + (b - a) * (float)_rng.NextDouble();

        /// <summary>A spot this critter can stand on (flyers: any spot off the path).</summary>
        public bool CanStand(CritterGround g, Vector2 p)
        {
            if (g.PathDistance(p.x, p.y) < (Kind.Flies ? 3f : PathClear)) return false;
            if (Kind.Flies) return true;
            if (g.Lava(p.x, p.y) > 0.08f) return false;
            if (g.Blocked != null && g.Blocked(p.x, p.y, Kind.Size * 0.35f)) return false;
            return g.Slope(p.x, p.y) < (Kind.Gait == CritterGait.Stomp ? 0.35f : 0.5f);
        }

        /// <summary>The whole straight way there is walkable (owner 2026-12-03: "simplify and secure the walking paths").</summary>
        public bool ClearWay(CritterGround g, Vector2 from, Vector2 to)
        {
            float len = (to - from).magnitude;
            int n = Mathf.Max(1, Mathf.CeilToInt(len / 0.4f));
            for (int i = 1; i <= n; i++) if (!CanStand(g, Vector2.Lerp(from, to, i / (float)n))) return false;
            return true;
        }

        private bool PickTarget(CritterGround g, float min, float max)
        {
            for (int i = 0; i < 10; i++)
            {
                float a = R(0, 6.2832f), r = R(min, max);
                var c = Pos + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                if ((c - Home).magnitude > Range) c = Home + (c - Home).normalized * R(0, Range); // stays around home
                if (CanStand(g, c) && (Kind.Flies || ClearWay(g, Pos, c))) { Target = c; return true; }
            }
            return false;
        }

        public void Step(float dt, CritterGround g)
        {
            _age += dt;
            if (Kind.Flies) Fly(dt, g); else Walk(dt, g);
            Animate(dt);
        }

        private void Walk(float dt, CritterGround g)
        {
            _timer -= dt;
            if (!Moving)
            {
                Speed = 0;
                if (_timer > 0) return;
                bool far = Kind.Gait == CritterGait.Darts || Kind.Gait == CritterGait.Trot;
                if (!PickTarget(g, far ? 3 : 1.5f, far ? 9 : 5)) { _timer = R(0.5f, 1.5f); return; }
                Moving = true;
                _dash = Kind.DashSpeed > 0 && (Kind.Gait == CritterGait.Darts || _rng.NextDouble() < 0.18);
                _timer = Kind.Gait == CritterGait.Bursts ? R(0.35f, 0.9f) : Kind.Gait == CritterGait.Darts ? R(0.25f, 0.6f) : 99;
            }
            var to = Target - Pos;
            float dist = to.magnitude;
            if (dist < 0.08f) { Stop(); return; }
            var want = to / dist;
            // turn towards the target (crabs and beetles at once, the big ones swing round)
            float turn = Kind.Gait == CritterGait.Stomp ? 2.2f : Kind.Gait == CritterGait.Trot ? 4.5f : 12f;
            Heading = Rotate(Heading, want, turn * dt);
            float speed = _dash ? Kind.DashSpeed : Kind.Speed;
            if (Kind.Gait == CritterGait.Stomp) speed *= 0.25f + 0.75f * Mathf.Max(0, Mathf.Sin(_phase)); // moves on the step, plants between
            if (Vector2.Dot(Heading, want) < 0.3f) speed *= 0.2f; // turning first
            Speed = speed;
            var next = Pos + Heading * Mathf.Min(dist, speed * dt);
            if (!CanStand(g, next)) { Stop(); return; }
            if (g.Crowded != null && g.Crowded(this, next)) { Stop(); _timer = Mathf.Min(_timer, R(0.3f, 0.8f)); return; } // someone in the way: wait, then another way
            Pos = next;
            if (_timer <= 0) Stop(); // a burst or a dart is over: freeze a moment, then on
        }

        private void Stop()
        {
            Moving = false; Speed = 0; _dash = false;
            switch (Kind.Gait)
            {
                case CritterGait.Bursts: _timer = R(0.3f, 1.1f); break;
                case CritterGait.Darts: _timer = R(1.0f, 3.5f); break;
                case CritterGait.Stomp: _timer = R(2.0f, 5.0f); break;
                default: _timer = R(0.8f, 3.0f); break;
            }
        }

        private void Fly(float dt, CritterGround g)
        {
            _timer -= dt;
            var to = Target - Pos;
            bool buzz = Kind.Gait == CritterGait.Buzz;
            if (to.magnitude < (buzz ? 0.3f : 1.5f) || _timer < -12)
            {
                if (buzz && _timer > 0) { Speed = 0; Moving = false; return; } // hovering at a flower
                if (!PickTarget(g, buzz ? 2 : 6, buzz ? 7 : 14)) Target = Home;
                _timer = buzz ? R(0.6f, 2.2f) : 0;
                _altTarget = R(Kind.MinAlt, Kind.MaxAlt);
            }
            Moving = true;
            var want = (Target - Pos).normalized;
            Heading = Rotate(Heading, want, (buzz ? 6f : 2.4f) * dt); // bats bank round in arcs
            Speed = Kind.Speed * (buzz ? 0.7f + 0.3f * Mathf.Sin(_age * 5) : 1);
            var next = Pos + Heading * Speed * dt;
            if (g.PathDistance(next.x, next.y) < 2.5f) { Target = Home; next = Pos + (Home - Pos).normalized * Speed * dt; } // never over the path
            Pos = next;
            // keep the band over the ground, swooping (bats) or bobbing (insects)
            Alt = Mathf.MoveTowards(Alt, _altTarget + (buzz ? Mathf.Sin(_age * 2.3f) * 0.3f : Mathf.Sin(_age * 0.9f) * 1.2f), dt * 1.5f);
        }

        private static Vector2 Rotate(Vector2 from, Vector2 to, float maxRad)
        {
            float a = Mathf.Atan2(from.y, from.x), b = Mathf.Atan2(to.y, to.x);
            float d = Mathf.DeltaAngle(a * Mathf.Rad2Deg, b * Mathf.Rad2Deg) * Mathf.Deg2Rad;
            a += Mathf.Clamp(d, -maxRad, maxRad);
            return new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        }

        /// <summary>The body's animation from the gait, the speed and the step phase.</summary>
        private void Animate(float dt)
        {
            float k = Kind.Flies ? 1 : Kind.Speed > 0 ? Mathf.Clamp01(Speed / Kind.Speed) : 0;
            float hz = Kind.StepHz * (Kind.Flies ? 1 : Moving ? Mathf.Lerp(0.6f, 1.4f, Mathf.Clamp01(Speed / Mathf.Max(0.01f, Kind.DashSpeed > 0 ? Kind.DashSpeed : Kind.Speed))) : 0.15f);
            _phase += hz * 6.2832f * dt;
            float sp = Mathf.Sin(_phase), breathe = Mathf.Sin(_age * 2.1f);
            Lift = 0; ScaleX = ScaleY = 1; Tilt = 0;
            switch (Kind.Gait)
            {
                case CritterGait.Trot:
                    if (Moving) { Lift = Kind.Bob * Mathf.Abs(sp) * (_dash ? 1.5f : 1); Tilt = 4 * Mathf.Sin(_phase * 0.5f) + (_dash ? -6 : 0); }
                    else { ScaleY = 1 + 0.025f * breathe; ScaleX = 1 - 0.012f * breathe; }
                    break;
                case CritterGait.Scuttle:
                    if (Moving) { Lift = Kind.Bob * Mathf.Abs(sp); Tilt = 2 * sp; }
                    else ScaleY = 1 + 0.015f * breathe;
                    break;
                case CritterGait.Bursts:
                    if (Moving) { Lift = Kind.Bob * Mathf.Abs(sp); ScaleX = 1 + 0.05f * sp; ScaleY = 1 - 0.04f * sp; }
                    else { ScaleY = 1 + 0.02f * breathe; Tilt = 3 * Mathf.Sin(_age * 3.3f); } // claws up, looking round
                    break;
                case CritterGait.Stomp:
                {
                    float lift = Mathf.Max(0, sp);
                    if (Moving) { Lift = Kind.Bob * lift; ScaleY = 1 - 0.06f * (1 - lift) * (1 - lift); ScaleX = 1 + 0.04f * (1 - lift); Tilt = 3 * Mathf.Sin(_phase * 0.5f); }
                    else ScaleY = 1 + 0.02f * breathe;
                    break;
                }
                case CritterGait.Darts:
                    if (Moving) { ScaleX = 1.14f; ScaleY = 0.9f; Lift = Kind.Bob * Mathf.Abs(sp); }
                    else { ScaleY = 1 + 0.03f * Mathf.Max(0, Mathf.Sin(_age * 4)); Tilt = 2 * breathe; } // throat pulsing, still
                    break;
                case CritterGait.Flap:
                    ScaleY = 1 + 0.2f * sp; ScaleX = 1 - 0.1f * sp; Lift = Kind.Bob * sp; Tilt = -8 * Vector2.Dot(Heading, Vector2.right) * 0.3f;
                    break;
                case CritterGait.Buzz:
                    ScaleX = 1 + 0.05f * sp; ScaleY = 1 - 0.03f * sp; Lift = Kind.Bob * Mathf.Sin(_age * 6) + 0.03f * Mathf.Sin(_phase * 0.37f);
                    break;
            }
        }
    }
}
