using RogueStars.Client.Services;
using UnityEngine;

namespace RogueStars.Client.App
{
    /// <summary>The only object in Main.unity: builds the whole UI from code and drives the app.</summary>
    public sealed class AppBootstrap : MonoBehaviour
    {
        public static ClientApp Current { get; private set; }

        private void Awake()
        {
            Application.targetFrameRate = 60;
            // The game is played hands-off for long stretches (auto runs, battle playback): never let the screen dim or lock while it is open.
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Screen.orientation = ScreenOrientation.Portrait;
            // the loading screen first (its own canvas on top): the first frame Unity draws is ours, it fades into the home once
            // the service is connected (or failed: its error modal is then up under it). Batchmode editor runs (tests,
            // screenshot showcases) skip it so their shots show the app.
            var loading = Application.isEditor && Application.isBatchMode ? null : LoadingScreen.ShowOverlay();
            var canvas = ClientApp.CreateCanvas();
            Current = ClientApp.Build(canvas, ClientSettings.Load());
            loading?.Attach(Current);
            Current.Start();
        }

        private void Update()
        {
            if (Current == null) return;
            Current.Update(Time.unscaledDeltaTime);
            if (Input.GetKeyDown(KeyCode.Escape)) Current.HandleBack();
        }

        private void OnApplicationPause(bool paused)
        {
            if (Current == null) return;
            if (paused) (Current.Session.Service as LocalGameService)?.Save();
            else Current.Session.Refresh();
        }

        private void OnApplicationQuit() => (Current?.Session.Service as LocalGameService)?.Save();
    }
}
