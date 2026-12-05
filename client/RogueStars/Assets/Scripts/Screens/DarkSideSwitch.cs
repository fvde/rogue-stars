using RogueStars.Client.App;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using UnityEngine;

namespace RogueStars.Client.Screens
{
    /// <summary>
    /// The Dark Side switch (docs/design/looping-path-and-dark-side.md §4.3): next to the home screen's START and at the top of the
    /// level screen, once the Dark Side is unlocked. It keeps its state between sessions (this device's preferences).
    /// </summary>
    public static class DarkSideSwitch
    {
        private const string Key = "rs_dark_side_switch";
        private static int _on = -1;

        /// <summary>The switch's position (false before the Dark Side unlocks, whatever was saved).</summary>
        public static bool On
        {
            get { if (_on < 0) _on = PlayerPrefs.GetInt(Key, 0); return _on == 1; }
            set { _on = value ? 1 : 0; PlayerPrefs.SetInt(Key, _on); PlayerPrefs.Save(); }
        }

        /// <summary>The switch shows (and counts) once the Dark Side is unlocked.</summary>
        public static bool Active(GameSession session) => session != null && session.IsUnlocked(Features.DarkSide) && On;

        /// <summary>The next Dark Side level to play (the highest cleared + 1).</summary>
        public static LevelDef NextLevel(GameState s, ContentDb c) => c.DarkSideLevel(PortalsScreen.DarkSideFrontier(s));

        /// <summary>The violet of the Dark Side's START and switch.</summary>
        public static readonly Color Purple = new Color(0.52f, 0.24f, 0.86f);
    }
}
