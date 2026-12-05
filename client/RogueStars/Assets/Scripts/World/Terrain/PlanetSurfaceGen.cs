using System;
using System.Collections.Generic;
using UnityEngine;

namespace RogueStars.Client.World.Terrain
{
    /// <summary>
    /// The planet's ground for the 3D run board, made for one map when its board opens (owner 2026-12-03: deterministic from the
    /// map, generated at run start, cached for the run). Everything is in surface coordinates: s along the equator, t across it,
    /// h up (world units); the terrain shader bends it onto the planet of the board's radius.
    /// <para>
    /// The shape follows the map, in two bands around its tiles (owner): the <b>inner band</b> is how far the camera may roam from
    /// the path; the <b>outer band</b> (inner + the camera's horizon distance) is where ground and scenery exist at all: from
    /// anywhere the camera can be, everything up to its horizon is built, nothing more. Chunks of <see cref="PlanetSurfaceSpec.Chunk"/>
    /// units are built where they touch the outer band, finer the nearer the path (skirts hide the steps between resolutions).
    /// </para>
    /// <para>
    /// The ground: stylized basalt (terraced plateaus with sharp risers, small rubble), lava channels carved as trenches, craters,
    /// and volcanoes set beside the path all along it, so one is always in view. The path lies in a bed: under the tiles the
    /// ground is level with the slabs half sunk in, and it rises back into the landscape over a few units. Light is baked per
    /// vertex against a sun fixed in the local frame (the planet is lit alike wherever the worm is): cast shadows, ambient
    /// occlusion and the glow of nearby lava.
    /// </para>
    /// <para>Vertex = (t, h, s); colour = (lava, cliff, crust, unused: the sun is real and moves); uv0 = (s, t) / 4; uv1 = (ambient occlusion, lava glow); uv2.x = the path's bed (1 on it).</para>
    /// </summary>
    public static class PlanetSurfaceGen
    {
        public sealed class ChunkData
        {
            public Vector3[] Vertices; public Vector3[] Normals; public Vector2[] Uv; public Vector2[] Uv2; public Vector2[] Uv3; public Vector2[] Uv4; public Color[] Colors; public int[] Triangles;
            public float Step;
        }

        public sealed class Result
        {
            public List<ChunkData> Chunks = new List<ChunkData>();
            public Rect Area;
            public List<Vector3> Volcanoes = new List<Vector3>(); // s, t, height (the volcano landmarks' craters)
            /// <summary>The map's identity (owner 2026-12-04), its zones and its landmarks.</summary>
            public AreaIdentity Identity;
            public ZonePatches Zones;
            public ZoneFields Fields;
            public List<Landmark> Landmarks = new List<Landmark>();
            public float InnerBand, OuterBand;
            public bool Floating; // the spec's floating mode: solid ground only on the deck and the islands
            /// <summary>A Looping path's lap along s (0 = none) and where it starts: s and s + Wrap are the same spot.</summary>
            public float Wrap, WrapS0;
            /// <summary>The ground's height at a strip point (bilinear over the coarse grid; scenery placement).</summary>
            public Func<float, float, float> HeightAt;
            /// <summary>The exact ground height (the fine field; scenery and critters stand on it).</summary>
            public Func<float, float, float> GroundAt;
            /// <summary>Molten lava there (0..1), the ground's steepness (0 flat .. 1 vertical), the distance to the nearest tile.</summary>
            public Func<float, float, float> LavaAt, SlopeAt, PathDistance;
            /// <summary>Sunlight at a spot, ~half a unit over the ground (1 lit, 0 in a cast shadow), and the light of lava near it.</summary>
            public Func<float, float, float> ShadowAt, GlowAt;
            /// <summary>The zones' living spots (owner 2026-12-04): bubbles and steam or mist on the fluids, lights along their shores.</summary>
            public List<AreaSpot> Spots = new List<AreaSpot>();
            /// <summary>The standing and lying scenery of this map (<see cref="PlanetScenery"/>).</summary>
            public List<ScenePiece> Scenery = new List<ScenePiece>();
        }

        /// <summary>Tests and tools: every map gets this identity (by name) when its biome has it.</summary>
        public static string ForceIdentity;

        /// <summary>Builds the ground around <paramref name="tiles"/> (tile centres, s / t). Pure: safe on a worker thread.</summary>
        /// <param name="wrap">A Looping path's lap along s (world units; 0 = none): the ground covers exactly one lap from the first
        /// tile and is sampled periodically, so where the ring comes round its ground meets the start's seamlessly.</param>
        public static Result Generate(PlanetSurfaceSpec spec, IList<Vector2> tiles, int seed, float innerBand, float horizon, float back = float.MaxValue, float wrap = 0)
        {
            float wrapS0 = 0;
            if (wrap > 0 && tiles.Count > 0)
            {
                wrapS0 = float.MaxValue;
                foreach (var p in tiles) wrapS0 = Mathf.Min(wrapS0, p.x);
                // the distance field sees the ring's ends across the seam: the tiles once more a lap before and after
                var copies = new List<Vector2>(tiles);
                foreach (var p in tiles) { if (p.x < wrapS0 + horizon + innerBand) copies.Add(p + new Vector2(wrap, 0)); if (p.x > wrapS0 + wrap - horizon - innerBand) copies.Add(p - new Vector2(wrap, 0)); }
                tiles = copies;
            }
            var res = new Result { InnerBand = innerBand, OuterBand = innerBand + horizon };
            float outer = res.OuterBand;
            float s0 = float.MaxValue, s1 = float.MinValue, t0 = float.MaxValue, t1 = float.MinValue;
            foreach (var p in tiles) { s0 = Mathf.Min(s0, p.x); s1 = Mathf.Max(s1, p.x); t0 = Mathf.Min(t0, p.y); t1 = Mathf.Max(t1, p.y); }
            if (tiles.Count == 0) s0 = s1 = t0 = t1 = 0;
            float C = spec.Chunk;
            // behind the path's first tile (owner 2026-12-03) only what the camera can see from there: <paramref name="back"/>
            int cs0 = Mathf.FloorToInt((s0 - Mathf.Min(outer, back)) / C), cs1 = Mathf.FloorToInt((s1 + outer) / C);
            if (wrap > 0) { cs0 = Mathf.FloorToInt(wrapS0 / C); cs1 = Mathf.FloorToInt((wrapS0 + wrap - 1e-3f) / C); } // one lap (the last chunk's overhang repeats the start exactly)
            int ct0 = Mathf.FloorToInt((t0 - outer) / C), ct1 = Mathf.FloorToInt((t1 + outer) / C);
            res.Area = new Rect(cs0 * C, ct0 * C, (cs1 - cs0 + 1) * C, (ct1 - ct0 + 1) * C);

            var dist = new DistanceField(tiles, res.Area, spec.DistCell);
            var field = new Field(spec, seed, dist, tiles, ZonePatches.ViewBounds(tiles, innerBand, 1.5f, 5, horizon)) { Wrap = wrap, WrapS0 = wrapS0 };
            res.Identity = field.Id; res.Zones = field.Zones; res.Fields = field.Fields;
            res.Landmarks.AddRange(field.Landmarks);
            foreach (var l in field.Landmarks) if (l.Kind == LandmarkKind.Volcano) res.Volcanoes.Add(new Vector3(l.S, l.T, l.Height));
            // the coarse grid: shadows, occlusion and glow are baked from it
            var coarse = new Grid(res.Area, spec.LightCell, field);
            res.HeightAt = coarse.Height;
            res.GroundAt = field.Height;
            res.LavaAt = coarse.Lava; res.Floating = spec.Floating;
            res.SlopeAt = coarse.Slope;
            res.PathDistance = dist.At;
            if (spec.Scenery != null) res.Scenery.AddRange(PlanetScenery.Place(spec.Scenery, res, seed, outer));
            if (res.Zones != null) res.Spots.AddRange(PlanetScenery.Spots(res, seed));
            if (wrap > 0)
            {
                // one lap's worth: what stands past the seam is the start's own ground (sampled periodically), never twice
                res.Scenery.RemoveAll(p => p.S < wrapS0 || p.S >= wrapS0 + wrap);
                res.Spots.RemoveAll(p => p.S < wrapS0 || p.S >= wrapS0 + wrap);
                res.Wrap = wrap; res.WrapS0 = wrapS0;
            }
            var sun = spec.Sun.normalized;
            res.ShadowAt = (s, t) => coarse.Shadow(s, t, field.Height(s, t) + 0.6f, sun);
            res.GlowAt = coarse.Glow;
            Casters casters = null; // real shadows now (the shadow map); PlanetSurfaceGen.Casters stays for tools and tests

            for (int cy = ct0; cy <= ct1; cy++)
                for (int cx = cs0; cx <= cs1; cx++)
                {
                    float ca = cx * C, cb = cy * C;
                    float dMin = dist.MinIn(ca, cb, ca + C, cb + C);
                    if (dMin > outer) continue;
                    float step = dMin < spec.NearBand ? spec.NearStep : dMin < spec.MidBand ? spec.MidStep : spec.FarStep;
                    res.Chunks.Add(BuildChunk(spec, field, coarse, sun, ca, cb, C, step, casters));
                }
            if (spec.Floating && field.Zones != null) { var pipes = PlanetPipes.Build(field, seed); if (pipes != null) res.Chunks.Add(pipes); }
            return res;
        }

        private static ChunkData BuildChunk(PlanetSurfaceSpec spec, Field f, Grid coarse, Vector3 sun, float sa, float ta, float size, float step, Casters casters)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(size / step));
            step = size / n;
            int side = n + 1, body = side * side, skirt = 4 * side;
            var c = new ChunkData { Vertices = new Vector3[body + skirt], Normals = new Vector3[body + skirt], Uv = new Vector2[body + skirt], Uv2 = new Vector2[body + skirt], Uv3 = new Vector2[body + skirt], Uv4 = new Vector2[body + skirt], Colors = new Color[body + skirt], Step = step };
            var h = new float[(side + 2) * (side + 2)];
            var masks = new Color[body];
            // heights with a one-vertex margin (normals across the chunk border match the neighbour's)
            for (int y = -1; y <= n + 1; y++)
                for (int x = -1; x <= n + 1; x++)
                {
                    float s = sa + x * step, t = ta + y * step;
                    if (x >= 0 && x <= n && y >= 0 && y <= n) { f.RenderSample(s, t, out float hh, out var m); h[(y + 1) * (side + 2) + x + 1] = hh; masks[y * side + x] = m; }
                    else h[(y + 1) * (side + 2) + x + 1] = f.RenderHeight(s, t);
                }
            float H(int x, int y) => h[(y + 1) * (side + 2) + x + 1];
            for (int y = 0; y <= n; y++)
                for (int x = 0; x <= n; x++)
                {
                    int i = y * side + x;
                    float s = sa + x * step, t = ta + y * step, hh = H(x, y);
                    var nrm = new Vector3(-(H(x, y + 1) - H(x, y - 1)) / (2 * step), 1, -(H(x + 1, y) - H(x - 1, y)) / (2 * step)).normalized;
                    var m = masks[i];
                    m.g = Mathf.Max(m.g, Mathf.InverseLerp(0.85f, 0.55f, nrm.y)); // cliffs: steeper than ~30°
                    // m.a: the zone's second-texture share (ash, moss, sand); the sun's shadows come from the shadow map
                    c.Vertices[i] = new Vector3(t, hh, s);
                    c.Normals[i] = nrm;
                    c.Uv[i] = new Vector2(s, t) / 4;
                    c.Uv2[i] = new Vector2(coarse.Occlusion(s, t, hh), coarse.Glow(s, t));
                    c.Uv3[i] = new Vector2(f.RenderBed(s, t), f.Tone(s, t)); // the path's bed (1 on it), the zone's tone
                    c.Uv4[i] = new Vector2(f.Special(s, t), 0);        // the zone's own ground texture (obsidian, wet mud)
                    c.Colors[i] = m;
                }
            var tris = new List<int>(n * n * 6 + n * 24);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int a = y * side + x, b = a + 1, cc = a + side, d = cc + 1;
                    tris.Add(a); tris.Add(b); tris.Add(cc);
                    tris.Add(b); tris.Add(d); tris.Add(cc);
                }
            // skirts: each border hangs a strip down, hiding cracks against a neighbour of another resolution
            int k = body;
            void Skirt(Func<int, int> edge, bool flip)
            {
                int start = k;
                for (int j = 0; j <= n; j++)
                {
                    int src = edge(j);
                    c.Vertices[k] = c.Vertices[src] - new Vector3(0, spec.SkirtDepth, 0);
                    c.Normals[k] = c.Normals[src]; c.Uv[k] = c.Uv[src]; c.Uv2[k] = c.Uv2[src]; c.Uv3[k] = c.Uv3[src]; c.Uv4[k] = c.Uv4[src]; c.Colors[k] = c.Colors[src];
                    k++;
                }
                for (int j = 0; j < n; j++)
                {
                    int a = edge(j), b = edge(j + 1), a2 = start + j, b2 = start + j + 1;
                    if (!flip) { tris.Add(a); tris.Add(a2); tris.Add(b); tris.Add(b); tris.Add(a2); tris.Add(b2); }
                    else { tris.Add(a); tris.Add(b); tris.Add(a2); tris.Add(b); tris.Add(b2); tris.Add(a2); }
                }
            }
            Skirt(j => j, false);                 // t = ta edge
            Skirt(j => n * side + j, true);       // t = ta + size
            Skirt(j => j * side, true);           // s = sa
            Skirt(j => j * side + n, false);      // s = sa + size
            c.Triangles = tris.ToArray();
            return c;
        }

        /// <summary>Several chunks as one (fewer draw calls).</summary>
        public static ChunkData Merge(List<ChunkData> parts)
        {
            int nv = 0, nt = 0;
            foreach (var p in parts) { nv += p.Vertices.Length; nt += p.Triangles.Length; }
            var m = new ChunkData { Vertices = new Vector3[nv], Normals = new Vector3[nv], Uv = new Vector2[nv], Uv2 = new Vector2[nv], Uv3 = new Vector2[nv], Uv4 = new Vector2[nv], Colors = new Color[nv], Triangles = new int[nt], Step = parts[0].Step };
            int ov = 0, ot = 0;
            foreach (var p in parts)
            {
                Array.Copy(p.Vertices, 0, m.Vertices, ov, p.Vertices.Length); Array.Copy(p.Normals, 0, m.Normals, ov, p.Vertices.Length);
                Array.Copy(p.Uv, 0, m.Uv, ov, p.Vertices.Length); Array.Copy(p.Uv2, 0, m.Uv2, ov, p.Vertices.Length); Array.Copy(p.Uv3, 0, m.Uv3, ov, p.Vertices.Length); Array.Copy(p.Uv4, 0, m.Uv4, ov, p.Vertices.Length); Array.Copy(p.Colors, 0, m.Colors, ov, p.Vertices.Length);
                for (int i = 0; i < p.Triangles.Length; i++) m.Triangles[ot + i] = p.Triangles[i] + ov;
                ov += p.Vertices.Length; ot += p.Triangles.Length;
            }
            return m;
        }

        /// <summary>The box round a ground mesh once bent onto the planet of <paramref name="radius"/> (as the terrain shader does).</summary>
        public static Bounds BentBounds(Mesh mesh, float radius)
        {
            var v = mesh.vertices;
            if (v.Length == 0) return new Bounds();
            Vector3 lo = Vector3.one * float.MaxValue, hi = Vector3.one * float.MinValue;
            for (int i = 0; i < v.Length; i++)
            {
                float lon = v[i].z / radius, lat = Mathf.Clamp(v[i].x / radius, -1.45f, 1.45f), r = radius + v[i].y;
                var p = new Vector3(Mathf.Cos(lat) * Mathf.Sin(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Cos(lon)) * r;
                lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p);
            }
            var b = new Bounds(); b.SetMinMax(lo, hi);
            return b;
        }

        public static Mesh ToMesh(ChunkData c, string name)
        {
            var m = new Mesh { name = name };
            if (c.Vertices.Length > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.vertices = c.Vertices; m.normals = c.Normals; m.uv = c.Uv; m.uv2 = c.Uv2; m.uv3 = c.Uv3; m.uv4 = c.Uv4; m.colors = c.Colors; m.triangles = c.Triangles;
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 100000); // the shader bends it onto the planet: never cull by the flat bounds
            return m;
        }

        // ---- fake shadows of the flat art ----------------------------------------------------------------------------------

        /// <summary>
        /// The shadows the standing sprites and the path's tiles would cast (they are flat art: owner 2026-12-03, "bake a fake shadow
        /// into the ground"): each a soft tapering band from its foot away from the sun, as long as the sun's height makes it.
        /// </summary>
        public sealed class Casters
        {
            private readonly Vector2 _away, _side;
            private readonly float _lengthPerHeight;
            private readonly Dictionary<(int, int), List<Vector4>> _cells = new Dictionary<(int, int), List<Vector4>>();
            private const float Cell = 4;
            public const float Strength = 0.6f;

            public Casters(Vector3 sun)
            {
                var g = new Vector2(sun.z, sun.x); // towards the sun on the ground (s, t)
                float len = Mathf.Max(1e-3f, g.magnitude);
                _away = -g / len;
                _side = new Vector2(-_away.y, _away.x);
                _lengthPerHeight = Mathf.Clamp(len / Mathf.Max(0.05f, sun.y), 0.5f, 2.5f);
            }

            public void Add(float s, float t, float height, float width)
            {
                var c = new Vector4(s, t, height, width);
                float reach = height * _lengthPerHeight + width;
                int x0 = Mathf.FloorToInt((s - reach) / Cell), x1 = Mathf.FloorToInt((s + reach) / Cell);
                int y0 = Mathf.FloorToInt((t - reach) / Cell), y1 = Mathf.FloorToInt((t + reach) / Cell);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        if (!_cells.TryGetValue((x, y), out var l)) _cells[(x, y)] = l = new List<Vector4>();
                        l.Add(c);
                    }
            }

            /// <summary>1 = no caster's shadow here, down to 1 − <see cref="Strength"/> deep inside one.</summary>
            public float Light(float s, float t)
            {
                if (!_cells.TryGetValue((Mathf.FloorToInt(s / Cell), Mathf.FloorToInt(t / Cell)), out var l)) return 1;
                float shade = 0;
                foreach (var c in l)
                {
                    var r = new Vector2(s - c.x, t - c.y);
                    float along = Vector2.Dot(r, _away), across = Mathf.Abs(Vector2.Dot(r, _side));
                    float length = c.z * _lengthPerHeight, half = c.w * 0.5f;
                    if (along < -half * 0.6f || along > length + half * 0.5f) continue;
                    float k = Mathf.Clamp01(along / Mathf.Max(0.01f, length));
                    float w = half * (1 - 0.45f * k); // narrower towards its tip
                    float edge = 1 - Smooth(w * 0.55f, w, across);
                    float ends = (1 - Smooth(length * 0.7f, length + half * 0.5f, along)) * Smooth(-half * 0.6f, -half * 0.1f, along);
                    shade = Mathf.Max(shade, edge * ends * (1 - 0.35f * k));
                }
                return 1 - Strength * shade;
            }
        }

        // ---- the distance to the path -------------------------------------------------------------------------------------

        /// <summary>Distance (world units) from any strip point to the nearest tile centre, on a grid.</summary>
        /// <summary>
        /// The tiles' grid axes in the strip (floating biomes, owner 2026-12-05: "align the axis of the tiles with the generated
        /// meshes"): a board-game tile steps along ground X or Y, which lie at 45° in (s, t); (u, v) is that frame, same scale.
        /// </summary>
        public static Vector2 GridUV(float s, float t) => new Vector2((s + t) * 0.70710678f, (s - t) * 0.70710678f);
        public static Vector2 FromGridUV(float u, float v) => new Vector2((u + v) * 0.70710678f, (u - v) * 0.70710678f);

        /// <summary>Floating: the square distance (in the tiles' grid frame) to the nearest tile, so the deck's walls run with the tiles' edges.</summary>
        public sealed class DeckField
        {
            private readonly Dictionary<long, List<Vector2>> _b = new Dictionary<long, List<Vector2>>();
            private const float B = 3;
            private static long Key(int x, int y) => ((long)x << 32) ^ (uint)y;
            public DeckField(IList<Vector2> tiles)
            {
                foreach (var p in tiles)
                {
                    var q = GridUV(p.x, p.y);
                    long k = Key(Mathf.FloorToInt(q.x / B), Mathf.FloorToInt(q.y / B));
                    if (!_b.TryGetValue(k, out var l)) _b[k] = l = new List<Vector2>();
                    l.Add(q);
                }
            }
            /// <summary>max(|du|, |dv|) to the nearest tile (capped at 2 × the bucket).</summary>
            public float At(float s, float t)
            {
                var q = GridUV(s, t);
                int bx = Mathf.FloorToInt(q.x / B), by = Mathf.FloorToInt(q.y / B);
                float best = 2 * B;
                for (int y = by - 1; y <= by + 1; y++)
                    for (int x = bx - 1; x <= bx + 1; x++)
                        if (_b.TryGetValue(Key(x, y), out var l))
                            foreach (var c in l) best = Mathf.Min(best, Mathf.Max(Mathf.Abs(q.x - c.x), Mathf.Abs(q.y - c.y)));
                return best;
            }
        }

        public sealed class DistanceField
        {
            private readonly float[] _d; private readonly int _w, _h; private readonly Rect _r; private readonly float _cell;

            public DistanceField(IList<Vector2> tiles, Rect area, float cell)
            {
                _r = area; _cell = cell;
                _w = Mathf.CeilToInt(area.width / cell) + 1; _h = Mathf.CeilToInt(area.height / cell) + 1;
                _d = new float[_w * _h];
                for (int i = 0; i < _d.Length; i++) _d[i] = float.MaxValue;
                // exact near the tiles, then a two-pass chamfer sweep for the rest
                foreach (var p in tiles)
                {
                    int cx = Mathf.RoundToInt((p.x - area.x) / cell), cy = Mathf.RoundToInt((p.y - area.y) / cell), r = Mathf.CeilToInt(3 / cell);
                    for (int y = Mathf.Max(0, cy - r); y <= Mathf.Min(_h - 1, cy + r); y++)
                        for (int x = Mathf.Max(0, cx - r); x <= Mathf.Min(_w - 1, cx + r); x++)
                        {
                            float d = Vector2.Distance(new Vector2(area.x + x * cell, area.y + y * cell), p);
                            if (d < _d[y * _w + x]) _d[y * _w + x] = d;
                        }
                }
                float o = cell, dg = cell * 1.4142f;
                for (int y = 0; y < _h; y++)
                    for (int x = 0; x < _w; x++)
                    {
                        float v = _d[y * _w + x];
                        if (x > 0) v = Mathf.Min(v, _d[y * _w + x - 1] + o);
                        if (y > 0) v = Mathf.Min(v, _d[(y - 1) * _w + x] + o);
                        if (x > 0 && y > 0) v = Mathf.Min(v, _d[(y - 1) * _w + x - 1] + dg);
                        if (x < _w - 1 && y > 0) v = Mathf.Min(v, _d[(y - 1) * _w + x + 1] + dg);
                        _d[y * _w + x] = v;
                    }
                for (int y = _h - 1; y >= 0; y--)
                    for (int x = _w - 1; x >= 0; x--)
                    {
                        float v = _d[y * _w + x];
                        if (x < _w - 1) v = Mathf.Min(v, _d[y * _w + x + 1] + o);
                        if (y < _h - 1) v = Mathf.Min(v, _d[(y + 1) * _w + x] + o);
                        if (x < _w - 1 && y < _h - 1) v = Mathf.Min(v, _d[(y + 1) * _w + x + 1] + dg);
                        if (x > 0 && y < _h - 1) v = Mathf.Min(v, _d[(y + 1) * _w + x - 1] + dg);
                        _d[y * _w + x] = v;
                    }
            }

            public float At(float s, float t)
            {
                float fx = Mathf.Clamp((s - _r.x) / _cell, 0, _w - 1.001f), fy = Mathf.Clamp((t - _r.y) / _cell, 0, _h - 1.001f);
                int x = (int)fx, y = (int)fy; fx -= x; fy -= y;
                float a = Mathf.Lerp(_d[y * _w + x], _d[y * _w + x + 1], fx), b = Mathf.Lerp(_d[(y + 1) * _w + x], _d[(y + 1) * _w + x + 1], fx);
                return Mathf.Lerp(a, b, fy);
            }

            public float MinIn(float sa, float ta, float sb, float tb)
            {
                int x0 = Mathf.Clamp(Mathf.FloorToInt((sa - _r.x) / _cell), 0, _w - 1), x1 = Mathf.Clamp(Mathf.CeilToInt((sb - _r.x) / _cell), 0, _w - 1);
                int y0 = Mathf.Clamp(Mathf.FloorToInt((ta - _r.y) / _cell), 0, _h - 1), y1 = Mathf.Clamp(Mathf.CeilToInt((tb - _r.y) / _cell), 0, _h - 1);
                float m = float.MaxValue;
                for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) m = Mathf.Min(m, _d[y * _w + x]);
                return m;
            }
        }

        // ---- the coarse light grid ----------------------------------------------------------------------------------------

        private sealed class Grid
        {
            private readonly float[] _h, _lava; private readonly int _w, _hh; private readonly Rect _r; private readonly float _cell;
            private float[] _glow;

            public Grid(Rect area, float cell, Field f)
            {
                _r = area; _cell = cell;
                _w = Mathf.CeilToInt(area.width / cell) + 1; _hh = Mathf.CeilToInt(area.height / cell) + 1;
                _h = new float[_w * _hh]; _lava = new float[_w * _hh];
                for (int y = 0; y < _hh; y++)
                    for (int x = 0; x < _w; x++)
                    {
                        f.Sample(area.x + x * cell, area.y + y * cell, out float h, out var m);
                        _h[y * _w + x] = h; _lava[y * _w + x] = m.r;
                    }
            }

            private float Bilinear(float[] a, float s, float t)
            {
                float fx = Mathf.Clamp((s - _r.x) / _cell, 0, _w - 1.001f), fy = Mathf.Clamp((t - _r.y) / _cell, 0, _hh - 1.001f);
                int x = (int)fx, y = (int)fy; fx -= x; fy -= y;
                float p = Mathf.Lerp(a[y * _w + x], a[y * _w + x + 1], fx), q = Mathf.Lerp(a[(y + 1) * _w + x], a[(y + 1) * _w + x + 1], fx);
                return Mathf.Lerp(p, q, fy);
            }

            public float Height(float s, float t) => Bilinear(_h, s, t);

            public float Lava(float s, float t) => Bilinear(_lava, s, t);

            /// <summary>Steepness 0 (flat) .. 1 (vertical) over one grid cell.</summary>
            public float Slope(float s, float t)
            {
                float e = _cell;
                float gs = (Height(s + e, t) - Height(s - e, t)) / (2 * e), gt = (Height(s, t + e) - Height(s, t - e)) / (2 * e);
                return 1 - 1 / Mathf.Sqrt(1 + gs * gs + gt * gt);
            }

            /// <summary>1 lit, 0 in a cast shadow (a soft edge): marched towards the sun over the grid.</summary>
            public float Shadow(float s, float t, float h, Vector3 sun)
            {
                // sun in strip coordinates: x = t, y = h, z = s
                var dir = new Vector2(sun.z, sun.x); float len = dir.magnitude;
                if (len < 1e-4f) return 1;
                dir /= len; float rise = sun.y / len;
                float lit = 1, d = _cell * 0.75f;
                for (int i = 0; i < 28 && d < 90; i++)
                {
                    float above = Height(s + dir.x * d, t + dir.y * d) - (h + 0.05f + rise * d);
                    if (above > 0) lit = Mathf.Min(lit, 1 - Mathf.Clamp01(above / (0.25f + d * 0.06f)));
                    if (lit <= 0) break;
                    d *= 1.18f; d += _cell * 0.3f;
                }
                return lit;
            }

            /// <summary>Ambient occlusion: how far the ground around (2 and 6 units) rises above this point.</summary>
            public float Occlusion(float s, float t, float h)
            {
                float occ = 0;
                foreach (float r in new[] { 1.5f, 5f })
                    for (int k = 0; k < 8; k++)
                    {
                        float a = k * Mathf.PI / 4 + r;
                        float up = Height(s + Mathf.Cos(a) * r, t + Mathf.Sin(a) * r) - h;
                        occ += Mathf.Clamp01(up / r) / 16;
                    }
                return Mathf.Clamp01(1 - occ * 1.8f);
            }

            /// <summary>The light of lava nearby (0..1).</summary>
            public float Glow(float s, float t)
            {
                if (_glow == null)
                {
                    // a box blur, twice, over ~4 units
                    var a = (float[])_lava.Clone(); var b = new float[a.Length]; int r = Mathf.Max(1, Mathf.RoundToInt(2 / _cell));
                    for (int pass = 0; pass < 2; pass++)
                    {
                        for (int y = 0; y < _hh; y++)
                            for (int x = 0; x < _w; x++)
                            {
                                float sum = 0; int cnt = 0;
                                for (int dx = -r; dx <= r; dx++) { int xx = x + dx; if (xx < 0 || xx >= _w) continue; sum += a[y * _w + xx]; cnt++; }
                                b[y * _w + x] = sum / cnt;
                            }
                        for (int y = 0; y < _hh; y++)
                            for (int x = 0; x < _w; x++)
                            {
                                float sum = 0; int cnt = 0;
                                for (int dy = -r; dy <= r; dy++) { int yy = y + dy; if (yy < 0 || yy >= _hh) continue; sum += b[yy * _w + x]; cnt++; }
                                a[y * _w + x] = sum / cnt;
                            }
                    }
                    _glow = a;
                }
                return Mathf.Clamp01(Bilinear(_glow, s, t) * 2.2f);
            }
        }

        // ---- the landscape --------------------------------------------------------------------------------------------------

        internal sealed class Field
        {
            private readonly PlanetSurfaceSpec _s; private readonly DistanceField _dist; private readonly Vector3 _off;
            public readonly AreaIdentity Id;
            public readonly ZonePatches Zones;
            public readonly ZoneFields Fields;
            public readonly List<Landmark> Landmarks = new List<Landmark>();
            /// <summary>Floating mode: the islands' raised storeys (the tiles' grid frame <see cref="GridUV"/>: centre, half sizes along u / v, top height).</summary>
            public readonly List<(Vector2 C, Vector2 Half, float Top)> Blocks = new List<(Vector2, Vector2, float)>();
            public PlanetSurfaceSpec Spec => _s;
            /// <summary>The ground points the path stands on (tiles, the big platforms' footprints).</summary>
            public IList<Vector2> Tiles { get; private set; }

            /// <summary>
            /// What the ground MESH shows: floating biomes draw only the gas there (the islands, deck, floors and tower are crisp
            /// boxes, <see cref="PlanetPipes"/>; owner 2026-12-05: the height grid's 45° walls were sawtooth); queries still see them.
            /// </summary>
            public void RenderSample(float s, float t, out float h, out Color mask)
            {
                s = W(s);
                if (!_s.Floating) { Sample(s, t, out h, out mask); return; }
                h = _s.SeaLevel + (Fbm((new Vector3(s, t, 0) + _off) / 5f, 3) - 0.5f) * 0.35f; // as SampleFloating's sea
                mask = new Color(1, 0, 0, 0.2f);
            }
            public float RenderHeight(float s, float t) { RenderSample(s, t, out float h, out _); return h; }
            public float RenderBed(float s, float t) => _s.Floating ? 0 : Bed(s, t);
            public DeckField Deck => _deck;

            private readonly DeckField _deck;

            public Field(PlanetSurfaceSpec s, int seed, DistanceField dist, IList<Vector2> tiles, Rect view)
            {
                _s = s; _dist = dist; Tiles = tiles;
                if (s.Floating) _deck = new DeckField(tiles);
                var rng = new System.Random(seed);
                _off = new Vector3((float)rng.NextDouble() * 1000, (float)rng.NextDouble() * 1000, (float)rng.NextDouble() * 1000);
                // the map's identity (owner 2026-12-04): one of its biome's, from the map's seed — the ground's overall character
                var ids = s.Identities != null && s.Identities.Length > 0 ? s.Identities : new[] { new AreaIdentity { Name = "plain", LandmarkEvery = 0 } };
                Id = ids[rng.Next(ids.Length)];
                if (ForceIdentity != null) Id = Array.Find(ids, i => i.Name == ForceIdentity) ?? Id;
                // the zones (owner 2026-12-04): organic patches over all the camera can show, each with its biome's zone type
                if (tiles.Count > 0)
                {
                    Zones = new ZonePatches(view, dist.At, ZoneType.For(s.Biome), tiles[0], seed ^ 0x2A7E, s.Floating);
                    Fields = new ZoneFields(Zones, dist.At);
                    if (s.Floating) CutIslands(s);
                    // the defining zone's landmark: at its deepest spot, as big as the zone allows
                    foreach (var p in Zones.Patches)
                    {
                        if (p.Size == 0 || p.Type == null || p.Type.Role != ZoneRole.Defining) continue;
                        // its deepest spot that keeps clear of the path (the landmark looms beside it, never over the tiles)
                        Vector2 at = p.Centroid; float depth = 0, bestScore = float.MinValue;
                        foreach (int c in Zones.Cells[p.Id])
                        {
                            var q = Zones.CellCentre(c); float pd = dist.At(q.x, q.y);
                            if (pd < 8) continue;
                            // in the camera's wedge: 8–12 units off the path's line, as deep in its zone as that allows
                            float score = Mathf.Min(Zones.EdgeDist[c], 6) - Mathf.Max(0, pd - 12) * 1.5f;
                            if (score > bestScore) { bestScore = score; at = q; depth = Zones.EdgeDist[c]; }
                        }
                        float r = Mathf.Min(Mathf.Clamp(depth * 1.5f, Id.LandmarkRadius * 0.6f, Id.LandmarkRadius), dist.At(at.x, at.y) - 3);
                        if (Zones.Rects != null)
                        {
                            // floating: the tower stands on its island, its walls set back from the island's edge
                            var au = GridUV(at.x, at.y);
                            var isl = Solids[p.Id].Find(r0 => r0.Contains(au));
                            if (isl.width <= 0) isl = Largest(p.Id);
                            float room = Mathf.Min(Mathf.Min(au.x - isl.xMin, isl.xMax - au.x), Mathf.Min(au.y - isl.yMin, isl.yMax - au.y)) - IslandGap - 0.8f;
                            r = Mathf.Min(r, room / 0.45f);
                        }
                        // it faces the path: the volcano's notch and lava channel, the crater's furrow point down the distance field's slope
                        var toPath = -new Vector2(dist.At(at.x + 1, at.y) - dist.At(at.x - 1, at.y), dist.At(at.x, at.y + 1) - dist.At(at.x, at.y - 1));
                        toPath = toPath.sqrMagnitude > 1e-6f ? toPath.normalized : Vector2.down;
                        Landmarks.Add(new Landmark { Kind = Id.Landmark, S = at.x, T = at.y, Radius = r, Height = Id.LandmarkHeight * Mathf.Lerp(0.9f, 1f, (float)rng.NextDouble()), Lean = toPath, Seed = (float)rng.NextDouble() * 100 });
                    }
                    if (s.Floating) PlaceBlocks(s, dist, rng);
                }
            }

            /// <summary>
            /// Floating mode: each island zone's solid pieces (the tiles' grid frame): its rectangle, set back <see cref="IslandGap"/>
            /// from its neighbours, less the gas round the path's walkway (<see cref="WalkwayGap"/>) and whatever the path walls in
            /// (owner 2026-12-05: "path should not be on a big platform, but on a thin walkway; if enclosed middle zone in path, it
            /// must be a cloud / fluid zone"), cut into at most four clean rectangles. Empty for the gas zones.
            /// </summary>
            public List<Rect>[] Solids;

            /// <summary>Floating mode: open gas between the walkway's edge and an island.</summary>
            public const float WalkwayGap = 1.2f;

            /// <summary>Floating mode: an island piece's shortest side (narrower slivers stay gas).</summary>
            public const float MinPiece = 3f;

            public Rect Largest(int patch)
            {
                var best = new Rect();
                if (Solids?[patch] != null) foreach (var r in Solids[patch]) if (r.width * r.height > best.width * best.height) best = r;
                return best;
            }

            private void CutIslands(PlanetSurfaceSpec s)
            {
                Solids = new List<Rect>[Zones.Patches.Count];
                var enclosed = Zones.Enclosed();
                const float q = 0.5f;
                foreach (var p in Zones.Patches)
                {
                    Solids[p.Id] = new List<Rect>();
                    if (p.Id == 0 || !IsIsland(p.Type) || Zones.Rects[p.Id].width <= 0) continue;
                    var r = Zones.Rects[p.Id];
                    r = Rect.MinMaxRect(r.xMin + IslandGap, r.yMin + IslandGap, r.xMax - IslandGap, r.yMax - IslandGap);
                    int nx = Mathf.FloorToInt(r.width / q), ny = Mathf.FloorToInt(r.height / q);
                    if (nx <= 0 || ny <= 0) continue;
                    var free = new bool[nx, ny];
                    for (int i = 0; i < nx; i++)
                        for (int j = 0; j < ny; j++)
                        {
                            var st = FromGridUV(r.xMin + (i + 0.5f) * q, r.yMin + (j + 0.5f) * q);
                            free[i, j] = _deck.At(st.x, st.y) > s.DeckHalfWidth + WalkwayGap && !enclosed[Zones.IndexAt(st.x, st.y)];
                        }
                    // the largest free rectangle, again and again (a histogram sweep per row), while pieces are big enough
                    for (int piece = 0; piece < 4; piece++)
                    {
                        var hist = new int[nx]; int bi = 0, bj = 0, bw = 0, bh = 0;
                        for (int j = 0; j < ny; j++)
                        {
                            for (int i = 0; i < nx; i++) hist[i] = free[i, j] ? hist[i] + 1 : 0;
                            for (int i = 0; i < nx; i++)
                            {
                                int h = int.MaxValue;
                                for (int k = i; k < nx && hist[k] > 0; k++)
                                {
                                    h = Mathf.Min(h, hist[k]);
                                    int w = k - i + 1;
                                    if (w * q < MinPiece || h * q < MinPiece) continue;
                                    if (w * h > bw * bh) { bi = i; bj = j - h + 1; bw = w; bh = h; }
                                }
                            }
                        }
                        if (bw == 0) break;
                        Solids[p.Id].Add(new Rect(r.xMin + bi * q, r.yMin + bj * q, bw * q, bh * q));
                        for (int i = bi; i < bi + bw; i++) for (int j = bj; j < bj + bh; j++) free[i, j] = false;
                    }
                }
            }

            /// <summary>Floating mode: a zone that is an island (owner 2026-12-05: "the zones ARE the island"); the fluid and the
            /// vegetation-like drift zones are open gas.</summary>
            public static bool IsIsland(ZoneType t) => t != null && t.Role != ZoneRole.Fluid && t.Role != ZoneRole.Vegetation && t.Role != ZoneRole.Path;

            /// <summary>Floating mode: one floor of a building (world units).</summary>
            public const float FloorHeight = 1.4f;

            /// <summary>Floating mode: the rig tower's levels (half size, top height; × the landmark's square half and its tower height).</summary>
            public static readonly Vector2[] TowerLevels = { new Vector2(1f, 0.45f), new Vector2(0.74f, 0.75f), new Vector2(0.5f, 1f) };

            /// <summary>Floating mode: the gas between two neighbouring islands is twice this (each keeps it from its rectangle's edge).</summary>
            public const float IslandGap = 0.8f;

            /// <summary>
            /// Floating mode: each island zone's whole rectangle is solid at the deck's height; on it 0–2 raised storeys (a step or
            /// two up, or one stacked on another), axis-aligned like the island so every wall runs parallel ("intelligent
            /// construction"), set back from its edge and clear of the path. The landing pad stays flat.
            /// </summary>
            private void PlaceBlocks(PlanetSurfaceSpec s, DistanceField dist, System.Random rng)
            {
                float R(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
                bool ClearOfPath(Rect r) // r in the grid frame
                {
                    for (float x = r.xMin - 0.5f; x <= r.xMax + 0.5f; x += 1) for (float y = r.yMin - 0.5f; y <= r.yMax + 0.5f; y += 1)
                    {
                        var q = FromGridUV(x, y);
                        if (_deck.At(q.x, q.y) < s.DeckHalfWidth + 1.5f) return false;
                    }
                    return true;
                }
                foreach (var p in Zones.Patches)
                {
                    if (p.Id == 0 || !IsIsland(p.Type) || p.Type.Role == ZoneRole.Clearing || p.Type.Role == ZoneRole.Defining) continue;
                    var isl = Largest(p.Id);
                    var inner = Rect.MinMaxRect(isl.xMin + 1, isl.yMin + 1, isl.xMax - 1, isl.yMax - 1);
                    if (inner.width < 3 || inner.height < 3) continue;
                    // multi-layered (owner 2026-12-05: "easily 2-3 floors where there's place"): 1–2 buildings side by side,
                    // each stacked a second floor where its roof has room and a third on top of that
                    int bases = rng.Next(1, 3);
                    var level1 = new List<Rect>();
                    for (int attempt = 0; attempt < 20 && level1.Count < bases; attempt++)
                    {
                        float w = inner.width * (bases == 1 ? R(0.5f, 0.8f) : R(0.35f, 0.55f)), hgt = inner.height * (bases == 1 ? R(0.5f, 0.8f) : R(0.35f, 0.55f));
                        var r = new Rect(R(inner.xMin, inner.xMax - w), R(inner.yMin, inner.yMax - hgt), w, hgt);
                        if (r.width < 2.5f || r.height < 2.5f || !ClearOfPath(r)) continue;
                        if (level1.Exists(o => Rect.MinMaxRect(o.xMin - 1.2f, o.yMin - 1.2f, o.xMax + 1.2f, o.yMax + 1.2f).Overlaps(r))) continue;
                        level1.Add(r);
                        float top = s.BedHeight + FloorHeight * (1 + rng.Next(2) * 0.4f);
                        Blocks.Add((r.center, r.size / 2, top));
                        var host = r;
                        for (int floor = 2; floor <= 3; floor++)
                        {
                            float side = Mathf.Min(host.width, host.height);
                            if (side < (floor == 2 ? 3.6f : 3f) || rng.NextDouble() > (floor == 2 ? 0.9f : 0.7f)) break;
                            float fw = host.width * R(0.55f, 0.8f), fh = host.height * R(0.55f, 0.8f);
                            // set back from the floor below, flush to one of its sides now and then (a stepped silhouette)
                            float fx = rng.Next(3) == 0 ? host.xMin + 0.4f : rng.Next(2) == 0 ? host.xMax - 0.4f - fw : R(host.xMin + 0.6f, host.xMax - 0.6f - fw);
                            float fy = R(host.yMin + 0.6f, Mathf.Max(host.yMin + 0.6f, host.yMax - 0.6f - fh));
                            var up = new Rect(Mathf.Clamp(fx, host.xMin + 0.4f, host.xMax - 0.4f - fw), fy, fw, fh);
                            if (up.width < 2f || up.height < 2f) break;
                            top += FloorHeight;
                            Blocks.Add((up.center, up.size / 2, top));
                            host = up;
                        }
                    }
                }
            }

            /// <summary>Floating mode's ground (<see cref="PlanetSurfaceSpec.Floating"/>): the gas sea, the path's deck, the blocks.</summary>
            private void SampleFloating(float s, float t, out float h, out Color mask)
            {
                var p = new Vector3(s, t, 0) + _off;
                float d = _dist.At(s, t);
                // the sea: a gently heaving surface of the liquid
                h = _s.SeaLevel + (Fbm(p / 5f, 3) - 0.5f) * 0.35f;
                float liquid = 1, crust = 0, solid = 0, ash = 0.2f;
                // the path's deck: flat at the bed, sheer walls down to the sea, square with the tiles
                float deck = 1 - Smooth(_s.DeckHalfWidth, _s.DeckHalfWidth + 0.18f, _deck.At(s, t));
                var g = GridUV(s, t); // islands, storeys and the tower are square with the tiles too
                if (deck > 0) { h = Mathf.Lerp(h, _s.BedHeight, deck); solid = Mathf.Max(solid, deck); }
                // the island: its zone's whole rectangle at the deck's height, a gap of gas to the next (owner 2026-12-05)
                var zp = Zones.RectAt(s, t);
                if (zp != null && IsIsland(zp.Type))
                {
                    float e = -1; // how far inside its solid pieces
                    foreach (var r in Solids[zp.Id]) e = Mathf.Max(e, Mathf.Min(Mathf.Min(g.x - r.xMin, r.xMax - g.x), Mathf.Min(g.y - r.yMin, r.yMax - g.y)));
                    float inside = Smooth(-0.05f, 0.18f, e);
                    if (inside > 0)
                    {
                        // plated all over (the pack's ground textures are clouds); the zones differ by their tone, storeys and props
                        h = Mathf.Max(h, Mathf.Lerp(h, _s.BedHeight, inside)); solid = Mathf.Max(solid, inside);
                        crust = Mathf.Max(crust, inside);
                    }
                }
                // its raised storeys: flat tops, vertical walls (a soft edge of one vertex spacing)
                foreach (var b in Blocks)
                {
                    float e = Mathf.Max(Mathf.Abs(g.x - b.C.x) - b.Half.x, Mathf.Abs(g.y - b.C.y) - b.Half.y);
                    float inside = 1 - Smooth(-0.05f, 0.18f, e);
                    if (inside <= 0) continue;
                    h = Mathf.Max(h, Mathf.Lerp(h, b.Top, inside));
                    solid = Mathf.Max(solid, inside); crust = Mathf.Max(crust, inside);
                }
                // the landmark: a tall square tower block the rig stands on
                foreach (var v in Landmarks)
                {
                    // a stepped tower, three levels (owner 2026-12-05: "multi layered")
                    var rel = g - GridUV(v.S, v.T);
                    for (int k = 0; k < TowerLevels.Length; k++)
                    {
                        float half = v.Radius * 0.45f * TowerLevels[k].x, e = Mathf.Max(Mathf.Abs(rel.x), Mathf.Abs(rel.y)) - half;
                        float inside = 1 - Smooth(-0.05f, 0.25f, e);
                        if (inside <= 0) continue;
                        h = Mathf.Max(h, Mathf.Lerp(h, v.Height * 0.55f * TowerLevels[k].y, inside));
                        solid = Mathf.Max(solid, inside); crust = Mathf.Max(crust, inside);
                    }
                }
                h = SoftMin(h, _s.Envelope(d), 0.4f); // the view's envelope still holds beside the path
                // the liquid by height, not by footprint: walls take the cliff look instead of a stretched gas smear
                liquid = 1 - Smooth(_s.SeaLevel + 0.25f, _s.SeaLevel + 0.6f, h);
                mask = new Color(Mathf.Clamp01(liquid), 0, Mathf.Clamp01(crust), ash);
            }

            public float Height(float s, float t) { Sample(s, t, out float h, out _); return h; }

            /// <summary>1 on the path's bed (under and right around the tiles), fading to 0 where the landscape takes over.</summary>
            /// <summary>A Looping path's lap (0 = none) and its start: every sample is taken within one lap, so the ring's ends meet.</summary>
            public float Wrap, WrapS0;
            private float W(float s) => Wrap > 0 ? WrapS0 + Mathf.Repeat(s - WrapS0, Wrap) : s;

            public float Bed(float s, float t) => BedAt(W(s), t);
            private float BedAt(float s, float t) => _deck != null
                ? 1 - Smooth(_s.DeckHalfWidth - 0.15f, _s.DeckHalfWidth + 0.05f, _deck.At(s, t)) // floating: the deck's grating, square with the tiles
                : 1 - Smooth(_s.BedFlat, _s.BedFlat + _s.BedRamp * 0.6f, _dist.At(s, t));

            /// <summary>The ground's tone there (0 dark and cool .. 1 light and warm; the zone's).</summary>
            public float Tone(float s, float t) => Fields != null ? Fields.Tone(W(s), t) : 0.5f;

            /// <summary>The zone's own ground texture's share there (0..1).</summary>
            public float Special(float s, float t) => Fields != null ? Fields.Special(W(s), t) : 0;

            public void Sample(float s, float t, out float h, out Color mask)
            {
                s = W(s);
                if (_s.Floating) { SampleFloating(s, t, out h, out mask); return; }
                var p = new Vector3(s, t, 0) + _off;
                float d = _dist.At(s, t);
                float lava = 0, crust = 0, ash = 0.3f;
                float relief = 0.5f, lift = 0, rough = 0, dunes = 0, terr = 0, liquid = 0;
                if (Fields != null)
                {
                    var zv = Fields.At(s, t);
                    relief = zv.Relief; lift = zv.Lift; rough = zv.Rough; dunes = zv.Dunes; terr = zv.Terraces; ash = zv.Ash; crust = zv.Crust; liquid = zv.Liquid;
                }
                // the zone's ground: rolling hills by its relief (the identity's character), a plateau's lift or a basin's dip,
                // jagged rock, ash dunes (long crests across the path's direction, so they read from the camera)
                float scale = _s.PlateauScale * Id.Scale * 0.6f;
                float round = Fbm(p / scale, 4) - 0.45f;
                float ridge = 1 - Mathf.Abs(2 * Fbm(p / (scale * 0.7f) + new Vector3(13, 3, 7), 4) - 1);
                float n = Mathf.Lerp(round, (ridge * ridge - 0.3f) * 1.4f, Id.Ridged * 0.5f);
                h = n * 2 * _s.PlateauHeight * Id.Relief * relief * 0.6f + lift;
                h += rough * (Mathf.Pow(1 - Mathf.Abs(2 * Fbm(p / 1.6f + new Vector3(4, 1, 9), 3) - 1), 2) - 0.35f) * 1.6f;
                if (dunes > 0)
                {
                    float wave = Mathf.Sin(s * 0.55f + Fbm(p / 6f, 2) * 6f);
                    h += dunes * (Mathf.Abs(wave) * -1 + 0.6f) * 0.9f;
                }
                if (terr > 0)
                {
                    float stepH = _s.TerraceStep, k = Mathf.Floor(h / stepH), fr = h / stepH - k;
                    h = Mathf.Lerp(h, (k + Smooth(0.8f, 0.97f, fr)) * stepH, terr);
                }
                h += (Fbm(p / 2.2f + new Vector3(5, 9, 2), 3) - 0.5f) * _s.Rubble * Id.Rubble * 1.2f; // fine grain
                // the fluid zones' liquid: a flat body with a crusted shore
                if (liquid > 0.01f)
                {
                    h = Mathf.Lerp(h, Mathf.Min(h, _s.LakeLevel), Smooth(0f, 0.5f, liquid));
                    lava = Mathf.Max(lava, Smooth(0.45f, 0.75f, liquid));
                    crust = Mathf.Max(crust, Smooth(0f, 0.45f, liquid) * 0.8f);
                }
                foreach (var v in Landmarks) ShapeLandmark(v, p, s, t, ref h, ref lava, ref crust);
                // the view's envelope beside the path (a soft min: the ground bends under it, never a flat cut)
                h = SoftMin(h, _s.Envelope(d), 0.8f);
                h = -SoftMin(-h, _s.Floor(d), 0.8f); // nor a chasm: the board never hangs over a drop
                // the path's bed: level with the tiles (slabs half sunk in), rising back into the landscape over a few units,
                // a little rubble rim right beside the tiles
                float bed = Smooth(_s.BedFlat, _s.BedFlat + _s.BedRamp, d);
                float rim = Mathf.Exp(-(d - _s.BedFlat - 0.3f) * (d - _s.BedFlat - 0.3f) * 6) * 0.12f * (0.5f + Fbm(p / 0.7f, 2));
                h = Mathf.Lerp(_s.BedHeight, h, bed) + rim;
                lava *= bed; crust *= bed;
                mask = new Color(Mathf.Clamp01(lava), 0, Mathf.Clamp01(crust), Mathf.Clamp01(ash));
            }

            private static void ShapeLandmark(Landmark v, Vector3 p, float s, float t, ref float h, ref float lava, ref float crust)
            {
                var rel = new Vector2(s - v.S, t - v.T);
                float vd = rel.magnitude / v.Radius;
                if (vd > 1.4f) return;
                switch (v.Kind)
                {
                    case LandmarkKind.Volcano:
                    {
                        // a mountain, not a cone (owner 2026-12-04): an uneven outline, concave flanks cut by gullies, a ragged caldera rim
                        // with a notch facing the path and a lava channel running down from it
                        float ang = Mathf.Atan2(rel.y, rel.x);
                        float facing = rel.sqrMagnitude > 1e-6f ? Vector2.Dot(rel.normalized, v.Lean) : 0;
                        float outline = 1 + 0.18f * Mathf.Sin(ang * 2 + v.Seed) + 0.1f * Mathf.Sin(ang * 3 + v.Seed * 1.7f) + 0.08f * facing; // longer towards the path
                        float u = vd / outline;
                        if (u > 1.25f) break;
                        float body = Mathf.Max(0, 1 - u);
                        float shape = Mathf.Pow(body, 1.7f) * v.Height;                        // concave: steep near the top, a long foot
                        float gully = Mathf.Pow(Mathf.Abs(Mathf.Sin(ang * 7 + Fbm(p / 4f, 2) * 4 + v.Seed)), 3);
                        shape -= gully * Mathf.Clamp01((u - 0.15f) * 3) * Mathf.Clamp01((0.95f - u) * 4) * v.Height * 0.07f;
                        shape += (Fbm(p / 2.5f, 3) - 0.5f) * body * 2f;                         // rock texture on the flanks
                        // the caldera: a rim with a broken edge and a notch on the path's side, a lava-filled crater inside
                        float rimR = 0.16f + 0.02f * Mathf.Sin(ang * 5 + v.Seed);
                        float notch = Mathf.Clamp01((facing - 0.85f) / 0.15f);
                        if (u < rimR) { float c = (rimR - u) / rimR; shape -= c * c * v.Height * 0.22f; lava = Mathf.Max(lava, Mathf.Clamp01(c * 3)); }
                        shape -= notch * Mathf.Clamp01((0.3f - u) / 0.15f) * v.Height * 0.12f;
                        h = Mathf.Max(h, shape);
                        // the lava channel from the notch down the flank towards the path
                        float side = rel.sqrMagnitude > 1e-6f ? Mathf.Abs(Vector2.Dot(rel.normalized, new Vector2(-v.Lean.y, v.Lean.x))) * vd : 1;
                        float chW = 0.05f + 0.04f * u + Mathf.Sin(vd * 9 + v.Seed) * 0.01f;
                        if (facing > 0 && u > rimR * 0.8f && u < 1.0f) lava = Mathf.Max(lava, Mathf.Clamp01((chW - side) / 0.02f) * Mathf.Clamp01((1.0f - u) * 5));
                        crust = Mathf.Max(crust, body * 0.35f);
                        break;
                    }
                    case LandmarkKind.Hill:
                    {
                        // a crooked hill: its top leans off its middle, the more the higher, with a little flat on top for its piece
                        float up = Mathf.Max(0, 1 - vd);
                        var q = rel - v.Lean * v.Radius * 0.3f * up;
                        float qd = q.magnitude / v.Radius;
                        float body = Mathf.Max(0, 1 - qd);
                        float shape = Mathf.Min(body * body * (3 - 2 * body), 0.93f) * v.Height + (Fbm(p / 2.6f, 2) - 0.5f) * body * 1.4f;
                        h = Mathf.Max(h, shape);
                        break;
                    }
                    case LandmarkKind.Crater:
                    {
                        // an impact crater: a raised rim round a sunk floor where its piece lies
                        float rimH = Mathf.Exp(-(vd - 0.8f) * (vd - 0.8f) * 18) * v.Height;
                        float floor = vd < 0.75f ? -Smooth(0.75f, 0.45f, vd) * 0.6f : 0;
                        float blend = Smooth(1.4f, 1.0f, vd);
                        h = Mathf.Lerp(h, Mathf.Max(h * 0.4f, 0) * (vd < 0.75f ? 0.2f : 1) + rimH + floor, blend);
                        crust = Mathf.Max(crust, (vd < 0.8f ? 0.7f : 0.3f) * blend);
                        // the furrow it dug coming down, towards the path: a trench with raised lips, the rim torn open there
                        float alongF = Vector2.Dot(rel, v.Lean) / v.Radius, acrossF = Mathf.Abs(Vector2.Dot(rel, new Vector2(-v.Lean.y, v.Lean.x))) / v.Radius;
                        if (alongF > 0.3f && alongF < 2.2f)
                        {
                            float fade = Mathf.Clamp01((2.2f - alongF) / 0.8f), w = 0.22f;
                            float trench = Mathf.Clamp01(1 - acrossF / w), lip = Mathf.Exp(-(acrossF - w) * (acrossF - w) * 120);
                            h += (-trench * trench * 0.7f + lip * 0.35f) * fade;
                            crust = Mathf.Max(crust, trench * fade * 0.8f);
                        }
                        break;
                    }
                }
            }

            private static float SoftMin(float a, float b, float k)
            {
                float hh = Mathf.Clamp01(0.5f + 0.5f * (b - a) / k);
                return Mathf.Lerp(b, a, hh) - k * hh * (1 - hh);
            }
        }

        /// <summary>The grey tiling detail texture the terrain shader multiplies (seamless fractal noise).</summary>
        public static Texture2D Detail()
        {
            const int S = 256;
            var tex = new Texture2D(S, S, TextureFormat.R8, true) { wrapMode = TextureWrapMode.Repeat, name = "surface_detail" };
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = x / (float)S * Mathf.PI * 2, v = y / (float)S * Mathf.PI * 2;
                    var p = new Vector3(Mathf.Cos(u) * 1.6f, Mathf.Sin(u) * 1.6f + Mathf.Cos(v) * 1.6f, Mathf.Sin(v) * 1.6f) + Vector3.one * 5;
                    float n = Fbm(p * 1.8f, 5);
                    px[y * S + x] = new Color(n, n, n, 1);
                }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        // ---- noise -----------------------------------------------------------------------------------------------------------

        private static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / Mathf.Max(1e-6f, b - a));
            return t * t * (3 - 2 * t);
        }

        private static float Hash(int x, int y, int z)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + z * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / (float)0xFFFFFF;
            }
        }

        private static float Value(Vector3 p)
        {
            int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y), z = Mathf.FloorToInt(p.z);
            float fx = p.x - x, fy = p.y - y, fz = p.z - z;
            fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy); fz = fz * fz * (3 - 2 * fz);
            float L(float a, float b, float t) => a + (b - a) * t;
            return L(L(L(Hash(x, y, z), Hash(x + 1, y, z), fx), L(Hash(x, y + 1, z), Hash(x + 1, y + 1, z), fx), fy),
                     L(L(Hash(x, y, z + 1), Hash(x + 1, y, z + 1), fx), L(Hash(x, y + 1, z + 1), Hash(x + 1, y + 1, z + 1), fx), fy), fz);
        }

        public static float Fbm(Vector3 p, int octaves)
        {
            float sum = 0, amp = 0.5f, norm = 0;
            for (int i = 0; i < octaves; i++) { sum += Value(p) * amp; norm += amp; amp *= 0.5f; p *= 2.03f; }
            return sum / norm;
        }
    }

    /// <summary>A biome's ground (<see cref="PlanetSurfaceGen"/>). World units (a tile is 1.35 wide; slabs 0.35 deep, ground 0.37 under their top).</summary>
    [Serializable]
    public sealed class PlanetSurfaceSpec
    {
        public string Biome;
        /// <summary>Chunk size; vertex spacing near the path (within NearBand), further out (MidBand) and beyond.</summary>
        public float Chunk = 16, NearStep = 0.33f, MidStep = 0.5f, FarStep = 1.6f, NearBand = 14, MidBand = 30; // finer mid ground: lakes and zone edges (owner 2026-12-04)
        public float DistCell = 0.5f, LightCell = 1f, SkirtDepth = 1.5f;
        /// <summary>The path's bed: flat out to BedFlat from a tile centre at BedHeight (above the ground radius: the slabs sit in it), back to the landscape over BedRamp.</summary>
        public float BedFlat = 0.85f, BedRamp = 3.5f, BedHeight = 0.02f;
        /// <summary>How far a path tile's slab stands out of its bed (its shadow's height).</summary>
        public float TileRise = 0.33f;
        public float PlateauScale = 24, PlateauHeight = 6f, TerraceStep = 1.3f, NearRelief = 0.6f, Rubble = 0.28f;
        public float ChannelScale = 60, ChannelWidth = 1.6f, ChannelDepth = 0.9f;
        /// <summary>A lake's surface (under the bed's level).</summary>
        public float LakeLevel = -0.7f;
        /// <summary>
        /// The view's envelope beside the path (owner 2026-12-04, "consider the viewing angle"): the camera looks down at 45° from
        /// behind the worm, so the ground right beside the path rises at most ViewSlope per unit (never hiding the tiles); from
        /// ViewFree out (well to the side of what it looks at) it may climb steeply into landmarks.
        /// </summary>
        public float ViewSlope = 0.6f, ViewFree = 4.5f, FreeSlope = 3f;

        public float Envelope(float d) => BedHeight + Mathf.Max(0, d - BedFlat - 1.2f) * ViewSlope + Mathf.Max(0, d - ViewFree) * FreeSlope;

        /// <summary>How deep the ground may sink beside the path (below the bed): gently, a drop beside the tiles reads as the board hanging over a void.</summary>
        public float Floor(float d) => 0.4f - BedHeight + Mathf.Max(0, d - BedFlat - 1.2f) * ViewSlope + Mathf.Max(0, d - 8) * 1.5f;
        public int Craters = 3;
        /// <summary>
        /// Floating mode (owner 2026-12-05, the gas giant: "outside of the path should be free air"): the ground off the path is a sea
        /// of the biome's liquid (gas) at <see cref="SeaLevel"/>; the path runs on a deck (<see cref="DeckHalfWidth"/>) with sheer
        /// walls; the only other solid ground is blocky, square buildings — one per building zone (Feature, Clearing), sized
        /// <see cref="BlockMin"/>..<see cref="BlockMax"/>, flat-topped with vertical walls — and the landmark's tall block.
        /// Every other biome keeps the landscape generator.
        /// </summary>
        public bool Floating;
        public float SeaLevel = -2.6f, DeckHalfWidth = 1.2f, BlockMin = 4f, BlockMax = 8f;
        /// <summary>The identities a map of this biome may have (owner 2026-12-04), one picked per map.</summary>
        public AreaIdentity[] Identities;
        /// <summary>The sun in the local frame, strip coordinates (x across, y up, z along): low, from the left and a little ahead: relief and shadows read from the camera.</summary>
        public Vector3 Sun = new Vector3(-0.8f, 0.45f, 0.25f);
        /// <summary>The biome's scenery set (null: bare ground).</summary>
        public SceneSet Scenery;

        public static readonly PlanetSurfaceSpec[] All =
        {
            // lava (owner 2026-12-04 identities): soft ash hills under a smoking volcano; stark jagged peaks under a giant one that
            // spits fire past the top of the screen; a basin of wide lava lakes
            new PlanetSurfaceSpec
            {
                Biome = "lava", Scenery = SceneSet.Lava, Identities = new[]
                {
                    new AreaIdentity { Name = "ash hills", Relief = 0.55f, Terraces = 0.1f, Ridged = 0, Scale = 1.4f, Rubble = 0.5f, Channels = 0,
                        Landmark = LandmarkKind.Volcano, LandmarkRadius = 13, LandmarkHeight = 40, LandmarkEvery = 55, LandmarkGap = 8.5f },
                    new AreaIdentity { Name = "jagged peaks", Relief = 1.5f, Terraces = 1, Ridged = 0.85f, Scale = 0.9f, Rubble = 1.1f, Channels = 0,
                        Landmark = LandmarkKind.Volcano, LandmarkRadius = 15, LandmarkHeight = 48, LandmarkEvery = 60, LandmarkGap = 9.5f },
                    new AreaIdentity { Name = "lava lakes", Relief = 0.7f, Terraces = 0.6f, Ridged = 0.2f, Scale = 1.1f, Rubble = 0.8f, Channels = 0,
                        Landmark = LandmarkKind.Volcano, LandmarkRadius = 14, LandmarkHeight = 44, LandmarkEvery = 55, LandmarkGap = 9 },
                },
            },
            // the swamp: low wet bog lowlands of slime pools, or mossy mounds of groves; the witch hut on its crooked hill
            new PlanetSurfaceSpec
            {
                Biome = "toxic_swamp", Scenery = SceneSet.ToxicSwamp, PlateauHeight = 2.4f, TerraceStep = 0.9f, NearRelief = 0.45f, Rubble = 0.18f,
                ChannelScale = 44, ChannelWidth = 2.6f, ChannelDepth = 0.55f, Craters = 2, LakeLevel = -0.45f, Identities = new[]
                {
                    new AreaIdentity { Name = "bog lowlands", Relief = 0.6f, Terraces = 0, Ridged = 0, Scale = 1.4f, Rubble = 0.5f, Channels = 0,
                        Landmark = LandmarkKind.Hill, LandmarkRadius = 9, LandmarkHeight = 14, LandmarkEvery = 45, LandmarkGap = 6.5f, LandmarkProp = "hut", LandmarkPropSize = 6 },
                    new AreaIdentity { Name = "mossy mounds", Relief = 1.6f, Terraces = 0.15f, Ridged = 0, Scale = 0.9f, Rubble = 0.7f, Channels = 0,
                        Landmark = LandmarkKind.Hill, LandmarkRadius = 10, LandmarkHeight = 16, LandmarkEvery = 45, LandmarkGap = 7, LandmarkProp = "hut", LandmarkPropSize = 6.5f },
                },
            },
            // the gas giant (owner 2026-12-04): flat refinery decks, or terraced storm shelves; the great extraction rig towers on its hill
            // (the defining zone lies in the path's last third, ~130 units out: hill and derrick must be tall to clear the horizon)
            new PlanetSurfaceSpec
            {
                // the path on a thin walkway (owner 2026-12-05: "not on a big platform"): just wider than a tile (GlobeCell 1.35)
                Biome = "gas_giant", Scenery = SceneSet.GasGiant, Floating = true, DeckHalfWidth = 0.75f, PlateauHeight = 3.5f, TerraceStep = 1.0f, NearRelief = 0.4f, Rubble = 0.2f,
                ChannelScale = 50, ChannelWidth = 2f, ChannelDepth = 0.7f, Craters = 2, LakeLevel = -0.6f, Identities = new[]
                {
                    new AreaIdentity { Name = "refinery decks", Relief = 0.5f, Terraces = 0.8f, Ridged = 0.1f, Scale = 1.3f, Rubble = 0.5f, Channels = 0,
                        Landmark = LandmarkKind.Hill, LandmarkRadius = 12, LandmarkHeight = 28, LandmarkEvery = 50, LandmarkGap = 8, LandmarkProp = "rig", LandmarkPropSize = 12 },
                    new AreaIdentity { Name = "storm shelves", Relief = 1.2f, Terraces = 1, Ridged = 0.4f, Scale = 1f, Rubble = 0.8f, Channels = 0,
                        Landmark = LandmarkKind.Hill, LandmarkRadius = 13, LandmarkHeight = 32, LandmarkEvery = 50, LandmarkGap = 8.5f, LandmarkProp = "rig", LandmarkPropSize = 13 },
                },
            },
            // the shipwreck: a flat crash plain, or ridges of scrap; the great wreck lies in the crater it made
            new PlanetSurfaceSpec
            {
                Biome = "shipwreck", Scenery = SceneSet.Shipwreck, PlateauHeight = 4f, TerraceStep = 1.2f, NearRelief = 0.55f, Rubble = 0.36f,
                ChannelScale = 52, ChannelWidth = 1.3f, ChannelDepth = 0.8f, Craters = 4, Identities = new[]
                {
                    new AreaIdentity { Name = "crash plain", Relief = 0.45f, Terraces = 0.4f, Ridged = 0, Scale = 1.3f, Rubble = 0.8f, Channels = 0,
                        Landmark = LandmarkKind.Crater, LandmarkRadius = 6, LandmarkHeight = 1.5f, LandmarkEvery = 45, LandmarkGap = 7.5f, LandmarkProp = "wreck", LandmarkPropSize = 10 },
                    new AreaIdentity { Name = "scrap ridges", Relief = 1.3f, Terraces = 1, Ridged = 0.7f, Scale = 1f, Rubble = 1.1f, Channels = 0,
                        Landmark = LandmarkKind.Crater, LandmarkRadius = 7, LandmarkHeight = 2f, LandmarkEvery = 45, LandmarkGap = 8, LandmarkProp = "wreck", LandmarkPropSize = 11 },
                },
            },
        };

        public static PlanetSurfaceSpec For(string biome) => Array.Find(All, s => s.Biome == biome);
    }
}
