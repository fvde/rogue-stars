using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using RogueStars.Client.Editor;
using RogueStars.Client.UiKit;
using RogueStars.Client.World;
using RogueStars.Rules.Content;
using RogueStars.Rules.Systems;
using UnityEngine;

namespace RogueStars.Client.Tests
{
    /// <summary>
    /// Footprints from the art (owner, 2026-11-29, docs/design/city.md "Footprints from the art"): each blueprint's W × H follows
    /// the shape of its art's foundation plate, a rotated footprint draws the art mirrored, and buildings are depth-sorted by
    /// footprint so none cuts into another.
    /// </summary>
    public sealed class CityFootprintArtTests
    {
        /// <summary>The plate's lower-left / lower-right edge lengths (px) of an imported building PNG (SpriteContact.FindPlate's walk).</summary>
        private static (float left, float right) Edges(string id)
        {
            var path = "Assets/Art/Resources/" + ArtCatalog.BuildingFolder + "/" + id + ".png";
            var tex = new Texture2D(2, 2);
            try
            {
                Assert.That(tex.LoadImage(File.ReadAllBytes(path)), Is.True, id);
                int w = tex.width, h = tex.height;
                var px = tex.GetPixels32();
                var plate = SpriteContact.FindPlate(px, w, h);
                Assert.That(plate.Valid, Is.True, id);
                int min = w, max = -1;
                for (int x = 0; x < w; x++)
                    if (px[Mathf.RoundToInt(plate.Bottom) * w + x].a > SpriteContact.SolidAlpha) { min = Mathf.Min(min, x); max = Mathf.Max(max, x); }
                float bx = (min + max + 1) * 0.5f;
                float left = plate.X - plate.Width * 0.5f, right = plate.X + plate.Width * 0.5f;
                return (bx - left, right - bx);
            }
            finally { Object.DestroyImmediate(tex); }
        }

        [Test]
        public void EveryFootprint_HasTheShapeOfItsPlate()
        {
            foreach (var def in new ContentDb().Blueprints.Values)
            {
                var (l, r) = Edges(def.Id);
                float ratio = l / r;
                if (def.Width == def.Height)
                    Assert.That(ratio, Is.InRange(0.78f, 1.25f), def.Id + ": a square footprint stands on a near-square plate (" + l + " / " + r + ")");
                else
                {
                    Assert.That(def.Width, Is.LessThan(def.Height), def.Id + ": the plates' long edge is the lower-right one (grid y)");
                    Assert.That(ratio, Is.LessThan(0.78f), def.Id + ": a lopsided footprint stands on a lopsided plate (" + l + " / " + r + ")");
                }
            }
            var (pl, pr) = Edges(CityArt.PlazaId);
            Assert.That(pl / pr, Is.InRange(0.95f, 1.05f), "the plaza is square");
        }

        [Test]
        public void RotatedFootprint_MirrorsTheArt()
        {
            var c = new ContentDb();
            var refinery = c.Blueprint("bp_fuel_refinery");
            Assert.That((refinery.Width, refinery.Height), Is.EqualTo((1, 2)));
            CityLayout.Footprint(refinery, false, out int w, out int h);
            Assert.That(CityWorld.Mirrored(refinery, w, h), Is.False);
            CityLayout.Footprint(refinery, true, out w, out h);
            Assert.That(CityWorld.Mirrored(refinery, w, h), Is.True);
            var dome = c.Blueprint("bp_barracks_dome");
            Assert.That(CityWorld.Mirrored(dome, 3, 3), Is.False, "square: never mirrored");

            var go = new GameObject("FlipProbe");
            try
            {
                var sr = go.AddComponent<SpriteRenderer>();
                var sprite = ArtCatalog.Building(refinery.Id);
                CityWorld.FitBuilding(sr, sprite, true, 2, 1, true);
                Assert.That(sr.flipX, Is.True);
                Assert.That(((Vector2)sr.transform.localPosition).magnitude, Is.LessThan(1e-3f), "mirrored about the plate centre (the pivot)");
                Assert.That(sr.bounds.size.x, Is.LessThanOrEqualTo(3 * Iso.StepX + 1e-3f), "the plate never spans more than the footprint");
                CityWorld.FitBuilding(sr, sprite, true, 1, 2);
                Assert.That(sr.flipX, Is.False);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void SortOrders_ABuildingBehindAnotherOnAnAxis_DrawsFirst()
        {
            // painter's order as CityWorld.Order on a 20 × 20 grid: larger x + y is further front
            int Order(float x, float y) => Iso.Order(19 - y, 19 - x);
            var items = new List<CityGridItem>
            {
                new CityGridItem { Uid = "long", X = 4, Y = 4, W = 1, H = 3 },  // (4, 4..6): front tile sum 10
                new CityGridItem { Uid = "small", X = 5, Y = 4, W = 1, H = 1 }, // beside it at larger x: front tile sum 9, yet in front
                new CityGridItem { Uid = "far", X = 0, Y = 0, W = 1, H = 1 },
                new CityGridItem { Uid = "near", X = 9, Y = 9, W = 3, H = 3 },
            };
            var o = CityWorld.SortOrders(items, Order);
            Assert.That(o["small"], Is.GreaterThan(o["long"]), "the small building beside the long one (larger x) draws over it");
            Assert.That(o["far"], Is.LessThan(o["long"]));
            Assert.That(o["near"], Is.GreaterThan(o["small"]));
            Assert.That(CityWorld.Behind(items[0], items[1]), Is.True);
            Assert.That(CityWorld.Behind(items[1], items[0]), Is.False);
        }
    }
}
