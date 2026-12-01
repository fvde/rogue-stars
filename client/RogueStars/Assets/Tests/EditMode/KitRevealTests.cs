using System.IO;
using System.Linq;
using NUnit.Framework;
using RogueStars.Client.Editor;
using RogueStars.Client.Screens;
using RogueStars.Client.UiKit;
using RogueStars.Rules.Core;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Tests
{
    /// <summary>
    /// Kit v3 showpieces, batch 1 (asset plan 2026-11-29): the importer's checkerboard key-out (only the listed pieces; the
    /// checker goes, the art stays) and the shared reveal (<see cref="KitReveal"/>: one rarity → tier table, every staged piece
    /// imported, a crate opens and can be skipped).
    /// </summary>
    public sealed class KitRevealTests
    {
        [Test]
        public void CheckerKeyOut_OnlyTheListedPieces()
        {
            Assert.That(Kit3ImportRules.CheckerKeyOut.Count, Is.EqualTo(17), "6 auras, 6 pedestals, 3 bursts, claim, time");
            Assert.That(Kit3ImportRules.CheckerKeyOutOf("04_rewards/aura_mythic"), Is.EqualTo(Kit3KeyOut.Halo));
            Assert.That(Kit3ImportRules.CheckerKeyOutOf("04_rewards/pedestal_rare"), Is.EqualTo(Kit3KeyOut.Beam));
            Assert.That(Kit3ImportRules.CheckerKeyOutOf("04_rewards/time_effect"), Is.EqualTo(Kit3KeyOut.Halo));
            foreach (var id in new[] { "04_rewards/crate_rare_closed", "04_rewards/stars", "04_rewards/confetti", "02_shop/burst_red", null })
                Assert.That(Kit3ImportRules.CheckerKeyOutOf(id), Is.EqualTo(Kit3KeyOut.None), id);
            foreach (var id in Kit3ImportRules.CheckerKeyOut.Keys) Assert.That(Kit3Art.Piece(id), Is.Not.Null, id + " is a table piece");
        }

        [Test]
        public void CheckerKeyOut_ClearsTheTwoToneChecker_KeepsTheArt()
        {
            const int w = 128, h = 128; // 1/4 of a 512 piece: the window is 6 px, cells of 6 px
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    bool art = x < 40 && y < 40;
                    byte v = ((x / 6 + y / 6) & 1) == 0 ? (byte)242 : (byte)253;
                    px[y * w + x] = art ? new Color32(40, 60, 120, 255) : new Color32(v, v, v, 255);
                }
            var o = Kit3ImportRules.KeyOutPixels(px, w, h, Kit3KeyOut.Halo);
            Assert.That(o[90 * w + 90].a, Is.LessThan(20), "checker → transparent");
            Assert.That(o[95 * w + 70].a, Is.LessThan(20), "both tones");
            Assert.That(o[10 * w + 10], Is.EqualTo(new Color32(40, 60, 120, 255)), "the art is unchanged");
            Assert.That(Kit3ImportRules.KeyOutPixels(px, w, h, Kit3KeyOut.None)[90 * w + 90], Is.EqualTo(px[90 * w + 90]));
        }

        [Test]
        public void CheckerKeyOut_ASmoothWhiteCore_Stays()
        {
            const int w = 128, h = 128; // a burst-like glow: white core fading to orange, no checker
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float d = Mathf.Clamp01(Vector2.Distance(new Vector2(x, y), new Vector2(64, 64)) / 60f);
                    px[y * w + x] = Color32.Lerp(new Color32(255, 255, 255, 255), new Color32(250, 150, 40, 255), d);
                }
            var o = Kit3ImportRules.KeyOutPixels(px, w, h, Kit3KeyOut.Halo);
            Assert.That(o[64 * w + 64].a, Is.EqualTo(255), "the core is light, not checker");
        }

        [Test]
        public void ImportedEffects_HaveNoCheckerLeft()
        {
            string dir = Path.Combine(Application.dataPath, "Art/Resources/" + Kit3Art.Folder + Kit3Art.Rewards);
            Color32 Centre(string n, float fy = 0.5f)
            {
                var t = new Texture2D(2, 2);
                Assert.That(t.LoadImage(File.ReadAllBytes(Path.Combine(dir, n + ".png"))), n);
                var c = t.GetPixel(t.width / 2, (int)(t.height * fy));
                Object.DestroyImmediate(t);
                return c;
            }
            foreach (var t in KitReveal.TierOfRarity) Assert.That(Centre("aura_" + t).a, Is.LessThan(40), "aura_" + t + ": the ring's centre is see-through");
            Assert.That(Centre("burst_gold").a, Is.GreaterThan(200), "the burst's white core stays");
            Assert.That(Centre("pedestal_rare", 0.2f).a, Is.GreaterThan(200), "the pedestal base stays");
        }

        [Test]
        public void Reveal_OneTierTable_ByColour_MythicHottest()
        {
            Assert.That(Enumerable.Range(0, 5).Select(KitReveal.Tier), Is.EqualTo(new[] { "common", "uncommon", "rare", "epic", "mythic" }));
            Assert.That(KitReveal.Tier(-1), Is.EqualTo("common"));
            Assert.That(KitReveal.Tier(9), Is.EqualTo("mythic"), "part ladder rarities above Mythic stay mythic");
            Assert.That(KitReveal.RarityOf(Reward.Cur(Currencies.Diamonds, 30)), Is.EqualTo(2));
            Assert.That(KitReveal.RarityOf(Reward.Cur(Currencies.Biomass, 30)), Is.EqualTo(1));
            Assert.That(KitReveal.RarityOf(Reward.Cur(Currencies.Ore, 30)), Is.EqualTo(0));
            Assert.That(KitReveal.RarityOf(new Reward(RewardKinds.Part, "x", 1, 3)), Is.EqualTo(3));
            Assert.That(KitReveal.BurstId(4), Does.EndWith("burst_gold"));
            Assert.That(KitReveal.IsBig(3) && KitReveal.IsBig(4) && !KitReveal.IsBig(2), Is.True);
            Assert.That(RunScreen.ChestRarity("chest_mythic"), Is.EqualTo((int)Rarity.Mythic));
            for (int r = 0; r <= 4; r++)
                foreach (var id in new[] { KitReveal.PedestalId(r), KitReveal.AuraId(r), KitReveal.CrateId(r, false), KitReveal.CrateId(r, true), KitReveal.BurstId(r) })
                    Assert.That(Kit3Art.Get(id), Is.Not.Null, id);
        }

        [Test]
        public void Crate_Opens_Once_ToItsOpenArt()
        {
            var root = new GameObject("t", typeof(RectTransform));
            try
            {
                var c = KitReveal.Crate(root.transform, 4, 400);
                Assert.That(c.Stage.Root.name, Is.EqualTo("CrateStage"));
                Assert.That(c.Stage.Aura.sprite, Is.SameAs(World.ScreenArt.Glow()), "a soft glow in the tier's colour (owner, 2026-12-01)");
                Assert.That(c.Stage.Pedestal.sprite, Is.SameAs(World.ScreenArt.Glow()), "a pool of the tier's light on the ground (owner, 2026-12-01)");
                Assert.That(c.Crate.sprite, Is.SameAs(Kit3Art.Get(KitReveal.CrateId(4, false))));
                int done = 0;
                c.Open(false, () => done++);
                c.Open(false, () => done++);
                Assert.That(done, Is.EqualTo(1));
                Assert.That(c.Done, Is.True);
                Assert.That(c.Crate.sprite, Is.SameAs(Kit3Art.Get(KitReveal.CrateId(4, true))));
                Assert.That(c.Stage.Root.GetComponentsInChildren<Image>(true).Any(i => i.name == "Burst"), Is.True, "the flash of the tier's light");
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
