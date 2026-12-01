using System.Linq;
using NUnit.Framework;
using RogueStars.Client.Editor;
using RogueStars.Client.UiKit;
using RogueStars.Client.World;
using RogueStars.Rules.Content;
using UnityEngine;

namespace RogueStars.Client.Tests
{
    /// <summary>
    /// The owner's clean City art (2026-11-29, <see cref="CityImportRules"/>): every blueprint and the plaza come from
    /// <c>buildings-clean</c>, trimmed, each on its plate pivot; the plaza fills its 3 × 3 square with the fireplace on the fire cell.
    /// (Every building's pivot and fit: <c>ArtImportTests.Batch4_EveryBuilding_StandsOnItsPlate_FitsItsFootprint_AndReachesItsIcons</c>.)
    /// </summary>
    public sealed class CityArtImportTests
    {
        [Test]
        public void Plan_TakesEveryBpFile_TrimmedIntoTheBuildingFolder()
        {
            var plan = CityImportRules.Plan("/r", d => new[] { d + "/bp_ore_mine.png", d + "/bp_city_plaza.png", d + "/README.txt", d + "/preview.png" });
            Assert.That(plan.Select(p => p.Dest), Is.EqualTo(new[] { "Art/City/Buildings/bp_ore_mine.png", "Art/City/Buildings/bp_city_plaza.png" }));
            Assert.That(plan.All(p => p.Trim && !p.Isolate && !p.DropCellFragments && !p.KeepExisting), Is.True);
        }

        [Test]
        public void EveryBlueprint_AndThePlaza_HaveArtWithAValidPlatePivot()
        {
            var ids = new ContentDb().Blueprints.Keys.Append(CityArt.PlazaId).ToList();
            Assert.That(ids.Count, Is.EqualTo(26), "25 blueprints + the plaza");
            foreach (var id in ids)
            {
                var sprite = ArtCatalog.Building(id);
                Assert.That(sprite, Is.Not.Null, id);
                var path = "Assets/Art/Resources/" + ArtCatalog.BuildingFolder + "/" + id + ".png";
                var plate = ArtImportSettings.PlateOfFile(path, out int w, out int h);
                Assert.That(plate.Valid, Is.True, id);
                var have = new Vector2(sprite.pivot.x / sprite.rect.width, sprite.pivot.y / sprite.rect.height);
                Assert.That(Vector2.Distance(have, SpriteContact.Pivot01(plate, w, h)), Is.LessThan(0.01f), id + ": pivot on the plate");
                Assert.That(have.x, Is.InRange(0.4f, 0.6f), id + ": the plate centre is near the middle");
            }
        }

        [Test]
        public void ThePlaza_FillsItsThreeByThreeSquare_CentredOnTheFire()
        {
            var plaza = CityArt.Plaza();
            Assert.That(plaza, Is.Not.Null);
            var go = new GameObject("PlazaProbe");
            try
            {
                var sr = new GameObject("Sprite").AddComponent<SpriteRenderer>();
                sr.transform.SetParent(go.transform, false);
                CityWorld.FitBuilding(sr, plaza, true, 3, 3);
                var size = Vector2.Scale(plaza.bounds.size, sr.transform.localScale);
                CityPlates.TryGet(plaza, out var plate);
                Assert.That(size.x * plate.Width / plate.FileW, Is.EqualTo(CityIso.FootprintWidth(3, 3)).Within(1e-3f), "the plate spans the plaza");
                Assert.That(((Vector2)sr.transform.localPosition).magnitude, Is.LessThan(0.08f), "its plate centre on the plaza centre (the fire cell)");
                Assert.That(size.y / size.x, Is.InRange(0.45f, 0.9f), "a flat square, not a tower (squashed onto the 2 : 1 tiles)");
                Object.DestroyImmediate(sr.gameObject);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
