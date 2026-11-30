using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace RogueStars.WormRig.Editor
{
    /// <summary>
    /// The worm's clips, keyed by hand in code (cartoon timing: anticipation, squash and stretch, overshoot, follow-through).
    /// Channels are named "&lt;transform&gt;.&lt;kind&gt;": r = z rotation in degrees added to the rest pose, x/y = local
    /// offset in units added to the rest pose, sx/sy/s = scale factor, a = sprite alpha; "tint" = the green/blue of every part
    /// (red flash). Bones: hips belly chest neck head, tail1-3, antL1-2/antR1-2, upper/fore/hand _L/_R; plus Rig (ground
    /// pivot: jumps, leans, squash), Spin (body-centre pivot: flips), Shadow, glowL/glowR/glowAL/glowAR.
    /// Sign conventions (+ = counter-clockwise): spine + leans back/left, - leans forward/right (the attack side);
    /// tail + coils tighter, - whips straight; arm raise + lifts the arm on both sides (mirrored); antenna droop + spreads
    /// them outwards/down, lean + tips both to the right.
    /// </summary>
    public static class WormClips
    {
        public const float Fps = 30f;

        public sealed class ClipDef
        {
            public readonly string Name;
            public readonly float Length;
            public readonly bool Loop;
            public readonly Dictionary<string, SortedDictionary<int, (float v, bool lin)>> Keys = new();

            public ClipDef(string name, float length, bool loop = false)
            {
                Name = name;
                Length = length;
                Loop = loop;
            }

            public ClipDef K(string ch, float t, float v, bool lin = false)
            {
                if (!Keys.TryGetValue(ch, out var keys)) Keys[ch] = keys = new SortedDictionary<int, (float, bool)>();
                keys[Mathf.RoundToInt(t * 1000)] = (v, lin);
                return this;
            }

            /// <summary>Dense keys (every frame) of f over [t0, t1] — ballistic arcs, waves, eased spins.</summary>
            public ClipDef Fn(string ch, float t0, float t1, Func<float, float> f)
            {
                int n = Mathf.Max(1, Mathf.RoundToInt((t1 - t0) * Fps));
                for (int i = 0; i <= n; i++)
                {
                    float t = t0 + (t1 - t0) * i / n;
                    K(ch, t, f(t), true);
                }
                return this;
            }
        }

        // ------------------------------------------------------------------------------------------------ pose helpers

        static readonly string[] SpineBones = { "hips", "belly", "chest", "neck", "head" };
        static readonly string[] TailBones = { "tail1", "tail2", "tail3" };

        static void Spine(ClipDef c, float t, float hips, float belly, float chest, float neck, float head, bool lin = false)
        {
            c.K("hips.r", t, hips, lin).K("belly.r", t, belly, lin).K("chest.r", t, chest, lin)
                .K("neck.r", t, neck, lin).K("head.r", t, head, lin);
        }

        static void Tail(ClipDef c, float t, float a, float b, float d, bool lin = false) =>
            c.K("tail1.r", t, a, lin).K("tail2.r", t, b, lin).K("tail3.r", t, d, lin);

        static void ArmL(ClipDef c, float t, float raise, float bend, float hand) =>
            c.K("upper_L.r", t, -raise).K("fore_L.r", t, -bend).K("hand_L.r", t, -hand);

        static void ArmR(ClipDef c, float t, float raise, float bend, float hand) =>
            c.K("upper_R.r", t, raise).K("fore_R.r", t, bend).K("hand_R.r", t, hand);

        static void Arms(ClipDef c, float t, float raise, float bend, float hand)
        {
            ArmL(c, t, raise, bend, hand);
            ArmR(c, t, raise, bend, hand);
        }

        static void Ant(ClipDef c, float t, float droop1, float droop2, float lean1 = 0, float lean2 = 0) =>
            c.K("antL1.r", t, droop1 - lean1).K("antL2.r", t, droop2 - lean2)
                .K("antR1.r", t, -droop1 - lean1).K("antR2.r", t, -droop2 - lean2);

        static void Sq(ClipDef c, float t, float sx, float sy, bool lin = false) =>
            c.K("Rig.sx", t, sx, lin).K("Rig.sy", t, sy, lin);

        static void Rest(ClipDef c, float t)
        {
            Spine(c, t, 0, 0, 0, 0, 0);
            Tail(c, t, 0, 0, 0);
            Arms(c, t, 0, 0, 0);
            Ant(c, t, 0, 0);
            Sq(c, t, 1, 1);
            c.K("Rig.x", t, 0).K("Rig.y", t, 0).K("Rig.r", t, 0).K("Spin.r", t, 0);
            c.K("Shadow.s", t, 1).K("Shadow.a", t, 1);
            c.K("head.sx", t, 1).K("head.sy", t, 1).K("neck.sx", t, 1);
        }

        static float Smooth(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3 - 2 * x);
        }

        static Func<float, float> Arc(float t0, float t1, float h) =>
            t => { float u = (t - t0) / (t1 - t0); return 4 * h * u * (1 - u); };

        /// <summary>Shadow shrinks and fades with the height of a jump arc.</summary>
        static void ShadowArc(ClipDef c, float t0, float t1, float h, float maxH)
        {
            var y = Arc(t0, t1, h);
            c.Fn("Shadow.s", t0, t1, t => 1 - 0.45f * y(t) / maxH);
            c.Fn("Shadow.a", t0, t1, t => 1 - 0.55f * y(t) / maxH);
        }

        // ------------------------------------------------------------------------------------------------ clips

        public static List<ClipDef> Defs()
        {
            return new List<ClipDef> { Idle(), Hop(), BigJump(), Whip(), TailSlam(), Headbutt(), Hit(), Cast(), Victory() };
        }

        /// <summary>Breathing bounce; a slow wave travels up the body, the antennae and tail tip trail behind it.</summary>
        static ClipDef Idle()
        {
            const float T = 2.4f;
            var c = new ClipDef("idle", T, loop: true);
            Func<float, float> S(float amp, float phase, float harmonic = 1) =>
                t => amp * Mathf.Sin(2 * Mathf.PI * harmonic * t / T - phase);
            c.Fn("Rig.sy", 0, T, t => 1 + S(0.028f, 0)(t));
            c.Fn("Rig.sx", 0, T, t => 1 - S(0.014f, 0)(t));
            c.Fn("hips.r", 0, T, S(1.5f, 0.2f));
            c.Fn("belly.r", 0, T, S(2.5f, 0.6f));
            c.Fn("chest.r", 0, T, S(3f, 1.0f));
            c.Fn("neck.r", 0, T, S(3.5f, 1.4f));
            c.Fn("head.r", 0, T, S(4.5f, 1.8f));
            c.Fn("head.sx", 0, T, t => 1 + S(0.02f, 0.5f)(t));
            c.Fn("tail1.r", 0, T, S(3f, 0.8f));
            c.Fn("tail2.r", 0, T, S(5f, 1.3f));
            c.Fn("tail3.r", 0, T, S(8f, 1.8f));
            c.Fn("antL1.r", 0, T, t => S(5f, 2.2f)(t) + S(3f, 1.0f, 2)(t));
            c.Fn("antL2.r", 0, T, t => S(9f, 2.8f)(t) + S(5f, 1.6f, 2)(t));
            c.Fn("antR1.r", 0, T, t => S(5f, 2.3f)(t) - S(3f, 1.0f, 2)(t));
            c.Fn("antR2.r", 0, T, t => S(9f, 2.9f)(t) - S(5f, 1.6f, 2)(t));
            c.Fn("upper_L.r", 0, T, S(-4f, 0.9f));
            c.Fn("fore_L.r", 0, T, S(-6f, 1.4f));
            c.Fn("hand_L.r", 0, T, S(-9f, 1.9f));
            c.Fn("upper_R.r", 0, T, S(4f, 0.9f));
            c.Fn("fore_R.r", 0, T, S(6f, 1.4f));
            c.Fn("hand_R.r", 0, T, S(9f, 1.9f));
            return c;
        }

        /// <summary>Small hop: squash → stretch → airborne float → land squash → overshoot → settle.</summary>
        static ClipDef Hop()
        {
            var c = new ClipDef("hop", 1.05f);
            Rest(c, 0);
            Rest(c, c.Length);
            // anticipation
            Sq(c, 0.16f, 1.18f, 0.78f);
            Spine(c, 0.16f, 0, 5, -7, 7, -9);
            Tail(c, 0.16f, 8, 10, 12);
            Arms(c, 0.16f, -18, 10, 10);
            Ant(c, 0.18f, -10, -12);
            // launch
            const float t0 = 0.2f, t1 = 0.64f, h = 0.85f;
            Sq(c, 0.23f, 0.84f, 1.22f, true);
            c.Fn("Rig.y", t0, t1, Arc(t0, t1, h));
            ShadowArc(c, t0, t1, h, h);
            Spine(c, 0.26f, 0, -3, 3, -3, 6);
            Tail(c, 0.3f, -14, -18, -20);
            Arms(c, 0.3f, 45, 25, 20);
            Ant(c, 0.3f, 18, 26);
            // apex float
            Sq(c, 0.42f, 1.0f, 1.02f);
            Ant(c, 0.46f, -10, -16);
            Arms(c, 0.46f, 55, 35, 25);
            Tail(c, 0.48f, -4, -6, -6);
            // fall + land
            Sq(c, 0.6f, 0.92f, 1.1f);
            Sq(c, 0.64f, 1.3f, 0.7f, true);
            Spine(c, 0.66f, 0, 6, -8, 8, -10);
            Tail(c, 0.68f, 12, 14, 18);
            Arms(c, 0.66f, -10, 5, -10);
            Ant(c, 0.7f, 28, 34);
            // overshoot + settle
            Sq(c, 0.75f, 0.94f, 1.08f);
            Spine(c, 0.78f, 0, -2, 3, -3, 4);
            Ant(c, 0.8f, -16, -22);
            Sq(c, 0.85f, 1.03f, 0.97f);
            Tail(c, 0.84f, -4, -5, -6);
            Ant(c, 0.9f, 6, 9);
            Sq(c, 0.94f, 1f, 1f);
            Ant(c, 0.98f, -2, -3);
            return c;
        }

        /// <summary>Spring-coil big jump: the body winds into an S-spring and trembles, then fires straight up, tucks into
        /// a forward flip, opens and lands in a deep squash with a "ta-da".</summary>
        static ClipDef BigJump()
        {
            var c = new ClipDef("bigjump", 2.0f);
            Rest(c, 0);
            Rest(c, c.Length);
            // coil into a spring
            Sq(c, 0.38f, 1.2f, 0.72f);
            Spine(c, 0.36f, 14, -30, 32, -24, 12);
            Tail(c, 0.36f, 22, 30, 38);
            Arms(c, 0.34f, -30, 45, 20);
            Ant(c, 0.36f, 22, 30, 8, 12);
            c.K("head.sx", 0.36f, 0.9f).K("head.sy", 0.36f, 1.08f);
            // tremble (spring loaded)
            float[] shake = { 0.4f, 0.43f, 0.46f };
            for (int i = 0; i < shake.Length; i++)
                c.K("Rig.x", shake[i], i % 2 == 0 ? 0.02f : -0.02f, true).K("hips.r", shake[i], i % 2 == 0 ? 12 : 8, true);
            c.K("Rig.x", 0.49f, 0, true);
            Sq(c, 0.47f, 1.22f, 0.7f);
            // release
            const float t0 = 0.5f, t1 = 1.32f, h = 2.3f;
            Sq(c, 0.54f, 0.72f, 1.4f, true);
            c.Fn("Rig.y", t0, t1, Arc(t0, t1, h));
            ShadowArc(c, t0, t1, h, h);
            Spine(c, 0.55f, -4, 8, -8, 6, 4, true);
            Tail(c, 0.56f, -30, -32, -34, true);
            Arms(c, 0.56f, 80, 10, 20);
            Ant(c, 0.58f, 38, 46);
            c.K("head.sx", 0.55f, 1.06f).K("head.sy", 0.55f, 0.95f);
            // tuck + forward flip
            Sq(c, 0.68f, 1f, 1f);
            c.K("head.sx", 0.68f, 1f).K("head.sy", 0.68f, 1f);
            c.Fn("Spin.r", 0.62f, 1.18f, t => -360f * Smooth((t - 0.62f) / 0.56f));
            c.K("Spin.r", c.Length, -360f); // same orientation as rest: no unwinding after the flip
            Spine(c, 0.72f, -6, -22, -26, -24, -18);
            Spine(c, 1.04f, -6, -22, -26, -24, -18);
            Tail(c, 0.74f, 30, 36, 40);
            Tail(c, 1.04f, 30, 36, 40);
            Arms(c, 0.72f, -20, 70, 30);
            Arms(c, 1.04f, -20, 70, 30);
            Ant(c, 0.76f, -20, -28);
            Ant(c, 0.98f, 10, 16);
            // open up for the landing
            Spine(c, 1.18f, 0, 3, -3, 2, 4);
            Tail(c, 1.18f, -10, -12, -14);
            Arms(c, 1.16f, 60, 15, 15);
            Sq(c, 1.28f, 0.88f, 1.14f);
            Ant(c, 1.2f, -8, -12);
            // land
            Sq(c, 1.32f, 1.32f, 0.66f, true);
            Spine(c, 1.34f, 0, 8, -10, 10, -12);
            Tail(c, 1.36f, -18, -10, 6);
            Arms(c, 1.34f, -15, 10, -15);
            Ant(c, 1.38f, 36, 44);
            c.K("head.sx", 1.36f, 0.88f).K("head.sy", 1.36f, 1.1f);
            // overshoot "ta-da"
            Sq(c, 1.44f, 0.88f, 1.15f);
            c.K("head.sx", 1.46f, 1.05f).K("head.sy", 1.46f, 0.97f);
            Spine(c, 1.46f, 0, -2, 3, -2, 6);
            Arms(c, 1.5f, 68, -10, 35);
            Tail(c, 1.48f, 8, 12, 16);
            Ant(c, 1.5f, -18, -26);
            Sq(c, 1.56f, 1.05f, 0.96f);
            c.K("head.sx", 1.58f, 1f).K("head.sy", 1.58f, 1f);
            Sq(c, 1.66f, 1f, 1f);
            Ant(c, 1.62f, 8, 12);
            Arms(c, 1.72f, 62, -5, 30);
            Ant(c, 1.76f, -3, -4);
            Spine(c, 1.75f, 0, 0, 0, 0, 0);
            Tail(c, 1.8f, 0, 0, 0);
            return c;
        }

        /// <summary>Full-body whip: leans and coils back, trembles, then the whole body snaps forward like a spring, the
        /// bend travelling hips → head and on into the antennae and tail; recoil wobble.</summary>
        static ClipDef Whip()
        {
            var c = new ClipDef("whip", 1.25f);
            Rest(c, 0);
            Rest(c, c.Length);
            // wind up
            c.K("Rig.r", 0.36f, 9).K("Rig.x", 0.36f, -0.12f);
            Sq(c, 0.36f, 1.1f, 0.9f);
            Spine(c, 0.34f, 5, 11, 14, 15, 12);
            Tail(c, 0.36f, 20, 26, 32);
            ArmL(c, 0.34f, 30, 30, 20);
            ArmR(c, 0.34f, 70, 30, 30);
            Ant(c, 0.4f, 6, 8, 18, 26);
            // hold + tremble
            c.K("Rig.r", 0.4f, 10, true).K("Rig.r", 0.42f, 8, true).K("Rig.r", 0.44f, 10, true);
            Spine(c, 0.44f, 6, 12, 15, 16, 13);
            // snap — each bone peaks a frame after the one below it
            c.K("Rig.r", 0.5f, -10, true).K("Rig.x", 0.5f, 0.42f, true);
            Sq(c, 0.49f, 0.84f, 1.18f, true);
            c.K("hips.r", 0.49f, -5, true).K("belly.r", 0.5f, -12, true).K("chest.r", 0.52f, -17, true)
                .K("neck.r", 0.54f, -19, true).K("head.r", 0.56f, -16, true);
            c.K("tail1.r", 0.49f, -28, true).K("tail2.r", 0.51f, -36, true).K("tail3.r", 0.54f, -46, true);
            ArmL(c, 0.52f, 60, -30, -20);
            ArmR(c, 0.5f, 10, -10, -30);
            c.K("neck.sx", 0.52f, 1.18f);
            Ant(c, 0.56f, 0, 0, -40, -55);
            // overshoot
            c.K("Rig.r", 0.56f, -13).K("Rig.x", 0.58f, 0.48f);
            Sq(c, 0.58f, 1.08f, 0.93f);
            c.K("hips.r", 0.58f, -6).K("belly.r", 0.6f, -14).K("chest.r", 0.62f, -19).K("neck.r", 0.64f, -20)
                .K("head.r", 0.66f, -15);
            Ant(c, 0.66f, 0, 0, 25, 40);
            // recoil wobble
            c.K("Rig.r", 0.7f, 6).K("Rig.x", 0.72f, 0.3f);
            c.K("neck.sx", 0.68f, 0.96f);
            Sq(c, 0.7f, 0.97f, 1.04f);
            Spine(c, 0.74f, 3, 6, 8, 9, 10);
            Tail(c, 0.72f, 10, 14, 18);
            ArmL(c, 0.74f, 20, 30, 10);
            ArmR(c, 0.72f, -10, 20, 10);
            Ant(c, 0.8f, 0, 0, -14, -20);
            c.K("Rig.r", 0.86f, -2.5f).K("neck.sx", 0.82f, 1f);
            Spine(c, 0.9f, -1, -2, -3, -3, -4);
            Sq(c, 0.86f, 1.01f, 0.99f);
            Ant(c, 0.94f, 0, 0, 6, 9);
            c.K("Rig.x", 1.0f, 0);
            Ant(c, 1.08f, 0, 0, -2, -3);
            return c;
        }

        /// <summary>Tail slam: springs up and rolls back so the tail swings up high, hangs, then the whole body hammers
        /// forward tail-first into the ground — impact squash and a ground shake.</summary>
        static ClipDef TailSlam()
        {
            var c = new ClipDef("tailslam", 1.55f);
            Rest(c, 0);
            Rest(c, c.Length);
            // crouch
            Sq(c, 0.2f, 1.16f, 0.82f);
            Spine(c, 0.2f, 0, 6, -6, 6, -6);
            Tail(c, 0.2f, 12, 16, 20);
            Arms(c, 0.2f, -15, 10, 0);
            Ant(c, 0.22f, -8, -10);
            // spring up and roll back: the body tips over to the left so the tail swings up high on the right
            const float t0 = 0.24f, apex = 0.6f, hang = 0.7f, hit = 0.8f, h = 1.25f;
            c.Fn("Rig.y", t0, apex, t => h * (1 - Mathf.Pow(1 - (t - t0) / (apex - t0), 2)));
            c.K("Rig.y", hang, h + 0.05f);
            c.Fn("Rig.y", hang, hit, t => (h + 0.05f) * (1 - Mathf.Pow((t - hang) / (hit - hang), 2)));
            Func<float, float> air = t => t <= t0 || t >= hit ? 0 : t < hang ? Mathf.Clamp01((t - t0) / (apex - t0)) : 1 - Mathf.Pow((t - hang) / (hit - hang), 2);
            c.Fn("Shadow.s", t0, hit, t => 1 - 0.45f * air(t));
            c.Fn("Shadow.a", t0, hit, t => 1 - 0.5f * air(t));
            Sq(c, 0.3f, 0.86f, 1.16f, true);
            Sq(c, 0.5f, 1f, 1f);
            c.K("Spin.r", t0, 0).K("Spin.r", apex, 92).K("Spin.r", hang, 102);
            Tail(c, apex, -14, -24, -34);
            Tail(c, hang, -18, -28, -40);
            Spine(c, apex, 2, 6, 8, 8, 10);
            Arms(c, 0.5f, 70, 30, 20);
            Ant(c, 0.45f, 26, 34);
            Ant(c, hang, -14, -20);
            // hammer down: the whole body swings forward, tail first, and slams into the ground
            c.K("Spin.r", hit, -28, true);
            Tail(c, hit - 0.02f, 4, 0, -10, true);
            Spine(c, hit, -2, -8, -12, -12, -10, true);
            Arms(c, hit - 0.02f, 20, 10, 0);
            Sq(c, hit - 0.04f, 0.9f, 1.12f);
            Sq(c, hit, 1.38f, 0.64f, true);
            Tail(c, hit + 0.04f, 24, 30, 36);
            c.K("head.sx", hit + 0.02f, 0.86f).K("head.sy", hit + 0.02f, 1.12f);
            // ground shake
            float[] sx = { 0.045f, -0.04f, 0.03f, -0.018f, 0.008f, 0f };
            for (int i = 0; i < sx.Length; i++) c.K("Rig.x", hit + 0.025f * (i + 1), sx[i], true);
            Ant(c, hit + 0.05f, 36, 46);
            Arms(c, hit + 0.05f, -25, 20, -20);
            // recover
            Sq(c, 0.92f, 0.92f, 1.1f);
            c.K("Spin.r", 0.96f, 7);
            c.K("head.sx", 0.94f, 1.05f).K("head.sy", 0.94f, 0.97f);
            Tail(c, 0.98f, -8, -10, -12);
            Spine(c, 0.96f, 0, 3, 4, 4, 6);
            Ant(c, 1.0f, -16, -22);
            Sq(c, 1.04f, 1.03f, 0.97f);
            c.K("Spin.r", 1.12f, -2f);
            c.K("head.sx", 1.06f, 1f).K("head.sy", 1.06f, 1f);
            Tail(c, 1.12f, 4, 5, 6);
            Ant(c, 1.14f, 6, 9);
            Sq(c, 1.15f, 1f, 1f);
            Arms(c, 1.22f, 0, 0, 0);
            Spine(c, 1.15f, 0, 0, 0, 0, 0);
            Ant(c, 1.3f, -2, -2);
            return c;
        }

        /// <summary>Headbutt lunge: pulls the head back, shoots forward with a stretched neck, the head squashes on impact,
        /// bounces back and hops home.</summary>
        static ClipDef Headbutt()
        {
            var c = new ClipDef("headbutt", 1.1f);
            Rest(c, 0);
            Rest(c, c.Length);
            c.K("Rig.r", 0.3f, 8).K("Rig.x", 0.3f, -0.1f);
            Sq(c, 0.3f, 1.08f, 0.92f);
            Spine(c, 0.3f, 2, 4, 8, 16, 14);
            c.K("neck.sx", 0.3f, 0.9f);
            ArmL(c, 0.3f, 25, 20, 10);
            ArmR(c, 0.3f, 30, 40, 20);
            Tail(c, 0.3f, 14, 18, 22);
            Ant(c, 0.34f, 4, 6, 14, 20);
            // lunge
            c.K("Rig.x", 0.4f, 0.9f, true).K("Rig.r", 0.4f, -6, true);
            Sq(c, 0.38f, 1.06f, 0.95f, true);
            Spine(c, 0.4f, -3, -9, -16, -22, -8, true);
            c.K("neck.sx", 0.4f, 1.35f, true).K("head.sx", 0.38f, 1.1f).K("head.sy", 0.38f, 0.94f);
            ArmL(c, 0.4f, 40, 30, 30);
            ArmR(c, 0.4f, -45, -10, -20);
            Tail(c, 0.4f, -24, -28, -30, true);
            Ant(c, 0.42f, 10, 14, 30, 42);
            // impact
            c.K("head.sx", 0.44f, 0.74f, true).K("head.sy", 0.44f, 1.22f, true);
            c.K("Rig.x", 0.45f, 0.82f).K("neck.sx", 0.46f, 0.92f);
            c.K("head.r", 0.45f, -6);
            Ant(c, 0.5f, -6, -10, -40, -55);
            // bounce back
            c.K("head.sx", 0.52f, 1.08f).K("head.sy", 0.52f, 0.95f);
            c.K("head.sx", 0.6f, 1f).K("head.sy", 0.6f, 1f);
            c.K("Rig.x", 0.6f, 0.5f).K("Rig.r", 0.6f, 7).K("neck.sx", 0.6f, 1.04f);
            Spine(c, 0.6f, 1, 3, 6, 8, 10);
            Tail(c, 0.6f, 8, 10, 14);
            Ant(c, 0.62f, 0, 0, 16, 24);
            ArmL(c, 0.6f, 15, 15, 0);
            ArmR(c, 0.6f, 10, 10, 0);
            // hop home
            c.Fn("Rig.y", 0.66f, 0.9f, Arc(0.66f, 0.9f, 0.16f));
            c.K("Rig.x", 0.66f, 0.42f).K("Rig.x", 0.9f, 0f);
            c.K("Rig.r", 0.78f, -3).K("neck.sx", 0.72f, 1f);
            Sq(c, 0.64f, 1.06f, 0.95f);
            Sq(c, 0.7f, 0.96f, 1.05f);
            Sq(c, 0.9f, 1.08f, 0.92f, true);
            Spine(c, 0.8f, 0, -1, -2, -2, -3);
            Ant(c, 0.84f, -6, -8, -6, -8);
            Sq(c, 0.98f, 0.99f, 1.01f);
            c.K("Rig.r", 0.96f, 0);
            Ant(c, 0.96f, 6, 8);
            return c;
        }

        /// <summary>Hit from the right: instant knock-back pose with a red flash, whiplash up the body, decaying wobble.</summary>
        static ClipDef Hit()
        {
            var c = new ClipDef("hit", 0.8f);
            Rest(c, 0);
            Rest(c, c.Length);
            c.K("tint", 0, 1).K("tint", 0.03f, 0.62f, true).K("tint", 0.1f, 0.66f).K("tint", 0.22f, 1f).K("tint", c.Length, 1);
            c.K("Rig.r", 0.04f, 15, true).K("Rig.x", 0.04f, -0.2f, true);
            Sq(c, 0.04f, 1.14f, 0.86f, true);
            c.K("hips.r", 0.04f, 4, true).K("belly.r", 0.06f, 10).K("chest.r", 0.08f, 15).K("neck.r", 0.1f, 18)
                .K("head.r", 0.12f, 24);
            c.K("head.sx", 0.04f, 0.88f, true).K("head.sy", 0.04f, 1.1f, true);
            Tail(c, 0.07f, -16, -20, -26);
            Arms(c, 0.1f, 55, 40, 30);
            Ant(c, 0.14f, 0, 0, -34, -50);
            Sq(c, 0.12f, 0.95f, 1.05f);
            c.K("head.sx", 0.14f, 1.05f).K("head.sy", 0.14f, 0.97f);
            // wobble decay
            c.K("Rig.r", 0.22f, -6).K("Rig.x", 0.24f, -0.12f);
            Spine(c, 0.26f, -2, -4, -6, -8, -10);
            Ant(c, 0.3f, 0, 0, 16, 24);
            Tail(c, 0.24f, 10, 12, 16);
            Arms(c, 0.26f, -10, 0, -10);
            c.K("head.sx", 0.26f, 1f).K("head.sy", 0.26f, 1f);
            Sq(c, 0.24f, 1.03f, 0.97f);
            c.K("Rig.r", 0.36f, 3).K("Rig.x", 0.4f, -0.03f);
            Spine(c, 0.4f, 1, 2, 3, 4, 5);
            Ant(c, 0.44f, 0, 0, -8, -12);
            Sq(c, 0.38f, 1f, 1f);
            c.K("Rig.r", 0.5f, -1);
            Spine(c, 0.54f, 0, -1, -1, -2, -2);
            Ant(c, 0.58f, 0, 0, 3, 4);
            Tail(c, 0.5f, -3, -4, -5);
            Arms(c, 0.5f, 4, 0, 4);
            return c;
        }

        /// <summary>Cast: a wiggle wave builds up the body, the arms rise overhead and the worm floats; hands and antenna
        /// tips flare up, hold, pulse, release.</summary>
        static ClipDef Cast()
        {
            var c = new ClipDef("cast", 1.8f);
            Rest(c, 0);
            Rest(c, c.Length);
            const float f = 3.2f;
            Func<float, float> Env = t => Smooth(t / 0.3f) * (1 - Smooth((t - 0.75f) / 0.2f));
            string[] chain = { "hips", "belly", "chest", "neck", "head", };
            float[] amp = { 5, 10, 14, 14, 11 };
            for (int i = 0; i < chain.Length; i++)
            {
                int k = i;
                c.Fn(chain[k] + ".r", 0, 0.98f, t => amp[k] * Mathf.Sin(2 * Mathf.PI * f * t - k * 0.9f) * Env(t));
            }
            float[] tailAmp = { 10, 14, 18 };
            for (int i = 0; i < 3; i++)
            {
                int k = i;
                c.Fn(TailBones[k] + ".r", 0, 0.98f,
                    t => tailAmp[k] * Mathf.Sin(2 * Mathf.PI * f * t + Mathf.PI - k * 0.9f) * Env(t) + 10 * Smooth(t / 0.8f));
            }
            // arms rise overhead with a little wiggle of their own
            c.Fn("upper_L.r", 0, 0.98f, t => -(64 * Smooth((t - 0.1f) / 0.6f) + 6 * Mathf.Sin(2 * Mathf.PI * f * t - 2) * Env(t)));
            c.Fn("upper_R.r", 0, 0.98f, t => 64 * Smooth((t - 0.15f) / 0.6f) + 6 * Mathf.Sin(2 * Mathf.PI * f * t - 2.5f) * Env(t));
            c.Fn("fore_L.r", 0, 0.98f, t => -(25 * Smooth((t - 0.2f) / 0.5f) + 10 * Mathf.Sin(2 * Mathf.PI * f * t - 2.6f) * Env(t)));
            c.Fn("fore_R.r", 0, 0.98f, t => 25 * Smooth((t - 0.25f) / 0.5f) + 10 * Mathf.Sin(2 * Mathf.PI * f * t - 3.1f) * Env(t));
            c.Fn("hand_L.r", 0, 0.98f, t => -(30 * Smooth((t - 0.3f) / 0.5f)));
            c.Fn("hand_R.r", 0, 0.98f, t => 30 * Smooth((t - 0.35f) / 0.5f));
            // antennae buzz
            c.Fn("antL1.r", 0.3f, 1.25f, t => 6 * Mathf.Sin(2 * Mathf.PI * 9 * t) * Smooth((t - 0.3f) / 0.2f) * (1 - Smooth((t - 1.05f) / 0.2f)));
            c.Fn("antR1.r", 0.3f, 1.25f, t => -6 * Mathf.Sin(2 * Mathf.PI * 9 * t + 1) * Smooth((t - 0.3f) / 0.2f) * (1 - Smooth((t - 1.05f) / 0.2f)));
            c.Fn("antL2.r", 0.3f, 1.25f, t => (12 * Mathf.Sin(2 * Mathf.PI * 9 * t - 1) - 12) * Smooth((t - 0.3f) / 0.2f) * (1 - Smooth((t - 1.05f) / 0.2f)));
            c.Fn("antR2.r", 0.3f, 1.25f, t => (-12 * Mathf.Sin(2 * Mathf.PI * 9 * t) + 12) * Smooth((t - 0.3f) / 0.2f) * (1 - Smooth((t - 1.05f) / 0.2f)));
            // float up, tall pose, hold
            Sq(c, 0.5f, 0.96f, 1.05f);
            Sq(c, 0.85f, 0.93f, 1.1f);
            Sq(c, 1.2f, 0.94f, 1.09f);
            c.K("Rig.y", 0.3f, 0).K("Rig.y", 0.9f, 0.2f).K("Rig.y", 1.2f, 0.24f);
            c.K("Shadow.s", 0.9f, 0.85f).K("Shadow.a", 0.9f, 0.75f).K("Shadow.s", 1.2f, 0.84f).K("Shadow.a", 1.2f, 0.72f);
            c.K("head.r", 1.05f, 6).K("head.r", 1.2f, 6);
            Spine(c, 1.0f, 0, 0, 0, 0, 6);
            c.K("upper_L.r", 1.2f, -68).K("upper_R.r", 1.2f, 68).K("fore_L.r", 1.2f, -22).K("fore_R.r", 1.2f, 22);
            c.K("hand_L.r", 1.2f, -35).K("hand_R.r", 1.2f, 35);
            Tail(c, 1.2f, 12, 12, 14);
            // glow: flare, pulse, release
            foreach (string g in new[] { "glowL", "glowR", "glowAL", "glowAR" })
            {
                float d = g.StartsWith("glowA") ? 0.08f : 0f;
                c.K(g + ".a", 0.45f + d, 0).K(g + ".a", 0.85f + d, 1).K(g + ".a", 0.98f + d, 0.7f).K(g + ".a", 1.12f + d, 1)
                    .K(g + ".a", 1.42f, 0, true);
                c.K(g + ".s", 0.45f + d, 0.3f).K(g + ".s", 0.88f + d, 1.35f).K(g + ".s", 1.0f + d, 1.05f)
                    .K(g + ".s", 1.14f + d, 1.3f).K(g + ".s", 1.42f, 2.0f, true).K(g + ".s", c.Length, 1f);
            }
            // release
            c.K("Rig.y", 1.36f, 0, true);
            Sq(c, 1.36f, 1.1f, 0.92f, true);
            Sq(c, 1.46f, 0.98f, 1.03f);
            Sq(c, 1.56f, 1f, 1f);
            c.K("Shadow.s", 1.36f, 1).K("Shadow.a", 1.36f, 1);
            Arms(c, 1.45f, 20, 10, 10);
            Tail(c, 1.42f, -6, -8, -10);
            Spine(c, 1.4f, 0, 2, -3, 3, -4);
            Ant(c, 1.42f, 22, 28);
            Ant(c, 1.56f, -8, -10);
            Ant(c, 1.68f, 2, 3);
            return c;
        }

        /// <summary>Victory dance (loops): bouncy hops on the beat, hip sway against a counter-swaying chest, pumping arms,
        /// wagging tail, floppy antennae — and a hop-spin every other bar.</summary>
        static ClipDef Victory()
        {
            const float T = 2.0f, beat = 0.5f;
            var c = new ClipDef("victory", T, loop: true);
            float W(float t, float period, float phase = 0) => Mathf.Sin(2 * Mathf.PI * t / period - phase);
            const float spin0 = 1.0f, spin1 = 1.5f;
            c.Fn("Rig.y", 0, T, t =>
            {
                if (t >= spin0 && t <= spin1) return Arc(spin0, spin1, 0.55f)(t);
                float p = (t % beat) / beat;
                return 0.14f * Mathf.Sin(Mathf.PI * p);
            });
            c.Fn("Rig.sy", 0, T, t =>
            {
                float p = (t % beat) / beat;
                float contact = Mathf.Max(0, 1 - Mathf.Min(p, 1 - p) / 0.12f);
                return 1 - 0.1f * contact + 0.04f * Mathf.Sin(Mathf.PI * p);
            });
            c.Fn("Rig.sx", 0, T, t =>
            {
                float p = (t % beat) / beat;
                float contact = Mathf.Max(0, 1 - Mathf.Min(p, 1 - p) / 0.12f);
                return 1 + 0.08f * contact - 0.03f * Mathf.Sin(Mathf.PI * p);
            });
            c.Fn("Spin.r", 0, T, t => t < spin0 ? 0 : t > spin1 ? 360 : 360 * Smooth((t - spin0) / (spin1 - spin0)));
            c.Fn("Shadow.s", 0, T, t => 1 - 0.35f * (t >= spin0 && t <= spin1 ? Arc(spin0, spin1, 1)(t) : 0.25f * Mathf.Sin(Mathf.PI * (t % beat) / beat)));
            c.Fn("Rig.r", 0, T, t => 7 * W(t, 1.0f));
            c.Fn("hips.r", 0, T, t => 3 * W(t, 1.0f, 0.3f));
            c.Fn("belly.r", 0, T, t => -8 * W(t, 1.0f, 0.5f));
            c.Fn("chest.r", 0, T, t => -6 * W(t, 1.0f, 0.9f));
            c.Fn("neck.r", 0, T, t => 8 * W(t, 1.0f, 1.3f));
            c.Fn("head.r", 0, T, t => 10 * W(t, beat, 0.6f) + 4 * W(t, 1.0f, 1.7f));
            c.Fn("head.sx", 0, T, t => 1 + 0.03f * W(t, beat, 2.2f));
            c.Fn("upper_L.r", 0, T, t => -(38 + 34 * W(t, 1.0f)));
            c.Fn("fore_L.r", 0, T, t => -(35 + 25 * W(t, 1.0f, 0.7f)));
            c.Fn("hand_L.r", 0, T, t => -(20 + 25 * W(t, 1.0f, 1.3f)));
            c.Fn("upper_R.r", 0, T, t => 38 - 34 * W(t, 1.0f));
            c.Fn("fore_R.r", 0, T, t => 35 - 25 * W(t, 1.0f, 0.7f));
            c.Fn("hand_R.r", 0, T, t => 20 - 25 * W(t, 1.0f, 1.3f));
            c.Fn("tail1.r", 0, T, t => 14 * W(t, beat));
            c.Fn("tail2.r", 0, T, t => 20 * W(t, beat, 0.6f));
            c.Fn("tail3.r", 0, T, t => 28 * W(t, beat, 1.2f));
            c.Fn("antL1.r", 0, T, t => 12 * W(t, beat, 1.4f) + 6);
            c.Fn("antL2.r", 0, T, t => 20 * W(t, beat, 2.0f) + 6);
            c.Fn("antR1.r", 0, T, t => 12 * W(t, beat, 1.5f) - 6);
            c.Fn("antR2.r", 0, T, t => 20 * W(t, beat, 2.1f) - 6);
            return c;
        }

        // ------------------------------------------------------------------------------------------------ writing

        struct Binding
        {
            public EditorCurveBinding binding;
            public Func<float, float> map;
        }

        static float DefaultOf(string ch)
        {
            if (ch == "tint") return 1;
            string kind = ch.Substring(ch.LastIndexOf('.') + 1);
            return kind is "sx" or "sy" or "s" ? 1 : kind == "a" && ch.StartsWith("Shadow") ? 1 : 0;
        }

        static SortedDictionary<int, (float v, bool lin)> Normalized(ClipDef def, string ch)
        {
            def.Keys.TryGetValue(ch, out var src);
            var keys = src != null ? new SortedDictionary<int, (float v, bool lin)>(src) : new SortedDictionary<int, (float v, bool lin)>();
            float d = DefaultOf(ch);
            int end = Mathf.RoundToInt(def.Length * 1000);
            if (!keys.ContainsKey(0)) keys[0] = (keys.Count > 0 && def.Loop ? keys.Last().Value.v : d, false);
            if (keys.Keys.Max() < end) keys[end] = (def.Loop ? keys[0].v : d, false);
            return keys;
        }

        static AnimationCurve Curve(SortedDictionary<int, (float v, bool lin)> keys, Func<float, float> map)
        {
            var curve = new AnimationCurve(keys.Select(k => new Keyframe(k.Key / 1000f, map(k.Value.v))).ToArray());
            int i = 0;
            foreach (var k in keys)
            {
                var mode = k.Value.lin ? AnimationUtility.TangentMode.Linear : AnimationUtility.TangentMode.ClampedAuto;
                AnimationUtility.SetKeyLeftTangentMode(curve, i, mode);
                AnimationUtility.SetKeyRightTangentMode(curve, i, mode);
                i++;
            }
            return curve;
        }

        /// <summary>While the worm stands on the ground, a lean (Rig.r) or hip swing would sweep its tail through the
        /// floor (the tail hangs off the hips): counter-rotate tail1 so the tail stays planted, and lift the rig by what the
        /// lean pushes the belly below the ground line. Fades out as soon as the worm leaves the ground.</summary>
        static void PlantTail(ClipDef def)
        {
            if (!def.Keys.ContainsKey("Rig.r") && !def.Keys.ContainsKey("hips.r")) return;
            AnimationCurve C(string ch) => Curve(Normalized(def, ch), v => v);
            AnimationCurve rigR = C("Rig.r"), hipsR = C("hips.r"), rigY = C("Rig.y"), tail1 = C("tail1.r");
            int n = Mathf.RoundToInt(def.Length * Fps);
            var newTail = new SortedDictionary<int, (float, bool)>();
            var newY = new SortedDictionary<int, (float, bool)>();
            for (int i = 0; i <= n; i++)
            {
                float t = i / Fps;
                float y = rigY.Evaluate(t), r = rigR.Evaluate(t), hr = hipsR.Evaluate(t);
                float planted = 1 - Smooth(y / 0.15f);
                int key = Mathf.RoundToInt(t * 1000);
                newTail[key] = (tail1.Evaluate(t) - (r + hr) * planted, true);
                float lift = r > 0 ? 0.42f * Mathf.Sin(r * Mathf.Deg2Rad) : 0.3f * Mathf.Sin(-r * Mathf.Deg2Rad);
                newY[key] = (y + lift * planted, true);
            }
            def.Keys["tail1.r"] = newTail;
            def.Keys["Rig.y"] = newY;
        }

        /// <summary>Writes every clip to <see cref="WormRigBuilder.ClipDir"/>; channels a clip does not key are written at
        /// rest so each clip fully owns the pose (Animator write-defaults and SampleAnimation both start clean).</summary>
        public static List<AnimationClip> Build(Transform root)
        {
            List<ClipDef> defs = Defs();
            foreach (ClipDef def in defs) PlantTail(def);
            var all = root.GetComponentsInChildren<Transform>(true).ToDictionary(t => t.name);
            var parts = root.Find("Rig/Spin/Base/Parts");
            var union = new SortedSet<string>(defs.SelectMany(d => d.Keys.Keys));

            List<Binding> Resolve(string ch, List<(EditorCurveBinding, float)> companions)
            {
                var list = new List<Binding>();
                if (ch == "tint")
                {
                    foreach (Transform p in parts)
                    {
                        string path = AnimationUtility.CalculateTransformPath(p, root);
                        list.Add(new Binding { binding = EditorCurveBinding.FloatCurve(path, typeof(SpriteRenderer), "m_Color.g"), map = v => v });
                        list.Add(new Binding { binding = EditorCurveBinding.FloatCurve(path, typeof(SpriteRenderer), "m_Color.b"), map = v => v });
                    }
                    return list;
                }
                int dot = ch.LastIndexOf('.');
                Transform t = all[ch.Substring(0, dot)];
                string kind = ch.Substring(dot + 1);
                string tp = AnimationUtility.CalculateTransformPath(t, root);
                EditorCurveBinding B(string prop) => EditorCurveBinding.FloatCurve(tp, typeof(Transform), prop);
                Vector3 p0 = t.localPosition, s0 = t.localScale;
                float r0 = Mathf.DeltaAngle(0, t.localEulerAngles.z);
                switch (kind)
                {
                    case "r":
                        list.Add(new Binding { binding = B("localEulerAnglesRaw.z"), map = v => r0 + v });
                        companions.Add((B("localEulerAnglesRaw.x"), 0));
                        companions.Add((B("localEulerAnglesRaw.y"), 0));
                        break;
                    case "x":
                        list.Add(new Binding { binding = B("m_LocalPosition.x"), map = v => p0.x + v });
                        companions.Add((B("m_LocalPosition.z"), p0.z));
                        break;
                    case "y":
                        list.Add(new Binding { binding = B("m_LocalPosition.y"), map = v => p0.y + v });
                        companions.Add((B("m_LocalPosition.z"), p0.z));
                        break;
                    case "sx":
                        list.Add(new Binding { binding = B("m_LocalScale.x"), map = v => s0.x * v });
                        companions.Add((B("m_LocalScale.z"), s0.z));
                        break;
                    case "sy":
                        list.Add(new Binding { binding = B("m_LocalScale.y"), map = v => s0.y * v });
                        companions.Add((B("m_LocalScale.z"), s0.z));
                        break;
                    case "s":
                        list.Add(new Binding { binding = B("m_LocalScale.x"), map = v => s0.x * v });
                        list.Add(new Binding { binding = B("m_LocalScale.y"), map = v => s0.y * v });
                        companions.Add((B("m_LocalScale.z"), s0.z));
                        break;
                    case "a":
                        list.Add(new Binding
                        {
                            binding = EditorCurveBinding.FloatCurve(tp, typeof(SpriteRenderer), "m_Color.a"), map = v => v
                        });
                        break;
                    default:
                        throw new ArgumentException($"unknown channel kind {ch}");
                }
                return list;
            }

            if (!AssetDatabase.IsValidFolder(WormRigBuilder.ClipDir))
                AssetDatabase.CreateFolder(WormRigBuilder.Dir, "Clips");
            var clips = new List<AnimationClip>();
            foreach (ClipDef def in defs)
            {
                string path = $"{WormRigBuilder.ClipDir}/{def.Name}.anim";
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if (clip == null)
                {
                    clip = new AnimationClip();
                    AssetDatabase.CreateAsset(clip, path);
                }
                clip.ClearCurves();
                clip.frameRate = Fps;
                var companions = new List<(EditorCurveBinding, float)>();
                foreach (string ch in union)
                {
                    var keys = Normalized(def, ch);
                    foreach (Binding b in Resolve(ch, companions))
                        AnimationUtility.SetEditorCurve(clip, b.binding, Curve(keys, b.map));
                }
                foreach (var (binding, value) in companions.Distinct())
                    AnimationUtility.SetEditorCurve(clip, binding, AnimationCurve.Constant(0, def.Length, value));
                var settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime = def.Loop;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                EditorUtility.SetDirty(clip);
                clip.name = def.Name;
                clips.Add(clip);
            }
            AssetDatabase.SaveAssets();
            return clips;
        }
    }
}
