using System.Collections.Generic;
using UnityEngine;

namespace RogueStars.Client.World.Terrain
{
    /// <summary>
    /// The floating biomes' pipework as real meshes (owner 2026-12-05: "the rigs need to be more complex, multi layered with
    /// actual pipes (meshes)"; loose pipe sprites never worked: pipes must be attached). Every pipe runs square with the tiles'
    /// grid (<see cref="PlanetSurfaceGen.GridUV"/>) and is fixed at both ends: bundles along an island's edge that dive into
    /// its deck, risers up a storey's wall that turn onto its roof and end in a vent, belts round a storey, links between two
    /// storeys of one island, bundles bridging the gas to the next island, and the rig tower's risers and rings. Steel with
    /// painted flanges at every joint and every few units. Built in strip coordinates (t, h, s) as one more ground chunk, so
    /// the terrain shader bends, lights and shadows it like the ground (its paint flag: uv4.y). Pure: worker thread.
    /// </summary>
    public static class PlanetPipes
    {
        private const int Sides = 8;
        private const float Steel = 1, Band = 2;

        private sealed class Builder
        {
            public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>();
            public readonly List<float> Paint = new List<float>();
            public readonly List<Color> Mask = new List<Color>();
            public readonly List<Vector2> BedTone = new List<Vector2>();
            public readonly List<int> T = new List<int>();

            private void Vert(Vector3 g, Vector3 n, float paint, Color mask, Vector2 bedTone)
            {
                V.Add(Strip(g)); N.Add((Strip(n) - Strip(Vector3.zero)).normalized); Paint.Add(paint); Mask.Add(mask); BedTone.Add(bedTone);
            }

            /// <summary>
            /// A box (grid frame: rect in u / v, from bottom to top), its faces cut into ≤ 1 unit squares so they follow the
            /// planet's curve when the shader bends them. Owner 2026-12-05: crisp walls and decks instead of the height grid's
            /// sawtooth at 45°. The top: plating (or the deck's grating with <paramref name="bed"/>); the walls: cliffs.
            /// </summary>
            public void Box(Rect r, float bottom, float top, bool bed, float tone)
            {
                int nx = Mathf.Max(1, Mathf.CeilToInt(r.width)), nz = Mathf.Max(1, Mathf.CeilToInt(r.height));
                var topMask = new Color(0, 0, 1, 0.2f); var wallMask = new Color(0, 1, 0, 0);
                var bt = new Vector2(bed ? 1 : 0, tone);
                int b0 = V.Count;
                for (int j = 0; j <= nz; j++)
                    for (int i = 0; i <= nx; i++)
                        Vert(new Vector3(r.xMin + r.width * i / nx, top, r.yMin + r.height * j / nz), Vector3.up, 0, topMask, bt);
                for (int j = 0; j < nz; j++)
                    for (int i = 0; i < nx; i++)
                    {
                        int a = b0 + j * (nx + 1) + i, b = a + 1, c = a + nx + 1, d = c + 1;
                        T.Add(a); T.Add(c); T.Add(b); T.Add(b); T.Add(c); T.Add(d);
                    }
                void Wall(Vector3 from, Vector3 to, Vector3 n)
                {
                    int m = Mathf.Max(1, Mathf.CeilToInt((to - from).magnitude)), w0 = V.Count;
                    for (int i = 0; i <= m; i++)
                    {
                        var q = Vector3.Lerp(from, to, i / (float)m);
                        Vert(new Vector3(q.x, top, q.z), n, 0, wallMask, new Vector2(0, tone));
                        Vert(new Vector3(q.x, bottom, q.z), n, 0, wallMask, new Vector2(0, tone));
                    }
                    for (int i = 0; i < m; i++)
                    {
                        int a = w0 + i * 2;
                        T.Add(a); T.Add(a + 2); T.Add(a + 1); T.Add(a + 1); T.Add(a + 2); T.Add(a + 3);
                    }
                }
                Vector3 P(float u, float v) => new Vector3(u, 0, v);
                Wall(P(r.xMin, r.yMin), P(r.xMax, r.yMin), Vector3.back);
                Wall(P(r.xMax, r.yMin), P(r.xMax, r.yMax), Vector3.right);
                Wall(P(r.xMax, r.yMax), P(r.xMin, r.yMax), Vector3.forward);
                Wall(P(r.xMin, r.yMax), P(r.xMin, r.yMin), Vector3.left);
            }

            // grid frame (u, h, v) → strip (t, h, s)
            private static Vector3 Strip(Vector3 g) { var st = PlanetSurfaceGen.FromGridUV(g.x, g.z); return new Vector3(st.y, g.y, st.x); }

            /// <summary>A straight tube from a to b (grid frame: x = u, y = height, z = v).</summary>
            public void Tube(Vector3 a, Vector3 b, float r, float paint)
            {
                var d = b - a; float len = d.magnitude;
                if (len < 1e-4f) return;
                if (len > 1.5f) // short pieces follow the planet's curve when bent
                {
                    int m = Mathf.CeilToInt(len / 1.5f);
                    for (int i = 0; i < m; i++) Tube(Vector3.Lerp(a, b, i / (float)m), Vector3.Lerp(a, b, (i + 1) / (float)m), r, paint);
                    return;
                }
                d /= len;
                var p1 = Vector3.Cross(d, Mathf.Abs(d.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                var p2 = Vector3.Cross(d, p1);
                int b0 = V.Count;
                for (int i = 0; i <= Sides; i++)
                {
                    float ang = i * Mathf.PI * 2 / Sides;
                    var n = p1 * Mathf.Cos(ang) + p2 * Mathf.Sin(ang);
                    foreach (var c in new[] { a, b })
                    {
                        Vert(c + n * r, n, paint, new Color(0, 0, 0, 0), new Vector2(0, 0.5f));
                    }
                }
                for (int i = 0; i < Sides; i++)
                {
                    int k = b0 + i * 2;
                    T.Add(k); T.Add(k + 2); T.Add(k + 1); // outward (Unity's clockwise front faces)
                    T.Add(k + 1); T.Add(k + 2); T.Add(k + 3);
                }
            }

            /// <summary>A painted flange round the pipe at p, along its direction d.</summary>
            public void Flange(Vector3 p, Vector3 d, float r)
            {
                d = d.normalized;
                Tube(p - d * r * 0.45f, p + d * r * 0.45f, r * 1.45f, Band);
            }

            /// <summary>A pipe along the points (each step square with the grid): tubes, a flange at every joint, the ends and every ~2.4 units.</summary>
            public void Run(IList<Vector3> pts, float r)
            {
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    var a = pts[i]; var b = pts[i + 1]; var d = b - a;
                    Tube(a, b, r, Steel);
                    Flange(a, d, r);
                    int n = Mathf.FloorToInt(d.magnitude / 2.4f);
                    for (int k = 1; k <= n; k++) Flange(Vector3.Lerp(a, b, k / (n + 1f)), d, r);
                    if (i + 2 == pts.Count) Flange(b, d, r);
                }
            }

            public PlanetSurfaceGen.ChunkData Chunk()
            {
                int n = V.Count;
                if (n == 0) return null;
                var c = new PlanetSurfaceGen.ChunkData
                {
                    Vertices = V.ToArray(), Normals = N.ToArray(), Uv = new Vector2[n], Uv2 = new Vector2[n], Uv3 = new Vector2[n], Uv4 = new Vector2[n],
                    Colors = new Color[n], Triangles = T.ToArray(), Step = 0,
                };
                for (int i = 0; i < n; i++)
                {
                    c.Uv[i] = new Vector2(V[i].z, V[i].x) / 4;
                    c.Uv2[i] = new Vector2(1, 0);      // no occlusion, no glow
                    c.Uv3[i] = BedTone[i];             // the deck's grating, the zone's tone
                    c.Uv4[i] = new Vector2(0, Paint[i]);
                    c.Colors[i] = Mask[i];
                }
                return c;
            }
        }

        internal static PlanetSurfaceGen.ChunkData Build(PlanetSurfaceGen.Field f, int seed)
        {
            var z = f.Zones; var spec = f.Spec;
            if (z?.Rects == null || f.Deck == null) return null;
            var rng = new System.Random(seed ^ 0x51BE);
            float R(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
            var bld = new Builder();
            float bed = spec.BedHeight, gap = PlanetSurfaceGen.Field.IslandGap;
            float clear = spec.DeckHalfWidth + 0.5f;
            bool Free(Vector3 g) { var st = PlanetSurfaceGen.FromGridUV(g.x, g.z); return f.Deck.At(st.x, st.y) > clear; }
            bool AllFree(IList<Vector3> pts)
            {
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    int n = Mathf.Max(1, Mathf.CeilToInt((pts[i + 1] - pts[i]).magnitude / 0.4f));
                    for (int k = 0; k <= n; k++) if (!Free(Vector3.Lerp(pts[i], pts[i + 1], k / (float)n))) return false;
                }
                return true;
            }
            bool InStorey(Vector3 g, float margin)
            {
                foreach (var b in f.Blocks)
                    if (Mathf.Abs(g.x - b.C.x) < b.Half.x + margin && Mathf.Abs(g.z - b.C.y) < b.Half.y + margin && g.y < b.Top + 0.2f) return true;
                return false;
            }
            void Bundle(Vector3 a, Vector3 b, Vector3 side, int count, float r, bool diveA, bool diveB)
            {
                for (int k = 0; k < count; k++)
                {
                    var off = side * (k - (count - 1) * 0.5f) * (r * 2.6f);
                    var pts = new List<Vector3>();
                    if (diveA) pts.Add(a + off + Vector3.down * (a.y - bed + 0.05f));
                    pts.Add(a + off); pts.Add(b + off);
                    if (diveB) pts.Add(b + off + Vector3.down * (b.y - bed + 0.05f));
                    if (AllFree(pts)) bld.Run(pts, r);
                }
            }

            var islands = new List<(int Id, Rect Solid)>();
            foreach (var p in z.Patches)
            {
                if (p.Id == 0 || !PlanetSurfaceGen.Field.IsIsland(p.Type)) continue;
                var r = z.Rects[p.Id];
                islands.Add((p.Id, Rect.MinMaxRect(r.xMin + gap, r.yMin + gap, r.xMax - gap, r.yMax - gap)));
            }

            // the structures as crisp boxes: each island, the path's deck square round every tile (a hair above the islands it
            // crosses), every floor, the rig tower's levels; walls reach well into the gas
            float deep = spec.SeaLevel - 1.6f;
            foreach (var (id, a) in islands)
            {
                var cst = PlanetSurfaceGen.FromGridUV(a.center.x, a.center.y);
                bld.Box(a, deep, bed, false, f.Fields != null ? f.Fields.Tone(cst.x, cst.y) : 0.5f);
            }
            foreach (var t in f.Tiles)
            {
                var g = PlanetSurfaceGen.GridUV(t.x, t.y); float hw = spec.DeckHalfWidth;
                bld.Box(new Rect(g.x - hw, g.y - hw, 2 * hw, 2 * hw), deep, bed + 0.03f, true, 0.5f);
            }
            foreach (var b in f.Blocks)
            {
                var cst = PlanetSurfaceGen.FromGridUV(b.C.x, b.C.y);
                bld.Box(new Rect(b.C - b.Half, b.Half * 2), bed - 0.1f, b.Top, false, f.Fields != null ? f.Fields.Tone(cst.x, cst.y) : 0.5f);
            }
            foreach (var l in f.Landmarks)
            {
                var c = PlanetSurfaceGen.GridUV(l.S, l.T);
                foreach (var lv in PlanetSurfaceGen.Field.TowerLevels)
                {
                    float hf = l.Radius * 0.45f * lv.x;
                    if (hf > 0.3f) bld.Box(new Rect(c.x - hf, c.y - hf, 2 * hf, 2 * hf), deep, l.Height * 0.55f * lv.y, false, 0.4f);
                }
            }

            foreach (var (id, a) in islands)
            {
                // edge bundles: along one or two of the island's sides, diving into the deck at both ends
                int sides = rng.Next(2, 4);
                for (int k = 0; k < sides; k++)
                {
                    int side = rng.Next(4);
                    float h = bed + 0.2f, inset = 0.5f;
                    Vector3 p0, p1, inward;
                    switch (side)
                    {
                        case 0: p0 = new Vector3(a.xMin + 0.8f, h, a.yMin + inset); p1 = new Vector3(a.xMax - 0.8f, h, a.yMin + inset); inward = Vector3.forward; break;
                        case 1: p0 = new Vector3(a.xMin + 0.8f, h, a.yMax - inset); p1 = new Vector3(a.xMax - 0.8f, h, a.yMax - inset); inward = Vector3.back; break;
                        case 2: p0 = new Vector3(a.xMin + inset, h, a.yMin + 0.8f); p1 = new Vector3(a.xMin + inset, h, a.yMax - 0.8f); inward = Vector3.right; break;
                        default: p0 = new Vector3(a.xMax - inset, h, a.yMin + 0.8f); p1 = new Vector3(a.xMax - inset, h, a.yMax - 0.8f); inward = Vector3.left; break;
                    }
                    // cut where the path's deck or a storey is in the way: the clear stretches longer than 2.5
                    var dir = (p1 - p0).normalized; float len = (p1 - p0).magnitude, run0 = -1;
                    for (float x = 0; x <= len + 0.25f; x += 0.25f)
                    {
                        var q = p0 + dir * Mathf.Min(x, len);
                        bool ok = x <= len && Free(q + inward * 0.6f) && Free(q) && !InStorey(q + inward * 0.5f, 0.35f);
                        if (ok && run0 < 0) run0 = x;
                        if (!ok && run0 >= 0)
                        {
                            if (x - 0.25f - run0 > 2.5f) Bundle(p0 + dir * run0, p0 + dir * (x - 0.25f), inward, rng.Next(2, 4), R(0.17f, 0.24f), true, true);
                            run0 = -1;
                        }
                    }
                }
            }

            // storeys: a riser up one wall onto the roof ending in a vent, a belt along another wall
            foreach (var b in f.Blocks)
            {
                var c = b.C; var hf = b.Half;
                float baseH = bed;
                foreach (var o in f.Blocks) // standing on another storey: its roof is the base
                    if (o.Top < b.Top && Mathf.Abs(c.x - o.C.x) < o.Half.x && Mathf.Abs(c.y - o.C.y) < o.Half.y) baseH = Mathf.Max(baseH, o.Top);
                int wall = rng.Next(4);
                Vector3 Out(int w) => w == 0 ? Vector3.back : w == 1 ? Vector3.forward : w == 2 ? Vector3.left : Vector3.right;
                Vector3 WallMid(int w, float h) => w == 0 ? new Vector3(c.x, h, c.y - hf.y) : w == 1 ? new Vector3(c.x, h, c.y + hf.y) : w == 2 ? new Vector3(c.x - hf.x, h, c.y) : new Vector3(c.x + hf.x, h, c.y);
                {
                    float along = R(-0.6f, 0.6f);
                    var o = Out(wall); var t = new Vector3(o.z, 0, -o.x); // along the wall
                    float span = wall < 2 ? hf.x : hf.y;
                    var foot = WallMid(wall, baseH) + o * 0.28f + t * along * span;
                    var pts = new List<Vector3> { foot, new Vector3(foot.x, b.Top + 0.3f, foot.z) };
                    var roof = pts[1] - o * Mathf.Min(1.6f, (wall < 2 ? hf.y : hf.x) * 0.8f);
                    pts.Add(roof); pts.Add(roof + Vector3.up * R(1.2f, 2.2f)); // its vent stands up into the air
                    if (AllFree(pts)) bld.Run(pts, R(0.2f, 0.28f));
                }
                {
                    int w2 = (wall + 1 + rng.Next(3)) % 4;
                    var o = Out(w2); var t = new Vector3(o.z, 0, -o.x);
                    float span = (w2 < 2 ? hf.x : hf.y) - 0.35f, h = baseH + (b.Top - baseH) * R(0.35f, 0.65f);
                    var mid = WallMid(w2, h) + o * 0.22f;
                    var pts = new List<Vector3> { mid - t * span - o * 0.22f, mid - t * span, mid + t * span, mid + t * span - o * 0.22f };
                    if (AllFree(pts)) bld.Run(pts, R(0.13f, 0.18f));
                }
            }

            // stacks into the air (owner 2026-12-05: "more pipes should stick up into the air"): on every top roof 1–3
            // chimneys, on open deck now and then a tall one; flanged, a wide cap on top
            void Stack(Vector3 foot, float height, float r)
            {
                var top = foot + Vector3.up * height;
                bld.Run(new List<Vector3> { foot, top }, r);
                bld.Tube(top, top + Vector3.up * r * 0.9f, r * 1.7f, Band);
            }
            foreach (var b in f.Blocks)
            {
                bool covered = false;
                foreach (var o in f.Blocks)
                    if (o.Top > b.Top && Mathf.Abs(o.C.x - b.C.x) < b.Half.x && Mathf.Abs(o.C.y - b.C.y) < b.Half.y) { covered = true; break; }
                int n = covered ? rng.Next(0, 2) : rng.Next(1, 4);
                for (int k = 0; k < n; k++)
                {
                    var foot = new Vector3(b.C.x + R(-0.7f, 0.7f) * b.Half.x, b.Top, b.C.y + R(-0.7f, 0.7f) * b.Half.y);
                    if (InStorey(foot + Vector3.up * 0.05f, 0.25f) && covered) continue;
                    if (Free(foot)) Stack(foot, R(1.6f, 3.6f), R(0.18f, 0.32f));
                }
            }
            foreach (var (id, a) in islands)
            {
                int n = rng.Next(0, 3);
                for (int k = 0; k < n; k++)
                {
                    var foot = new Vector3(R(a.xMin + 1, a.xMax - 1), bed, R(a.yMin + 1, a.yMax - 1));
                    if (Free(foot) && Free(foot + Vector3.right) && Free(foot + Vector3.left) && !InStorey(foot, 0.6f)) Stack(foot, R(2.5f, 5f), R(0.25f, 0.4f));
                }
            }

            // links between two storeys of one island: out of one wall, square across the deck, into the other
            for (int i = 0; i < f.Blocks.Count; i++)
                for (int j = i + 1; j < f.Blocks.Count; j++)
                {
                    var A = f.Blocks[i]; var B = f.Blocks[j];
                    if (z.RectAt(PlanetSurfaceGen.FromGridUV(A.C.x, A.C.y).x, PlanetSurfaceGen.FromGridUV(A.C.x, A.C.y).y) != z.RectAt(PlanetSurfaceGen.FromGridUV(B.C.x, B.C.y).x, PlanetSurfaceGen.FromGridUV(B.C.x, B.C.y).y)) continue;
                    if (rng.Next(3) == 0) continue;
                    float h = bed + 0.55f;
                    if (A.Top < h + 0.3f || B.Top < h + 0.3f) continue;
                    // leave A towards B along u, turn along v into B
                    float su = Mathf.Sign(B.C.x - A.C.x), sv = Mathf.Sign(B.C.y - A.C.y);
                    var a0 = new Vector3(A.C.x + su * A.Half.x, h, A.C.y);
                    var corner = new Vector3(B.C.x, h, A.C.y);
                    var b0 = new Vector3(B.C.x, h, B.C.y - sv * B.Half.y);
                    if (Mathf.Abs(B.C.x - A.C.x) < A.Half.x + 0.6f || Mathf.Abs(B.C.y - A.C.y) < B.Half.y + 0.6f) continue;
                    var pts = new List<Vector3> { a0, corner, b0 };
                    bool hits = false;
                    for (float x = 0.4f; x < 1; x += 0.05f)
                    {
                        var q = x < 0.5f ? Vector3.Lerp(a0, corner, x * 2) : Vector3.Lerp(corner, b0, x * 2 - 1);
                        if (InStorey(q, 0.15f) && (q - a0).magnitude > 0.5f && (q - b0).magnitude > 0.5f) { hits = true; break; }
                    }
                    if (!hits && AllFree(pts)) { bld.Run(pts, 0.22f); bld.Run(new List<Vector3> { a0 + Vector3.up * 0.5f, corner + Vector3.up * 0.5f, b0 + Vector3.up * 0.5f }, 0.15f); }
                }

            // bridges: bundles across the gas to the neighbouring island, fixed in both decks
            for (int i = 0; i < islands.Count; i++)
                for (int j = 0; j < islands.Count; j++)
                {
                    if (i == j) continue;
                    var a = islands[i].Solid; var b = islands[j].Solid;
                    float lo, hi; Vector3 from, to, side;
                    if (Mathf.Abs(b.xMin - a.xMax - 2 * gap) < 0.05f && (lo = Mathf.Max(a.yMin, b.yMin) + 1.5f) < (hi = Mathf.Min(a.yMax, b.yMax) - 1.5f))
                    {
                        float v = R(lo, hi); from = new Vector3(a.xMax - 1.2f, bed + 0.3f, v); to = new Vector3(b.xMin + 1.2f, bed + 0.3f, v); side = Vector3.forward;
                    }
                    else if (Mathf.Abs(b.yMin - a.yMax - 2 * gap) < 0.05f && (lo = Mathf.Max(a.xMin, b.xMin) + 1.5f) < (hi = Mathf.Min(a.xMax, b.xMax) - 1.5f))
                    {
                        float u = R(lo, hi); from = new Vector3(u, bed + 0.3f, a.yMax - 1.2f); to = new Vector3(u, bed + 0.3f, b.yMin + 1.2f); side = Vector3.right;
                    }
                    else continue;
                    if (rng.Next(4) == 0) continue;
                    Bundle(from, to, side, rng.Next(2, 4), R(0.18f, 0.25f), true, true);
                }

            // the rig tower: risers up every level's walls onto its roof, a belt round each level
            foreach (var l in f.Landmarks)
            {
                var c = PlanetSurfaceGen.GridUV(l.S, l.T);
                float half0 = l.Radius * 0.45f, H = l.Height * 0.55f, below = bed;
                var levels = PlanetSurfaceGen.Field.TowerLevels;
                for (int k = 0; k < levels.Length; k++)
                {
                    float hf = half0 * levels[k].x, top = H * levels[k].y;
                    if (hf < 0.8f) continue;
                    for (int w = 0; w < 4; w++)
                    {
                        var o = w == 0 ? Vector3.back : w == 1 ? Vector3.forward : w == 2 ? Vector3.left : Vector3.right;
                        var t = new Vector3(o.z, 0, -o.x);
                        var wallMid = new Vector3(c.x, 0, c.y) + o * hf;
                        foreach (float along in new[] { -0.45f, 0.35f })
                        {
                            var foot = wallMid + o * 0.3f + t * along * hf; foot.y = below;
                            var up = new Vector3(foot.x, top + 0.35f, foot.z);
                            var roof = up - o * Mathf.Min(1.2f, hf * 0.3f);
                            bld.Run(new List<Vector3> { foot, up, roof, roof + Vector3.up * 0.6f }, 0.28f);
                        }
                        float bh = below + (top - below) * 0.5f;
                        bld.Run(new List<Vector3> { wallMid + o * 0.25f - t * (hf + 0.25f) + Vector3.up * bh, wallMid + o * 0.25f + t * (hf + 0.25f) + Vector3.up * bh }, 0.18f);
                    }
                    below = top;
                }
                // the rig's tall stacks rising off its top level
                float topHalf = half0 * levels[levels.Length - 1].x;
                for (int k = 0; k < 3; k++)
                {
                    var foot = new Vector3(c.x + (k - 1) * topHalf * 0.55f, H, c.y + (k == 1 ? topHalf * 0.5f : -topHalf * 0.4f));
                    Stack(foot, R(3f, 5.5f), R(0.3f, 0.45f));
                }
            }
            return bld.Chunk();
        }
    }
}
