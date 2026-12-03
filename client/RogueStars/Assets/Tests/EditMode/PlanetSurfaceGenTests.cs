using System.Collections.Generic;
using NUnit.Framework;
using RogueStars.Client.World.Terrain;
using UnityEngine;

namespace RogueStars.Client.Tests
{
    public class PlanetSurfaceGenTests
    {
        private static PlanetSurfaceSpec Lava => System.Array.Find(PlanetSurfaceSpec.All, s => s.Biome == "lava");

        [Test]
        public void SameSpecSameMesh()
        {
            var a = PlanetSurfaceGen.Generate(Lava); var b = PlanetSurfaceGen.Generate(Lava);
            Assert.AreEqual(a.Vertices.Length, b.Vertices.Length);
            for (int i = 0; i < a.Vertices.Length; i += 97) Assert.AreEqual(a.Vertices[i], b.Vertices[i]);
        }

        [Test]
        public void LandscapeRisesAndGlows()
        {
            var r = PlanetSurfaceGen.Generate(Lava);
            float high = 0, lava = 0, calm = 0, wild = 0;
            for (int i = 0; i < r.Height.Length; i++)
            {
                high = Mathf.Max(high, r.Height[i]);
                lava = Mathf.Max(lava, r.Colors[i].r);
                float lat = Mathf.Abs(Mathf.Asin(Mathf.Clamp(r.Vertices[i].normalized.y, -1, 1)));
                if (lat < 0.2f) calm = Mathf.Max(calm, r.Height[i]); else if (lat > 0.9f) wild = Mathf.Max(wild, r.Height[i]);
            }
            Assert.Greater(high, 0.06f, "volcanoes and ridges stand out");
            Assert.AreEqual(1f, lava, 1e-4f, "molten lava somewhere");
            Assert.Less(calm, wild, "calmer along the equator than towards the poles");
        }

        [Test]
        public void NormalsAndWindingFaceOutward()
        {
            var r = PlanetSurfaceGen.Generate(Lava);
            int inward = 0, faces = 0;
            for (int t = 0; t < r.Triangles.Length; t += 3 * 37)
            {
                var a = r.Vertices[r.Triangles[t]]; var b = r.Vertices[r.Triangles[t + 1]]; var c = r.Vertices[r.Triangles[t + 2]];
                var fn = Vector3.Cross(b - a, c - a);
                if (fn.sqrMagnitude < 1e-14f) continue; // the poles' degenerate rows
                faces++;
                if (Vector3.Dot(fn, a + b + c) < 0) inward++;
            }
            Assert.Greater(faces, 100);
            Assert.AreEqual(0, inward);
            for (int i = 0; i < r.Normals.Length; i += 53) Assert.Greater(Vector3.Dot(r.Normals[i], r.Vertices[i]), 0f);
        }

        /// <summary>The path mask is full under each tile (any longitude, the seam included) and empty far from the path.</summary>
        [Test]
        public void PathMaskCoversTheTiles()
        {
            var pts = new List<Vector2> { new Vector2(0, 0), new Vector2(0.5f, 2f), new Vector2(-0.6f, 6.27f) };
            var px = PlanetPathMask.Build(pts, 16, 1.15f, 2.7f);
            byte At(float lat, float lon)
            {
                int x = Mathf.FloorToInt(Mathf.Repeat(lon, 2 * Mathf.PI) / (2 * Mathf.PI) * PlanetPathMask.Width) % PlanetPathMask.Width;
                int y = Mathf.Clamp(Mathf.FloorToInt((lat + Mathf.PI / 2) / Mathf.PI * PlanetPathMask.Height), 0, PlanetPathMask.Height - 1);
                return px[y * PlanetPathMask.Width + x];
            }
            foreach (var p in pts) Assert.AreEqual(255, At(p.x, p.y), "under the tile at " + p);
            Assert.AreEqual(255, At(-0.6f, 6.27f + 0.02f), "across the seam");
            Assert.AreEqual(0, At(0, 3.5f));
            Assert.AreEqual(0, At(1.2f, 0));
        }
    }
}
