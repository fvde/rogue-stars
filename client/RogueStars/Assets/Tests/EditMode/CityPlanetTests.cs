using NUnit.Framework;
using RogueStars.Client.World;
using RogueStars.Rules.Content;
using UnityEngine;

namespace RogueStars.Client.Tests
{
    /// <summary>
    /// The City on its 3D planet (owner 2026-12-03): the flat iso diorama mapped onto a gently curved planet. Taps must land where
    /// the player points: a point shown on the screen (<see cref="CityWorld.ToOverlay"/>) reads back as the same city point
    /// (<see cref="CityWorld.FromOverlay"/>) and the same cell; the ground plane un-squashes the iso exactly.
    /// </summary>
    public sealed class CityPlanetTests
    {
        private CityWorld _world;

        [SetUp] public void SetUp() { Assert.That(CityWorld.Planet, Is.True, "the City is a planet"); _world = new CityWorld(new ContentDb()); }
        [TearDown] public void TearDown() => _world.Dispose();

        [Test]
        public void ThePlane_UnsquashesTheIso_AndTheGroundRoundTrips()
        {
            // a grid step along x and along y is the same length on the ground (iso depth × 2)
            var a = _world.PlaneOf(_world.Pos(5, 5)); var bx = _world.PlaneOf(_world.Pos(6, 5)); var by = _world.PlaneOf(_world.Pos(5, 6));
            Assert.That((bx - a).magnitude, Is.EqualTo((by - a).magnitude).Within(1e-4f));
            Assert.That(Vector2.Dot(bx - a, by - a), Is.EqualTo(0).Within(1e-4f), "cells are squares on the ground");
            for (float u = -15; u <= 15; u += 5)
                for (float v = -15; v <= 15; v += 5)
                {
                    CityWorld.Ground(new Vector2(u, v), 0, out var p, out var n, out _, out _);
                    var back = CityWorld.PlaneAt(n);
                    Assert.That(Vector2.Distance(back, new Vector2(u, v)), Is.LessThan(1e-3f));
                }
        }

        [Test]
        public void ATapReadsBackTheCityPointUnderIt()
        {
            _world.EnsureTarget(1080, 2400);
            _world.SetView(_world.Pos(10, 10), CityWorld.OverviewWidth);
            var size = new Vector2(1080, 2400);
            for (int x = 6; x <= 14; x += 2)
                for (int y = 6; y <= 14; y += 2)
                {
                    var p = _world.Pos(x, y);
                    var px = _world.ToOverlay(p, size);
                    if (px.x < 0 || px.x > size.x || px.y > 0 || px.y < -size.y) continue; // off the screen
                    var back = _world.FromOverlay(px, size);
                    Assert.That(Vector2.Distance(back, p), Is.LessThan(0.08f), $"cell {x},{y}"); // 1–2 px: the projection's float precision ~9000 units out; a cell is ~1.2
                    Assert.That(CityWorld.CellOf(_world.ToGrid(back)), Is.EqualTo(new Vector2Int(x, y)));
                }
        }
    }
}
