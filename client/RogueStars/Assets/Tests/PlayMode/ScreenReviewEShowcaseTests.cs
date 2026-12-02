using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RogueStars.Client.App;
using RogueStars.Client.Screens;
using RogueStars.Client.Services;
using RogueStars.Client.UiKit;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace RogueStars.Client.PlayTests
{
    /// <summary>
    /// Kit v3 showpieces batch E (asset plan 2026-11-29: quests reward ladder, the shared reveal, comparison panels, arena, mail,
    /// passes, guild, journal, observatory): the after shots for the before/after sheet. The same mid-game player as
    /// <see cref="ScreenReviewDShowcaseTests"/>. Explicit (<c>-testFilter ScreenReviewEShowcaseTests</c>, needs graphics: run WITHOUT
    /// -nographics); writes to <c>$ROGUESTARS_SHOTS_DIR</c> or client/RogueStars/Screenshots/review_e.
    /// </summary>
    [Explicit("renders the review E screenshots; run with -testFilter ScreenReviewEShowcaseTests")]
    public sealed class ScreenReviewEShowcaseTests
    {
        private const int W = 1080, H = 2400;
        private const long T0 = 1_772_452_800_000L;
        private ClientApp _app;
        private LocalGameService _svc;
        private string _dir, _shots;
        private Camera _cam;
        private RenderTexture _rt;
        private Texture2D _tex;

        private GameState S => _svc.State;
        private ContentDb C => _svc.Content;

        [UnityTest, Timeout(900000)]
        public IEnumerator ReviewE()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;
            _app = AppBootstrap.Current;
            _dir = Path.Combine(Application.temporaryCachePath, "review_e_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_dir);
            _svc = new LocalGameService(_dir, "local_inventory", "Wiggles", new ManualClock(T0), 11) { AdsDisabled = true };
            _app.Start(_svc);
            string env = Environment.GetEnvironmentVariable("ROGUESTARS_SHOTS_DIR");
            _shots = !string.IsNullOrEmpty(env) ? env : Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Screenshots", "review_e"));
            Directory.CreateDirectory(_shots);
            SetupCapture();
            yield return Wait(0.4f);

            // the inventory's mid-game player
            _svc.DevGrantStarterKit();
            S.Counters[Requirements.MainLevelCounter] = 30;
            for (int i = 1; i <= 30; i++) S.Run.Levels[C.MainLevelId(i)] = new LevelProgress { Cleared = true, Clears = 1, Feats = new List<bool> { true, true, false } };
            S.Flags.Add(Features.DevUnlockAllFlag);
            _svc.Refresh(_ => { });
            foreach (var id in S.Onboarding.Unlocked.Keys.ToList()) S.Onboarding.Celebrated.Add(id);
            var defs = new List<string>(C.PartsConfig.Defs.Keys);
            defs.Sort(string.CompareOrdinal);
            var grants = new List<Reward>();
            for (int i = 0; i < defs.Count; i++) grants.Add(new Reward(RewardKinds.Part, defs[i], 1 + i % 2, i % 5));
            var aliens = new List<string>(C.AlienTypes.Keys);
            aliens.Sort(string.CompareOrdinal);
            for (int i = 0; i < aliens.Count && i < 8; i++) grants.Add(new Reward(RewardKinds.Alien, aliens[i], 1 + i % 3));
            grants.Add(Reward.Cur(Currencies.Diamonds, 2400));
            grants.Add(Reward.Cur(Currencies.Ore, 50000));
            grants.Add(Reward.Cur(Currencies.Biomass, 50000));
            _svc.DevGrant(grants);
            foreach (PartSlot slot in Enum.GetValues(typeof(PartSlot)))
                foreach (var uid in PartsSystem.SortedPartUids(S))
                    if (!PartsSystem.IsEquipped(S, uid) && _svc.ExecuteNow(new PartEquip { Uid = uid, Slot = slot }).Ok) break;
            _svc.ExecuteNow(new WormLevelUp { Levels = 10 });

            // quests: 55 daily points with the first chest taken, two quests done (one claimable row), achievements on their way
            S.Quests.DailyPoints = 55;
            S.Quests.WeeklyPoints = 230;
            _svc.ExecuteNow(new QuestClaimChest { Track = PointTrack.Daily, Points = 20 });
            S.Count("runs_completed", 3);
            S.Count("run_skills_drafted", 2);
            S.Count("run_enemies_defeated", 240);
            S.Count("run_bosses_killed", 12);
            _svc.Refresh(_ => { });
            yield return OpenScreen("quests");
            yield return Shot("e_quests");
            yield return Tab("Weekly");
            yield return Shot("e_quests_weekly");
            yield return Tab("Achieve");
            yield return Shot("e_quests_achieve");
            yield return Tab("Login");
            yield return Shot("e_quests_login");
            yield return Tab("Newbie");
            yield return Shot("e_quests_newbie");

            // the shared reveal: a crate opening, then the cards (a Legendary part and a Mythic alien among them)
            var mythicAlien = aliens.FirstOrDefault(a => C.AlienType(a)?.Rarity == Rarity.Mythic) ?? aliens[0];
            var rewards = new List<Reward>
            {
                Reward.Cur(Currencies.Diamonds, 100), Reward.Cur(Currencies.Ore, 500), new Reward(RewardKinds.Part, defs[1], 1, 2),
                new Reward(RewardKinds.Part, defs[2], 1, 3), new Reward(RewardKinds.Alien, mythicAlien, 1),
            };
            Ui.Clear(_app.ModalLayer);
            _app.Router.Reset(new HubScreen());
            yield return Wait(0.4f);
            PullReveal.Show(_app.ModalLayer, PullReveal.FromRewards(rewards, C), new RevealOptions { Title = "Rewards" });
            yield return Wait(2.0f);
            yield return Shot("e_reveal_open");
            yield return Wait(5f);
            yield return Shot("e_reveal");
            Ui.Clear(_app.ModalLayer);

            // mail: a gift (unread, rewards) and a read letter
            MailSystem.Push(S, C, _svc.NowMs, "Welcome, little worm!", "A gift for your first steps.", new[] { Reward.Cur(Currencies.Diamonds, 100), Reward.Cur(Currencies.Stamina, 30) });
            string read = MailSystem.Push(S, C, _svc.NowMs, "Patch notes", "The arena opens on Fridays.", new Reward[0]);
            _svc.ExecuteNow(new MailRead { MailId = read });
            _svc.Refresh(_ => { });
            yield return OpenScreen("mail");
            yield return Shot("e_mail");

            // arena: the league header and the opponents, then the leaderboard with the top three on medals
            yield return OpenScreen("arena");
            yield return Wait(0.6f);
            yield return Shot("e_arena");
            ClickText(_app.Router.Current.Root, "Leaderboard");
            yield return Wait(0.6f);
            yield return Shot("e_arena_board");

            // passes: the top, then the season pass and the funds
            yield return OpenScreen("passes");
            yield return Shot("e_passes");
            Scroll(_app.Router.Current.Root, 0f);
            yield return Wait(0.4f);
            yield return Shot("e_passes_funds");

            yield return OpenScreen("guild");
            yield return Shot("e_guild");
            yield return OpenScreen("journal");
            yield return Shot("e_journal");
            yield return OpenScreen("observatory");
            yield return Shot("e_observatory");

            // the comparison panels: a part's level-up preview, an alien's star-up, a building's upgrade
            yield return OpenScreen("worm");
            if (ClickFirst(_app.Router.Current.Root, "Part:"))
            {
                yield return Wait(0.8f);
                var cmp = _app.ModalLayer.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(t => t.name == "Stats"); // the stats table (now · next level)
                var sr = cmp != null ? cmp.GetComponentInParent<ScrollRect>() : null;
                if (sr != null) { Canvas.ForceUpdateCanvases(); ScrollTo(sr, cmp); }
                yield return Wait(0.4f);
                yield return Shot("e_compare_part");
            }
            yield return OpenScreen("aliens");
            if (_app.Router.Current is AliensScreen al)
            {
                var a = S.Aliens.Owned.Values.Where(x => x.Stars < AlienSystem.MaxStars).OrderByDescending(x => (int)(C.AlienType(x.TypeId)?.Rarity ?? Rarity.Common)).ThenBy(x => x.TypeId).First();
                al.ShowAlien(a.TypeId);
                yield return Wait(0.9f);
                yield return Shot("e_compare_alien");
            }
            var prod = C.Blueprints.Values.Where(d => d.ProduceCurrency != null).OrderBy(d => d.Id).First();
            if (!S.City.Buildings.Any(x => x.BlueprintId == prod.Id))
            {
                S.City.Buildings.Add(new CityBuilding { Uid = prod.Id + "#1", BlueprintId = prod.Id, Placed = true, Level = 3, X = 14, Y = 11 });
                CityLayout.Invalidate(S);
                _svc.Refresh(_ => { });
            }
            var b = S.City.Buildings.Where(x => x.Placed && x.TimerId == null && x.Level >= 1 && C.Blueprint(x.BlueprintId)?.ProduceCurrency != null).OrderBy(x => x.Uid).FirstOrDefault();
            yield return OpenScreen("city");
            if (b != null && _app.Router.Current is CityScreen city)
            {
                city.Select(b.Uid);
                yield return Wait(0.9f);
                yield return Shot("e_compare_city");
            }
        }

        private IEnumerator OpenScreen(string id)
        {
            Ui.Clear(_app.ModalLayer);
            _app.Router.Reset(new HubScreen());
            yield return Wait(0.2f);
            _app.Open(id);
            yield return Wait(0.9f);
            Ui.Clear(_app.ModalLayer); // no unlock moment or tip over the screen
            yield return Wait(0.1f);
        }

        private IEnumerator Tab(string label)
        {
            ClickText(_app.Root, label);
            yield return Wait(0.7f);
        }

        private static bool ClickText(Transform root, string text)
        {
            foreach (var b in root.GetComponentsInChildren<Button>(false))
                if (b.GetComponentInChildren<TMP_Text>()?.text == text) { b.onClick.Invoke(); return true; }
            return false;
        }

        private static bool ClickFirst(Transform root, string prefix)
        {
            foreach (var b in root.GetComponentsInChildren<Button>(false))
                if (b.name.StartsWith(prefix) && b.interactable) { b.onClick.Invoke(); return true; }
            return false;
        }

        private static void Scroll(Transform root, float pos)
        {
            var sr = root.GetComponentsInChildren<ScrollRect>(false).OrderByDescending(s => s.content != null ? s.content.rect.height : 0).FirstOrDefault();
            if (sr != null) { Canvas.ForceUpdateCanvases(); sr.verticalNormalizedPosition = pos; }
        }

        /// <summary>Scrolls <paramref name="sr"/> so <paramref name="target"/>'s top sits near the view's top.</summary>
        private static void ScrollTo(ScrollRect sr, RectTransform target)
        {
            var content = sr.content;
            float contentH = content.rect.height, viewH = sr.viewport != null ? sr.viewport.rect.height : ((RectTransform)sr.transform).rect.height;
            if (contentH <= viewH) return;
            var local = content.InverseTransformPoint(target.TransformPoint(new Vector3(0, target.rect.yMax, 0)));
            float fromTop = -local.y - 40;
            sr.verticalNormalizedPosition = Mathf.Clamp01(1 - fromTop / (contentH - viewH));
        }

        private void SetupCapture()
        {
            _rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
            var go = new GameObject("ShowcaseCamera");
            _cam = go.AddComponent<Camera>();
            _cam.targetTexture = _rt;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = Color.black;
            _cam.orthographic = true;
            _cam.cullingMask = ~(1 << World.WorldBoard.Layer);
            var canvas = _app.Root.GetComponentInParent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = _cam;
            canvas.planeDistance = 1;
            _cam.nearClipPlane = 0.1f;
            _cam.farClipPlane = 10;
            var fitter = _app.Root.GetComponent<SafeAreaFitter>();
            if (fitter != null) fitter.enabled = false;
            Ui.Stretch(_app.Root);
            _tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        }

        private IEnumerator Shot(string name)
        {
            yield return null;
            yield return null;
            Canvas.ForceUpdateCanvases();
            _cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            _tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
            _tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(_shots, name + ".png"), _tex.EncodeToPNG());
        }

        private static IEnumerator Wait(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end) yield return null;
        }
    }
}
