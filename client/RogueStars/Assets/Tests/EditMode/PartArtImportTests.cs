using System.Linq;
using NUnit.Framework;
using RogueStars.Client.Editor;
using RogueStars.Client.World;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Client.Screens;
using UnityEditor;
using UnityEngine;

namespace RogueStars.Client.Tests
{
    /// <summary>
    /// Parts v2 item icons (the owner's 150 AI icons, 2026-11-29): every part id has its icon under <c>Resources/Art/Parts/&lt;id&gt;</c>,
    /// imported as a mip-mapped small icon, and the importer's neighbour-cell cleanup (<see cref="PartsImportRules.FragmentMask"/>) is pure.
    /// </summary>
    public sealed class PartArtImportTests
    {
        [Test]
        public void EveryPartId_LoadsItsIcon_AsAMipMappedSmallIcon()
        {
            var defs = new ContentDb().PartsConfig.Defs.Values.ToList();
            Assert.That(defs.Count, Is.EqualTo(150), "120 standard items + 30 Mythics");
            foreach (var def in defs)
            {
                var icon = PartArt.Icon(def);
                Assert.That(icon, Is.Not.Null, def.Id + " icon");
                // reward slots and the pull reveal show it too
                var reward = new Reward(RewardKinds.Part, def.Id, 1);
                Assert.That(SummonArt.RewardIcon(reward), Is.SameAs(icon), def.Id + " reward icon");
                Assert.That(PullReveal.ArtFor(reward), Is.Not.Null, def.Id + " reveal art");
                var ti = (TextureImporter)AssetImporter.GetAtPath("Assets/Art/Resources/" + PartArt.Folder + "/" + def.Id + ".png");
                Assert.That(ti, Is.Not.Null, def.Id + " importer");
                Assert.That(ti.mipmapEnabled, Is.True, def.Id + " mip maps");
                Assert.That(ti.maxTextureSize, Is.EqualTo(256), def.Id + " capped like the small icons");
            }
        }

        [Test]
        public void Plan_TakesEveryPartFile_CleanedAndTrimmed()
        {
            var plan = PartsImportRules.Plan("/r", d => new[] { d + "/c_head_guard.png", d + "/myth_storm_coil.png", d + "/notes.txt" });
            Assert.That(plan.Select(p => p.Dest), Is.EqualTo(new[] { "Art/Parts/c_head_guard.png", "Art/Parts/myth_storm_coil.png" }));
            Assert.That(plan.All(p => p.Trim && p.DropCellFragments && !p.Isolate), Is.True);
            Assert.That(PullReveal.ArtFor(new Reward(RewardKinds.Part, "*", 1)), Is.Null, "a random part keeps the placeholder glyph");
        }

        [Test]
        public void FragmentMask_DropsCutNeighbourBits_KeepsCloseAndInnerPieces()
        {
            const int w = 120, h = 100;
            var px = new Color32[w * h];
            void Fill(int x0, int y0, int x1, int y1, byte a = 255) { for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) px[y * w + x] = new Color32(255, 255, 255, a); }
            Fill(10, 30, 49, 99);  // left leg (the main body; touches the top edge: the cell's top)
            Fill(56, 30, 89, 99);  // right leg, 6 px away: a second piece of the design, kept
            Fill(100, 50, 104, 54); // a spark well inside the box, far away: kept (not cut by an edge)
            Fill(20, 0, 60, 3);    // the bottom of the neighbour cell, cut flat by the edge, 26 px away: dropped
            Fill(115, 10, 119, 11, 120); // a soft crumb in the edge band, far away: dropped
            var mask = PartsImportRules.FragmentMask(px, w, h);
            Assert.That(mask, Is.Not.Null);
            Assert.That(mask[1 * w + 30], Is.True, "neighbour bit dropped");
            Assert.That(mask[10 * w + 117], Is.True, "crumb dropped");
            Assert.That(mask[60 * w + 70], Is.False, "second leg kept");
            Assert.That(mask[52 * w + 102], Is.False, "spark kept");
            Assert.That(mask[60 * w + 20], Is.False, "main kept");

            var single = new Color32[w * h];
            for (int i = 0; i < 50; i++) single[i] = new Color32(1, 1, 1, 255);
            Assert.That(PartsImportRules.FragmentMask(single, w, h), Is.Null, "one piece: nothing to clear");
        }
    }
}
