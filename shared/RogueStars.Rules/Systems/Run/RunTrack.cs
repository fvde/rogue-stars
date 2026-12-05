using System;
using System.Collections.Generic;
using RogueStars.Rules.Core;

namespace RogueStars.Rules.Systems
{
    /// <summary>
    /// Track geometry of a shaped board (owner, 2026-11-30: "start fresh ... truly build natural pathing, nice curves ... truly
    /// build strict pattern levels with nice blocky paths, splits, interesting patterns, everything isometric"). A track is the
    /// default path as points on the ground (grid units: one tile per unit, the client spreads them by its pitch) plus detours
    /// (the other arm of a split: leaves the path at <see cref="Detour.From"/>, rejoins at <see cref="Detour.To"/>).
    /// <list type="bullet">
    /// <item>Strict (board game): every tile on a grid cell, moves along the grid axes. Open tracks chain patterns — corridors
    /// (with the odd gap the worm hops over), fine and wide staircases, serpentine U-turns — up the screen; closed tracks are
    /// orthogonally convex loops of four staircase chains (tall on the portrait screen). Splits: boxes at corners (the other arm
    /// turns first) and bumps along straights (the other arm detours two cells out).</item>
    /// <item>Natural (trail): all curves. Open tracks chain arcs — sweeps, tight bends, S-bends, waves, hairpins and the odd
    /// 270° curl — at unit spacing; closed tracks are irregular rounded loops (a radius with random 2-, 3- and 4-lobe waves),
    /// sampled at unit spacing. Splits: a lane that bows out to one side and back.</item>
    /// </list>
    /// Rules of space: no two tiles closer than a tile (strict: one empty cell between lanes) unless they are at most two steps
    /// apart on the board; natural lanes keep 3 units from other parts of the track. Deterministic for a given Rng.
    /// </summary>
    public static class RunTrack
    {
        public struct P
        {
            public double X, Y;
            public P(double x, double y) { X = x; Y = y; }
            public static P operator +(P a, P b) => new P(a.X + b.X, a.Y + b.Y);
            public static P operator -(P a, P b) => new P(a.X - b.X, a.Y - b.Y);
            public static P operator *(P a, double k) => new P(a.X * k, a.Y * k);
            public double Len => Math.Sqrt(X * X + Y * Y);
        }

        public sealed class Detour
        {
            public int From, To;
            public List<P> Pts = new List<P>();
        }

        public sealed class Track
        {
            public bool Strict, Closed;
            /// <summary>The default path in order (index 0 = the start tile). Closed: the last point leads back to the first.</summary>
            public List<P> Main = new List<P>();
            /// <summary>Main[i] is reached by a hop over an empty cell (strict open tracks).</summary>
            public List<bool> Jump = new List<bool>();
            public List<Detour> Detours = new List<Detour>();
            /// <summary>No split lane goes further off the equator than this, lateral units X − Y (The Loop: never toward the poles).</summary>
            public double MaxLateral = double.MaxValue;
        }

        /// <summary>
        /// A closed track starts on its straightest stretch (owner 2026-12-05: the start is a big platform; its neighbours make
        /// room on a straight, RunBoard.MakeRoom): the points turned round so index 0 has the flattest bends either side, then
        /// moved so the start is at the origin. Its splits keep their stretches (the start lies two tiles clear of every one).
        /// </summary>
        private static void StartOnStraight(Track t)
        {
            int n = t.Main.Count;
            if (n < 8) return;
            P At(int i) => t.Main[((i % n) + n) % n];
            double Cos(int i)
            {
                P a = At(i) - At(i - 1), b = At(i + 1) - At(i);
                return (a.X * b.X + a.Y * b.Y) / Math.Max(1e-9, a.Len * b.Len);
            }
            int best = 0; double bestScore = double.MinValue;
            for (int i = 0; i < n; i++)
            {
                bool hop = false;
                for (int d = -1; d <= 2; d++) hop |= t.Jump.Count == n && t.Jump[((i + d) % n + n) % n];
                if (hop) continue;
                bool inSplit = false;
                foreach (var dt in t.Detours) inSplit |= i >= dt.From - 2 && i <= dt.To + 2 || i + n <= dt.To + 2 || i - n >= dt.From - 2;
                if (inSplit) continue;
                double score = Math.Min(Math.Min(Cos(i - 1), Cos(i)), Cos(i + 1)) + 0.5 * Math.Min(Cos(i - 2), Cos(i + 2));
                if (score > bestScore + 1e-9) { bestScore = score; best = i; }
            }
            if (best == 0) return;
            var o = t.Main[best];
            var main = new List<P>(n); var jump = new List<bool>(n);
            for (int k = 0; k < n; k++)
            {
                main.Add(t.Main[(best + k) % n] - o);
                jump.Add(t.Jump.Count == n && t.Jump[(best + k) % n]);
            }
            t.Main = main; t.Jump = jump;
            foreach (var dt in t.Detours)
            {
                dt.From = ((dt.From - best) % n + n) % n; dt.To = ((dt.To - best) % n + n) % n;
                for (int k = 0; k < dt.Pts.Count; k++) dt.Pts[k] = dt.Pts[k] - o;
            }
            t.Detours.Sort((a, b) => a.From.CompareTo(b.From));
        }

        // grid headings as in RunBoard: 0 +Y (up-left on screen), 1 +X (up-right), 2 −Y, 3 −X
        private static readonly int[] DX = { 0, 1, 0, -1 };
        private static readonly int[] DY = { 1, 0, -1, 0 };
        private static int Opp(int d) => (d + 2) & 3;

        /// <summary>Screen-up and screen-right coordinates of a ground point (iso: +X up-right, +Y up-left).</summary>
        public static double Up(P p) => (p.X + p.Y) / Math.Sqrt(2);
        public static double Lat(P p) => (p.X - p.Y) / Math.Sqrt(2);
        private static P FromScreen(double lat, double up) => new P((up + lat) / Math.Sqrt(2), (up - lat) / Math.Sqrt(2));

        /// <summary>
        /// A track: <paramref name="steps"/> moves from the start (open: Main has steps + 1 points, the last is the end;
        /// closed: Main has steps points, the last leads back to the start), with about <paramref name="forks"/> splits.
        /// </summary>
        /// <summary>A track along given points (open), with about <paramref name="forks"/> splits added where they fit.</summary>
        public static Track Along(List<P> pts, bool strict, int forks, Rng rng, double maxLateral = double.MaxValue)
        {
            var t = new Track { Strict = strict, Closed = false, MaxLateral = maxLateral };
            t.Main.AddRange(pts);
            for (int i = 0; i < pts.Count; i++) t.Jump.Add(false);
            if (forks > 0) AddDetours(t, forks, rng);
            return t;
        }

        /// <summary>
        /// One stretch of The Loop's ring (owner 2026-12-05: "start out with a single smoothly curved path and add the pathways
        /// then"): a meander from (<paramref name="u0"/>, <paramref name="v0"/>) to (<paramref name="u1"/>, <paramref name="v1"/>)
        /// in climb (X + Y) and lateral (X − Y) units, leaving and arriving straight along the climb (room for the big platforms
        /// there), <paramref name="count"/> points: one unit apart on a natural track, a 4-connected staircase of grid cells
        /// tracing the same curve on a strict one. See <see cref="MeanderPlan"/>.
        /// </summary>
        public static List<P> Meander(bool strict, double u0, double v0, double u1, double v1, int count, double maxLateral, Rng rng)
        {
            // a staircase between two cells has the parity of their grid distance: one tile more when the count cannot fit
            if (strict && ((count - 1) - (long)Math.Round(Math.Abs(u1 - u0))) % 2 != 0) count++;
            List<P> best = null; int bestOff = int.MaxValue;
            for (int tries = 0; tries < 120; tries++)
            {
                // a second round a little looser (slightly tighter turns, narrower swings), a third looser still
                var plan = new MeanderPlan(rng) { Relax = tries / 40 };
                var pts = plan.Solve(strict, u0, v0, u1, v1, count, maxLateral);
                if (pts == null) continue;
                int off = Math.Abs(pts.Count - count);
                if (off == 0 || strict && off <= MeanderPlan.StrictSlack) return pts;
                if (off < bestOff) { bestOff = off; best = pts; }
            }
            return best ?? Straight(strict, u0, v0, u1, v1);
        }

        private static List<P> Straight(bool strict, double u0, double v0, double u1, double v1)
        {
            var line = new List<P> { FromScreen(v0 / Math.Sqrt(2), u0 / Math.Sqrt(2)), FromScreen(v1 / Math.Sqrt(2), u1 / Math.Sqrt(2)) };
            return strict ? Staircase(line) : Resample(line, Math.Max(2, (int)Math.Round((line[1] - line[0]).Len) + 1), false);
        }

        /// <summary>
        /// A meander's plan: lobes between lateral levels. Lobe j carries the path from one level to the next with its heading
        /// a half sine, 0 → ±A_j → 0 (A past 90°: the bend curls back a little, as a river's does): straight flanks, round turns
        /// where the lobes meet, the curvature never above 1 / <see cref="MinRadius"/>. The levels, the lobes' A and the
        /// occasional straight between them are drawn; one scale on all A (how curly) and one on the levels (how wide) are then
        /// solved so the stretch climbs exactly its range and holds its tiles. Plans that swing too far, turn too tight or
        /// bring two bends too close are drawn again.
        /// </summary>
        private sealed class MeanderPlan
        {
            public const int StrictSlack = 5; // the corridors change the count in jumps (of up to eight)
            public const double MinRadius = 2.4, Calm = 3.5, MinGap = 2.6, MaxAmp = 2.4; // MaxAmp: 137°, a bend curling well back
            private static readonly bool Dbg = Environment.GetEnvironmentVariable("RS_DBG") == "1";
            private static List<P> Fail(string why) { if (Dbg) Console.WriteLine("meander: " + why); return null; }
            private const int MaxLobes = 16;
            public int Relax;
            private double Radius => MinRadius * (Relax == 0 ? 1 : Relax == 1 ? 0.85 : 0.7);
            private readonly double[] _allLevel, _allA, _allGap; // drawn for MaxLobes; Solve uses the first m (levels −1..1, sides alternating)
            private double[] _level, _a, _gap;
            private readonly int[] _order; // the lobe counts tried, in a drawn order

            public MeanderPlan(Rng rng)
            {
                _allLevel = new double[MaxLobes + 1]; _allA = new double[MaxLobes]; _allGap = new double[MaxLobes];
                int side = rng.Chance(0.5) ? 1 : -1;
                for (int j = 1; j <= MaxLobes; j++)
                {
                    // the other side of the equator each time, a big step (a small one would be a tight bend)
                    _allLevel[j] = side * (0.5 + rng.NextDouble() * 0.5); // swings of the band's half to its whole
                    side = -side;
                }
                for (int j = 0; j < MaxLobes; j++)
                {
                    // a small swing curls little (a gentle S, no tight turn), a big one curls back
                    double step = Math.Abs(_allLevel[j + 1] - _allLevel[j]); // 1..2
                    _allA[j] = 0.62 + 0.45 * Math.Clamp(step - 1, 0, 1) + rng.NextDouble() * 0.15;
                    _allGap[j] = rng.Chance(0.2) ? 1.5 + rng.NextDouble() * 3 : 0;
                }
                var order = new List<int>();
                for (int m = 4; m <= MaxLobes; m++) order.Add(m);
                for (int k = order.Count - 1; k > 0; k--) { int j = rng.Range(0, k + 1); (order[k], order[j]) = (order[j], order[k]); }
                _order = order.ToArray();
            }

            private void Use(int m)
            {
                _level = new double[m + 1]; Array.Copy(_allLevel, _level, m); // the last level is the stretch's end (given)
                _a = new double[m]; Array.Copy(_allA, _a, m);
                _gap = new double[m]; Array.Copy(_allGap, _gap, m); _gap[m - 1] = 0;
                // straights where a stretch's two lairs go (a third and two thirds along): a platform needs its neighbours in line
                foreach (int k in new[] { (int)Math.Round(m / 3.0) - 1, (int)Math.Round(2 * m / 3.0) - 1 })
                    if (k >= 0 && k < m - 1) _gap[k] = Math.Max(_gap[k], PlatformStraight);
            }

            /// <summary>A straight long enough for a big platform and its neighbours in line (screen units).</summary>
            private const double PlatformStraight = 5;

            public List<P> Solve(bool strict, double u0, double v0, double u1, double v1, int count, double maxLateral)
            {
                foreach (int m in _order)
                {
                    Use(m);
                    var pts = SolveUsed(strict, u0, v0, u1, v1, count, maxLateral);
                    if (pts != null) return pts;
                }
                return null;
            }

            private static readonly double[] STab = new double[301], CTab = new double[301];
            static MeanderPlan()
            {
                for (int i = 0; i <= 300; i++)
                {
                    double a = i * 0.01, ss = 0, cc = 0; const int K = 200;
                    for (int k = 0; k < K; k++) { double x = Math.PI * (k + 0.5) / K; ss += Math.Sin(a * Math.Sin(x)); cc += Math.Cos(a * Math.Sin(x)); }
                    STab[i] = ss / K; CTab[i] = cc / K;
                }
            }
            // a lobe of heading amplitude A and length ℓ moves ℓ·S(A) across and ℓ·C(A) along
            private static double Tab(double[] t, double a) { double f = Math.Clamp(a, 0, 2.999) * 100; int i = (int)f; return t[i] + (t[i + 1] - t[i]) * (f - i); }

            /// <summary>The lobes' lengths for a curliness <paramref name="c"/> and level scale <paramref name="w"/> (screen units).</summary>
            private bool Lobes(double c, double w, double latEnd, double[] len, double[] amp, double[] dlat)
            {
                int m = _a.Length;
                for (int j = 0; j < m; j++)
                {
                    double from = j == 0 ? 0 : w * _level[j], to = j == m - 1 ? latEnd : w * _level[j + 1];
                    amp[j] = c * _a[j];
                    dlat[j] = to - from;
                    double sa = Tab(STab, amp[j]);
                    if (sa < 1e-6) return false;
                    len[j] = Math.Abs(dlat[j]) / sa;
                }
                return true;
            }

            private double Advance(double c, double w, double latEnd, double[] len, double[] amp, double[] dlat)
            {
                if (!Lobes(c, w, latEnd, len, amp, dlat)) return double.NaN;
                double up = 2 * Calm;
                for (int j = 0; j < len.Length; j++) up += len[j] * Tab(CTab, amp[j]) + _gap[j];
                return up;
            }

            private List<P> SolveUsed(bool strict, double u0, double v0, double u1, double v1, int count, double maxLateral)
            {
                double r2 = Math.Sqrt(2), up0 = u0 / r2, lat0 = v0 / r2, wantUp = (u1 - u0) / r2, latEnd = (v1 - v0) / r2;
                int m = _a.Length;
                var len = new double[m]; var amp = new double[m]; var dlat = new double[m];
                // for a curliness c: the level scale that climbs exactly the range (more width climbs less: the lobes get longer
                // across, their along part grows slower than the across part when A > 0)
                double WidthFor(double c)
                {
                    double lo = 0.5, hi = 30;
                    for (int it = 0; it < 22; it++)
                    {
                        double w = (lo + hi) / 2, a = Advance(c, w, latEnd, len, amp, dlat);
                        if (double.IsNaN(a)) return double.NaN;
                        if (a < wantUp) lo = w; else hi = w;
                    }
                    return (lo + hi) / 2;
                }
                // the plan's bounds for a curliness: lanes within the band, no tight turn (closed form: no curve made yet)
                string Bounds(double c, double w)
                {
                    double maxLat = 0;
                    for (int j = 1; j < m; j++) maxLat = Math.Max(maxLat, Math.Abs(w * _level[j]));
                    if (maxLat * r2 > maxLateral || maxLat * r2 < maxLateral * (Relax == 0 ? 0.6 : Relax == 1 ? 0.45 : 0.3)) return "band";
                    Lobes(c, w, latEnd, len, amp, dlat);
                    for (int j = 0; j < m; j++)
                        if (amp[j] > MaxAmp || len[j] / (amp[j] * Math.PI) < Radius) return "tight";
                    return null;
                }
                double Total(double c, double w)
                {
                    Lobes(c, w, latEnd, len, amp, dlat);
                    double l = 2 * Calm;
                    for (int j = 0; j < m; j++) l += len[j] + _gap[j];
                    return l;
                }
                // the curliness that gives the stretch its length (more curl, longer path; closed form): one unit a tile on a
                // natural track, about 1.25 grid steps a unit on a strict one (refined on the staircase below)
                double maxA = 0;
                foreach (double a in _a) maxA = Math.Max(maxA, a);
                double cMax = MaxAmp / maxA;
                double CurlFor(double target)
                {
                    double lo = 0.5, hi = cMax;
                    for (int it = 0; it < 22; it++)
                    {
                        double c = (lo + hi) / 2, w = WidthFor(c);
                        if (double.IsNaN(w) || Total(c, w) > target) hi = c; else lo = c;
                    }
                    return (lo + hi) / 2;
                }
                double cc = CurlFor(strict ? (count - 1) / 1.25 : count - 1), ww = WidthFor(cc);
                if (double.IsNaN(ww)) return Fail("none");
                if (!strict && Math.Abs(Total(cc, ww) - (count - 1)) > 0.5) return Fail("length"); // this plan cannot curl that long
                if (strict)
                {
                    // the staircase's real steps per unit of curve on this plan, then the estimate again
                    Lobes(cc, ww, latEnd, len, amp, dlat);
                    var line0 = Line(up0, lat0, len, amp, dlat);
                    double ratio = (Staircase(line0).Count - 1) / Math.Max(1, Length(line0));
                    cc = CurlFor((count - 1) / ratio); ww = WidthFor(cc);
                    if (double.IsNaN(ww)) return Fail("none");
                }
                string why = Bounds(cc, ww);
                if (why != null) return Fail(why);
                List<P> pts;
                if (!strict)
                {
                    Lobes(cc, ww, latEnd, len, amp, dlat);
                    pts = Resample(Line(up0, lat0, len, amp, dlat), count, false);
                }
                else
                {
                    // the staircase's steps: bisection near the estimate
                    // (its corridors step in jumps: the nearest within StrictSlack tiles of the count will do)
                    double clo = cc - 0.15, chi = Math.Min(cMax, cc + 0.15);
                    pts = null; double bc = 0, bw = 0; int boff = int.MaxValue;
                    for (int it = 0; it < 20; it++)
                    {
                        double c = (clo + chi) / 2, w = WidthFor(c);
                        if (double.IsNaN(w)) { chi = c; continue; }
                        Lobes(c, w, latEnd, len, amp, dlat);
                        var stair = Staircase(Line(up0, lat0, len, amp, dlat));
                        int off = Math.Abs(stair.Count - count);
                        if (off < boff) { boff = off; pts = stair; bc = c; bw = w; }
                        if (off == 0) break;
                        if (stair.Count < count) clo = c; else chi = c;
                    }
                    if (pts == null || boff > StrictSlack) return Fail("steps");
                    cc = bc; ww = bw;
                    why = Bounds(cc, ww);
                    if (why != null) return Fail(why);
                }
                if (!strict && !Spaced(pts)) return Fail("spaced");
                if (strict && !Valid(new Track { Strict = true, Main = pts, Jump = new List<bool>(new bool[pts.Count]) })) return Fail("valid");
                return pts;
            }

            /// <summary>The curve in ground coordinates: calm, the lobes (with their straights), calm.</summary>
            private List<P> Line(double up0, double lat0, double[] len, double[] amp, double[] dlat)
            {
                const double ds = 0.05;
                var line = new List<P>();
                double up = up0, lat = lat0;
                line.Add(FromScreen(lat, up));
                void Run(double length, Func<double, double> heading)
                {
                    int k = Math.Max(1, (int)Math.Ceiling(length / ds));
                    double h = length / k;
                    for (int i = 0; i < k; i++)
                    {
                        double th = heading((i + 0.5) * h);
                        up += Math.Cos(th) * h; lat += Math.Sin(th) * h;
                        line.Add(FromScreen(lat, up));
                    }
                }
                Run(Calm, _ => 0);
                for (int j = 0; j < len.Length; j++)
                {
                    double l = len[j], a = amp[j] * Math.Sign(dlat[j]);
                    Run(l, s => a * Math.Sin(Math.PI * s / l));
                    if (_gap[j] > 0) Run(_gap[j], _ => 0);
                }
                Run(Calm, _ => 0);
                return line;
            }

            private static double Length(List<P> line)
            {
                double l = 0;
                for (int i = 1; i < line.Count; i++) l += (line[i] - line[i - 1]).Len;
                return l;
            }

            /// <summary>Two tiles more than six apart along the path keep <see cref="MinGap"/> (room between bends, for lanes).</summary>
            private static bool Spaced(List<P> pts)
            {
                for (int i = 0; i < pts.Count; i++)
                    for (int j = i + 7; j < pts.Count; j++)
                        if ((pts[i] - pts[j]).Len < MinGap) return false;
                return true;
            }
        }

        /// <summary>
        /// A curve traced on the grid: a 4-connected staircase that keeps along one axis until the curve is 2.5 cells off (a
        /// board game's corridors) and leaves and reaches its ends two cells straight along X (room for the big platforms).
        /// The ends are grid cells.
        /// </summary>
        private static List<P> Staircase(List<P> line)
        {
            var outPts = new List<P>();
            int cx = (int)Math.Round(line[0].X), cy = (int)Math.Round(line[0].Y);
            outPts.Add(new P(cx, cy));
            const double Slack = 2.5, Overshoot = 2;
            // when the curve is more than Slack off, a corridor along the axis it is further off, run until the curve lies
            // Overshoot behind it (legs of four or five cells, also where the curve runs across the grid's diagonal)
            void StepTo(double tx, double ty, double slack, double overshoot)
            {
                while (Math.Abs(tx - cx) > slack || Math.Abs(ty - cy) > slack)
                {
                    double dx = tx - cx, dy = ty - cy;
                    int ax = Math.Abs(dx) >= Math.Abs(dy) ? 0 : 1;
                    int sg = ax == 0 ? Math.Sign(dx) : Math.Sign(dy);
                    do
                    {
                        if (ax == 0) cx += sg; else cy += sg;
                        outPts.Add(new P(cx, cy));
                    }
                    while ((ax == 0 ? (tx - cx) : (ty - cy)) * sg > -overshoot);
                }
            }
            for (int k = 0; k < 2; k++) { cx++; outPts.Add(new P(cx, cy)); }
            var endQ = line[line.Count - 1];
            int ex = (int)Math.Round(endQ.X), ey = (int)Math.Round(endQ.Y);
            double endUp = ex + ey;
            // the last stretch never passes the end's line: the staircase then only climbs onto it
            foreach (var q in line)
            {
                double u = q.X + q.Y;
                if (u >= endUp - 3 && (q - endQ).Len < 4) break;
                bool near = u > endUp - 8 && (q - endQ).Len < 8;
                StepTo(near ? Math.Min(q.X, ex - 2) : q.X, q.Y, Slack, near ? 0 : Overshoot);
            }
            StepTo(ex - 2, ey, 0, 0);
            for (int k = 0; k < 2; k++) { cx++; outPts.Add(new P(cx, cy)); }
            return outPts;
        }

        public static Track Build(bool strict, bool closed, int steps, int forks, Rng rng)
        {
            Track t = strict
                ? closed ? StrictLoop(steps, rng) : StrictOpen(steps, rng)
                : closed ? NaturalLoop(steps, rng) : NaturalOpen(steps, rng);
            if (forks > 0) AddDetours(t, forks, rng);
            if (closed) StartOnStraight(t);
            return t;
        }

        /// <summary>
        /// An open track whose walk (the default path plus the splits' long ways) is longer than <paramref name="steps"/> ends
        /// sooner: its last points go (and a split that would end within four of the new end), a few short of the extra never
        /// more. A hop into a dropped point is no concern: the path simply stops before it.
        /// </summary>
        public static void TrimTo(Track t, int steps)
        {
            if (t.Closed) return;
            while (t.Main.Count - 1 + Excess(t) > steps && t.Main.Count > 24)
            {
                t.Main.RemoveAt(t.Main.Count - 1);
                t.Jump.RemoveAt(t.Jump.Count - 1);
                int n = t.Main.Count;
                t.Detours.RemoveAll(d => d.To > n - 5);
            }
        }

        /// <summary>Steps the splits' detours add over the default path (summed over all splits; a shorter detour subtracts).</summary>
        public static int Excess(Track t)
        {
            int e = 0;
            foreach (var d in t.Detours) e += Math.Max(0, d.Pts.Count - (d.To - d.From - 1)); // a shortcut's long way is the path itself
            return e;
        }

        // ---- validity -------------------------------------------------------------------------------------------------

        /// <summary>
        /// The hard rule of space over the whole track: two tiles (or a hop's empty cell) that crowd each other — strict: in
        /// touching cells, natural: closer than 1.3 — must be at most two steps apart on the board.
        /// </summary>
        public static bool Valid(Track t)
        {
            var pts = new List<P>();
            var adj = new List<List<int>>();
            int Node(P p) { pts.Add(p); adj.Add(new List<int>()); return pts.Count - 1; }
            void Link(int a, int b) { adj[a].Add(b); adj[b].Add(a); }
            int n = t.Main.Count;
            for (int i = 0; i < n; i++) Node(t.Main[i]);
            for (int i = 1; i < n; i++)
            {
                if (t.Jump.Count > i && t.Jump[i])
                {
                    int g = Node((t.Main[i - 1] + t.Main[i]) * 0.5); // the hop's empty cell stays clear
                    Link(i - 1, g); Link(g, i);
                }
                else Link(i - 1, i);
            }
            if (t.Closed && n > 2) Link(n - 1, 0);
            foreach (var d in t.Detours)
            {
                int prev = d.From;
                foreach (var p in d.Pts) { int k = Node(p); Link(prev, k); prev = k; }
                Link(prev, d.To);
            }
            return Crowding(pts, adj, t.Strict) == 0;
        }

        private static int Crowding(List<P> pts, List<List<int>> adj, bool strict)
        {
            int bad = 0;
            var grid = new Dictionary<long, List<int>>();
            long Key(int cx, int cy) => ((long)cx << 32) ^ (uint)cy;
            for (int i = 0; i < pts.Count; i++)
            {
                long k = Key((int)Math.Floor(pts[i].X / 2), (int)Math.Floor(pts[i].Y / 2));
                if (!grid.TryGetValue(k, out var l)) grid[k] = l = new List<int>();
                l.Add(i);
            }
            for (int i = 0; i < pts.Count; i++)
            {
                int cx = (int)Math.Floor(pts[i].X / 2), cy = (int)Math.Floor(pts[i].Y / 2);
                for (int ox = -1; ox <= 1; ox++)
                    for (int oy = -1; oy <= 1; oy++)
                    {
                        if (!grid.TryGetValue(Key(cx + ox, cy + oy), out var l)) continue;
                        foreach (int j in l)
                        {
                            if (j <= i) continue;
                            double dx = Math.Abs(pts[i].X - pts[j].X), dy = Math.Abs(pts[i].Y - pts[j].Y);
                            bool crowd = strict ? dx < 1.5 && dy < 1.5 : dx * dx + dy * dy < 1.3 * 1.3;
                            if (!crowd) continue;
                            if (Near(adj, i, j)) continue;
                            bad++;
                        }
                    }
            }
            return bad;
        }

        private static bool Near(List<List<int>> adj, int a, int b)
        {
            foreach (int c in adj[a])
            {
                if (c == b) return true;
                foreach (int d in adj[c]) if (d == b) return true;
            }
            return false;
        }

        // ---- strict, open ---------------------------------------------------------------------------------------------

        private const int StrictBand = 7; // |screen-right| in cells (x − y)

        private static Track StrictOpen(int steps, Rng rng)
        {
            var t = new Track { Strict = true };
            // the path so far as a node chain (tiles and hop cells, in order): a new node may touch only its last two
            var nodes = new List<P>();
            int x = 0, y = 0;
            t.Main.Add(new P(0, 0)); t.Jump.Add(false); nodes.Add(new P(0, 0));
            int up = rng.Range(0, 2); // the axis the path runs along now (0 +Y / 1 +X)
            int maxUp = 0;
            int last = -1, last2 = -1;
            // each accepted pattern leaves a mark; when nothing fits, the last patterns are taken back and tried anew
            var marks = new Stack<(int main, int nodes, int x, int y, int up, int maxUp)>();
            int backtracks = 0;
            while (t.Main.Count < steps + 1)
            {
                int left = steps + 1 - t.Main.Count;
                List<(int d, bool hop)> best = null;
                int bestKind = -1, bestUp = up;
                for (int attempt = 0; attempt < 24 && best == null; attempt++)
                {
                    int kind = PickKind(rng, StrictWeights, last, last2);
                    int u2 = up;
                    var moves = StrictMacro(kind, ref u2, rng, left);
                    if (moves == null || moves.Count == 0) continue;
                    if (moves.Count > left) moves.RemoveRange(left, moves.Count - left);
                    if (Fits(nodes, x, y, maxUp, moves)) { best = moves; bestKind = kind; bestUp = u2; }
                }
                if (best == null && marks.Count > 0 && backtracks < 120)
                {
                    backtracks++;
                    var m = marks.Pop();
                    t.Main.RemoveRange(m.main, t.Main.Count - m.main);
                    t.Jump.RemoveRange(m.main, t.Jump.Count - m.main);
                    nodes.RemoveRange(m.nodes, nodes.Count - m.nodes);
                    x = m.x; y = m.y; up = m.up; maxUp = m.maxUp;
                    last = last2 = -1;
                    continue;
                }
                if (best == null)
                {
                    // nothing fits: one plain step on whichever axis still has room
                    foreach (int d in new[] { up, 1 - up, Opp(up), Opp(1 - up) })
                    {
                        var one = new List<(int, bool)> { (d, false) };
                        if (Fits(nodes, x, y, maxUp, one)) { best = one; break; }
                    }
                    if (best == null) best = new List<(int, bool)> { (up, false) };
                    bestUp = up;
                }
                marks.Push((t.Main.Count, nodes.Count, x, y, up, maxUp));
                up = bestUp;
                foreach (var (d, hop) in best)
                {
                    if (hop) { x += DX[d]; y += DY[d]; nodes.Add(new P(x, y)); }
                    x += DX[d]; y += DY[d];
                    nodes.Add(new P(x, y));
                    t.Main.Add(new P(x, y));
                    t.Jump.Add(hop);
                    maxUp = Math.Max(maxUp, x + y);
                }
                last2 = last; last = bestKind;
            }
            return t;
        }

        // corridor, corridor with a hop, fine stairs, wide stairs, serpentine U-turn, corner
        private static readonly double[] StrictWeights = { 3, 1.5, 2, 2, 2, 2 };

        private static int PickKind(Rng rng, double[] weights, int last, int last2)
        {
            var w = (double[])weights.Clone();
            if (last >= 0 && last == last2) w[last] = 0; // never the same pattern three times running
            if (last >= 0) w[last] *= 0.4;
            int k = rng.PickWeighted(w);
            return k < 0 ? 0 : k;
        }

        private static List<(int d, bool hop)> StrictMacro(int kind, ref int up, Rng rng, int left)
        {
            var m = new List<(int, bool)>();
            int other = 1 - up;
            switch (kind)
            {
                case 0: // corridor along the current axis or a turn onto the other
                {
                    if (rng.Chance(0.5)) up = other;
                    int len = rng.Range(3, 7);
                    for (int i = 0; i < len; i++) m.Add((up, false));
                    break;
                }
                case 1: // corridor with a hop over an empty cell
                {
                    if (rng.Chance(0.5)) up = other;
                    int len = rng.Range(4, 7);
                    int at = rng.Range(1, len - 1);
                    for (int i = 0; i < len; i++) m.Add((up, i == at));
                    break;
                }
                case 2: // fine staircase: straight up the screen
                {
                    int len = rng.Range(4, 9);
                    int d = up;
                    for (int i = 0; i < len; i++) { m.Add((d, false)); d = 1 - d; }
                    up = 1 - d;
                    break;
                }
                case 3: // wide staircase: legs of two
                {
                    int legs = rng.Range(3, 6);
                    int d = up;
                    for (int i = 0; i < legs; i++) { m.Add((d, false)); m.Add((d, false)); d = 1 - d; }
                    up = 1 - d;
                    break;
                }
                case 4: // serpentine: out along one axis, over two (one empty row between), back, over two
                {
                    if (left < 10) return null;
                    int a = rng.Chance(0.5) ? up : other, b = 1 - a;
                    int k = rng.Range(3, 6);
                    for (int i = 0; i < k; i++) m.Add((a, false));
                    m.Add((b, false)); m.Add((b, false));
                    for (int i = 0; i < k; i++) m.Add((Opp(a), false));
                    m.Add((b, false)); m.Add((b, false));
                    up = b;
                    break;
                }
                default: // corner: a short leg each way
                {
                    int a = rng.Range(2, 4), b = rng.Range(2, 4);
                    for (int i = 0; i < a; i++) m.Add((up, false));
                    for (int i = 0; i < b; i++) m.Add((other, false));
                    up = other;
                    break;
                }
            }
            return m;
        }

        /// <summary>The moves stay in the band, never sink far below the highest point so far, and crowd no older tile.</summary>
        private static bool Fits(List<P> nodes, int x, int y, int maxUp, List<(int d, bool hop)> moves)
        {
            var added = new List<P>();
            int cx = x, cy = y;
            foreach (var (d, hop) in moves)
            {
                if (hop) { cx += DX[d]; cy += DY[d]; added.Add(new P(cx, cy)); }
                cx += DX[d]; cy += DY[d];
                added.Add(new P(cx, cy));
                if (Math.Abs(cx - cy) > StrictBand || cx + cy < maxUp - 6) return false;
            }
            int n = nodes.Count;
            for (int i = 0; i < added.Count; i++)
            {
                var a = added[i];
                // older nodes: everything but the two right behind this one in the chain
                for (int j = 0; j < n + i - 2; j++)
                {
                    var b = j < n ? nodes[j] : added[j - n];
                    if (Math.Abs(a.X - b.X) < 1.5 && Math.Abs(a.Y - b.Y) < 1.5) return false;
                }
            }
            return true;
        }

        // ---- strict, closed -------------------------------------------------------------------------------------------

        /// <summary>
        /// A closed board-game loop of <paramref name="n"/> tiles (n even): four staircase chains — up the right side (+X/+Y),
        /// across the top (+Y/−X), down the left (−X/−Y), across the bottom (−Y/+X) — each with its own leg pattern (fine
        /// stairs, wide stairs, corridors). Tall on the screen; the start (the campsite) is the bottom corner.
        /// </summary>
        private static Track StrictLoop(int n, Rng rng)
        {
            int half = n / 2;
            for (int attempt = 0; attempt < 40; attempt++)
            {
                // every +X move is undone by a −X move (same for Y): X + Y = n / 2. Tall on the screen: the right and left
                // chains take about 72% of each axis, the caps the rest (a lateral cell shows twice as wide as an up cell)
                double f = attempt < 15 ? 0.72 : attempt < 30 ? 0.62 : 0.55; // rounder when a tall one leaves no room in the middle
                int X = half / 2 + rng.Range(-1, 2), Y = half - X;
                if (X < 3 || Y < 3) continue;
                int Clamp1(int v, int max) => Math.Max(1, Math.Min(max - 1, v));
                int xr = Clamp1((int)Math.Round(X * f) + rng.Range(-1, 2), X), xb = X - xr;
                int xt = Clamp1((int)Math.Round(X * (1 - f)) + rng.Range(-1, 2), X), xl = X - xt;
                int yr = Clamp1((int)Math.Round(Y * f) + rng.Range(-1, 2), Y), yt = Y - yr;
                int yb = Clamp1((int)Math.Round(Y * (1 - f)) + rng.Range(-1, 2), Y), yl = Y - yb;
                var moves = new List<int>();
                Chain(moves, 1, 0, xr, yr, rng);   // right: +X / +Y
                Chain(moves, 0, 3, yt, xt, rng);   // top: +Y / −X
                Chain(moves, 3, 2, xl, yl, rng);   // left: −X / −Y
                Chain(moves, 2, 1, yb, xb, rng);   // bottom: −Y / +X
                if (moves.Count != n || !HasStraight(moves, 4)) continue; // a straight for the campsite's big platform (StartOnStraight)
                var t = FromMoves(moves);
                if (Valid(t) && MiddleFree(t)) return t;
            }
            // a plain rectangle always works
            int a = Math.Max(3, half / 2), b = Math.Max(3, half - a);
            var plain = new List<int>();
            for (int i = 0; i < a; i++) plain.Add(1);
            for (int i = 0; i < b; i++) plain.Add(0);
            for (int i = 0; i < a; i++) plain.Add(3);
            for (int i = 0; i < b; i++) plain.Add(2);
            return FromMoves(plain);
        }

        /// <summary>Whether a closed move list has <paramref name="len"/> moves in one direction in a row (round the end too).</summary>
        private static bool HasStraight(List<int> moves, int len)
        {
            int n = moves.Count;
            for (int i = 0; i < n; i++)
            {
                int k = 1;
                while (k < len && moves[(i + k) % n] == moves[i]) k++;
                if (k >= len) return true;
            }
            return false;
        }

        /// <summary>A staircase chain of <paramref name="na"/> moves along a and <paramref name="nb"/> along b, alternating legs.</summary>
        private static void Chain(List<int> moves, int a, int b, int na, int nb, Rng rng)
        {
            // leg pattern of this chain: 0 fine stairs (legs of 1), 1 wide stairs (2), 2 corridors (3–5), 3 mixed (1–4)
            int style = rng.Range(0, 4);
            bool startA = rng.Chance(0.5);
            int ra = na, rb = nb;
            bool onA = startA;
            int guard = 0;
            while ((ra > 0 || rb > 0) && guard++ < 200)
            {
                int rem = onA ? ra : rb;
                if (rem > 0)
                {
                    int leg = style == 0 ? 1 : style == 1 ? 2 : style == 2 ? rng.Range(3, 6) : rng.Range(1, 5);
                    // the other axis still needs legs: keep some of this one for them
                    leg = Math.Max(1, Math.Min(leg, rem));
                    for (int i = 0; i < leg; i++) moves.Add(onA ? a : b);
                    if (onA) ra -= leg; else rb -= leg;
                }
                onA = !onA;
            }
        }

        private static Track FromMoves(List<int> moves)
        {
            var t = new Track { Strict = true, Closed = true };
            int x = 0, y = 0;
            t.Main.Add(new P(0, 0)); t.Jump.Add(false);
            for (int i = 0; i < moves.Count - 1; i++)
            {
                x += DX[moves[i]]; y += DY[moves[i]];
                t.Main.Add(new P(x, y)); t.Jump.Add(false);
            }
            return t;
        }

        // ---- natural, open --------------------------------------------------------------------------------------------

        private const double NaturalBand = 6.5; // |screen-right| in units
        private const double LaneGap = 3.0;     // other parts of the track keep this far (room for a split's bowed lane)

        private static Track NaturalOpen(int steps, Rng rng)
        {
            var t = new Track { Strict = false };
            var pos = new P(0, 0);
            double th = Math.PI / 4 + (rng.NextDouble() - 0.5) * 0.6; // about screen-up
            t.Main.Add(pos); t.Jump.Add(false);
            double maxUp = 0;
            int last = -1, last2 = -1;
            var marks = new Stack<(int main, P pos, double th, double maxUp)>();
            int backtracks = 0;
            while (t.Main.Count < steps + 1)
            {
                int left = steps + 1 - t.Main.Count;
                List<double> best = null;
                int bestKind = -1;
                for (int attempt = 0; attempt < 30 && best == null; attempt++)
                {
                    int kind = PickKind(rng, NaturalWeights, last, last2);
                    var ks = NaturalMacro(kind, rng, th, Lat(pos), attempt > 14);
                    if (ks.Count > left) ks.RemoveRange(left, ks.Count - left);
                    if (Curve(t.Main, pos, th, ks, maxUp, out _, out _)) { best = ks; bestKind = kind; }
                }
                if (best == null && marks.Count > 0 && backtracks < 120)
                {
                    // nothing fits: take the last shape back and try anew
                    backtracks++;
                    var m = marks.Pop();
                    t.Main.RemoveRange(m.main, t.Main.Count - m.main);
                    t.Jump.RemoveRange(m.main, t.Jump.Count - m.main);
                    pos = m.pos; th = m.th; maxUp = m.maxUp;
                    last = last2 = -1;
                    continue;
                }
                if (best == null)
                {
                    // still nothing: the gentlest curve towards the middle and up, a step at a time
                    double bestScore = double.MaxValue;
                    foreach (double k in new[] { -0.45, -0.3, -0.15, 0.15, 0.3, 0.45 })
                    {
                        var one = new List<double> { k };
                        Curve(t.Main, pos, th, one, maxUp, out var p1, out double th1);
                        double dev = Math.Abs(Wrap(th1 - Math.PI / 4));
                        double crowd = 0;
                        for (int j = 0; j < t.Main.Count - 5; j++) { double d = (t.Main[j] - p1).Len; if (d < LaneGap) crowd += LaneGap - d; }
                        double score = crowd * 10 + dev + Math.Abs(Lat(p1)) * 0.2;
                        if (score < bestScore) { bestScore = score; best = one; }
                    }
                }
                marks.Push((t.Main.Count, pos, th, maxUp));
                Curve(t.Main, pos, th, best, maxUp, out pos, out th, t.Main);
                for (int q = 0; q < best.Count; q++) t.Jump.Add(false);
                foreach (var p in t.Main) maxUp = Math.Max(maxUp, Up(p));
                last2 = last; last = bestKind;
            }
            return t;
        }

        // sweep, bend, S-bend, wave, hairpin, curl
        private static readonly double[] NaturalWeights = { 3, 3, 3, 2, 2, 0.8 };

        /// <summary>Curvatures (radians per step) of one shape; the sign steers back to the middle / up when the path strays.</summary>
        private static List<double> NaturalMacro(int kind, Rng rng, double th, double lat, bool gentle)
        {
            var ks = new List<double>();
            double dev = Wrap(th - Math.PI / 4); // + = turned left of up
            // turn left (+) or right (−): back towards up / the middle when far off, else either way
            double sign = rng.Chance(0.5) ? 1 : -1;
            if (Math.Abs(dev) > 1.2 && rng.Chance(0.85)) sign = dev > 0 ? -1 : 1;
            else if (Math.Abs(lat) > 3.5 && rng.Chance(0.75)) sign = lat > 0 ? 1 : -1;
            double U(double a, double b) => a + rng.NextDouble() * (b - a);
            if (gentle) kind = 0;
            switch (kind)
            {
                case 0: { int n = rng.Range(5, 10); double k = sign * U(0.13, 0.24); for (int i = 0; i < n; i++) ks.Add(k); break; }
                case 1: { int n = rng.Range(3, 6); double k = sign * U(0.32, 0.46); for (int i = 0; i < n; i++) ks.Add(k); break; }
                case 2:
                {
                    int n1 = rng.Range(3, 6), n2 = rng.Range(3, 6);
                    double k1 = sign * U(0.24, 0.4), k2 = -sign * U(0.24, 0.4);
                    for (int i = 0; i < n1; i++) ks.Add(k1);
                    for (int i = 0; i < n2; i++) ks.Add(k2);
                    break;
                }
                case 3:
                {
                    int pieces = rng.Range(3, 5);
                    double s = sign;
                    for (int p = 0; p < pieces; p++) { int n = rng.Range(2, 4); double k = s * U(0.22, 0.34); for (int i = 0; i < n; i++) ks.Add(k); s = -s; }
                    break;
                }
                case 4: { double r = U(2.3, 2.9); int n = (int)Math.Round(Math.PI * r); for (int i = 0; i < n; i++) ks.Add(sign / r); break; }
                default: { double r = U(2.5, 3.0); int n = (int)Math.Round(1.5 * Math.PI * r); for (int i = 0; i < n; i++) ks.Add(sign / r); break; }
            }
            return ks;
        }

        /// <summary>
        /// Walks the curvatures from (pos, th) at unit steps; false when a point leaves the band, sinks far below the highest
        /// point so far, or comes within <see cref="LaneGap"/> of an older part of the track. Appends to <paramref name="into"/>.
        /// </summary>
        private static bool Curve(List<P> main, P pos, double th, List<double> ks, double maxUp, out P end, out double endTh, List<P> into = null)
        {
            bool ok = true;
            var added = new List<P>();
            foreach (double k in ks)
            {
                th += k / 2;
                pos = pos + new P(Math.Cos(th), Math.Sin(th));
                th += k / 2;
                added.Add(pos);
                if (Math.Abs(Lat(pos)) > NaturalBand || Up(pos) < maxUp - 4.5) ok = false;
            }
            if (ok)
            {
                int n = main.Count;
                for (int i = 0; i < added.Count && ok; i++)
                    for (int j = 0; j < n + i - 5 && ok; j++)
                    {
                        var b = j < n ? main[j] : added[j - n];
                        if ((added[i] - b).Len < LaneGap) ok = false;
                    }
            }
            if (into != null) into.AddRange(added);
            end = pos; endTh = th;
            return ok;
        }

        private static double Wrap(double a)
        {
            while (a > Math.PI) a -= 2 * Math.PI;
            while (a < -Math.PI) a += 2 * Math.PI;
            return a;
        }

        // ---- natural, closed ------------------------------------------------------------------------------------------

        /// <summary>
        /// A closed trail of <paramref name="n"/> tiles: an irregular rounded loop (radius with random 2-, 3- and 4-lobe waves),
        /// tall on the screen, scaled so the tiles sit one unit apart all round. The start (the campsite) is the lowest point.
        /// </summary>
        private static Track NaturalLoop(int n, Rng rng)
        {
            Track fallback = null;
            for (int attempt = 0; attempt < 16; attempt++)
            {
                double damp = attempt < 12 ? 1 : 0.4;
                double a2 = rng.NextDouble() * 0.16 * damp, a3 = rng.NextDouble() * 0.14 * damp, a4 = rng.NextDouble() * 0.08 * damp;
                double p2 = rng.NextDouble() * Math.PI * 2, p3 = rng.NextDouble() * Math.PI * 2, p4 = rng.NextDouble() * Math.PI * 2;
                // tall on the screen; rounder when a tall one leaves no room in the middle for the boss's platform
                double stretch = attempt < 6 ? 2.0 + rng.NextDouble() * 0.7 : attempt < 12 ? 1.5 + rng.NextDouble() * 0.4 : 1.15 + rng.NextDouble() * 0.25;
                bool ccw = rng.Chance(0.5);
                const int dense = 720;
                var line = new List<P>();
                for (int i = 0; i <= dense; i++)
                {
                    double f = (ccw ? 1 : -1) * 2 * Math.PI * i / dense - Math.PI / 2; // from the bottom
                    double r = 1 + a2 * Math.Cos(2 * f + p2) + a3 * Math.Cos(3 * f + p3) + a4 * Math.Cos(4 * f + p4);
                    line.Add(FromScreen(r * Math.Cos(f), r * Math.Sin(f) * stretch));
                }
                double len = 0;
                for (int i = 1; i < line.Count; i++) len += (line[i] - line[i - 1]).Len;
                double scale = n / len;
                for (int i = 0; i < line.Count; i++) line[i] = line[i] * scale;
                var pts = Resample(line, n, true);
                // start at the lowest point
                int low = 0;
                for (int i = 1; i < pts.Count; i++) if (Up(pts[i]) < Up(pts[low])) low = i;
                var t = new Track { Strict = false, Closed = true };
                for (int i = 0; i < n; i++) { t.Main.Add(pts[(low + i) % n] - pts[low]); t.Jump.Add(false); }
                fallback = fallback ?? t;
                bool smooth = true;
                for (int i = 0; i < n && smooth; i++) if ((t.Main[(i + 1) % n] - t.Main[i]).Len < 0.93) smooth = false;
                if (smooth && Valid(t) && LoopRoomy(t) && MiddleFree(t)) return t;
            }
            return fallback;
        }

        /// <summary>
        /// How far a closed loop's tiles keep from its middle (the boss's platform stands there): every tile, a miniboss slot's
        /// big reach included, leaves RunBoard.MinLoopPlatformRoom free round the centre.
        /// </summary>
        public static double LoopMiddleNeed => RunBoard.MinLoopPlatformRoom + RunBoard.Reach(true) + RunBoard.Padding;

        private static bool MiddleFree(Track t)
        {
            var c = new P(0, 0);
            foreach (var m in t.Main) c = c + m;
            c = c * (1.0 / t.Main.Count);
            foreach (var m in t.Main) if ((m - c).Len < LoopMiddleNeed) return false;
            return true;
        }

        /// <summary>Points of a closed loop more than five steps apart (both ways round) keep <see cref="LaneGap"/>.</summary>
        private static bool LoopRoomy(Track t)
        {
            int n = t.Main.Count;
            for (int i = 0; i < n; i++)
                for (int j = i + 6; j < n; j++)
                {
                    if (n - (j - i) <= 5) continue;
                    if ((t.Main[i] - t.Main[j]).Len < LaneGap) return false;
                }
            return true;
        }

        /// <summary>
        /// <paramref name="count"/> points evenly spaced along a polyline by arc length (closed: the first and last points of the
        /// line coincide and the result does not repeat the start; open: both ends included).
        /// </summary>
        private static List<P> Resample(List<P> line, int count, bool closed)
        {
            var acc = new double[line.Count];
            for (int i = 1; i < line.Count; i++) acc[i] = acc[i - 1] + (line[i] - line[i - 1]).Len;
            double total = acc[line.Count - 1];
            var res = new List<P>();
            int seg = 1;
            int div = closed ? count : count - 1;
            for (int k = 0; k < count; k++)
            {
                double want = div <= 0 ? 0 : total * k / div;
                while (seg < line.Count - 1 && acc[seg] < want) seg++;
                double span = acc[seg] - acc[seg - 1];
                double f = span < 1e-9 ? 0 : (want - acc[seg - 1]) / span;
                f = Math.Max(0, Math.Min(1, f));
                res.Add(line[seg - 1] + (line[seg] - line[seg - 1]) * f);
            }
            return res;
        }

        // ---- splits ---------------------------------------------------------------------------------------------------

        /// <summary>
        /// Adds up to <paramref name="forks"/> splits along the default path, spread out (a few steps between them, none at the
        /// start or right before the end). Strict: a box at a corner (the other arm turns first) or a bump along a straight (the
        /// other arm runs two cells out); natural: a lane bowing out to one side. Each candidate must keep the rules of space.
        /// </summary>
        private static void AddDetours(Track t, int forks, Rng rng)
        {
            int n = t.Main.Count;
            int lo = 2, hi = t.Closed ? n - 2 : n - 4;
            if (hi - lo < 6) return;
            // evenly spread targets with some jitter; each split of a drawn kind (owner 2026-12-05: "the pathways could be
            // shortcuts every now and then, it doesn't need to be the exact same length ... side pockets only is boring"):
            // a shortcut across a bend's neck, a long way swinging wide, or a pocket beside the path; the others if it fits none
            for (int f = 0; f < forks; f++)
            {
                double centre = lo + (hi - lo) * (f + 0.5) / forks;
                double roll = rng.NextDouble();
                var kinds = roll < 0.35 ? new[] { SplitKind.Shortcut, SplitKind.Long, SplitKind.Pocket }
                    : roll < 0.6 ? new[] { SplitKind.Long, SplitKind.Pocket, SplitKind.Shortcut }
                    : new[] { SplitKind.Pocket, SplitKind.Long, SplitKind.Shortcut };
                bool placed = false;
                foreach (var kind in kinds)
                {
                    int reach = kind == SplitKind.Shortcut ? 14 : 8;
                    var order = new List<int>();
                    for (int o = 0; o <= reach; o++) { order.Add((int)Math.Round(centre) + o); if (o > 0) order.Add((int)Math.Round(centre) - o); }
                    foreach (int from in order)
                    {
                        if (from < lo || from >= hi) continue;
                        foreach (var d in Candidates(t, from, kind, rng))
                        {
                            if (d.To > hi || Overlaps(t, d) || !InBand(t, d)) continue;
                            t.Detours.Add(d);
                            if ((kind == SplitKind.Shortcut ? ClearAcross(t, d) : Clear(t, d)) && LaneFits(t, d)) { placed = true; break; } // Valid(t), checked for the new lane only
                            t.Detours.RemoveAt(t.Detours.Count - 1);
                        }
                        if (placed) break;
                    }
                    if (placed) break;
                }
            }
            t.Detours.Sort((a, b) => a.From.CompareTo(b.From));
        }

        private enum SplitKind { Pocket, Long, Shortcut }

        private static bool InBand(Track t, Detour d)
        {
            foreach (var p in d.Pts) if (Math.Abs(p.X - p.Y) > t.MaxLateral) return false;
            return true;
        }

        /// <summary>A shortcut: its lane is at least this many tiles shorter than the stretch of path it skips.</summary>
        public const int ShortcutSaves = 8;
        /// <summary>A shortcut's lane holds at least this many tiles (its long way, the path, at least <see cref="MinArm"/>).</summary>
        public const int MinShortcut = 5;

        /// <summary>Whether a split's lane is a shortcut (shorter than the path it skips).</summary>
        public static bool IsShortcut(Detour d) => d.Pts.Count < d.To - d.From - 1;

        /// <summary>
        /// <see cref="Valid"/> for a track that was valid before <paramref name="d"/> joined it: a new lane only adds links (pairs
        /// of the old track never get worse), so only pairs with one of the lane's points are checked — the same crowding rule and
        /// the same "two links apart" exception, without rebuilding the whole graph per candidate.
        /// </summary>
        private static bool LaneFits(Track t, Detour d)
        {
            int n = t.Main.Count, m = d.Pts.Count;
            bool Crowd(P a, P b)
            {
                double dx = Math.Abs(a.X - b.X), dy = Math.Abs(a.Y - b.Y);
                return t.Strict ? dx < 1.5 && dy < 1.5 : dx * dx + dy * dy < 1.3 * 1.3;
            }
            int M(int i) => t.Closed ? ((i % n) + n) % n : i;
            for (int k = 0; k < m; k++)
            {
                // the main points within two links of lane point k (through the fork or the join)
                var near = new HashSet<int>();
                if (k == 0) { near.Add(M(d.From)); near.Add(M(d.From - 1)); near.Add(M(d.From + 1)); }
                if (k == 1) near.Add(M(d.From));
                if (k == m - 1) { near.Add(M(d.To)); near.Add(M(d.To - 1)); near.Add(M(d.To + 1)); }
                if (k == m - 2) near.Add(M(d.To));
                for (int i = 0; i < n; i++)
                    if (!near.Contains(i) && Crowd(d.Pts[k], t.Main[i])) return false;
                for (int j = k + 3; j < m; j++)
                    if (Crowd(d.Pts[k], d.Pts[j])) return false;
                foreach (var o in t.Detours)
                    if (o != d)
                        foreach (var q in o.Pts)
                            if (Crowd(d.Pts[k], q)) return false;
                // a hop's empty middle cell stays clear too
                for (int i = 1; i < n; i++)
                    if (t.Jump.Count > i && t.Jump[i] && Crowd(d.Pts[k], (t.Main[i - 1] + t.Main[i]) * 0.5)) return false;
            }
            return true;
        }

        /// <summary>Splits keep three steps between them.</summary>
        private static bool Overlaps(Track t, Detour d)
        {
            foreach (var o in t.Detours)
                if (d.From <= o.To + 3 && o.From <= d.To + 3) return true;
            return false;
        }

        /// <summary>A natural lane keeps 2 units from every part of the track outside its own stretch (and from other lanes).</summary>
        private static bool Clear(Track t, Detour d)
        {
            if (t.Strict) return true;
            int n = t.Main.Count;
            foreach (var p in d.Pts)
            {
                for (int i = 0; i < n; i++)
                {
                    if (i >= d.From - 2 && i <= d.To + 2) continue;
                    if ((t.Main[i] - p).Len < 2.0) return false;
                }
                foreach (var o in t.Detours)
                    if (o != d)
                        foreach (var q in o.Pts)
                            if ((q - p).Len < 2.0) return false;
            }
            return true;
        }

        /// <summary>
        /// A shortcut's lane keeps 2 units (natural) from every tile but the few at its two ends: it crosses open ground, the
        /// stretch it skips included.
        /// </summary>
        private static bool ClearAcross(Track t, Detour d)
        {
            int n = t.Main.Count;
            int M(int i) => t.Closed ? ((i % n) + n) % n : i;
            var skip = new HashSet<int>();
            for (int k = -2; k <= 2; k++) { skip.Add(M(d.From + k)); skip.Add(M(d.To + k)); }
            double gap = t.Strict ? 1.9 : 2.0;
            for (int k = 0; k < d.Pts.Count; k++)
            {
                var p = d.Pts[k];
                bool nearEnd = k < 2 || k >= d.Pts.Count - 2;
                for (int i = 0; i < n; i++)
                {
                    if (skip.Contains(i) && nearEnd) continue;
                    if (skip.Contains(i) && (t.Main[i] - p).Len >= 1.2) continue;
                    if (!skip.Contains(i) && (t.Main[i] - p).Len < gap) return false;
                    if (skip.Contains(i) && (t.Main[i] - p).Len < 1.2) return false;
                }
                foreach (var o in t.Detours)
                    if (o != d)
                        foreach (var q in o.Pts)
                            if ((q - p).Len < gap) return false;
            }
            return true;
        }

        /// <summary>
        /// Every side path holds more than 12 tiles (owner 2026-12-03: with short arms a roll's two targets both lay past the
        /// rejoin, "BEHIND the two paths").
        /// </summary>
        public const int MinArm = 13;

        /// <summary>
        /// On a loop a side path bows outward only (owner 2026-12-03: the loop's middle holds the boss's platform): each of its
        /// points lies further from the loop's centre than the nearest point of the loop itself.
        /// </summary>
        private static bool Outward(Track t, Detour d)
        {
            if (!t.Closed) return true;
            var c = new P(0, 0);
            foreach (var m in t.Main) c = c + m;
            c = c * (1.0 / t.Main.Count);
            foreach (var p in d.Pts)
            {
                P near = t.Main[0]; double best = double.MaxValue;
                foreach (var m in t.Main) { double dd = (m - p).Len; if (dd < best) { best = dd; near = m; } }
                if ((p - c).Len <= (near - c).Len) return false;
            }
            return true;
        }

        private static IEnumerable<Detour> Candidates(Track t, int from, SplitKind kind, Rng rng)
        {
            if (kind == SplitKind.Shortcut)
            {
                foreach (var d in Shortcuts(t, from, rng)) if (Outward(t, d)) yield return d;
                yield break;
            }
            bool wide = kind == SplitKind.Long;
            if (t.Strict)
            {
                foreach (var d in AllCandidates(t, from, wide, rng))
                    if (d.Pts.Count >= MinArm && Outward(t, d) && (!wide || d.Pts.Count >= d.To - d.From + 7)) yield return d;
                yield break;
            }
            // natural lanes are made one by one (each a resampled curve): the first that fits ends the search. A long way spans
            // few tiles and swings wide (twice the tiles or more), a pocket runs beside the path
            int[] spans = wide ? (rng.Chance(0.5) ? new[] { 7, 8, 6, 9 } : new[] { 8, 7, 9, 6 }) : rng.Chance(0.5) ? new[] { 12, 11, 13, 14 } : new[] { 11, 13, 12, 14 };
            double[] heights = wide ? new[] { 4.5, 5.5, 6.5 } : new[] { 2.2, 2.7 };
            foreach (int span in spans)
            {
                if (from + span >= t.Main.Count || Overlaps(t, new Detour { From = from, To = from + span })) continue; // before any curve is made
                foreach (double h0 in heights)
                    foreach (int side in rng.Chance(0.5) ? new[] { 1, -1 } : new[] { -1, 1 })
                    foreach (double angle in wide ? new[] { 80.0, 60.0 } : new[] { 55.0, 70.0 })
                    {
                        var bow = Bow(t, from, from + span, side, h0 + rng.NextDouble() * 0.2, angle);
                        if (bow != null && bow.Pts.Count >= MinArm && Outward(t, bow)) yield return bow;
                    }
            }
        }

        /// <summary>
        /// Shortcuts from Main[from]: a lane to a later point of the path that lies close across open ground (a bend's neck),
        /// at least <see cref="ShortcutSaves"/> tiles shorter than the stretch it skips (which holds <see cref="MinArm"/> or
        /// more). Natural: a gentle curve, tiles about one unit apart; strict: an L of grid cells (either corner).
        /// </summary>
        private static IEnumerable<Detour> Shortcuts(Track t, int from, Rng rng)
        {
            int n = t.Main.Count;
            var a = t.Main[from];
            var ends = new List<int>();
            // (two tiles to spare on the long way: a platform's room may take one or two of its tiles, RunBoard.MakeRoom)
            for (int j = from + Math.Max(MinArm + 3, MinShortcut + ShortcutSaves + 1); j < Math.Min(n, from + 45); j++)
            {
                // a lane is never shorter than the straight line: it saves enough only when the point lies that close
                double dist = (t.Main[j] - a).Len;
                if (dist >= 2.5 && dist + 1 <= j - from - 1 - ShortcutSaves && dist <= 16) ends.Add(j);
            }
            // the nearest across first (the biggest saving)
            ends.Sort((x, y) => (t.Main[x] - a).Len.CompareTo((t.Main[y] - a).Len));
            foreach (int j in ends)
            {
                var b = t.Main[j];
                double dist = (b - a).Len;
                if (dist > 16) break;
                int skipped = j - from - 1;
                if (t.Strict)
                {
                    int dx = (int)Math.Round(b.X - a.X), dy = (int)Math.Round(b.Y - a.Y);
                    int inner = Math.Abs(dx) + Math.Abs(dy) - 1;
                    if (inner < MinShortcut || inner > skipped - ShortcutSaves || dx == 0 || dy == 0) continue;
                    foreach (bool xFirst in rng.Chance(0.5) ? new[] { true, false } : new[] { false, true })
                    {
                        var d = new Detour { From = from, To = j };
                        int cx = (int)Math.Round(a.X), cy = (int)Math.Round(a.Y);
                        void Walk(int sx, int sy, int k) { for (int i = 0; i < k; i++) { cx += sx; cy += sy; d.Pts.Add(new P(cx, cy)); } }
                        if (xFirst) { Walk(Math.Sign(dx), 0, Math.Abs(dx)); Walk(0, Math.Sign(dy), Math.Abs(dy)); }
                        else { Walk(0, Math.Sign(dy), Math.Abs(dy)); Walk(Math.Sign(dx), 0, Math.Abs(dx)); }
                        d.Pts.RemoveAt(d.Pts.Count - 1); // the last cell is Main[j] itself
                        yield return d;
                    }
                    continue;
                }
                foreach (double bend in new[] { 0.0, 0.8, -0.8, 1.6, -1.6 })
                {
                    var d = Across(a, b, from, j, bend);
                    if (d == null || d.Pts.Count < MinShortcut || d.Pts.Count > skipped - ShortcutSaves) continue;
                    yield return d;
                }
            }
        }

        /// <summary>A natural lane straight across from <paramref name="a"/> to <paramref name="b"/>, bowed <paramref name="bend"/> units, tiles one unit apart.</summary>
        private static Detour Across(P a, P b, int i, int j, double bend)
        {
            var chord = b - a; double l = chord.Len;
            if (l < 2) return null;
            var nrm = new P(-chord.Y / l, chord.X / l);
            var line = new List<P>();
            for (int s = 0; s <= 40; s++) { double f = s / 40.0; line.Add(a + chord * f + nrm * (bend * 4 * f * (1 - f))); }
            double len = 0;
            for (int s = 1; s < line.Count; s++) len += (line[s] - line[s - 1]).Len;
            int inner = Math.Max(1, (int)Math.Round(len) - 1);
            var pts = Resample(line, inner + 2, false);
            var d = new Detour { From = i, To = j };
            for (int s = 1; s <= inner; s++) d.Pts.Add(pts[s]);
            // tiles about one unit apart, measured tile to tile (on a bend the chord is shorter than the arc)
            for (int s = 1; s < pts.Count; s++) { double c = (pts[s] - pts[s - 1]).Len; if (c < 0.93 || c > 1.3) return null; }
            return d;
        }

        private static IEnumerable<Detour> AllCandidates(Track t, int from, bool wide, Rng rng)
        {
            var list = new List<Detour>();
            if (t.Strict)
            {
                int n = t.Main.Count;
                int Dir(int i) // the move into Main[i]
                {
                    var d = t.Main[i] - t.Main[i - 1];
                    return d.X > 0.5 ? 1 : d.X < -0.5 ? 3 : d.Y > 0.5 ? 0 : 2;
                }
                bool Hop(int i) => t.Jump.Count > i && t.Jump[i];
                // straight run from `from`: k moves along one heading
                int a = from + 1 < n ? Dir(from + 1) : -1;
                int k = 0;
                while (from + k + 1 < n && Dir(from + k + 1) == a && !Hop(from + k + 1)) k++;
                // bump: the other arm runs 2..4 cells out to either side along 3..10 moves of the straight
                // (a long way: 5..7 cells out along 3..6 moves, three times the tiles or so)
                for (int len = Math.Min(k, wide ? 6 : 10); len >= 3; len--)
                    for (int outN = wide ? 5 : 2; outN <= (wide ? 7 : 4); outN++)
                        foreach (int side in rng.Chance(0.5) ? new[] { 1, 3 } : new[] { 3, 1 })
                        {
                            int p = (a + side) & 3;
                            var d = new Detour { From = from, To = from + len };
                            var o = t.Main[from];
                            var pp = new P(DX[p], DY[p]); var aa = new P(DX[a], DY[a]);
                            for (int u = 1; u <= outN; u++) d.Pts.Add(o + pp * u);
                            for (int i = 1; i <= len; i++) d.Pts.Add(o + pp * outN + aa * i);
                            for (int u = outN - 1; u >= 1; u--) d.Pts.Add(o + pp * u + aa * len);
                            list.Add(d);
                        }
                // box: a corner after k1 moves along a then k2 along b; the other arm takes b first
                if (k >= 2 && !wide)
                    for (int k1 = Math.Min(k, 8); k1 >= 2; k1--)
                    {
                        int c = from + k1;
                        if (c + 2 >= n) continue;
                        int b = Dir(c + 1);
                        if (b == a || b == Opp(a)) continue;
                        int k2 = 0;
                        while (c + k2 + 1 < n && Dir(c + k2 + 1) == b && !Hop(c + k2 + 1) && k2 < 8) k2++;
                        if (k2 < 2) continue;
                        var d = new Detour { From = from, To = c + k2 };
                        var o = t.Main[from];
                        var aa = new P(DX[a], DY[a]); var bb = new P(DX[b], DY[b]);
                        for (int j = 1; j <= k2; j++) d.Pts.Add(o + bb * j);
                        for (int i = 1; i < k1; i++) d.Pts.Add(o + bb * k2 + aa * i);
                        list.Add(d);
                    }
            }
            return list;
        }

        /// <summary>
        /// A natural lane from Main[i] to Main[j] bowing about <paramref name="h"/> units out to one side, tiles one unit apart:
        /// a smooth curve (cubic Bézier, owner 2026-12-05: smooth, no kinks) leaving the path turned <paramref name="angle"/>
        /// degrees outward and coming back in the same way.
        /// </summary>
        private static Detour Bow(Track t, int i, int j, int side, double h, double angle = 65)
        {
            int n = t.Main.Count;
            P Tan(int k)
            {
                var d = t.Main[Math.Min(n - 1, k + 1)] - t.Main[Math.Max(0, k - 1)];
                double l = d.Len;
                return l < 1e-9 ? new P(1, 0) : d * (1 / l);
            }
            P Nrm(P tan) => new P(-tan.Y * side, tan.X * side);
            double a = angle * Math.PI / 180, ca = Math.Cos(a), sa = Math.Sin(a);
            P t0 = Tan(i), t3 = Tan(j);
            var leave = t0 * ca + Nrm(t0) * sa;
            var arrive = t3 * ca - Nrm(t3) * sa;
            double k = h / (0.75 * sa);
            P p0 = t.Main[i], p3 = t.Main[j], p1 = p0 + leave * k, p2 = p3 - arrive * k;
            var line = new List<P>();
            for (int s = 0; s <= 80; s++)
            {
                double f = s / 80.0, g = 1 - f;
                line.Add(p0 * (g * g * g) + p1 * (3 * g * g * f) + p2 * (3 * g * f * f) + p3 * (f * f * f));
            }
            double len = 0;
            for (int s = 1; s < line.Count; s++) len += (line[s] - line[s - 1]).Len;
            int inner = Math.Max(1, (int)Math.Floor(len) - 1);
            var pts = Resample(line, inner + 2, false);
            var d = new Detour { From = i, To = j };
            for (int s = 1; s <= inner; s++) d.Pts.Add(pts[s]);
            // tiles about one unit apart, measured tile to tile (on a bend the chord is shorter than the arc)
            for (int s = 1; s < pts.Count; s++) { double c = (pts[s] - pts[s - 1]).Len; if (c < 0.93 || c > 1.3) return null; }
            return d;
        }
    }
}
