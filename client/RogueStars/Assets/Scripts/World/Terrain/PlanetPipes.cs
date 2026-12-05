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
        private const int Sides = 12;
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

            /// <summary>
            /// A triangle facing <paramref name="outward"/> (strip frame): the winding is chosen from the vertices, so every face
            /// shows its front from outside (owner 2026-12-05: the pipes looked open — inward-facing walls are culled).
            /// </summary>
            private void Tri(int a, int b, int c, Vector3 outward)
            {
                var n = Vector3.Cross(V[b] - V[a], V[c] - V[a]);
                if (Vector3.Dot(n, outward) >= 0) { T.Add(a); T.Add(b); T.Add(c); }
                else { T.Add(a); T.Add(c); T.Add(b); }
            }

            private Vector3 StripDir(Vector3 g) => Strip(g) - Strip(Vector3.zero);

            /// <summary>A ring of <see cref="Sides"/> + 1 vertices round <paramref name="c"/> across <paramref name="d"/> (frame p1, p2).</summary>
            private int Ring(Vector3 c, Vector3 p1, Vector3 p2, float r, float paint)
            {
                int b0 = V.Count;
                for (int i = 0; i <= Sides; i++)
                {
                    float ang = i * Mathf.PI * 2 / Sides;
                    var n = p1 * Mathf.Cos(ang) + p2 * Mathf.Sin(ang);
                    Vert(c + n * r, n, paint, new Color(0, 0, 0, 0), new Vector2(0, 0.5f));
                }
                return b0;
            }

            /// <summary>The side wall between two rings (each Sides + 1 vertices), facing out from the axis through c0 / c1.</summary>
            private void Skin(int r0, int r1)
            {
                for (int i = 0; i < Sides; i++)
                {
                    var outward = N[r0 + i] + N[r0 + i + 1] + N[r1 + i] + N[r1 + i + 1];
                    Tri(r0 + i, r0 + i + 1, r1 + i, outward);
                    Tri(r0 + i + 1, r1 + i + 1, r1 + i, outward);
                }
            }

            /// <summary>A flat cap closing a ring: a fan round its centre, facing <paramref name="d"/> (grid frame).</summary>
            private void Cap(Vector3 c, Vector3 d, Vector3 p1, Vector3 p2, float r, float paint)
            {
                var nd = StripDir(d).normalized;
                int b0 = V.Count;
                Vert(c, d, paint, new Color(0, 0, 0, 0), new Vector2(0, 0.5f));
                for (int i = 0; i <= Sides; i++)
                {
                    float ang = i * Mathf.PI * 2 / Sides;
                    Vert(c + (p1 * Mathf.Cos(ang) + p2 * Mathf.Sin(ang)) * r, d, paint, new Color(0, 0, 0, 0), new Vector2(0, 0.5f));
                }
                for (int i = 0; i < Sides; i++) Tri(b0, b0 + 1 + i, b0 + 2 + i, nd);
            }

            /// <summary>The frame across direction d (grid frame); <paramref name="hint"/> keeps neighbouring pieces' rings in line.</summary>
            private static void Frame(Vector3 d, Vector3 hint, out Vector3 p1, out Vector3 p2)
            {
                p1 = Vector3.Cross(d, hint);
                if (p1.sqrMagnitude < 1e-6f) p1 = Vector3.Cross(d, Mathf.Abs(d.y) < 0.9f ? Vector3.up : Vector3.right);
                p1.Normalize();
                p2 = Vector3.Cross(d, p1).normalized;
            }

            /// <summary>A closed straight tube from a to b (grid frame: x = u, y = height, z = v), capped where asked.</summary>
            public void Tube(Vector3 a, Vector3 b, float r, float paint, bool capA = true, bool capB = true, Vector3 hint = default)
            {
                var d = b - a; float len = d.magnitude;
                if (len < 1e-4f) return;
                d /= len;
                Frame(d, hint == default ? Vector3.up : hint, out var p1, out var p2);
                // short pieces follow the planet's curve when bent: rings every ≤ 1.5 units
                int m = Mathf.Max(1, Mathf.CeilToInt(len / 1.5f));
                int prev = Ring(a, p1, p2, r, paint);
                for (int i = 1; i <= m; i++)
                {
                    int ring = Ring(Vector3.Lerp(a, b, i / (float)m), p1, p2, r, paint);
                    Skin(prev, ring);
                    prev = ring;
                }
                if (capA) Cap(a, -d, p1, p2, r, paint);
                if (capB) Cap(b, d, p1, p2, r, paint);
            }

            /// <summary>
            /// A quarter bend from direction d1 into d2 round the corner <paramref name="corner"/> (bend radius <paramref name="bend"/>):
            /// rings swept along the arc, in line with the straight tubes on both sides (owner 2026-12-05: "curves don't look correct").
            /// </summary>
            private void Elbow(Vector3 corner, Vector3 d1, Vector3 d2, float bend, float r, float paint)
            {
                var centre = corner - d1 * bend + d2 * bend;
                var axis = Vector3.Cross(d1, d2).normalized;
                const int steps = 6;
                int prev = -1;
                for (int k = 0; k <= steps; k++)
                {
                    float phi = k * Mathf.PI / 2 / steps;
                    var pos = centre - d2 * bend * Mathf.Cos(phi) + d1 * bend * Mathf.Sin(phi);
                    var tangent = (d1 * Mathf.Cos(phi) + d2 * Mathf.Sin(phi)).normalized;
                    Frame(tangent, axis, out var p1, out var p2);
                    int ring = Ring(pos, p1, p2, r, paint);
                    if (prev >= 0) Skin(prev, ring);
                    prev = ring;
                }
            }

            /// <summary>
            /// A square steel beam from a to b (grid frame), <paramref name="w"/> thick: four faces and its end caps, wound outward,
            /// cut every ≤ 1.5 units so it follows the planet's curve.
            /// </summary>
            public void Beam(Vector3 a, Vector3 b, float w, float paint)
            {
                var d = b - a; float len = d.magnitude;
                if (len < 1e-4f) return;
                d /= len;
                Frame(d, Mathf.Abs(d.y) > 0.9f ? Vector3.right : Vector3.up, out var p1, out var p2);
                float h = w * 0.5f;
                var corners = new[] { (p1 + p2) * h, (p1 - p2) * h, (-p1 - p2) * h, (-p1 + p2) * h };
                var normals = new[] { p1, -p2, -p1, p2 };
                int m = Mathf.Max(1, Mathf.CeilToInt(len / 1.5f));
                for (int f = 0; f < 4; f++)
                {
                    var c0 = corners[f]; var c1 = corners[(f + 1) % 4]; var n = normals[f];
                    int b0 = V.Count;
                    for (int i = 0; i <= m; i++)
                    {
                        var q = Vector3.Lerp(a, b, i / (float)m);
                        Vert(q + c0, n, paint, new Color(0, 0, 0, 0), new Vector2(0, 0.5f));
                        Vert(q + c1, n, paint, new Color(0, 0, 0, 0), new Vector2(0, 0.5f));
                    }
                    var sn = StripDir(n);
                    for (int i = 0; i < m; i++) { int k = b0 + i * 2; Tri(k, k + 1, k + 2, sn); Tri(k + 1, k + 3, k + 2, sn); }
                }
                foreach (var (c, dn) in new[] { (a, -d), (b, d) })
                {
                    int b0 = V.Count;
                    foreach (var o in corners) Vert(c + o, dn, paint, new Color(0, 0, 0, 0), new Vector2(0, 0.5f));
                    var sn = StripDir(dn);
                    Tri(b0, b0 + 1, b0 + 2, sn); Tri(b0, b0 + 2, b0 + 3, sn);
                }
            }

            /// <summary>
            /// A deck carried by a steel frame (owner 2026-12-05: "oil rigs … would use scaffolding; make these blocks look proper
            /// weight carrying frames"): a thin plate at <paramref name="top"/> (grating on the path's walkway, plating elsewhere),
            /// girders round its underside, legs down its edges every ~<paramref name="spacing"/>, and tiers of rails with X braces
            /// between the legs down to <paramref name="bottom"/> (into the clouds).
            /// </summary>
            public void Scaffold(Rect r, float bottom, float top, bool bed, float tone, float spacing = 2.4f, float plate = 0.28f)
            {
                Box(r, top - plate, top, bed, tone);
                float under = top - plate, inset = 0.12f;
                var a = Rect.MinMaxRect(r.xMin + inset, r.yMin + inset, r.xMax - inset, r.yMax - inset);
                int nu = Mathf.Max(1, Mathf.RoundToInt(a.width / spacing)), nv = Mathf.Max(1, Mathf.RoundToInt(a.height / spacing));
                // the legs round the edge, in order (corners included once)
                var ring = new List<Vector2>();
                for (int i = 0; i < nu; i++) ring.Add(new Vector2(a.xMin + a.width * i / nu, a.yMin));
                for (int j = 0; j < nv; j++) ring.Add(new Vector2(a.xMax, a.yMin + a.height * j / nv));
                for (int i = nu; i > 0; i--) ring.Add(new Vector2(a.xMin + a.width * i / nu, a.yMax));
                for (int j = nv; j > 0; j--) ring.Add(new Vector2(a.xMin, a.yMin + a.height * j / nv));
                float legW = Mathf.Clamp(spacing * 0.075f, 0.13f, 0.24f);
                foreach (var l in ring) Beam(new Vector3(l.x, bottom, l.y), new Vector3(l.x, under, l.y), legW, Steel);
                // tiers: the girder under the deck (painted), then rails every ~1.6 down
                var tiers = new List<float> { under - 0.06f };
                for (float h = under - 1.6f; h > bottom + 0.4f; h -= 1.6f) tiers.Add(h);
                for (int k = 0; k < ring.Count; k++)
                {
                    var p = ring[k]; var q = ring[(k + 1) % ring.Count];
                    for (int t = 0; t < tiers.Count; t++)
                    {
                        float h = tiers[t];
                        Beam(new Vector3(p.x, h, p.y), new Vector3(q.x, h, q.y), t == 0 ? legW * 0.95f : legW * 0.6f, t == 0 ? Band : Steel);
                        if (t + 1 < tiers.Count)
                        {
                            float h2 = tiers[t + 1];
                            // an X brace in the bay between two tiers
                            Beam(new Vector3(p.x, h, p.y), new Vector3(q.x, h2, q.y), legW * 0.45f, Steel);
                            Beam(new Vector3(q.x, h, q.y), new Vector3(p.x, h2, p.y), legW * 0.45f, Steel);
                        }
                    }
                }
                // big decks: cross girders under the plate (they carry its middle)
                for (int i = 1; i < nu; i++) { float u = a.xMin + a.width * i / nu; Beam(new Vector3(u, under - 0.08f, a.yMin), new Vector3(u, under - 0.08f, a.yMax), legW * 0.7f, Steel); }
            }

            /// <summary>
            /// The walkway's pylon under one of its plates: a single leg into the clouds with four struts splayed up to the plate's
            /// corners and a collar where they meet.
            /// </summary>
            public void Pylon(Vector2 c, float bottom, float under, float half)
            {
                float knee = under - Mathf.Min(1.2f, half * 1.6f);
                Beam(new Vector3(c.x, bottom, c.y), new Vector3(c.x, under, c.y), 0.16f, Steel);
                foreach (var o in new[] { new Vector2(1, 1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(-1, -1) })
                    Beam(new Vector3(c.x, knee, c.y), new Vector3(c.x + o.x * half * 0.8f, under - 0.02f, c.y + o.y * half * 0.8f), 0.08f, Steel);
                Beam(new Vector3(c.x, knee - 0.12f, c.y), new Vector3(c.x, knee + 0.12f, c.y), 0.26f, Band);
            }

            /// <summary>A painted flange round the pipe at p, along its direction d: a short closed collar.</summary>
            public void Flange(Vector3 p, Vector3 d, float r, Vector3 hint = default)
            {
                d = d.normalized;
                Tube(p - d * r * 0.45f, p + d * r * 0.45f, r * 1.45f, Band, true, true, hint);
            }

            /// <summary>
            /// A pipe along the points (each step square with the grid): straight tubes shortened at every turn by its bend, an
            /// elbow round each turn, caps at both open ends, a flange at each bend's ends, the ends and every ~2.4 units.
            /// </summary>
            public void Run(IList<Vector3> pts, float r)
            {
                int n = pts.Count;
                if (n < 2) return;
                // each joint's bend radius (0 where the pipe runs straight on)
                var bend = new float[n];
                for (int i = 1; i + 1 < n; i++)
                {
                    var d1 = (pts[i] - pts[i - 1]); var d2 = (pts[i + 1] - pts[i]);
                    if (d1.sqrMagnitude < 1e-6f || d2.sqrMagnitude < 1e-6f || Vector3.Cross(d1.normalized, d2.normalized).sqrMagnitude < 1e-4f) continue;
                    bend[i] = Mathf.Min(r * 2.2f, d1.magnitude * 0.45f, d2.magnitude * 0.45f);
                }
                for (int i = 0; i + 1 < n; i++)
                {
                    var a = pts[i]; var b = pts[i + 1]; var d = b - a; float len = d.magnitude;
                    if (len < 1e-4f) continue;
                    d /= len;
                    var a1 = a + d * bend[i]; var b1 = b - d * bend[i + 1];
                    // the rings in line with the bend at its end (else the one at its start): no twist where tube meets elbow
                    var hint = i + 2 < n && bend[i + 1] > 0 ? Vector3.Cross(d, pts[i + 2] - b).normalized
                        : i > 0 && bend[i] > 0 ? Vector3.Cross(pts[i] - pts[i - 1], d).normalized : Vector3.up;
                    Tube(a1, b1, r, Steel, i == 0, i + 2 == n, hint);
                    Flange(a1, d, r, hint);
                    if (i + 2 == n || bend[i + 1] > 0) Flange(b1, d, r, hint);
                    int k = Mathf.FloorToInt((b1 - a1).magnitude / 2.4f);
                    for (int j = 1; j <= k; j++) Flange(Vector3.Lerp(a1, b1, j / (k + 1f)), d, r, hint);
                    if (i + 2 < n && bend[i + 1] > 0) Elbow(b, d, (pts[i + 2] - b).normalized, bend[i + 1], r, Steel);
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

            // each island's solid pieces (cut back from the walkway, PlanetSurfaceGen.Field.Solids)
            var islands = new List<(int Id, Rect Solid)>();
            foreach (var p in z.Patches)
            {
                if (p.Id == 0 || !PlanetSurfaceGen.Field.IsIsland(p.Type) || f.Solids?[p.Id] == null) continue;
                foreach (var r in f.Solids[p.Id]) islands.Add((p.Id, r));
            }

            // the structures as crisp boxes: each island, the path's deck square round every tile (a hair above the islands it
            // crosses), every floor, the rig tower's levels; walls reach well into the gas
            float deep = spec.SeaLevel - 1.6f;
            // owner 2026-12-05: "oil rigs … would use scaffolding": every deck is a plate on a steel frame, not a solid block
            foreach (var (id, a) in islands)
            {
                var cst = PlanetSurfaceGen.FromGridUV(a.center.x, a.center.y);
                bld.Scaffold(a, deep, bed, false, f.Fields != null ? f.Fields.Tone(cst.x, cst.y) : 0.5f);
            }
            // the walkway: a grating plate per tile, on pylons (one under every ~1.8 units of walkway)
            var pylons = new List<Vector2>();
            foreach (var t in f.Tiles)
            {
                var g = PlanetSurfaceGen.GridUV(t.x, t.y); float hw = spec.DeckHalfWidth;
                bld.Box(new Rect(g.x - hw, g.y - hw, 2 * hw, 2 * hw), bed - 0.22f, bed + 0.03f, true, 0.5f);
                if (pylons.Exists(o => (o - g).sqrMagnitude < 1.8f * 1.8f)) continue;
                pylons.Add(g);
                bld.Pylon(g, deep, bed - 0.22f, hw);
            }
            // the buildings: open frames, each storey's deck on its own legs (on the island's deck, or the storey below)
            foreach (var b in f.Blocks)
            {
                var cst = PlanetSurfaceGen.FromGridUV(b.C.x, b.C.y);
                float baseH = bed;
                foreach (var o in f.Blocks)
                    if (o.Top < b.Top && Mathf.Abs(b.C.x - o.C.x) < o.Half.x && Mathf.Abs(b.C.y - o.C.y) < o.Half.y) baseH = Mathf.Max(baseH, o.Top);
                bld.Scaffold(new Rect(b.C - b.Half, b.Half * 2), baseH, b.Top, false, f.Fields != null ? f.Fields.Tone(cst.x, cst.y) : 0.5f, 1.8f, 0.22f);
            }
            // the rig tower: a stepped lattice, each level's deck on the frame rising from the one below
            foreach (var l in f.Landmarks)
            {
                var c = PlanetSurfaceGen.GridUV(l.S, l.T);
                float below = deep;
                foreach (var lv in PlanetSurfaceGen.Field.TowerLevels)
                {
                    float hf = l.Radius * 0.45f * lv.x, top = l.Height * 0.55f * lv.y;
                    if (hf > 0.3f) bld.Scaffold(new Rect(c.x - hf, c.y - hf, 2 * hf, 2 * hf), below, top, false, 0.4f, 2.2f, 0.3f);
                    below = top - 0.3f;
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
