using System;
using System.Collections.Generic;
using UnityEngine;

namespace RogueStars.Client.World.Terrain
{
    /// <summary>
    /// The planet's ground for the 3D run board (owner 2026-12-03: "a procedural surface mesh generator that communicates the identity of
    /// the biome and is easy to texture; only the player's path is flat, everything else a believable surface; generated at build
    /// time"). The camera geometry (<see cref="GlobeCamera"/>) makes the planet big (hundreds of units) and only a cap around the
    /// camera is ever in view, so the ground is a <b>strip</b> along the equator in surface coordinates — s along the equator, t across
    /// it, h up, all in world units — repeating every <see cref="PlanetSurfaceSpec.Period"/> along s, cut into chunks. The terrain shader
    /// wraps it onto the planet of the board's radius and lays as many chunks as the camera can see; the run's
    /// <see cref="PlanetPathMask"/> flattens it under the tiles only.
    /// <para>
    /// Mesh vertex = (t, h, s within the chunk); the normal in the same frame; UV0 = (s, t) / 4 (tiling); the vertex colour carries the
    /// masks a shader blends textures by: R = molten lava, G = cliff (steep slopes), B = crust (around lava and in craters).
    /// Pure and deterministic; the editor bakes it at build time (PlanetSurfaceBake), the game only loads it.
    /// </para>
    /// </summary>
    public static class PlanetSurfaceGen
    {
        public sealed class Chunk
        {
            public Vector3[] Vertices;
            public Vector3[] Normals;
            public Vector2[] Uv;
            public Color[] Colors;
            public int[] Triangles;
            public int Columns, Rows;
        }

        /// <summary>The lateral positions (t) of the strip's rows: <see cref="PlanetSurfaceSpec.Step"/> apart near the path, then widening to the edge.</summary>
        public static float[] RowsT(PlanetSurfaceSpec s)
        {
            var half = new List<float>();
            float t = 0, step = s.Step;
            while (t < s.MaxT)
            {
                half.Add(t);
                if (t >= s.DenseT) step *= s.RowGrowth;
                t += step;
            }
            half.Add(s.MaxT);
            var rows = new List<float>();
            for (int i = half.Count - 1; i > 0; i--) rows.Add(-half[i]);
            rows.AddRange(half);
            return rows.ToArray();
        }

        public static int ChunkCount(PlanetSurfaceSpec s) => Mathf.RoundToInt(s.Period / s.ChunkLength);

        /// <summary>Chunk <paramref name="index"/> of the strip (s from index × ChunkLength).</summary>
        public static Chunk Generate(PlanetSurfaceSpec spec, int index)
        {
            var f = new Field(spec);
            var rowsT = RowsT(spec);
            int cols = Mathf.Max(1, Mathf.RoundToInt(spec.ChunkLength / spec.Step)), rows = rowsT.Length - 1;
            int vc = (cols + 1) * (rows + 1);
            var c = new Chunk { Vertices = new Vector3[vc], Normals = new Vector3[vc], Uv = new Vector2[vc], Colors = new Color[vc], Triangles = new int[cols * rows * 6], Columns = cols, Rows = rows };
            float s0 = index * spec.ChunkLength, e = spec.Step * 0.5f;
            for (int y = 0; y <= rows; y++)
                for (int x = 0; x <= cols; x++)
                {
                    float sl = spec.ChunkLength * x / cols, s = s0 + sl, t = rowsT[y];
                    f.Sample(s, t, out float h, out Color mask);
                    float ds = f.Height(s + e, t) - f.Height(s - e, t), dt = f.Height(s, t + e) - f.Height(s, t - e);
                    var n = new Vector3(-dt / (2 * e), 1, -ds / (2 * e)).normalized;
                    mask.g = Mathf.Max(mask.g, Mathf.InverseLerp(0.82f, 0.55f, n.y)); // cliffs: steeper than ~35°
                    int i = y * (cols + 1) + x;
                    c.Vertices[i] = new Vector3(t, h, sl);
                    c.Normals[i] = n;
                    c.Uv[i] = new Vector2(s, t) / 4;
                    c.Colors[i] = mask;
                }
            int k = 0;
            for (int y = 0; y < rows; y++)
                for (int x = 0; x < cols; x++)
                {
                    int a = y * (cols + 1) + x, b = a + 1, cc = a + cols + 1, d = cc + 1;
                    // front faces up (+h; Unity: Cross(b − a, c − a) faces the viewer): x = t grows with the row, z = s with the column
                    c.Triangles[k++] = a; c.Triangles[k++] = b; c.Triangles[k++] = cc;
                    c.Triangles[k++] = b; c.Triangles[k++] = d; c.Triangles[k++] = cc;
                }
            return c;
        }

        /// <summary>The ground's height at a strip point (world units; tests, the bake's normals).</summary>
        public static float HeightAt(PlanetSurfaceSpec spec, float s, float t) => new Field(spec).Height(s, t);

        public static Mesh ToMesh(Chunk c, string name)
        {
            var m = new Mesh { name = name };
            m.vertices = c.Vertices; m.normals = c.Normals; m.uv = c.Uv; m.colors = c.Colors; m.triangles = c.Triangles;
            // the shader wraps the strip onto the planet: never cull by the flat bounds
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 100000);
            return m;
        }

        /// <summary>The landscape: hills everywhere, ridges, craters, volcanoes and winding lava rivers; periodic along s.</summary>
        private sealed class Field
        {
            private readonly PlanetSurfaceSpec _s;
            private readonly List<Vector4> _volcanoes = new List<Vector4>(), _craters = new List<Vector4>();
            private readonly float _r;

            public Field(PlanetSurfaceSpec s)
            {
                _s = s;
                _r = s.Period / (2 * Mathf.PI);
                var rng = new System.Random(s.Seed);
                for (int i = 0; i < s.Volcanoes; i++)
                {
                    float side = rng.Next(2) == 0 ? -1 : 1;
                    _volcanoes.Add(new Vector4(s.Period * (i + 0.2f + 0.6f * (float)rng.NextDouble()) / s.Volcanoes,
                        side * Mathf.Lerp(s.VolcanoTMin, s.VolcanoTMax, (float)rng.NextDouble()),
                        Mathf.Lerp(s.VolcanoRadius * 0.7f, s.VolcanoRadius * 1.2f, (float)rng.NextDouble()),
                        Mathf.Lerp(s.VolcanoHeight * 0.6f, s.VolcanoHeight, (float)rng.NextDouble())));
                }
                for (int i = 0; i < s.Craters; i++)
                    _craters.Add(new Vector4(s.Period * (float)rng.NextDouble(), (float)(rng.NextDouble() * 2 - 1) * s.MaxT * 0.6f,
                        Mathf.Lerp(2f, 7f, (float)rng.NextDouble()), 0));
            }

            /// <summary>A point of the strip in noise space: s wrapped onto a circle so the strip repeats seamlessly.</summary>
            private Vector3 P(float s, float t)
            {
                float a = s / _r;
                return new Vector3(Mathf.Cos(a) * _r, Mathf.Sin(a) * _r, t);
            }

            private float Ds(float a, float b) { float d = Mathf.Repeat(a - b + _s.Period / 2, _s.Period) - _s.Period / 2; return d; }

            public float Height(float s, float t) { Sample(s, t, out float h, out _); return h; }

            public void Sample(float s, float t, out float h, out Color mask)
            {
                var p = P(s, t);
                float at = Mathf.Abs(t);
                float hills = (Fbm(p / 14f + new Vector3(3, 7, 1), 4) - 0.5f) * 2 * _s.HillHeight;
                float bumps = (Fbm(p / 4f + new Vector3(9, 2, 5), 3) - 0.5f) * 2 * _s.BumpHeight;
                float ridge = Mathf.Pow(1 - Mathf.Abs(Fbm(p / 45f + Vector3.one * 11, 3) * 2 - 1), 3) * _s.RidgeHeight * Smooth(6, 40, at);
                h = hills + bumps + ridge;
                float lava = 0, crust = 0;

                // lava rivers: an iso-line of a slow field, cut into the ground, a crust bank on each side
                float field = Fbm(p / 60f + new Vector3(21, 4, 8), 3);
                float dRiver = Mathf.Abs(field - 0.5f);
                float bank = 1 - Smooth(_s.RiverWidth * 0.5f, _s.RiverWidth * 1.8f, dRiver);
                h = Mathf.Lerp(h, -_s.RiverDepth, bank);
                lava = Mathf.Max(lava, 1 - Smooth(_s.RiverWidth * 0.35f, _s.RiverWidth * 0.8f, dRiver));
                crust = Mathf.Max(crust, bank * 0.8f);

                foreach (var c in _craters)
                {
                    float d = new Vector2(Ds(s, c.x), t - c.y).magnitude / c.z;
                    if (d > 1.6f) continue;
                    float bowl = d < 1 ? -(1 - d * d) * 0.5f : 0;
                    float rim = Mathf.Exp(-(d - 1) * (d - 1) * 14) * 0.35f;
                    h += (bowl + rim) * c.z * 0.5f;
                    if (d < 1) crust = Mathf.Max(crust, 0.6f * (1 - d * d));
                }
                foreach (var v in _volcanoes)
                {
                    var rel = new Vector2(Ds(s, v.x), t - v.y);
                    float d = rel.magnitude / v.z;
                    if (d > 1.3f) continue;
                    float cone = Mathf.Max(0, 1 - d);
                    float top = Mathf.Pow(cone, 1.3f) * v.w;
                    float crater = d < 0.16f ? (0.16f - d) / 0.16f : 0;
                    h = Mathf.Max(h, top - crater * v.w * 0.25f + h * (1 - cone) * 0.5f);
                    if (crater > 0) lava = 1;
                    // a lava stream down the slope facing the path (towards t = 0)
                    var toward = new Vector2(0, -Mathf.Sign(v.y));
                    float along = rel.sqrMagnitude > 1e-6f ? Vector2.Dot(rel.normalized, toward) : 0;
                    float wobble = Mathf.Sin(d * 9 + v.x) * 0.04f;
                    if (d < 1 && d > 0.1f && along > 0.95f + wobble) lava = Mathf.Max(lava, Mathf.Clamp01((along - 0.95f - wobble) / 0.04f) * (1.1f - d));
                    crust = Mathf.Max(crust, cone * 0.35f);
                }
                // crack network: a shallow dip along the cell borders
                float cell = Cracks(p / 3.5f);
                h -= (1 - Smooth(0.03f, 0.1f, cell)) * _s.CrackDepth;
                mask = new Color(Mathf.Clamp01(lava), 0, Mathf.Clamp01(crust), 0);
            }
        }

        /// <summary>The grey tiling detail texture the terrain shader multiplies and draws its cracks from (seamless fractal noise).</summary>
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

        // ---- noise (deterministic) -----------------------------------------------------------------------------------------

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

        /// <summary>Fractal value noise in [0, 1].</summary>
        public static float Fbm(Vector3 p, int octaves)
        {
            float sum = 0, amp = 0.5f, norm = 0;
            for (int i = 0; i < octaves; i++) { sum += Value(p) * amp; norm += amp; amp *= 0.5f; p *= 2.03f; }
            return sum / norm;
        }

        /// <summary>Distance to the nearest cell border of a 3D Voronoi pattern (0 on a crack).</summary>
        private static float Cracks(Vector3 p)
        {
            int cx = Mathf.FloorToInt(p.x), cy = Mathf.FloorToInt(p.y), cz = Mathf.FloorToInt(p.z);
            float d1 = 9, d2 = 9;
            for (int z = -1; z <= 1; z++)
                for (int y = -1; y <= 1; y++)
                    for (int x = -1; x <= 1; x++)
                    {
                        int gx = cx + x, gy = cy + y, gz = cz + z;
                        var f = new Vector3(gx + Hash(gx, gy, gz), gy + Hash(gz, gx, gy), gz + Hash(gy, gz, gx));
                        float d = (f - p).sqrMagnitude;
                        if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) d2 = d;
                    }
            return Mathf.Sqrt(d2) - Mathf.Sqrt(d1);
        }
    }

    /// <summary>A biome's ground strip (<see cref="PlanetSurfaceGen"/>). Lengths and heights in world units (a tile is 1.35 wide).</summary>
    [Serializable]
    public sealed class PlanetSurfaceSpec
    {
        public string Biome;
        public int Seed = 1;
        /// <summary>The strip repeats every Period along the equator, cut into chunks of ChunkLength.</summary>
        public float Period = 256, ChunkLength = 16;
        /// <summary>Vertex spacing; rows stay this close up to DenseT across, then widen by RowGrowth per row up to MaxT.</summary>
        public float Step = 0.8f, DenseT = 30, RowGrowth = 1.08f, MaxT = 420;
        public float HillHeight = 1.3f, BumpHeight = 0.35f, RidgeHeight = 6f;
        public float RiverWidth = 0.006f, RiverDepth = 0.4f, CrackDepth = 0.08f;
        public int Volcanoes = 7, Craters = 40;
        public float VolcanoTMin = 22, VolcanoTMax = 140, VolcanoRadius = 16, VolcanoHeight = 12;

        public static readonly PlanetSurfaceSpec[] All =
        {
            new PlanetSurfaceSpec { Biome = "lava", Seed = 7 },
        };

        /// <summary>Resources key of a biome's baked chunk.</summary>
        public static string Key(string biome, int chunk) => "Art/Planet/surface_" + biome + "_" + chunk;
    }
}
