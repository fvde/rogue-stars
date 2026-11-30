using System.Collections.Generic;
using UnityEngine;

namespace RogueStars.WormRig
{
    /// <summary>
    /// Secondary motion for a bone (the worm's antennae): after the Animator has posed the bone, its tip is a damped mass on
    /// a spring pulled towards the animated tip. Steady motion leaves it on target (damping works on the velocity relative
    /// to the target); only accelerations — a launch, a landing, a hit, a snap — make it lag, overshoot and settle. The lag
    /// becomes a rotation on top of the animated pose, softly limited to <see cref="maxAngle"/>. Chained springs (antL1 →
    /// antL2) are stepped parent first by the topmost spring of the chain.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class WormSpring : MonoBehaviour
    {
        [Tooltip("Spring stiffness in 1/s² (natural frequency = sqrt(stiffness) rad/s). Higher = stiffer, faster.")]
        public float stiffness = 1400f;

        [Tooltip("Damping ratio: 1 = no overshoot, lower = more follow-through wobble.")]
        [Range(0.05f, 1.5f)]
        public float damping = 0.5f;

        [Tooltip("Largest rotation (degrees) the spring adds on top of the animated pose (soft limit).")]
        public float maxAngle = 8f;

        [Tooltip("Bone length in local units (pivot to tip along the bone's x axis).")]
        public float length = 0.27f;

        [Tooltip("The bone is not animated (a costume's cape hinge): start every step from the rest rotation, so the added lag never accumulates.")]
        public bool holdRest;

        [Tooltip("Local rest rotation (holdRest).")]
        public Quaternion rest = Quaternion.identity;

        const float MaxSubstep = 1f / 240f;

        Vector3 _tip, _vel, _prevTarget;
        bool _ready;
        WormSpring _parent;
        List<WormSpring> _children;

        void OnEnable() => _ready = false;

        void LateUpdate()
        {
            if (Parent == null) StepChain(Time.deltaTime);
        }

        WormSpring Parent => _parent != null ? _parent : _parent = transform.parent?.GetComponentInParent<WormSpring>();

        /// <summary>Forget the motion so far: the next step starts at rest on the animated pose.</summary>
        public void ResetState() => _ready = false;

        public void StepChain(float dt)
        {
            Step(dt);
            if (_children == null)
            {
                _children = new List<WormSpring>();
                foreach (WormSpring s in GetComponentsInChildren<WormSpring>(true))
                    if (s != this && s.Parent == this)
                        _children.Add(s);
            }
            foreach (WormSpring child in _children) child.StepChain(dt);
        }

        /// <summary>Steps every spring chain under root (edit-mode capture, where LateUpdate does not run).</summary>
        public static void StepAll(GameObject root, float dt)
        {
            foreach (WormSpring s in root.GetComponentsInChildren<WormSpring>(true))
                if (s.Parent == null)
                    s.StepChain(dt);
        }

        public static void ResetAll(GameObject root)
        {
            foreach (WormSpring s in root.GetComponentsInChildren<WormSpring>(true)) s.ResetState();
        }

        void Step(float dt)
        {
            if (holdRest) transform.localRotation = rest;
            if (dt <= 0) return;
            Vector3 pivot = transform.position;
            Vector3 dir = transform.right;
            float len = length * Mathf.Abs(transform.lossyScale.x);
            Vector3 target = pivot + dir * len;
            if (!_ready)
            {
                _tip = _prevTarget = target;
                _vel = Vector3.zero;
                _ready = true;
                return;
            }

            int n = Mathf.Max(1, Mathf.CeilToInt(dt / MaxSubstep));
            float h = dt / n, c = 2 * damping * Mathf.Sqrt(stiffness);
            Vector3 targetVel = (target - _prevTarget) / dt;
            for (int i = 1; i <= n; i++)
            {
                Vector3 goal = Vector3.Lerp(_prevTarget, target, (float)i / n);
                Vector3 acc = -stiffness * (_tip - goal) - c * (_vel - targetVel);
                _vel += acc * h;
                _tip += _vel * h;
            }
            _prevTarget = target;

            float lag = Vector2.SignedAngle(dir, _tip - pivot);
            float angle = maxAngle * Tanh(lag / maxAngle);
            Quaternion offset = Quaternion.AngleAxis(angle, Vector3.forward);
            transform.rotation = offset * transform.rotation;
            // the tip stays on the bone: drop the part of the lag beyond the limit and the radial velocity
            Vector3 ndir = offset * dir;
            _tip = pivot + ndir * len;
            _vel -= Vector3.Project(_vel, ndir);
        }

        static float Tanh(float x)
        {
            float e = Mathf.Exp(2 * Mathf.Clamp(x, -10, 10));
            return (e - 1) / (e + 1);
        }
    }
}
