using System.Collections.Generic;
using RogueStars.Client.UiKit;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.World.Anim
{
    /// <summary>
    /// Sprite-based animation for the combatants that are no worm (owner 2026-12-03: aliens, enemies, elites / minibosses,
    /// bosses): pose frames drawn on the creature's own canvas (Art/Poses/&lt;sprite name&gt;__&lt;pose&gt;: breathe, windup,
    /// attack, hit, ko, cheer) swapped into its Image as the battle plays its clips. The code deformation (UiCreature) keeps
    /// running on whichever frame shows. A creature without frames keeps its single sprite; a missing pose skips its swap.
    /// </summary>
    public sealed class CombatantPoses : MonoBehaviour
    {
        public static readonly string[] PoseNames = { "breathe", "windup", "attack", "hit", "ko", "cheer" };
        /// <summary>The breathing loop's half period, how long a hit and an attack frame show (seconds at speed 1).</summary>
        public const float BreathSeconds = 0.75f, HitSeconds = 0.42f, WindupSeconds = 0.16f, AttackSeconds = 0.34f;

        private Image _img;
        private Sprite _base;
        private readonly Dictionary<string, Sprite> _poses = new Dictionary<string, Sprite>();
        private readonly Queue<(string pose, float seconds)> _queue = new Queue<(string, float)>();
        private float _left, _breath, _speed = 1;
        private bool _down, _cheering;

        public int PoseCount => _poses.Count;
        public string Showing { get; private set; }

        /// <summary>The frames of <paramref name="img"/>'s creature (by its sprite's name), or null when it has none.</summary>
        public static CombatantPoses Attach(Image img)
        {
            if (img == null || img.sprite == null) return null;
            var found = new Dictionary<string, Sprite>();
            foreach (var p in PoseNames)
            {
                var s = ArtCatalog.Load("Art/Poses/" + img.sprite.name + "__" + p);
                if (s != null) found[p] = s;
            }
            if (found.Count == 0) return null;
            var c = img.gameObject.AddComponent<CombatantPoses>();
            c._img = img;
            c._base = img.sprite;
            foreach (var kv in found) c._poses[kv.Key] = kv.Value;
            return c;
        }

        /// <summary>Frames given directly (tests: no art needed).</summary>
        public static CombatantPoses AttachWith(Image img, Dictionary<string, Sprite> poses)
        {
            if (img == null || img.sprite == null || poses == null || poses.Count == 0) return null;
            var c = img.gameObject.AddComponent<CombatantPoses>();
            c._img = img;
            c._base = img.sprite;
            foreach (var kv in poses) c._poses[kv.Key] = kv.Value;
            return c;
        }

        /// <summary>Advances the frame clock (Update does it every frame; tests call it).</summary>
        public void Step(float dt)
        {
            if (_img == null || _down || _cheering) return;
            if (_left > 0)
            {
                _left -= dt;
                if (_left <= 0) Next();
                return;
            }
            if (!_poses.ContainsKey("breathe")) return;
            _breath += dt;
            bool inhale = Mathf.Repeat(_breath, BreathSeconds * 2) >= BreathSeconds;
            Show(inhale ? "breathe" : null);
        }

        /// <summary>A battle clip started (BattlePlaybackScreen.Clip): its frames, at the battle's <paramref name="speed"/>.</summary>
        public void On(CreatureClip clip, float speed)
        {
            _speed = Mathf.Max(0.25f, speed);
            if (_down) return; // the beaten stay down
            _queue.Clear();
            switch (clip)
            {
                case CreatureClip.Attack:
                    _queue.Enqueue(("windup", WindupSeconds));
                    _queue.Enqueue(("attack", AttackSeconds));
                    break;
                case CreatureClip.Hit: _queue.Enqueue(("hit", HitSeconds)); break;
                case CreatureClip.Death: _down = true; Show("ko"); return;
                case CreatureClip.Celebrate: _cheering = true; Show("cheer"); return;
                default: return;
            }
            Next();
        }

        private void Next()
        {
            while (_queue.Count > 0)
            {
                var (pose, seconds) = _queue.Dequeue();
                if (!_poses.ContainsKey(pose)) continue;
                Show(pose);
                _left = seconds / _speed;
                return;
            }
            _left = 0;
            Show(null);
        }

        private void Show(string pose)
        {
            Showing = pose;
            var s = pose != null && _poses.TryGetValue(pose, out var p) ? p : _base;
            if (_img != null && _img.sprite != s) _img.sprite = s;
        }

        // idle: the sample and its breathing frame in a slow loop; one-shot frames for their time
        private void Update() => Step(Time.unscaledDeltaTime);
    }
}
