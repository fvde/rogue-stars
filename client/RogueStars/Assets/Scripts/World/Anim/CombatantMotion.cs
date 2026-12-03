using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.World.Anim
{
    /// <summary>
    /// The battle animation of every combatant that is no worm (owner 2026-12-03: aliens, enemies, elites / minibosses, bosses;
    /// "no additional art, only sprite transformation: standing (breathing) and hit"): the sprite's own transform only.
    /// <para>Standing: a slow breath — the body stretches a little up and in, its feet stay planted. Hit: a recoil away from
    /// the attacker with a squash and a small tilt, springing back. It runs on its own (the deferred code deformation,
    /// AnimSettings, stays off), on top of the battle's hit flash, at the battle's speed.</para>
    /// </summary>
    public sealed class CombatantMotion : MonoBehaviour
    {
        /// <summary>The breath: period (seconds), how much taller at the top of it, how much narrower.</summary>
        public const float BreathPeriod = 2.6f, BreathStretch = 0.03f, BreathNarrow = 0.015f;
        /// <summary>The recoil: how long, how far back (share of the sprite's width), the squash and the tilt (degrees).</summary>
        public const float HitSeconds = 0.5f, HitBack = 0.09f, HitSquash = 0.12f, HitTilt = 7f;

        private RectTransform _rt;
        private Vector3 _baseScale;
        private Vector2 _basePos;
        private Quaternion _baseRot;
        private float _facing = 1, _phase, _time, _hit = -1, _speed = 1;
        private bool _down;

        /// <summary>The motion of a combatant's sprite; <paramref name="facing"/>: +1 when it faces right (its foes on the right).</summary>
        public static CombatantMotion Attach(Image body, float facing)
        {
            if (body == null) return null;
            var c = body.GetComponent<CombatantMotion>();
            if (c == null) c = body.gameObject.AddComponent<CombatantMotion>();
            c._rt = body.rectTransform;
            c._baseScale = c._rt.localScale;
            c._basePos = c._rt.anchoredPosition;
            c._baseRot = c._rt.localRotation;
            c._facing = facing >= 0 ? 1 : -1;
            // creatures side by side never breathe in step
            var p = c._rt.position;
            c._phase = Mathf.Abs(Mathf.RoundToInt(p.x * 0.37f + p.y * 0.71f)) % 97 * 0.173f;
            return c;
        }

        /// <summary>A battle clip started (BattlePlaybackScreen.Clip): a hit recoils, a death stops the breathing.</summary>
        public void On(CreatureClip clip, float speed)
        {
            _speed = Mathf.Max(0.25f, speed);
            if (clip == CreatureClip.Hit && !_down) _hit = 0;
            if (clip == CreatureClip.Death) { _down = true; _hit = -1; Apply(1, 1, 0, 0); }
        }

        /// <summary>Whether a recoil is playing (tests).</summary>
        public bool Recoiling => _hit >= 0;

        private void Update() => Step(Time.unscaledDeltaTime);

        /// <summary>Advances the motion (Update does it every frame; tests call it).</summary>
        public void Step(float dt)
        {
            if (_rt == null || _down) return;
            _time += dt;
            // the breath: in and out, slow
            float b = 0.5f - 0.5f * Mathf.Cos((_time + _phase) * Mathf.PI * 2 / BreathPeriod);
            float sx = 1 - BreathNarrow * b, sy = 1 + BreathStretch * b, back = 0, tilt = 0;
            if (_hit >= 0)
            {
                _hit += dt * _speed;
                float u = Mathf.Clamp01(_hit / HitSeconds);
                // a sharp kick back, then a damped spring home
                float kick = u < 0.15f ? u / 0.15f : Mathf.Exp(-(u - 0.15f) * 6) * Mathf.Cos((u - 0.15f) * 14);
                back = HitBack * kick;
                sx *= 1 + HitSquash * kick;
                sy *= 1 - HitSquash * kick;
                tilt = HitTilt * kick;
                if (u >= 1) _hit = -1;
            }
            Apply(sx, sy, back, tilt);
        }

        private void Apply(float sx, float sy, float back, float tilt)
        {
            _rt.localScale = new Vector3(_baseScale.x * sx, _baseScale.y * sy, _baseScale.z);
            // the feet stay planted: a taller sprite grows upwards from its bottom edge
            var r = _rt.rect;
            float keep = (sy - 1) * r.height * _rt.pivot.y * Mathf.Abs(_baseScale.y);
            _rt.anchoredPosition = _basePos + new Vector2(-_facing * back * r.width * Mathf.Abs(_baseScale.x), keep);
            // it tilts away from the blow (its top goes back)
            _rt.localRotation = _baseRot * Quaternion.Euler(0, 0, _facing * tilt);
        }
    }
}
