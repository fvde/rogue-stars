using UnityEngine;

namespace RogueStars.WormRig
{
    /// <summary>
    /// The costume layers of a <see cref="WormHeroSkin"/> on a worm instance: after the Animator has posed the worm, every
    /// costume sprite takes the body's colour (the clips' red hit flash tints the base parts only) and the floating props
    /// bob on their own slow sine. <see cref="Step"/> is public for edit-mode capture, where LateUpdate does not run.
    /// </summary>
    [DefaultExecutionOrder(-100)] // after the Animator, before the sprite skins deform
    public sealed class WormCostume : MonoBehaviour
    {
        /// <summary>
        /// A hero's arm rest pose: the sleeve is used at the angle and length it was drawn, so the arm's rest pose is set to
        /// match it (upper bone along the sleeve, the forearm straight, the hand at the cuff). The clips animate the upper
        /// and fore bones relative to the base rest pose: their deltas are kept (the forearm's half on the upper bone, the
        /// forearm itself stays straight, a stiff sleeve) on top of the hero's rest.
        /// </summary>
        [System.Serializable]
        public struct Arm
        {
            public Transform upper, fore, hand;
            public float baseUpper, baseFore; // the base rig's rest (local z, degrees)
            public float upperRest, foreRest; // the hero's rest (local z, degrees)
            public float upperLength, foreLength; // the hero's bone lengths (local units): fore and hand offsets
            [System.NonSerialized] public Quaternion lastUpper;
        }

        public Arm[] arms;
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
            if (arms != null)
                for (int i = 0; i < arms.Length; i++)
                    Pose(ref arms[i]);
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

        static void Pose(ref Arm a)
        {
            if (a.upper == null || a.fore == null || a.hand == null) return;
            // not animated since the last pose (a paused or missing Animator): keep it, don't add the offset twice
            if (Quaternion.Angle(a.upper.localRotation, a.lastUpper) < 0.001f) return;
            float du = Mathf.DeltaAngle(a.baseUpper, a.upper.localEulerAngles.z);
            float df = Mathf.DeltaAngle(a.baseFore, a.fore.localEulerAngles.z);
            a.upper.localRotation = Quaternion.Euler(0, 0, a.upperRest + du + 0.5f * df);
            a.fore.localRotation = Quaternion.Euler(0, 0, a.foreRest);
            a.fore.localPosition = new Vector3(a.upperLength, 0, a.fore.localPosition.z);
            a.hand.localPosition = new Vector3(a.foreLength, 0, a.hand.localPosition.z);
            a.lastUpper = a.upper.localRotation;
        }

        /// <summary>Resets the bob clock (captures start every clip at the same phase).</summary>
        public void ResetTime() => _time = 0;
    }
}
