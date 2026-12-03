using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RogueStars.Client.World.Terrain
{
    /// <summary>
    /// The planet's ground for the 3D run board (owner 2026-12-03: "a procedural surface mesh generator that communicates the identity of
    /// the biome and is easy to texture; it leaves the level paths largely flat; generated at build time, not runtime").
    /// <para>
    /// A unit sphere (radius 1, Y = the pole, the equator in the XZ plane like WorldBoard.GroundFrame) displaced along its normal: hills,
    /// ridges, craters, volcanoes and winding lava rivers, calmer in the belt around the equator where the paths run, wilder towards
    /// the poles (what curves off behind the path's horizon). The run flattens the ground under its own tiles in the vertex shader
    /// (<see cref="PlanetPathMask"/>), so any level's path lies flat. Pure and deterministic (same spec → same mesh); the editor bakes
    /// it into an asset (PlanetSurfaceBake) at build time, the game only loads it.
    /// </para>
    /// <para>
    /// Easy to texture: UV0 is a tiling latitude / longitude map (<see cref="PlanetSurfaceSpec.TileU"/> × TileV repeats); the vertex
    /// colour carries the masks a shader blends textures by: R = molten lava (glows), G = cliff (steep slopes), B = crust
    /// crust around lava (A unused; the path mask marks the path).
    /// </para>
    /// </summary>
    public static class PlanetSurfaceGen
    {
        public sealed class Result
        {
            public Vector3[] Vertices;
            public Vector3[] Normals;
            public Vector2[] Uv;
            public Color[] Colors;
            public int[] Triangles;
            /// <summary>Displacement per vertex (fraction of the radius; tests).</summary>
            public float[] Height;
            public int Columns, Rows;
        }

        /// <summary>Builds the surface of <paramref name="spec"/>.</summary>
        public static Result Generate(PlanetSurfaceSpec spec)
        {
            int cols = Math.Max(8, spec.Columns), rows = Math.Max(4, spec.Rows);
            int vc = (cols + 1) * (rows + 1);
            var r = new Result
            {
                Vertices = new Vector3[vc], Normals = new Vector3[vc], Uv = new Vector2[vc], Colors = new Color[vc], Height = new float[vc],
                Triangles = new int[cols * rows * 6], Columns = cols, Rows = rows,
            };
            var rng = new System.Random(spec.Seed);
            var volcanoes = new List<Vector4>(); // direction xyz, size
            for (int i = 0; i < spec.Volcanoes; i++)
            {
                float lat = (float)(spec.FeatureLatMin + (spec.FeatureLatMax - spec.FeatureLatMin) * rng.NextDouble()) * (rng.Next(2) == 0 ? -1 : 1);
                float lon = (float)(rng.NextDouble() * Math.PI * 2);
                volcanoes.Add(Dir(lat, lon, (float)(0.6 + 0.4 * rng.NextDouble())));
            }
            var craters = new List<Vector4>();
            for (int i = 0; i < spec.Craters; i++)
            {
                float lat = (float)(spec.CalmLat * 0.5 + (Math.PI / 2 - spec.CalmLat * 0.5) * rng.NextDouble()) * (rng.Next(2) == 0 ? -1 : 1);
                float lon = (float)(rng.NextDouble() * Math.PI * 2);
                craters.Add(Dir(lat, lon, (float)(0.03 + 0.06 * rng.NextDouble())));
            }
            float seedOff = (spec.Seed % 1000) * 1.37f;

            for (int y = 0; y <= rows; y++)
            {
                float lat = -Mathf.PI / 2 + Mathf.PI * y / rows;
                for (int x = 0; x <= cols; x++)
                {
                    float lon = Mathf.PI * 2 * x / cols;
                    var n = (Vector3)Dir(lat, lon, 0);
                    Sample(spec, n, lat, lon, volcanoes, craters, seedOff, out float h, out Color mask);
                    int i = y * (cols + 1) + x;
                    r.Height[i] = h;
                    r.Vertices[i] = n * (1 + h);
                    r.Uv[i] = new Vector2(spec.TileU * x / (float)cols, spec.TileV * y / (float)rows);
                    r.Colors[i] = mask;
                }
            }
            int t = 0;
            for (int y = 0; y < rows; y++)
                for (int x = 0; x < cols; x++)
                {
                    int a = y * (cols + 1) + x, b = a + 1, c = a + cols + 1, d = c + 1;
                    // outward-facing (Unity: clockwise seen from outside; lon runs +Z → +X, lat −Y → +Y)
                    r.Triangles[t++] = a; r.Triangles[t++] = b; r.Triangles[t++] = c;
                    r.Triangles[t++] = b; r.Triangles[t++] = d; r.Triangles[t++] = c;
                }
            Normals(r);
            // the cliff mask from the slope (the angle between the surface and the sphere's own normal)
            for (int i = 0; i < vc; i++)
            {
                var radial = r.Vertices[i].normalized;
                float steep = 1 - Mathf.Clamp01(Vector3.Dot(r.Normals[i], radial));
                var c = r.Colors[i];
                c.g = Mathf.Clamp01(Mathf.Max(c.g, Mathf.InverseLerp(0.06f, 0.25f, steep)));
                r.Colors[i] = c;
            }
            return r;
        }

        /// <summary>
        /// The unit direction at a latitude / longitude in WorldBoard's globe frame (GroundFrame: lon 0 = EqU = +Z, lon 90° = EqV =
        /// +X, the pole +Y), <paramref name="w"/> carried along.
        /// </summary>
        public static Vector4 Dir(float lat, float lon, float w) =>
            new Vector4(Mathf.Cos(lat) * Mathf.Sin(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Cos(lon), w);

        /// <summary>One point of the surface: its displacement and masks.</summary>
        private static void Sample(PlanetSurfaceSpec s, Vector3 n, float lat, float lon, List<Vector4> volcanoes, List<Vector4> craters, float off, out float h, out Color mask)
        {
            float alat = Mathf.Abs(lat);
            // calmer around the equator (the path's belt; the tiles themselves are flattened by the run's path mask), wilder to the poles
            float land = Mathf.Lerp(s.CalmShare, 1, Smooth(s.CalmLat, s.CalmLat + s.CalmBlend, alat));
            var p = n * s.NoiseScale + new Vector3(off, off * 0.7f, off * 1.3f);
            float hills = Fbm(p, 4) * s.HillHeight;
            float ridges = Mathf.Pow(1 - Mathf.Abs(Fbm(p * 1.7f + Vector3.one * 11, 3) * 2 - 1), 3) * s.RidgeHeight * Smooth(s.CalmLat, s.CalmLat + s.CalmBlend * 2, alat);
            h = land * (hills + ridges);
            float lava = 0, crust = 0;

            // lava rivers: winding along an iso-line of a slow noise field, cut into the ground
            float field = Fbm(n * s.RiverScale + new Vector3(off * 2.1f, 3, off), 3);
            float dRiver = Mathf.Abs(field - 0.5f);
            float bank = 1 - Smooth(s.RiverWidth * 0.5f, s.RiverWidth * 1.6f, dRiver);
            h = Mathf.Lerp(h, -s.RiverDepth, bank);
            lava = Mathf.Max(lava, 1 - Smooth(s.RiverWidth * 0.35f, s.RiverWidth * 0.8f, dRiver));
            crust = Mathf.Max(crust, bank * 0.7f);

            // craters: a rim and a bowl
            foreach (var c in craters)
            {
                float d = Mathf.Acos(Mathf.Clamp(Vector3.Dot(n, (Vector3)c), -1, 1)) / c.w;
                if (d > 1.6f) continue;
                float bowl = d < 1 ? -(1 - d * d) * 0.6f : 0;
                float rim = Mathf.Exp(-(d - 1) * (d - 1) * 18) * 0.5f;
                h += (bowl + rim) * c.w * 0.45f;
                crust = Mathf.Max(crust, d < 1 ? 0.5f : 0);
            }
            // volcanoes: a cone with a lava crater and a lava stream down the slope facing the equator
            foreach (var v in volcanoes)
            {
                float d = Mathf.Acos(Mathf.Clamp(Vector3.Dot(n, (Vector3)v), -1, 1)) / (s.VolcanoRadius * v.w);
                if (d > 1.2f) continue;
                float cone = Mathf.Max(0, 1 - d);
                float crater = d < 0.18f ? (0.18f - d) / 0.18f : 0;
                h = Mathf.Max(h, h * (1 - cone) + Mathf.Pow(cone, 1.4f) * s.VolcanoHeight * v.w - crater * s.VolcanoHeight * 0.35f);
                lava = Mathf.Max(lava, crater > 0 ? 1 : 0);
                var dir = (Vector3)v; var toward = Vector3.ProjectOnPlane(-new Vector3(0, Mathf.Sign(dir.y), 0), dir).normalized;
                var rel = n - dir; float rl = rel.magnitude;
                float along = rl > 1e-6f ? Vector3.Dot(rel / rl, toward) : 0;
                if (d < 1 && d > 0.12f && along > 0.92f) lava = Mathf.Max(lava, (along - 0.92f) / 0.08f * (1 - d));
            }
            // fine glowing cracks: the shader draws them (too thin for the mesh); the mesh dips a little along the coarse ones
            float cell = Cracks(p * s.CrackScale);
            h -= (1 - Smooth(0.02f, 0.07f, cell)) * s.CrackDepth;
            mask = new Color(Mathf.Clamp01(lava), 0, Mathf.Clamp01(crust), 0);
        }

        private static void Normals(Result r)
        {
            var acc = new Vector3[r.Vertices.Length];
            for (int i = 0; i < r.Triangles.Length; i += 3)
            {
                int a = r.Triangles[i], b = r.Triangles[i + 1], c = r.Triangles[i + 2];
                var fn = Vector3.Cross(r.Vertices[b] - r.Vertices[a], r.Vertices[c] - r.Vertices[a]);
                acc[a] += fn; acc[b] += fn; acc[c] += fn;
            }
            int cols = r.Columns;
            for (int y = 0; y <= r.Rows; y++)
            {
                // the seam: the first and last column are the same points
                int first = y * (cols + 1), last = first + cols;
                var sum = acc[first] + acc[last];
                acc[first] = acc[last] = sum;
            }
            // the poles: each pole row is one point
            foreach (int row in new[] { 0, r.Rows })
            {
                var sum = Vector3.zero;
                for (int x = 0; x <= cols; x++) sum += acc[row * (cols + 1) + x];
                for (int x = 0; x <= cols; x++) acc[row * (cols + 1) + x] = sum;
            }
            for (int i = 0; i < acc.Length; i++)
            {
                // by hand: Vector3.normalized returns zero under a length of 1e-5, and the faces near the poles are that small
                var v = acc[i]; float len = v.magnitude;
                r.Normals[i] = len > 1e-12f ? v / len : r.Vertices[i].normalized;
                if (Vector3.Dot(r.Normals[i], r.Vertices[i]) < 0) r.Normals[i] = -r.Normals[i];
            }
        }

        /// <summary>A Unity mesh of a result (32-bit indices: the grid has more than 65k vertices).</summary>
        public static Mesh ToMesh(Result r, string name)
        {
            var m = new Mesh { name = name, indexFormat = r.Vertices.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.vertices = r.Vertices; m.normals = r.Normals; m.uv = r.Uv; m.colors = r.Colors; m.triangles = r.Triangles;
            m.RecalculateBounds();
            return m;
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
                    // seamless: sampled on a torus in 4D folded into 3D
                    float u = x / (float)S * Mathf.PI * 2, v = y / (float)S * Mathf.PI * 2;
                    var p = new Vector3(Mathf.Cos(u) * 1.6f, Mathf.Sin(u) * 1.6f + Mathf.Cos(v) * 1.6f, Mathf.Sin(v) * 1.6f) + Vector3.one * 5;
                    float n = Fbm(p * 1.8f, 5);
                    px[y * S + x] = new Color(n, n, n, 1);
                }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        // ---- noise (deterministic, seam-free: sampled in 3D on the sphere) -----------------------------------------------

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

    /// <summary>
    /// A biome's surface (<see cref="PlanetSurfaceGen"/>): its band, landscape and features. Angles in radians, heights as a fraction of
    /// the radius (the board's planet is 16–26 world units: 0.01 ≈ a sixth of a tile).
    /// </summary>
    [Serializable]
    public sealed class PlanetSurfaceSpec
    {
        public string Biome;
        public int Seed = 1;
        public int Columns = 384, Rows = 192;
        public float TileU = 48, TileV = 24;
        /// <summary>
        /// The calm belt around the equator where the paths run (lava paths spread up to ±0.72 rad on the smallest planet): its
        /// half-width, the blend to the full landscape and the landscape's share inside it. The tiles themselves stand on ground the
        /// run flattens (PlanetPathMask).
        /// </summary>
        public float CalmLat = 0.3f, CalmBlend = 0.45f, CalmShare = 0.4f;
        public float NoiseScale = 3.5f, HillHeight = 0.05f, RidgeHeight = 0.12f;
        public float RiverScale = 1.6f, RiverWidth = 0.012f, RiverDepth = 0.012f;
        public float CrackScale = 9f, CrackDepth = 0.004f;
        public int Volcanoes = 9, Craters = 24;
        public float FeatureLatMin = 0.3f, FeatureLatMax = 1.2f, VolcanoRadius = 0.18f, VolcanoHeight = 0.18f;

        /// <summary>The surfaces the build bakes (one per biome with a 3D surface).</summary>
        public static readonly PlanetSurfaceSpec[] All =
        {
            new PlanetSurfaceSpec { Biome = "lava", Seed = 7 },
        };

        /// <summary>Resources key of a biome's baked surface mesh.</summary>
        public static string Key(string biome) => "Art/Planet/surface_" + biome;
    }
}
