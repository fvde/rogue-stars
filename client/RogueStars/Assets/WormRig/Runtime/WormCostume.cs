using UnityEngine;

namespace RogueStars.WormRig
{
    /// <summary>
    /// The costume layers of a <see cref="WormHeroSkin"/> on a worm instance: after the Animator has posed the worm, every
    /// costume sprite takes the body's colour (the clips' red hit flash tints the base parts only) and the floating props
    /// bob on their own slow sine. <see cref="Step"/> is public for edit-mode capture, where LateUpdate does not run.
    /// </summary>
    public sealed class WormCostume : MonoBehaviour
    {
        [System.Serializable]
        public struct Bob
        {
            public Transform target;
            public Vector3 rest;
            public float amplitude, period, phase;
        }

        public SpriteRenderer source;
        public SpriteRenderer[] targets;
        public Bob[] bobs;

        float _time;

        void LateUpdate() => Step(Time.unscaledDeltaTime);

        public void Step(float dt)
        {
            _time += dt;
            if (source != null && targets != null)
            {
                Color c = source.color;
                foreach (SpriteRenderer sr in targets)
                    if (sr != null) sr.color = c;
            }
            if (bobs == null) return;
            foreach (Bob b in bobs)
                if (b.target != null)
                    b.target.localPosition = b.rest + Vector3.up * (b.amplitude * Mathf.Sin(2 * Mathf.PI * _time / b.period + b.phase));
        }

        /// <summary>Resets the bob clock (captures start every clip at the same phase).</summary>
        public void ResetTime() => _time = 0;
    }
}
