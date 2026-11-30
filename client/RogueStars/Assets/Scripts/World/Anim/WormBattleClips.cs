using RogueStars.Rules.Systems;
using RogueStars.WormRig;
using UnityEngine;

namespace RogueStars.Client.World.Anim
{
    /// <summary>
    /// Which rig clip the player's worm plays for a battle log entry and how it lines up with the playback (pure; the
    /// battle screen drives the rig with it):
    /// - its rage attack casts; a crit is the big tail slam; other attacks alternate whip and headbutt (a combo keeps
    ///   alternating strike by strike) and never play the same clip twice in a row;
    /// - a hit taken plays hit, a dodge a quick hop; Last Word (survives at 1 HP) and a rewind back to life the big jump;
    /// - the clips run at <see cref="AnimSpeed"/> (faster than authored, scaled with ×1/×2/×3), and start at the time into
    ///   the clip that puts their impact (<see cref="WormClipInfo.Beat"/>) on the moment the playback's blow lands.
    /// </summary>
    public sealed class WormBattleClips
    {
        /// <summary>Rig speed per battle speed: the authored clips are long for a 0.55 s step, ×1 plays them a bit faster.</summary>
        public const float SpeedFactor = 1.4f;

        private int _attacks;
        public WormClip? Last { get; private set; }

        public static float AnimSpeed(float battleSpeed) => SpeedFactor * Mathf.Max(0.25f, battleSpeed);

        /// <summary>The worm attacks with this entry (its rage, basic, combo, counter or skill hit).</summary>
        public static bool IsWormAttack(BattleLogEntry e, int wormIndex) => e != null && e.Actor == wormIndex && e.Target != wormIndex && CreatureEvents.IsAttack(e.Action);

        /// <summary>The clip of the worm's next attack (does not advance the rotation; <see cref="Commit"/> does).</summary>
        public WormClip Peek(BattleAction action, bool crit)
        {
            if (action == BattleAction.Rage) return WormClip.Cast;
            if (crit) return WormClip.TailSlam;
            var pick = _attacks % 2 == 0 ? WormClip.Whip : WormClip.Headbutt;
            if (Last == pick) pick = pick == WormClip.Whip ? WormClip.Headbutt : WormClip.Whip;
            return pick;
        }

        /// <summary>The worm attacks: the clip for it, and the rotation moves on.</summary>
        public WormClip Next(BattleAction action, bool crit)
        {
            var c = Peek(action, crit);
            Commit(c);
            return c;
        }

        public void Commit(WormClip c)
        {
            if (c == WormClip.Whip || c == WormClip.Headbutt) _attacks++;
            Last = c;
        }

        /// <summary>The clip the worm plays as the target of an entry (null = none).</summary>
        public static WormClip? Target(BattleAction a, bool dodge)
        {
            if (a == BattleAction.CheatDeath) return WormClip.BigJump;
            var c = CreatureEvents.Target(a, dodge);
            if (c == CreatureClip.Hit) return WormClip.Hit;
            if (c == CreatureClip.Move) return WormClip.Hop;
            return null;
        }

        /// <summary>
        /// Where to start a clip (seconds into it) so its beat lands <paramref name="lead"/> real seconds from now at rig
        /// speed <paramref name="animSpeed"/>; 0 when the whole wind-up fits.
        /// </summary>
        public static float StartTime(WormClip clip, float lead, float animSpeed) =>
            Mathf.Max(0, WormClipInfo.Beat(clip) - Mathf.Max(0, lead) * animSpeed);

        /// <summary>Real seconds before its beat the clip wants to start (its whole wind-up at this speed).</summary>
        public static float WindUp(WormClip clip, float animSpeed) => WormClipInfo.Beat(clip) / Mathf.Max(0.01f, animSpeed);

        /// <summary>The real seconds a delayed start waits so a clip's beat lands <paramref name="lead"/> seconds from now.</summary>
        public static float Delay(WormClip clip, float lead, float animSpeed) => Mathf.Max(0, lead - WindUp(clip, animSpeed));
    }
}
