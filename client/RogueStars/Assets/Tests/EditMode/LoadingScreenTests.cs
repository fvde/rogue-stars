using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using RogueStars.Client.App;
using RogueStars.Client.Editor;
using TMPro;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.Tests
{
    /// <summary>
    /// The loading screen (docs/design/loading.md): builds with and without its art (loading_bg, logo), waits for the boot
    /// flow's readiness at least a second and at most <see cref="LoadingScreen.MaxWaitSeconds"/>, then fades out; the Unity
    /// splash is off, the splash colour is navy and the Android icons point at the stable app-icon files.
    /// </summary>
    public sealed class LoadingScreenTests
    {
        private RectTransform _canvas;
        private Texture2D _tex;

        [SetUp]
        public void SetUp() => _canvas = ClientApp.CreateCanvas("LoadingTestCanvas");

        [TearDown]
        public void TearDown()
        {
            LoadingArt.Override = null;
            if (_canvas != null) Object.DestroyImmediate(_canvas.gameObject);
            if (_tex != null) Object.DestroyImmediate(_tex);
            var es = Object.FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>();
            if (es != null) Object.DestroyImmediate(es.gameObject);
        }

        private Sprite MakeSprite(string name, int w, int h)
        {
            _tex = _tex != null ? _tex : new Texture2D(8, 8);
            var s = Sprite.Create(_tex, new Rect(0, 0, 8, 8), new Vector2(0.5f, 0.5f));
            s.name = name;
            return s;
        }

        private static string Texts(Transform t) => string.Join("|", t.GetComponentsInChildren<TMP_Text>(true).Select(x => x.text));

        [Test]
        public void BuildsWithPlaceholdersWithoutArt()
        {
            LoadingArt.Override = _ => null;
            var ls = LoadingScreen.Create(_canvas);
            Assert.That(ls.Backdrop, Is.Not.Null);
            Assert.That(ls.Backdrop.sprite, Is.Not.Null, "the calm home sky stands in for loading_bg");
            Assert.That(ls.Logo, Is.Null);
            Assert.That(ls.Title, Is.Not.Null, "the title is set in code");
            StringAssert.Contains("ROGUE", Texts(ls.Title));
            StringAssert.Contains("STARS", Texts(ls.Title));
            Assert.That(ls.Bar, Is.Not.Null);
            Assert.That(LoadingScreen.Tips, Does.Contain(ls.Tip.text));
            Assert.That(ls.Root.GetComponent<Image>().raycastTarget, Is.True, "taps during loading go nowhere");
        }

        [Test]
        public void BuildsWithArt()
        {
            var bg = MakeSprite("loading_bg", 8, 8);
            var logo = MakeSprite("logo", 8, 8);
            LoadingArt.Override = id => id == LoadingArt.BackgroundId ? bg : id == LoadingArt.LogoId ? logo : null;
            var ls = LoadingScreen.Create(_canvas);
            Assert.That(ls.Backdrop.sprite, Is.SameAs(bg));
            Assert.That(ls.Logo, Is.Not.Null);
            Assert.That(ls.Logo.sprite, Is.SameAs(logo));
            if (LoadingArt.LogoIncludesTitle) Assert.That(ls.Title, Is.Null);
            else Assert.That(ls.Title, Is.Not.Null, "an emblem without text keeps the title set in code under it");
        }

        [Test]
        public void WaitsForReadinessAtLeastTheMinimum()
        {
            LoadingArt.Override = _ => null;
            bool ready = false;
            var ls = LoadingScreen.Create(_canvas);
            ls.ManualTick = true;
            ls.ReadyWhen = () => ready;
            for (int i = 0; i < 100; i++) ls.Tick(0.05f); // 5 s without readiness
            Assert.That(ls.IsReady, Is.False);
            Assert.That(ls.IsDismissing, Is.False);
            Assert.That(ls.Progress, Is.LessThan(0.95f), "no full bar before the app is ready");

            var fresh = LoadingScreen.Create(_canvas);
            fresh.ManualTick = true;
            fresh.ReadyWhen = () => true; // ready at once (offline save)
            fresh.Tick(0.1f);
            Assert.That(fresh.IsReady, Is.True);
            while (fresh.Elapsed < LoadingScreen.MinSeconds - 0.1f) { fresh.Tick(0.1f); Assert.That(fresh.IsDismissing, Is.False, "never flashes"); }
            for (int i = 0; i < 40 && !fresh.IsDone; i++) fresh.Tick(0.1f);
            Assert.That(fresh.IsDone, Is.True);
            Assert.That(fresh.Elapsed, Is.LessThan(LoadingScreen.MinSeconds + 1.2f), "no artificial long delay");

            ready = true;
            for (int i = 0; i < 40 && !ls.IsDone; i++) ls.Tick(0.1f);
            Assert.That(ls.IsDone, Is.True);
        }

        [Test]
        public void NeverBlocksForever()
        {
            LoadingArt.Override = _ => null;
            var ls = LoadingScreen.Create(_canvas);
            ls.ManualTick = true;
            ls.ReadyWhen = () => false; // a hanging login
            for (int i = 0; i < (LoadingScreen.MaxWaitSeconds + 3) * 10 && !ls.IsDone; i++) ls.Tick(0.1f);
            Assert.That(ls.IsDone, Is.True);
        }

        [Test]
        public void AttachedToTheAppItWaitsForTheServiceConnect()
        {
            LoadingArt.Override = _ => null;
            using (var f = new AppFixture(start: false))
            {
                var ls = LoadingScreen.Create(f.Canvas);
                ls.ManualTick = true;
                ls.Attach(f.App);
                ls.Tick(0.1f);
                Assert.That(ls.IsReady, Is.False, "not before the service connected");
                f.App.Start(f.Service);
                ls.Tick(0.1f);
                Assert.That(ls.IsReady, Is.True);
                Assert.That(f.App.ConnectionStatus, Is.EqualTo("connected"));
            }
        }

        [Test]
        public void TipsRotateAndUseRoundNumbers()
        {
            LoadingArt.Override = _ => null;
            var ls = LoadingScreen.Create(_canvas);
            ls.ManualTick = true;
            ls.ReadyWhen = () => false;
            int first = ls.TipIndex;
            for (int i = 0; i < 45; i++) ls.Tick(0.1f);
            Assert.That(ls.TipIndex, Is.EqualTo((first + 1) % LoadingScreen.Tips.Length));
            foreach (var tip in LoadingScreen.Tips)
            {
                Assert.That(Regex.IsMatch(tip, @"\d[.,]\d"), Is.False, "no decimals: " + tip);
                Assert.That(tip.Length, Is.LessThanOrEqualTo(85), "two lines at most: " + tip);
            }
        }

        [Test]
        public void UnitySplashIsOffAndNavy()
        {
            Assert.That(PlayerSettings.SplashScreen.show, Is.False, "no Made with Unity splash");
            Assert.That(PlayerSettings.SplashScreen.showUnityLogo, Is.False);
            var c = PlayerSettings.SplashScreen.backgroundColor;
            var n = LoadingScreen.Navy;
            Assert.That(Mathf.Abs(c.r - n.r) + Mathf.Abs(c.g - n.g) + Mathf.Abs(c.b - n.b), Is.LessThan(0.02f), "splash background is our navy");
        }

        [Test]
        public void AndroidIconsUseTheStableAppIconFiles()
        {
            foreach (var p in new[] { BrandingSetup.ForegroundPath, BrandingSetup.BackgroundPath, BrandingSetup.FullPath })
                Assert.That(File.Exists(p), Is.True, p);
            var fg = AssetDatabase.LoadAssetAtPath<Texture2D>(BrandingSetup.ForegroundPath);
            var bg = AssetDatabase.LoadAssetAtPath<Texture2D>(BrandingSetup.BackgroundPath);
            var full = AssetDatabase.LoadAssetAtPath<Texture2D>(BrandingSetup.FullPath);
            var adaptive = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, AndroidPlatformIconKind.Adaptive);
            Assert.That(adaptive.Length, Is.GreaterThan(0));
            foreach (var icon in adaptive)
            {
                Assert.That(icon.GetTexture(0), Is.SameAs(bg), "adaptive background layer");
                Assert.That(icon.GetTexture(1), Is.SameAs(fg), "adaptive foreground layer");
            }
            var defaults = PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Any);
            Assert.That(defaults.Length, Is.GreaterThan(0));
            Assert.That(defaults[0], Is.SameAs(full), "default icon");
        }

        [Test]
        public void AndroidSplashPatchAddsTheIconAndANavyWindow()
        {
            const string v31 = "<style name=\"BaseUnityGameActivityTheme\" parent=\"Theme.AppCompat.Light.NoActionBar\">\n" +
                "<item name=\"android:windowSplashScreenAnimatedIcon\">@color/windowSplashScreenAnimatedIconColor</item>\n" +
                "<item name=\"android:windowBackground\">@android:color/black</item>\n</style>\n" +
                "<style name=\"X.Translucent\"><item name=\"android:windowBackground\">@android:color/transparent</item></style>";
            var patched = AndroidSplashPatch.PatchStyles(v31, true);
            StringAssert.Contains("\"android:windowSplashScreenAnimatedIcon\">@drawable/rs_splash_icon<", patched);
            StringAssert.Contains("\"android:windowBackground\">@color/staticSplashScreenBackgroundColor<", patched);
            StringAssert.Contains("@android:color/transparent", patched);
            StringAssert.DoesNotContain("@android:color/black", patched);
            StringAssert.Contains("windowSplashScreenAnimatedIconColor", AndroidSplashPatch.PatchStyles(v31, false));
        }
    }
}
