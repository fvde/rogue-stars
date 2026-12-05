using System.Collections.Generic;
using NUnit.Framework;
using RogueStars.Client.World.Terrain;
using UnityEngine;

namespace RogueStars.Client.Tests
{
    /// <summary>
    /// The gas giant's floating ground (owner 2026-12-05): the path on a thin walkway, never on a big platform; what the path
    /// walls in is open gas; most of the world is cloud, the islands stand apart from the path.
    /// </summary>
    public class GasGiantGroundTests
    {
        /// <summary>An approach, then a ring of tiles (a loop walls its inside in), then on.</summary>
        private static List<Vector2> PathWithALoop()
        {
            var tiles = new List<Vector2>();
            for (int i = 0; i < 30; i++) tiles.Add(new Vector2(i * 0.95f, 0));
            float R = 7, cx = 29 * 0.95f + R;
            int n = Mathf.RoundToInt(2 * Mathf.PI * R / 0.95f);
            for (int i = 1; i < n; i++) { float a = Mathf.PI + i * 2 * Mathf.PI / n; tiles.Add(new Vector2(cx + Mathf.Cos(a) * R, Mathf.Sin(a) * R)); }
            for (int i = 1; i < 60; i++) tiles.Add(new Vector2(cx + R + i * 0.95f, 0));
            return tiles;
        }

        [Test]
        public void ThePathRunsOnAThinWalkway_OverOpenGas_TheLoopsInsideIsGas_MostOfTheWorldIsCloud()
        {
            var spec = PlanetSurfaceSpec.For("gas_giant");
            Assert.That(spec.Floating, Is.True);
            Assert.That(spec.DeckHalfWidth, Is.LessThan(0.8f), "a walkway just wider than a tile");
            var tiles = PathWithALoop();
            var r = PlanetSurfaceGen.Generate(spec, tiles, 11, 6, 57);
            var deck = new PlanetSurfaceGen.DeckField(tiles);
            // open gas: the ground at the gas sea (the coarse liquid map blends at the walkway's edge; the height does not)
            bool Gas(float s, float t) => r.GroundAt(s, t) < spec.SeaLevel + 0.6f;
            // the walkway is solid on every tile; right beside it, open gas (no platform carries the path)
            foreach (var t in tiles) Assert.That(Gas(t.x, t.y), Is.False, "the walkway under " + t);
            int beside = 0, besideGas = 0;
            var area = ZonePatches.ViewBounds(tiles);
            for (float s = area.xMin; s < area.xMax; s += 0.7f)
                for (float t = area.yMin; t < area.yMax; t += 0.7f)
                {
                    float d = deck.At(s, t); // the gas beside the walkway: PlanetSurfaceGen.Field.WalkwayGap = 1.2
                    if (d < spec.DeckHalfWidth + 0.35f || d > spec.DeckHalfWidth + 1.2f - 0.3f) continue;
                    beside++;
                    if (Gas(s, t)) besideGas++;
                    else if (beside - besideGas < 12) Debug.Log("[GasGiant] solid beside the walkway at " + new Vector2(s, t) + " d " + d.ToString("0.00") + " ground " + r.GroundAt(s, t).ToString("0.00"));
                }
            Assert.That(beside, Is.GreaterThan(50));
            Assert.That(besideGas, Is.EqualTo(beside), "open gas between the walkway and any island");
            // the loop's inside (well clear of its ring): gas
            float cx = 29 * 0.95f + 7;
            for (float s = cx - 3.5f; s <= cx + 3.5f; s += 0.5f)
                for (float t = -3.5f; t <= 3.5f; t += 0.5f)
                    if (deck.At(s, t) > spec.DeckHalfWidth + 0.35f) Assert.That(Gas(s, t), Is.True, "inside the loop at " + new Vector2(s, t));
            // most of the world: cloud (owner: "80 % of ground … should be more clouds")
            int all = 0, gas = 0;
            for (float s = area.xMin; s < area.xMax; s += 1f)
                for (float t = area.yMin; t < area.yMax; t += 1f) { all++; if (Gas(s, t)) gas++; }
            Debug.Log("[GasGiant] open gas " + (100f * gas / all).ToString("0") + " % of the view");
            Assert.That(gas, Is.GreaterThan(all / 2), "more than half of the world is open gas");
        }
    }
}
