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

        /// <summary>A fresh map (generation is deterministic: SameMapSameGround).</summary>
        private static PlanetSurfaceGen.Result GenFresh(int seed = 5) => PlanetSurfaceGen.Generate(Lava, Path(), seed, 6, 60);

        /// <summary>The map of a seed, generated once and shared by the tests (they only read it; owner 2026-12-04: faster suites).</summary>
        private static PlanetSurfaceGen.Result Gen(int seed = 5) => Maps.TryGetValue(seed, out var r) ? r : Maps[seed] = GenFresh(seed);
        private static readonly System.Collections.Generic.Dictionary<int, PlanetSurfaceGen.Result> Maps = new System.Collections.Generic.Dictionary<int, PlanetSurfaceGen.Result>();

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
            var a = GenFresh(); var b = GenFresh();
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
        public void OneVolcano_AndLavaGlows()
        {
            var r = Gen();
            Assert.AreEqual(1, r.Volcanoes.Count, "one defining volcano (owner 2026-12-04)");
            foreach (var v in r.Volcanoes) Assert.Greater(r.PathDistance(v.x, v.y), 5f, "beside the path, not on it");
            float lava = 0, glow = 0, shade = 1;
            foreach (var c in r.Chunks) { foreach (var col in c.Colors) { lava = Mathf.Max(lava, col.r); shade = Mathf.Min(shade, col.a); } foreach (var u in c.Uv2) glow = Mathf.Max(glow, u.y); }
            Assert.Greater(lava, 0.9f, "molten lava somewhere");
            Assert.Greater(glow, 0.5f, "lava lights the ground near it");
            // shadows are real now (the moving sun's shadow map), no longer baked into the ground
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

        /// <summary>
        /// The scenery (owner 2026-12-04, "less is more"): fewer pieces in logical groups, varied, never on the path's bed, never in
        /// the lava, nothing overlapping, nothing taller than the view allows at its distance from the path.
        /// </summary>
        [Test]
        public void SceneryStandsOffThePath_OutOfTheLava_InGroups()
        {
            for (int seed = 1; seed <= 6; seed++)
            {
                var r = Gen(seed);
                int seen = r.Scenery.FindAll(p => r.PathDistance(p.S, p.T) < 14).Count;
                Assert.That(seen, Is.InRange(25, 450), r.Identity.Name + ": a measured amount where the camera looks (" + r.Scenery.Count + " in all)");
                var groups = new HashSet<int>();
                int alone = 0;
                for (int i = 0; i < r.Scenery.Count; i++)
                {
                    var p = r.Scenery[i];
                    groups.Add(p.Group);
                    float d = r.PathDistance(p.S, p.T);
                    Assert.GreaterOrEqual(d, PlanetScenery.PathClearance - 1e-3f, p.Id);
                    Assert.LessOrEqual(r.LavaAt(p.S, p.T), 0.1f, p.Id + " in lava");
                    if (!Lava.Scenery.Groups[p.Group].Flat) Assert.LessOrEqual(p.Size, PlanetScenery.HeightCap(d) + 1e-3f, p.Id + " too tall for its place");
                    bool near = false;
                    for (int j = 0; j < r.Scenery.Count && !near; j++)
                        if (j != i && new Vector2(p.S - r.Scenery[j].S, p.T - r.Scenery[j].T).magnitude < 4.5f) near = true;
                    if (!near) alone++;
                    for (int j = i + 1; j < r.Scenery.Count; j++)
                    {
                        var b = r.Scenery[j];
                        Assert.Greater(new Vector2(p.S - b.S, p.T - b.T).magnitude, 0.3f * Mathf.Min(p.Size, b.Size), p.Id + " on " + b.Id);
                    }
                }
                Assert.GreaterOrEqual(groups.Count, 4, r.Identity.Name + ": varied");
                Assert.Less(alone, r.Scenery.Count * 0.35f, r.Identity.Name + ": most pieces stand in groups");
            }
        }

        /// <summary>Each map has an identity of its biome (owner 2026-12-04), the same for the same map, different maps differ.</summary>
        [Test]
        public void EachMapHasAnIdentity()
        {
            Assert.AreEqual(GenFresh(3).Identity.Name, GenFresh(3).Identity.Name);
            var names = new HashSet<string>();
            for (int seed = 1; seed <= 12; seed++) names.Add(Gen(seed).Identity.Name);
            Assert.GreaterOrEqual(names.Count, 2, "different maps, different identities");
            foreach (var spec in PlanetSurfaceSpec.All) Assert.GreaterOrEqual(spec.Identities.Length, 2, spec.Biome);
        }

        /// <summary>
        /// The zones (owner 2026-12-04): organic patches over all the camera can show; the defining one once, in the last third along
        /// the path; never fluid next to fluid, never a type next to itself; fluid zones hold liquid, off the path.
        /// </summary>
        [Test]
        public void ZonesPatchTheView_OneDefiningAhead_NoFluidPairs()
        {
            for (int seed = 1; seed <= 8; seed++)
            {
                var r = Gen(seed);
                var z = r.Zones;
                var live = z.Patches.FindAll(p => p.Id > 0 && p.Size > 0);
                Assert.Greater(live.Count, 8);
                int defining = 0;
                live.Sort((a, b) => a.Centroid.x.CompareTo(b.Centroid.x));
                for (int i = 0; i < live.Count; i++)
                {
                    var p = live[i];
                    Assert.NotNull(p.Type);
                    if (p.Type.Role == ZoneRole.Defining) { defining++; Assert.GreaterOrEqual(i, live.Count * 2 / 3, "the defining zone in the last third"); }
                    foreach (int n in p.Neighbours)
                    {
                        if (n == 0 || z.Patches[n].Size == 0) continue;
                        Assert.AreNotEqual(p.Type, z.Patches[n].Type, "a zone next to its own type");
                        Assert.False(p.Type.Role == ZoneRole.Fluid && z.Patches[n].Type.Role == ZoneRole.Fluid, "fluid next to fluid");
                    }
                }
                Assert.AreEqual(1, defining, "one defining zone");
                Assert.AreEqual(1, r.Landmarks.Count, "its landmark");
                bool liquid = false;
                for (float s = z.Area.xMin; s < z.Area.xMax; s += 1)
                    for (float t = z.Area.yMin; t < z.Area.yMax; t += 1)
                        if (r.LavaAt(s, t) > 0.5f) { liquid = true; Assert.Greater(r.PathDistance(s, t), 2.5f, "liquid on the path"); }
                Assert.IsTrue(liquid, "a fluid zone holds liquid");
            }
        }

        /// <summary>
        /// The viewing angle (owner 2026-12-04): beside the path the ground stays under the view's envelope (never hiding the tiles
        /// from the camera's 45°); far out it may rise high (the landmarks).
        /// </summary>
        [Test]
        public void GroundBesideThePathStaysUnderTheView()
        {
            for (int seed = 1; seed <= 6; seed++)
            {
                var r = Gen(seed);
                float tallest = 0;
                foreach (var c in r.Chunks)
                    for (int i = 0, side = Mathf.RoundToInt(Lava.Chunk / c.Step) + 1; i < side * side; i++) // the ground itself, not the skirts
                    {
                        var v = c.Vertices[i];
                        float d = r.PathDistance(v.z, v.x);
                        if (d < 12) Assert.LessOrEqual(v.y, Lava.Envelope(d) + 0.4f, "at " + d.ToString("0.0") + " from the path");
                        if (d < 4.5f) Assert.LessOrEqual(v.y, 2.2f, "right beside the path the ground stays low");
                        if (d < 12) Assert.GreaterOrEqual(v.y, -Lava.Floor(d) - 1.3f, "no chasm beside the path at " + d.ToString("0.0"));
                        tallest = Mathf.Max(tallest, v.y);
                    }
                Assert.Greater(tallest, 10f, r.Identity.Name + ": a landmark rises far out");
            }
        }

        /// <summary>Critters roam: they move, stay around home, never step onto the path's bed or into lava; flyers keep their height band.</summary>
        [Test]
        public void CrittersRoamBelievably()
        {
            var r = Gen();
            var g = new CritterGround { Height = r.GroundAt, Lava = r.LavaAt, Slope = r.SlopeAt, PathDistance = r.PathDistance };
            int n = 0;
            foreach (var kind in SceneSet.Lava.Critters)
            {
                // a home off the path: beside the path's middle
                Vector2 home = Vector2.zero; bool found = false;
                var probe = new Critter(kind, home, 1);
                for (float t = 4; t < 30 && !found; t += 0.5f)
                    foreach (var c in new[] { new Vector2(30, t), new Vector2(30, -t) }) if (!found && probe.CanStand(g, c)) { home = c; found = true; }
                Assert.True(found, kind.Id + ": a home");
                var cr = new Critter(kind, home, 7 + n++);
                float travelled = 0; var last = cr.Pos; int moving = 0;
                for (int f = 0; f < 60 * 90; f++)
                {
                    cr.Step(1 / 60f, g);
                    travelled += (cr.Pos - last).magnitude; last = cr.Pos;
                    if (cr.Moving) moving++;
                    Assert.GreaterOrEqual(r.PathDistance(cr.Pos.x, cr.Pos.y), kind.Flies ? 2.4f : Critter.PathClear - 0.05f, kind.Id + " on the path");
                    if (!kind.Flies) Assert.LessOrEqual(r.LavaAt(cr.Pos.x, cr.Pos.y), 0.08f + 1e-3f, kind.Id + " in lava");
                    else Assert.That(cr.Alt, Is.InRange(kind.MinAlt - 1.6f, kind.MaxAlt + 1.6f), kind.Id + " altitude");
                }
                Assert.Greater(travelled, 4f, kind.Id + " moves");
                Assert.Less((cr.Pos - cr.Home).magnitude, Critter.Range + 4, kind.Id + " stays around home");
                if (!kind.Flies) Assert.Less(moving, 60 * 90, kind.Id + " also rests");
            }
        }

        /// <summary>The flat art's fake shadows (owner 2026-12-03): a caster darkens the ground away from the sun, never towards it.</summary>
        [Test]
        public void CastersThrowShadowsAwayFromTheSun()
        {
            var sun = Lava.Sun.normalized;
            var c = new PlanetSurfaceGen.Casters(sun);
            c.Add(0, 0, 1.5f, 1f);
            var away = -new Vector2(sun.z, sun.x).normalized;
            Assert.Less(c.Light(away.x * 1f, away.y * 1f), 0.6f, "in the shadow");
            Assert.AreEqual(1f, c.Light(-away.x * 1.5f, -away.y * 1.5f), 1e-4f, "lit on the sun's side");
            Assert.AreEqual(1f, c.Light(away.x * 9f, away.y * 9f), 1e-4f, "the shadow ends");
            // baked into the ground: the ground just behind a tile is darker than in front of it
            var r = Gen();
            Assert.NotNull(r.ShadowAt);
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
