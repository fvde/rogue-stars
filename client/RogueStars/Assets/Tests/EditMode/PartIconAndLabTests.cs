using System.IO;
using System.Linq;
using NUnit.Framework;
using RogueStars.Client.App;
using RogueStars.Client.Screens;
using RogueStars.Client.UiKit;
using RogueStars.Client.World;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Tests
{
    /// <summary>
    /// Owner review 2026-11-29 (Worm, Laboratory, Aliens): part icons centred by their visible art at one visual size; the
    /// Laboratory's calm wall, kit v3 node cards with full names and state words (no initials) and ribbon lane headers; the
    /// Aliens screen without squad buttons (the squad is managed only at the Launch Pod), the alien details as a sub-menu and
    /// the squad on lit rarity pedestals.
    /// </summary>
    public sealed class PartIconAndLabTests
    {
        private AppFixture _f;
        private GameState S => _f.Service.State;
        private ContentDb C => _f.Service.Content;

        [SetUp] public void SetUp() => _f = new AppFixture();
        [TearDown] public void TearDown() => _f.Dispose();

        // ---- worm: part icons ----

        [Test]
        public void PartIcons_EveryIconIsMeasured_AndTheTableMatchesTheArtFolder()
        {
            var files = Directory.GetFiles(Path.Combine(Application.dataPath, "Art/Resources", PartArt.Folder), "*.png").Select(Path.GetFileNameWithoutExtension).OrderBy(x => x).ToList();
            Assert.That(PartIconMetrics.ById.Keys.OrderBy(x => x), Is.EqualTo(files), "rerun tools/art/part_centres.py after re-importing part art");
            foreach (var def in C.PartsConfig.Defs.Values) Assert.That(PartArt.Metric(def.Id).HasValue, Is.True, def.Id);
        }



        // ---- laboratory ----

        private void LabReady()
        {
            _f.Service.DevGrant(new[] { new Reward(RewardKinds.Blueprint, ContentDb.LaboratoryId, 1), new Reward(RewardKinds.Alien, "alien_zib", 1) });
            var b = new CityBuilding { Uid = ContentDb.LaboratoryId + "#1", BlueprintId = ContentDb.LaboratoryId, Placed = true, Level = 1, X = 11, Y = 8 };
            S.City.Buildings.Add(b);
            AlienSystem.Owned(S, "alien_zib").WorkBuildingId = b.Uid;
            CityLayout.Invalidate(S);
            _f.Service.Refresh(_ => { });
        }


        // ---- aliens ----

        private void Aliens()
        {
            _f.Service.DevGrant(new[] { new Reward(RewardKinds.Alien, "alien_blorp", 1), new Reward(RewardKinds.Alien, "alien_zib", 1) });
            var pod = new CityBuilding { Uid = ContentDb.LaunchPodId + "#1", BlueprintId = ContentDb.LaunchPodId, Placed = true, Level = 1, X = 3, Y = 3 };
            S.City.Buildings.Add(pod);
            AlienSystem.Owned(S, "alien_blorp").WorkBuildingId = pod.Uid;
            S.Aliens.Squad.Clear();
            S.Aliens.Squad.Add("alien_blorp");
            S.Flags.Add(Features.DevUnlockAllFlag); // the squad commands need the Aliens feature
            CityLayout.Invalidate(S);
            _f.Service.Refresh(_ => { });
        }

    }
}
