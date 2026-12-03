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
            public Vector3[] Vertices; public Vector3[] Normals; public Vector2[] Uv; public Vector2[] Uv2; public Vector2[] Uv3; public Color[] Colors; public int[] Triangles;
            public float Step;
        }

        public sealed class Result
        {
            public List<ChunkData> Chunks = new List<ChunkData>();
            public Rect Area;
            public List<Vector3> Volcanoes = new List<Vector3>(); // s, t, height
            public float InnerBand, OuterBand;
            /// <summary>The ground's height at a strip point (bilinear over the coarse grid; scenery placement).</summary>
            public Func<float, float, float> HeightAt;
            /// <summary>The exact ground height (the fine field; scenery and critters stand on it).</summary>
            public Func<float, float, float> GroundAt;
            /// <summary>Molten lava there (0..1), the ground's steepness (0 flat .. 1 vertical), the distance to the nearest tile.</summary>
            public Func<float, float, float> LavaAt, SlopeAt, PathDistance;
            /// <summary>Sunlight at a spot, ~half a unit over the ground (1 lit, 0 in a cast shadow), and the light of lava near it.</summary>
            public Func<float, float, float> ShadowAt, GlowAt;
            /// <summary>The standing and lying scenery of this map (<see cref="PlanetScenery"/>).</summary>
            public List<ScenePiece> Scenery = new List<ScenePiece>();
        }

        /// <summary>Builds the ground around <paramref name="tiles"/> (tile centres, s / t). Pure: safe on a worker thread.</summary>
        public static Result Generate(PlanetSurfaceSpec spec, IList<Vector2> tiles, int seed, float innerBand, float horizon, float back = float.MaxValue)
        {
            var res = new Result { InnerBand = innerBand, OuterBand = innerBand + horizon };
            float outer = res.OuterBand;
            float s0 = float.MaxValue, s1 = float.MinValue, t0 = float.MaxValue, t1 = float.MinValue;
            foreach (var p in tiles) { s0 = Mathf.Min(s0, p.x); s1 = Mathf.Max(s1, p.x); t0 = Mathf.Min(t0, p.y); t1 = Mathf.Max(t1, p.y); }
            if (tiles.Count == 0) s0 = s1 = t0 = t1 = 0;
            float C = spec.Chunk;
            // behind the path's first tile (owner 2026-12-03) only what the camera can see from there: <paramref name="back"/>
            int cs0 = Mathf.FloorToInt((s0 - Mathf.Min(outer, back)) / C), cs1 = Mathf.FloorToInt((s1 + outer) / C);
            int ct0 = Mathf.FloorToInt((t0 - outer) / C), ct1 = Mathf.FloorToInt((t1 + outer) / C);
            res.Area = new Rect(cs0 * C, ct0 * C, (cs1 - cs0 + 1) * C, (ct1 - ct0 + 1) * C);

            var dist = new DistanceField(tiles, res.Area, spec.DistCell);
            var field = new Field(spec, seed, dist, tiles);
            res.Volcanoes.AddRange(field.Volcanoes);
            // the coarse grid: shadows, occlusion and glow are baked from it
            var coarse = new Grid(res.Area, spec.LightCell, field);
            res.HeightAt = coarse.Height;
            res.GroundAt = field.Height;
            res.LavaAt = coarse.Lava;
            res.SlopeAt = coarse.Slope;
            res.PathDistance = dist.At;
            if (spec.Scenery != null) res.Scenery.AddRange(PlanetScenery.Place(spec.Scenery, res, seed, outer));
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
            return res;
        }

        private static ChunkData BuildChunk(PlanetSurfaceSpec spec, Field f, Grid coarse, Vector3 sun, float sa, float ta, float size, float step, Casters casters)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(size / step));
            step = size / n;
            int side = n + 1, body = side * side, skirt = 4 * side;
            var c = new ChunkData { Vertices = new Vector3[body + skirt], Normals = new Vector3[body + skirt], Uv = new Vector2[body + skirt], Uv2 = new Vector2[body + skirt], Uv3 = new Vector2[body + skirt], Colors = new Color[body + skirt], Step = step };
            var h = new float[(side + 2) * (side + 2)];
            var masks = new Color[body];
            // heights with a one-vertex margin (normals across the chunk border match the neighbour's)
            for (int y = -1; y <= n + 1; y++)
                for (int x = -1; x <= n + 1; x++)
                {
                    float s = sa + x * step, t = ta + y * step;
                    if (x >= 0 && x <= n && y >= 0 && y <= n) { f.Sample(s, t, out float hh, out var m); h[(y + 1) * (side + 2) + x + 1] = hh; masks[y * side + x] = m; }
                    else h[(y + 1) * (side + 2) + x + 1] = f.Height(s, t);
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
                    m.a = 1; // the sun moves (real lighting, owner 2026-12-03): its shadows come from the shadow map, not baked
                    c.Vertices[i] = new Vector3(t, hh, s);
                    c.Normals[i] = nrm;
                    c.Uv[i] = new Vector2(s, t) / 4;
                    c.Uv2[i] = new Vector2(coarse.Occlusion(s, t, hh), coarse.Glow(s, t));
                    c.Uv3[i] = new Vector2(f.Bed(s, t), 0); // 1 on the path's bed (its own texture), 0 in the landscape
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
                    c.Normals[k] = c.Normals[src]; c.Uv[k] = c.Uv[src]; c.Uv2[k] = c.Uv2[src]; c.Uv3[k] = c.Uv3[src]; c.Colors[k] = c.Colors[src];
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
            var m = new ChunkData { Vertices = new Vector3[nv], Normals = new Vector3[nv], Uv = new Vector2[nv], Uv2 = new Vector2[nv], Uv3 = new Vector2[nv], Colors = new Color[nv], Triangles = new int[nt], Step = parts[0].Step };
            int ov = 0, ot = 0;
            foreach (var p in parts)
            {
                Array.Copy(p.Vertices, 0, m.Vertices, ov, p.Vertices.Length); Array.Copy(p.Normals, 0, m.Normals, ov, p.Vertices.Length);
                Array.Copy(p.Uv, 0, m.Uv, ov, p.Vertices.Length); Array.Copy(p.Uv2, 0, m.Uv2, ov, p.Vertices.Length); Array.Copy(p.Uv3, 0, m.Uv3, ov, p.Vertices.Length); Array.Copy(p.Colors, 0, m.Colors, ov, p.Vertices.Length);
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
            m.vertices = c.Vertices; m.normals = c.Normals; m.uv = c.Uv; m.uv2 = c.Uv2; m.uv3 = c.Uv3; m.colors = c.Colors; m.triangles = c.Triangles;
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

        private sealed class Field
        {
            private readonly PlanetSurfaceSpec _s; private readonly DistanceField _dist; private readonly Vector3 _off;
            public readonly List<Vector3> Volcanoes = new List<Vector3>();
            private readonly List<Vector4> _volc = new List<Vector4>(), _craters = new List<Vector4>();

            public Field(PlanetSurfaceSpec s, int seed, DistanceField dist, IList<Vector2> tiles)
            {
                _s = s; _dist = dist;
                var rng = new System.Random(seed);
                _off = new Vector3((float)rng.NextDouble() * 1000, (float)rng.NextDouble() * 1000, (float)rng.NextDouble() * 1000);
                // volcanoes all along the path, alternating sides, beside the camera's band: one always in view
                if (tiles.Count > 0 && s.VolcanoEvery > 0)
                {
                    float s0 = float.MaxValue, s1 = float.MinValue;
                    foreach (var p in tiles) { s0 = Mathf.Min(s0, p.x); s1 = Mathf.Max(s1, p.x); }
                    int side = rng.Next(2) == 0 ? -1 : 1;
                    for (float at = s0 - s.VolcanoEvery * 0.5f; at <= s1 + s.VolcanoEvery; at += s.VolcanoEvery * (0.8f + 0.4f * (float)rng.NextDouble()))
                    {
                        // the path's side spread there: the volcano stands VolcanoGap beyond the nearest tile on its side
                        float edge = 0; bool any = false;
                        foreach (var p in tiles) if (Mathf.Abs(p.x - at) < 25) { edge = any ? (side > 0 ? Mathf.Max(edge, p.y) : Mathf.Min(edge, p.y)) : p.y; any = true; }
                        float r = Mathf.Lerp(s.VolcanoRadius * 0.75f, s.VolcanoRadius * 1.2f, (float)rng.NextDouble());
                        float hgt = Mathf.Lerp(s.VolcanoHeight * 0.7f, s.VolcanoHeight, (float)rng.NextDouble());
                        float tt = edge + side * (s.VolcanoGap + r * 0.6f + (float)rng.NextDouble() * 10);
                        _volc.Add(new Vector4(at, tt, r, hgt));
                        Volcanoes.Add(new Vector3(at, tt, hgt));
                        side = -side;
                    }
                }
                for (int i = 0; i < s.Craters; i++)
                    _craters.Add(new Vector4((float)rng.NextDouble(), (float)rng.NextDouble(), Mathf.Lerp(1.5f, 5f, (float)rng.NextDouble()), 0));
            }

            public float Height(float s, float t) { Sample(s, t, out float h, out _); return h; }

            /// <summary>1 on the path's bed (under and right around the tiles), fading to 0 where the landscape takes over.</summary>
            public float Bed(float s, float t) => 1 - Smooth(_s.BedFlat, _s.BedFlat + _s.BedRamp * 0.6f, _dist.At(s, t));

            public void Sample(float s, float t, out float h, out Color mask)
            {
                var p = new Vector3(s, t, 0) + _off;
                float d = _dist.At(s, t);
                float lava = 0, crust = 0;
                // stylized basalt: terraced plateaus with sharp risers, calmer right at the path
                float amp = Mathf.Lerp(_s.NearRelief, 1, Smooth(2.5f, 14, d));
                float raw = (Fbm(p / _s.PlateauScale, 4) - 0.45f) * 2 * _s.PlateauHeight * amp;
                float stepH = _s.TerraceStep;
                float k = Mathf.Floor(raw / stepH), fr = raw / stepH - k;
                h = (k + Smooth(0.8f, 0.97f, fr)) * stepH;
                h += (Fbm(p / 2.2f + new Vector3(5, 9, 2), 3) - 0.5f) * _s.Rubble * 2;
                h += Mathf.Pow(Fbm(p / 0.9f + new Vector3(2, 4, 8), 2), 3) * _s.Rubble * 2.5f; // loose boulders
                // lava channels: trenches along an iso-line of a slow field, glowing at the bottom
                float field = Fbm(p / _s.ChannelScale + new Vector3(31, 7, 3), 3);
                float w = Mathf.Abs(field - 0.5f) * _s.ChannelScale; // ~ world units from the channel's middle
                float trench = 1 - Smooth(_s.ChannelWidth * 0.5f, _s.ChannelWidth, w);
                float away = Smooth(2.5f, 6f, d); // never through the path's bed
                h = Mathf.Lerp(h, Mathf.Min(h, -_s.ChannelDepth), trench * away);
                lava = Mathf.Max(lava, (1 - Smooth(_s.ChannelWidth * 0.3f, _s.ChannelWidth * 0.55f, w)) * away);
                crust = Mathf.Max(crust, trench * away * 0.7f);
                // craters away from the path
                foreach (var c in _craters)
                {
                    // spread over the area by hashing into 40-unit cells
                    float cs = Mathf.Floor(s / 40) * 40 + c.x * 40, ct = Mathf.Floor(t / 40) * 40 + c.y * 40;
                    float dd = new Vector2(s - cs, t - ct).magnitude / c.z;
                    if (dd > 1.6f || _dist.At(cs, ct) < 8) continue;
                    h += ((dd < 1 ? -(1 - dd * dd) * 0.6f : 0) + Mathf.Exp(-(dd - 1) * (dd - 1) * 14) * 0.4f) * c.z * 0.45f;
                    if (dd < 1) crust = Mathf.Max(crust, 0.5f * (1 - dd * dd));
                }
                foreach (var v in _volc)
                {
                    var rel = new Vector2(s - v.x, t - v.y);
                    float vd = rel.magnitude / v.z;
                    if (vd > 1.4f) continue;
                    float cone = Mathf.Max(0, 1 - vd);
                    float shape = Mathf.Pow(cone, 1.15f) * v.w + (Fbm(p / 3f, 2) - 0.5f) * cone * 1.2f; // rough flanks
                    float crater = vd < 0.17f ? (0.17f - vd) / 0.17f : 0;
                    h = Mathf.Max(h, shape - crater * v.w * 0.3f);
                    if (crater > 0.15f) lava = 1;
                    var toward = new Vector2(0, -Mathf.Sign(v.y)); // the lava stream runs down towards the path's side
                    float along = rel.sqrMagnitude > 1e-6f ? Vector2.Dot(rel / rel.magnitude, toward) : 0;
                    float wob = Mathf.Sin(vd * 11 + v.x) * 0.05f;
                    if (vd < 1.05f && vd > 0.1f) lava = Mathf.Max(lava, Mathf.Clamp01((along - 0.93f - wob) / 0.03f) * Mathf.Clamp01(1.15f - vd));
                    crust = Mathf.Max(crust, cone * 0.3f);
                }
                // the path's bed: level with the tiles (slabs half sunk in), rising back into the landscape over a few units,
                // a little rubble rim right beside the tiles
                float bed = Smooth(_s.BedFlat, _s.BedFlat + _s.BedRamp, d);
                float rim = Mathf.Exp(-(d - _s.BedFlat - 0.3f) * (d - _s.BedFlat - 0.3f) * 6) * 0.12f * (0.5f + Fbm(p / 0.7f, 2));
                h = Mathf.Lerp(_s.BedHeight, h, bed) + rim;
                lava *= bed; crust *= bed;
                mask = new Color(Mathf.Clamp01(lava), 0, Mathf.Clamp01(crust), 1);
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
        public float Chunk = 16, NearStep = 0.33f, MidStep = 1f, FarStep = 3.2f, NearBand = 14, MidBand = 45;
        public float DistCell = 0.5f, LightCell = 1f, SkirtDepth = 1.5f;
        /// <summary>The path's bed: flat out to BedFlat from a tile centre at BedHeight (above the ground radius: the slabs sit in it), back to the landscape over BedRamp.</summary>
        public float BedFlat = 0.85f, BedRamp = 3.5f, BedHeight = 0.02f;
        /// <summary>How far a path tile's slab stands out of its bed (its shadow's height).</summary>
        public float TileRise = 0.33f;
        public float PlateauScale = 24, PlateauHeight = 6f, TerraceStep = 1.3f, NearRelief = 0.6f, Rubble = 0.28f;
        public float ChannelScale = 60, ChannelWidth = 1.6f, ChannelDepth = 0.9f;
        public int Craters = 3;
        public float VolcanoEvery = 38, VolcanoGap = 16, VolcanoRadius = 14, VolcanoHeight = 13;
        /// <summary>The sun in the local frame, strip coordinates (x across, y up, z along): low, from the left and a little ahead: relief and shadows read from the camera.</summary>
        public Vector3 Sun = new Vector3(-0.8f, 0.45f, 0.25f);
        /// <summary>The biome's scenery set (null: bare ground).</summary>
        public SceneSet Scenery;

        public static readonly PlanetSurfaceSpec[] All =
        {
            new PlanetSurfaceSpec { Biome = "lava", Scenery = SceneSet.Lava },
            // the swamp (owner's approved pack, 2026-12-03): low and wet — gentle mounds instead of plateaus, wide slime channels,
            // a few bog craters, no volcanoes (VolcanoEvery 0)
            new PlanetSurfaceSpec
            {
                Biome = "toxic_swamp", Scenery = SceneSet.ToxicSwamp, PlateauHeight = 2.4f, TerraceStep = 0.9f, NearRelief = 0.45f, Rubble = 0.18f,
                ChannelScale = 44, ChannelWidth = 2.6f, ChannelDepth = 0.55f, Craters = 2, VolcanoEvery = 0,
            },
            // the shipwreck (owner's approved pack, 2026-12-03): a wreck field — mid plateaus with sharp terraces, lots of rubble,
            // narrow plasma channels, impact craters, no volcanoes
            new PlanetSurfaceSpec
            {
                Biome = "shipwreck", Scenery = SceneSet.Shipwreck, PlateauHeight = 4f, TerraceStep = 1.2f, NearRelief = 0.55f, Rubble = 0.36f,
                ChannelScale = 52, ChannelWidth = 1.3f, ChannelDepth = 0.8f, Craters = 5, VolcanoEvery = 0,
            },
        };

        public static PlanetSurfaceSpec For(string biome) => Array.Find(All, s => s.Biome == biome);
    }
}
