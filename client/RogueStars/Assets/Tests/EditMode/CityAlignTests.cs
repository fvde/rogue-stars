using NUnit.Framework;
using RogueStars.Client.UiKit;
using RogueStars.Client.World;
using RogueStars.Rules.Content;
using RogueStars.Rules.Systems;
using UnityEngine;

namespace RogueStars.Client.Tests
{
    /// <summary>
    /// Building-to-grid alignment (owner 2026-11-29: "Building alignment with the grid is disastrous still"; docs/design/city.md
    /// "Plates and the city projection"): the City runs on its own 2 : 1 iso (<see cref="CityIso"/>) like the building art, picking
    /// inverts it, and every building's measured foundation plate (<see cref="CityPlates"/>) spans its footprint diamond corner to
    /// corner with its centre on the footprint centre, mirrored or not.
    /// </summary>
    public sealed class CityAlignTests
    {
        private CityWorld _world;

        [SetUp] public void SetUp() => _world = new CityWorld(new ContentDb());
        [TearDown] public void TearDown() { _world.Dispose(); CityArt.ClearCache(); }

        [Test]
        public void CityIso_IsTwoToOne_AndInvertible()
        {
            Assert.That(CityIso.TileW / CityIso.TileH, Is.EqualTo(2f).Within(1e-5f), "the art's 2 : 1 iso");
            for (float gx = -3; gx <= 3; gx += 0.75f)
                for (float gy = -3; gy <= 3; gy += 0.75f)
                {
                    var back = CityIso.Grid(CityIso.Cell(gx, gy));
                    Assert.That(back.x, Is.EqualTo(gx).Within(1e-4f));
                    Assert.That(back.y, Is.EqualTo(gy).Within(1e-4f));
                }
            var right = CityIso.Cell(0.5f, -0.5f) - CityIso.Cell(0, 0);
            var top = CityIso.Cell(0.5f, 0.5f) - CityIso.Cell(0, 0);
            Assert.That(right.x * 2, Is.EqualTo(CityIso.TileW).Within(1e-5f));
            Assert.That(top.y * 2, Is.EqualTo(CityIso.TileH).Within(1e-5f));
        }

        [Test]
        public void Picking_RoundTrips_EveryCell_AndPointsInsideItsDiamond()
        {
            for (int y = 0; y < 20; y++)
                for (int x = 0; x < 20; x++)
                {
                    Assert.That(CityWorld.CellOf(_world.ToGrid(_world.Pos(x, y))), Is.EqualTo(new Vector2Int(x, y)));
                    // a point just inside each corner of the cell's diamond still picks the cell
                    foreach (var d in new[] { new Vector2(-0.45f, 0), new Vector2(0.45f, 0), new Vector2(0, -0.45f), new Vector2(0, 0.45f), new Vector2(0.3f, 0.3f) })
                        Assert.That(CityWorld.CellOf(_world.ToGrid(_world.Pos(x + d.x, y + d.y))), Is.EqualTo(new Vector2Int(x, y)));
                }
            // the screen diamond of a cell is 2 : 1
            var c = CityTerrain.Corners(_world.Pos, 5, 5);
            float wid = Mathf.Abs(c[1].x - c[3].x), hgt = Mathf.Abs(c[0].y - c[2].y);
            Assert.That(wid / hgt, Is.EqualTo(2f).Within(1e-4f));
        }

        [Test]
        public void EveryBuildingArt_HasAMeasuredTwoToOnePlate()
        {
            foreach (var def in new ContentDb().Blueprints.Values)
            {
                var sprite = ArtCatalog.Building(def.Id);
                Assert.That(sprite, Is.Not.Null, def.Id);
                Assert.That(CityPlates.TryGet(sprite, out var p), Is.True, def.Id + ": measured (tools/art/city_plates.py)");
                Assert.That(p.Aspect, Is.InRange(1.85f, 2.4f), def.Id + ": a 2 : 1 plate");
                Assert.That(p.FileW, Is.EqualTo(Mathf.RoundToInt(sprite.rect.width)), def.Id + ": measured on this file");
            }
            Assert.That(CityPlates.TryGet(CityArt.Plaza(), out var plaza), Is.True);
            Assert.That(plaza.Aspect, Is.LessThan(1.7f), "the plaza was drawn flatter-tiled (~1.46 : 1): squashed onto the 2 : 1 tiles");
        }

        /// <summary>A plate corner (file px) where FitBuilding drew it, in the footprint holder's space.</summary>
        private static Vector2 Placed(SpriteRenderer sr, Sprite sprite, CityPlate p, Vector2 filePx)
        {
            float px = sprite.rect.width / p.FileW, ppu = sprite.pixelsPerUnit;
            var local = (filePx * px - sprite.pivot) / ppu;
            if (sr.flipX) local.x = -local.x;
            return (Vector2)sr.transform.localPosition + Vector2.Scale(local, sr.transform.localScale);
        }

        [Test]
        public void EveryPlate_SpansItsFootprint_LessTheGap_CentredOnIt_EitherRotation()
        {
            var c = new ContentDb();
            var go = new GameObject("PlateProbe");
            try
            {
                var sr = go.AddComponent<SpriteRenderer>();
                foreach (var def in c.Blueprints.Values)
                    foreach (bool rotated in new[] { false, true })
                    {
                        var sprite = ArtCatalog.Building(def.Id);
                        CityPlates.TryGet(sprite, out var p);
                        CityLayout.Footprint(def, rotated, out int w, out int h);
                        bool flip = CityWorld.Mirrored(def, w, h);
                        CityWorld.FitBuilding(sr, sprite, true, w, h, flip);
                        // the footprint diamond around its centre (the holder's origin), from the City's own projection
                        var centre = _world.FootprintCentre(4, 4, w, h);
                        var a = _world.Pos(3.5f, 3.5f) - centre; // back
                        var b = _world.Pos(3.5f + w, 3.5f) - centre;
                        var d = _world.Pos(3.5f, 3.5f + h) - centre;
                        float minX = Mathf.Min(a.x, b.x, d.x), maxX = Mathf.Max(a.x, b.x, d.x);
                        var l = Placed(sr, sprite, p, p.Left);
                        var r = Placed(sr, sprite, p, p.Right);
                        if (flip) { var t = l; l = r; r = t; }
                        string id = def.Id + (rotated ? " rotated" : "");
                        // owner 2026-12-05: the cells lie CityWorld.Spread apart, the art keeps its size — the plate spans the
                        // footprint's diamond less the gap (its corners at 1 / Spread of the cells' corners), centred on it
                        Assert.That(l.x, Is.EqualTo(minX / CityWorld.Spread).Within(1e-3f), id + ": left plate corner, the gap inside the footprint");
                        Assert.That(r.x, Is.EqualTo(maxX / CityWorld.Spread).Within(1e-3f), id + ": right plate corner, the gap inside the footprint");
                        Assert.That(((l + r) / 2).magnitude, Is.LessThan(1e-3f), id + ": plate centre on the footprint centre");
                        Assert.That(sr.transform.localScale.x, Is.EqualTo(sr.transform.localScale.y).Within(1e-5f), id + ": not distorted");
                    }
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void TheFlatPlaza_IsSquashedOntoItsDiamond_TowersAreNotCapped()
        {
            var t = new ContentDb().CityTuning;
            var go = new GameObject("PlazaProbe");
            try
            {
                var sr = go.AddComponent<SpriteRenderer>();
                var plaza = CityArt.Plaza();
                CityPlates.TryGet(plaza, out var p);
                CityWorld.FitBuilding(sr, plaza, true, t.PlazaSize, t.PlazaSize);
                var top = Placed(sr, plaza, p, p.Left + p.Right - p.Bottom);
                var bottom = Placed(sr, plaza, p, p.Bottom);
                Assert.That(top.y - bottom.y, Is.EqualTo(t.PlazaSize * CityIso.TileH).Within(0.02f), "the plaza's plate is exactly its 3 × 3 diamond deep");

                var spire = ArtCatalog.Building("bp_command_spire");
                float height = CityWorld.FitBuilding(sr, spire, true, 3, 3);
                Assert.That(Vector2.Scale(spire.bounds.size, sr.transform.localScale).x, Is.GreaterThanOrEqualTo(6 * CityIso.StepX), "a tall building keeps its plate at full footprint width");
                Assert.That(height, Is.GreaterThan(4f), "stands as tall as the art draws it");
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
