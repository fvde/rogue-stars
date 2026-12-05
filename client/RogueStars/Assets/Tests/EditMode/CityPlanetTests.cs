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

        [SetUp] public void SetUp() => _world = new CityWorld(new ContentDb());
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
        public void StandingThings_DrawNearestOnTop_KeepingTheirOwnLayers()
        {
            // owner 2026-12-04 ("fix ordering"): by the camera depth of the ground contact, an object's parts keep their order
            _world.EnsureTarget(1080, 2400);
            _world.SetView(_world.Pos(10, 10), CityWorld.OverviewWidth);
            var tex = new Texture2D(10, 10);
            var sprite = Sprite.Create(tex, new Rect(0, 0, 10, 10), new Vector2(0.5f, 0), 10);
            GameObject Card(string name, int order)
            {
                var g = new GameObject(name, typeof(SpriteRenderer));
                g.transform.SetParent(_world.Root.transform, false);
                var r = g.GetComponent<SpriteRenderer>(); r.sprite = sprite; r.sortingOrder = order;
                var hat = new GameObject("Hat", typeof(SpriteRenderer)); hat.transform.SetParent(g.transform, false);
                var h = hat.GetComponent<SpriteRenderer>(); h.sprite = sprite; h.sortingOrder = order + 2;
                return g;
            }
            var far = Card("A", 29000);
            var near = Card("B", 29900);
            try
            {
                // the camera looks along +y on the grid: a lower y is nearer
                _world.Place(far.transform, _world.Pos(12, 12), far.GetComponent<SpriteRenderer>());
                _world.Place(near.transform, _world.Pos(8, 8), near.GetComponent<SpriteRenderer>());
                _world.PlanetPass();
                float Depth(GameObject g) => Vector3.Dot(g.transform.position - _world.Cam.transform.position, _world.Cam.transform.forward);
                var (front, back) = Depth(near) < Depth(far) ? (near, far) : (far, near);
                int fo = front.GetComponent<SpriteRenderer>().sortingOrder, bo = back.GetComponent<SpriteRenderer>().sortingOrder;
                Assert.That(fo, Is.GreaterThan(bo), "the nearer one draws over the farther one, whatever its grid order said");
                Assert.That(front.transform.Find("Hat").GetComponent<SpriteRenderer>().sortingOrder, Is.EqualTo(fo + 2), "its hat stays on it");
            }
            finally { Object.DestroyImmediate(far); Object.DestroyImmediate(near); Object.DestroyImmediate(tex); }
        }

        /// <summary>
        /// Owner 2026-12-05: "we see the planet turn under them; their own rotation needs to be fixed relative to the planet
        /// surface": a standing thing keeps its turn on its spot whatever the camera does (it stands on the ground's up there).
        /// </summary>
        [Test]
        public void StandingThings_KeepTheirTurnOnTheirSpot_WhenTheCameraMoves()
        {
            _world.EnsureTarget(1080, 2400);
            _world.SetView(_world.Pos(10, 10), CityWorld.OverviewWidth);
            var go = new GameObject("Standing");
            try
            {
                go.transform.SetParent(_world.Root.transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0), 4);
                _world.Place(go.transform, _world.Pos(12, 9), sr);
                _world.PlanetPass();
                var before = go.transform.localRotation;
                var at = go.transform.localPosition;
                _world.SetView(_world.Pos(4, 16), CityWorld.OverviewWidth); // the camera far off: the planet turned under it
                _world.PlanetPass();
                Assert.That(Quaternion.Angle(before, go.transform.localRotation), Is.LessThan(0.01f), "its turn is its spot's, not the camera's");
                Assert.That((go.transform.localPosition - at).magnitude, Is.LessThan(1e-3f), "it stays on its spot");
                // it stands up from the ground there
                var up = go.transform.localRotation * Vector3.up;
                var n = (at - new Vector3(0, -CityWorld.PlanetRadius, 0)).normalized;
                Assert.That(Vector3.Angle(up, n), Is.LessThan(CityWorld.ViewElevation + 1), "upright on the ground, leaning back to the art's view at most");
            }
            finally { Object.DestroyImmediate(go); }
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
                    Assert.That(Vector2.Distance(back, p), Is.LessThan(0.02f), $"cell {x},{y}"); // worked out in the city's own frame (the world lies 9000+ units out); a cell is ~1.2
                    Assert.That(CityWorld.CellOf(_world.ToGrid(back)), Is.EqualTo(new Vector2Int(x, y)));
                }
        }

        [Test]
        public void AGroundPiece_KeepsItsArtFloorOnTheGround_WhereverTheCameraLooksFrom()
        {
            // owner 2026-12-03: the buildings turned with the camera (a rocket drifted off its pad). A card's art floor at height h
            // shows the ground point 2h behind its bottom edge (iso art from ~30°): it must cover that ground point on screen,
            // near the top, the middle and the bottom of the screen alike.
            _world.EnsureTarget(1080, 2400);
            var tex = new Texture2D(100, 100);
            var go = new GameObject("Card", typeof(SpriteRenderer));
            try
            {
                var sr = go.GetComponent<SpriteRenderer>();
                sr.sprite = Sprite.Create(tex, new Rect(0, 0, 100, 100), new Vector2(0.5f, 0), 100); // 1 × 1, pivot bottom centre
                go.transform.SetParent(_world.Root.transform, false);
                var size = new Vector2(1080, 2400);
                int checkedCards = 0;
                float worst = 0;
                foreach (var centre in new[] { _world.Pos(10, 10), _world.Pos(10, 4), _world.Pos(10, 16), _world.Pos(6, 10), _world.Pos(14, 8), _world.Pos(4, 14) })
                {
                    _world.SetView(centre, CityWorld.OverviewWidth);
                    for (int cx = 4; cx <= 16; cx += 3)
                        for (int cy = 2; cy <= 18; cy += 4)
                        {
                            var at = _world.Pos(cx, cy);
                            _world.PlaceGround(go.transform, at, sr); // the plaza: its floor follows the ground fully
                            _world.PlanetPass();
                            // owner 2026-12-04: the camera always looks from the same direction: a card faces it, never turned on its own
                            Assert.That(Quaternion.Angle(go.transform.localRotation, _world.Cam.transform.localRotation), Is.LessThan(0.01f), $"card at cell {cx},{cy} turned");
                            var basePx = _world.Cam.WorldToScreenPoint(go.transform.position);
                            if (basePx.z <= 0 || basePx.x < 60 || basePx.x > 1020 || basePx.y < 60 || basePx.y > 2340) continue; // on the screen only
                            const float h = 0.4f;
                            var onCard = go.transform.TransformPoint(new Vector3(0, h, 0));
                            CityWorld.Ground(_world.PlaneOf(at) + new Vector2(0, 2 * h), 0, out var g, out _, out _, out _);
                            var onGround = _world.Root.transform.TransformPoint(g);
                            float px = Vector2.Distance(_world.Cam.WorldToScreenPoint(onCard), _world.Cam.WorldToScreenPoint(onGround));
                            worst = Mathf.Max(worst, px);
                            checkedCards++;
                            // what is left: perspective (the ground's depth lines lean towards the screen's centre off its middle,
                            // the grid-locked card stays upright) — ~10 px for 0.8 units near the screen's edge; the drift this
                            // fixed was hundreds of px
                            // the card faces the camera (never turned on its own): perspective leaves a little off the screen's centre
                            float allowed = 6f + 14f * Mathf.Abs(basePx.x - 540f) / 540f + 6f * Mathf.Abs(basePx.y - 1200f) / 1200f;
                            Assert.That(px, Is.LessThan(allowed), $"view at {centre}, card at cell {cx},{cy} (screen {basePx}): the art floor {px:0.0} px off its ground point");
                        }
                }
                Assert.That(checkedCards, Is.GreaterThan(10), "cards on the screen in every view");

                // a building card: its bottom edge on its ground point, the art's own size, facing the camera
                _world.SetView(_world.Pos(10, 4), CityWorld.OverviewWidth);
                go.transform.localScale = Vector3.one;
                _world.Place(go.transform, _world.Pos(10, 2), sr);
                _world.PlanetPass();
                Assert.That(go.transform.localScale, Is.EqualTo(Vector3.one));
                Assert.That(Vector3.Distance(go.transform.localPosition, _world.OnGround(_world.Pos(10, 2))), Is.LessThan(1e-3f), "its bottom edge on the ground point");
                Debug.Log($"[CityPlanetTests] {checkedCards} cards, worst {worst:0.0} px");
            }
            finally { Object.DestroyImmediate(go); Object.DestroyImmediate(tex); }
        }
    }
}
