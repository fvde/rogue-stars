using System.Collections.Generic;
using NUnit.Framework;
using RogueStars.Client.World;
using RogueStars.Client.World.Terrain;
using UnityEngine;

namespace RogueStars.Client.Tests
{
    public class PlanetSurfaceGenTests
    {
        private static PlanetSurfaceSpec Lava => System.Array.Find(PlanetSurfaceSpec.All, s => s.Biome == "lava");

        [Test]
        public void SameSpecSameChunk()
        {
            var a = PlanetSurfaceGen.Generate(Lava, 3); var b = PlanetSurfaceGen.Generate(Lava, 3);
            Assert.AreEqual(a.Vertices.Length, b.Vertices.Length);
            for (int i = 0; i < a.Vertices.Length; i += 31) Assert.AreEqual(a.Vertices[i], b.Vertices[i]);
        }

        /// <summary>Neighbouring chunks meet without a step, the last one included (the strip repeats).</summary>
        [Test]
        public void ChunksJoinSeamlessly()
        {
            var spec = Lava; int n = PlanetSurfaceGen.ChunkCount(spec);
            foreach (int i in new[] { 0, n - 1 })
            {
                var a = PlanetSurfaceGen.Generate(spec, i); var b = PlanetSurfaceGen.Generate(spec, (i + 1) % n);
                for (int y = 0; y <= a.Rows; y += 7)
                {
                    var end = a.Vertices[y * (a.Columns + 1) + a.Columns]; var start = b.Vertices[y * (b.Columns + 1)];
                    Assert.AreEqual(end.y, start.y, 1e-3f, "height at row " + y);
                    Assert.AreEqual(end.x, start.x, 1e-4f);
                }
            }
        }

        /// <summary>Owner 2026-12-03: only the path is flat; right beside it the ground is a real landscape.</summary>
        [Test]
        public void GroundBesideThePathIsNotFlat()
        {
            float min = float.MaxValue, max = float.MinValue;
            for (float s = 0; s < Lava.Period; s += 2)
                for (float t = -12; t <= 12; t += 3)
                {
                    float h = PlanetSurfaceGen.HeightAt(Lava, s, t);
                    min = Mathf.Min(min, h); max = Mathf.Max(max, h);
                }
            Assert.Greater(max - min, 2f, "hills and dips along the path's belt");
            float peak = 0;
            for (float s = 0; s < Lava.Period; s += 2)
                for (float t = 20; t <= 150; t += 2) peak = Mathf.Max(peak, PlanetSurfaceGen.HeightAt(Lava, s, t), PlanetSurfaceGen.HeightAt(Lava, s, -t));
            Assert.Greater(peak, 6f, "volcanoes and ridges further out");
        }

        [Test]
        public void ChunksFaceUpAndGlow()
        {
            var c = PlanetSurfaceGen.Generate(Lava, 5);
            for (int t = 0; t < c.Triangles.Length; t += 3 * 17)
            {
                var a = c.Vertices[c.Triangles[t]]; var b = c.Vertices[c.Triangles[t + 1]]; var d = c.Vertices[c.Triangles[t + 2]];
                Assert.Greater(Vector3.Cross(b - a, d - a).y, 0f, "Unity front face up");
            }
            float lava = 0;
            for (int i = 0; i < PlanetSurfaceGen.ChunkCount(Lava); i++) foreach (var col in PlanetSurfaceGen.Generate(Lava, i).Colors) lava = Mathf.Max(lava, col.r);
            Assert.AreEqual(1f, lava, 1e-3f, "molten lava somewhere on the strip");
        }

        [Test]
        public void PathMaskCoversOnlyTheTiles()
        {
            var pts = new List<Vector2> { new Vector2(0, 0), new Vector2(1.35f, 0), new Vector2(10, 4) };
            var px = PlanetPathMask.Build(pts, 0.75f, 1.2f, out int w, out int h, out var rect);
            byte At(float s, float t) => px[Mathf.FloorToInt((t - rect.y) / rect.height * h) * w + Mathf.FloorToInt((s - rect.x) / rect.width * w)];
            foreach (var p in pts) Assert.AreEqual(255, At(p.x, p.y));
            Assert.AreEqual(255, At(0.67f, 0), "between neighbours");
            Assert.AreEqual(0, At(5, 2), "off the path");
            Assert.AreEqual(0, At(0, 1.6f), "beside a tile");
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
