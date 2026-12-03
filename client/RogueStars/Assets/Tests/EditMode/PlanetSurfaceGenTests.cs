using System.Collections.Generic;
using NUnit.Framework;
using RogueStars.Client.World;
using RogueStars.Client.World.Terrain;
using UnityEngine;

namespace RogueStars.Client.Tests
{
    public class PlanetSurfaceGenTests
    {
        private static PlanetSurfaceSpec Lava => PlanetSurfaceSpec.For("lava");

        /// <summary>A wavy path of 80 tiles along s (tile centres 0.95 apart, as the board lays them).</summary>
        private static List<Vector2> Path()
        {
            var tiles = new List<Vector2>();
            for (int i = 0; i < 80; i++) tiles.Add(new Vector2(i * 0.95f, Mathf.Sin(i * 0.12f) * 6));
            return tiles;
        }

        private static PlanetSurfaceGen.Result Gen(int seed = 5) => PlanetSurfaceGen.Generate(Lava, Path(), seed, 6, 60);

        private static float VertexHeightNear(PlanetSurfaceGen.Result r, Vector2 st, out float dist)
        {
            float best = float.MaxValue, h = 0;
            foreach (var c in r.Chunks)
                foreach (var v in c.Vertices)
                {
                    float d = (new Vector2(v.z, v.x) - st).sqrMagnitude;
                    if (d < best) { best = d; h = v.y; }
                }
            dist = Mathf.Sqrt(best);
            return h;
        }

        [Test]
        public void SameMapSameGround()
        {
            var a = Gen(); var b = Gen();
            Assert.AreEqual(a.Chunks.Count, b.Chunks.Count);
            for (int i = 0; i < a.Chunks.Count; i += 5) Assert.AreEqual(a.Chunks[i].Vertices[17], b.Chunks[i].Vertices[17]);
        }

        /// <summary>Owner 2026-12-03: only the path is flat. Under the tiles: the bed's level; a few units off: a real landscape.</summary>
        [Test]
        public void FlatUnderTheTilesOnly()
        {
            var r = Gen();
            foreach (var p in Path())
            {
                float h = VertexHeightNear(r, p, out float d);
                Assert.Less(d, 0.3f);
                Assert.AreEqual(Lava.BedHeight, h, 0.2f, "the bed under the tile at " + p);
            }
            float min = float.MaxValue, max = float.MinValue;
            foreach (var c in r.Chunks)
                foreach (var v in c.Vertices)
                {
                    var st = new Vector2(v.z, v.x);
                    float near = float.MaxValue; foreach (var p in Path()) near = Mathf.Min(near, (p - st).magnitude);
                    if (near < 6 || near > 14) continue;
                    min = Mathf.Min(min, v.y); max = Mathf.Max(max, v.y);
                }
            Assert.Greater(max - min, 2f, "relief 6–14 units beside the path");
        }

        /// <summary>The two bands: chunks reach the outer band (inner + horizon) and no further; finest near the path.</summary>
        [Test]
        public void ShapedByTheBands()
        {
            var r = Gen();
            Assert.AreEqual(66f, r.OuterBand, 1e-3f);
            float nearestFine = float.MaxValue, farthest = 0;
            foreach (var c in r.Chunks)
            {
                var v0 = c.Vertices[0];
                float near = float.MaxValue; foreach (var p in Path()) near = Mathf.Min(near, (p - new Vector2(v0.z, v0.x)).magnitude);
                farthest = Mathf.Max(farthest, near);
                if (c.Step < 0.5f) nearestFine = Mathf.Min(nearestFine, near);
            }
            Assert.Less(farthest, r.OuterBand + Lava.Chunk * 1.5f, "nothing built beyond the outer band");
            Assert.Less(nearestFine, Lava.Chunk * 1.5f, "the finest chunks are at the path");
        }

        [Test]
        public void VolcanoesAllAlongThePath_AndLavaGlows()
        {
            var r = Gen();
            Assert.GreaterOrEqual(r.Volcanoes.Count, 2);
            foreach (var v in r.Volcanoes) Assert.Greater(Mathf.Abs(v.y - Mathf.Sin(v.x / 0.95f * 0.12f) * 6), 10f, "beside the camera's band, not on the path");
            float lava = 0, glow = 0, shade = 1;
            foreach (var c in r.Chunks) { foreach (var col in c.Colors) { lava = Mathf.Max(lava, col.r); shade = Mathf.Min(shade, col.a); } foreach (var u in c.Uv2) glow = Mathf.Max(glow, u.y); }
            Assert.Greater(lava, 0.9f, "molten lava somewhere");
            Assert.Greater(glow, 0.5f, "lava lights the ground near it");
            Assert.Less(shade, 0.3f, "something casts a shadow");
        }

        [Test]
        public void ChunksFaceUp()
        {
            var c = Gen().Chunks[3];
            int body = (Mathf.RoundToInt(Lava.Chunk / c.Step) + 1) * (Mathf.RoundToInt(Lava.Chunk / c.Step) + 1);
            for (int t = 0; t < c.Triangles.Length; t += 3)
            {
                int a = c.Triangles[t], b = c.Triangles[t + 1], d = c.Triangles[t + 2];
                if (a >= body || b >= body || d >= body) continue; // skirts hang down
                Assert.Greater(Vector3.Cross(c.Vertices[b] - c.Vertices[a], c.Vertices[d] - c.Vertices[a]).y, 0f);
            }
        }

        /// <summary>The solved camera meets the owner's three numbers and takes the gentle planet.</summary>
        [TestCase(35f, 0.8f, 40f)]
        [TestCase(30f, 0.7f, 50f)]
        [TestCase(40f, 0.9f, 30f)]
        public void CameraMeetsTheAngles(float edge, float fill, float fov)
        {
            var sol = GlobeCamera.Solve(45, edge, fill, fov);
            Assert.IsTrue(sol.Ok);
            Assert.Greater(sol.RadiusPerDistance, 2f, "a gentle curve: the planet much bigger than the camera's distance");
            // check by brute force in 2D: camera at distance 1, 45° over the top S of a planet of radius k
            double k = sol.RadiusPerDistance, p = sol.Pitch * Mathf.Deg2Rad, phi = fov * Mathf.Deg2Rad / 2;
            double cx = -System.Math.Cos(System.Math.PI / 4), cy = k + System.Math.Sin(System.Math.PI / 4);
            double Edge(double yScreen)
            {
                double fx = System.Math.Cos(p), fy = -System.Math.Sin(p), ux = System.Math.Sin(p), uy = System.Math.Cos(p), tt = yScreen * System.Math.Tan(phi);
                double dx = fx + tt * ux, dy = fy + tt * uy, nn = System.Math.Sqrt(dx * dx + dy * dy); dx /= nn; dy /= nn;
                double b = cx * dx + cy * dy, cc = cx * cx + cy * cy - k * k, disc = b * b - cc;
                if (disc < 0) return -1;
                double tr = -b - System.Math.Sqrt(disc);
                return System.Math.Acos(-(dx * (cx + tr * dx) + dy * (cy + tr * dy)) / k) * 180 / System.Math.PI;
            }
            Assert.AreEqual(edge, Edge(-1), 0.3, "the lower edge's asset angle");
            double yh = 2 * fill - 1;
            Assert.Greater(Edge(yh - 0.01), 0, "ground just under the horizon line");
            Assert.Less(Edge(yh + 0.01), 0, "sky just over it");
        }
    }
}
