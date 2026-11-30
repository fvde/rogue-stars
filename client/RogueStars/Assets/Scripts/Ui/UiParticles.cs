using Coffee.UIExtensions;
using RogueStars.Client.World;
using UnityEngine;

namespace RogueStars.Client.UiKit
{
    /// <summary>
    /// Real Unity particle systems inside the UI (owner, 2026-11-30), drawn by the open-source UI Particle package
    /// (com.coffee.ui-particle, MIT): an emitter is a ParticleSystem under a <see cref="UIParticle"/> so it sorts with the UI
    /// it sits in. Soft round particles (ScreenArt.Glow), additive.
    /// </summary>
    public static class UiParticles
    {
        private static Material _additive;

        private static Material Additive()
        {
            if (_additive != null) return _additive;
            var shader = Shader.Find("UI/Additive") ?? Shader.Find("Legacy Shaders/Particles/Additive") ?? Shader.Find("UI/Default");
            _additive = new Material(shader) { name = "UiParticleAdditive" };
            var glow = ScreenArt.Glow();
            if (glow != null) _additive.mainTexture = glow.texture;
            return _additive;
        }

        /// <summary>
        /// An engine / comet trail under <paramref name="parent"/>: particles left behind in world space as the parent moves,
        /// <paramref name="color"/> fading out over <paramref name="life"/> s while they grow from <paramref name="size"/> (UI px).
        /// </summary>
        public static ParticleSystem Trail(Transform parent, Color color, float size, float life = 0.6f, float rate = 45, float spread = 0.15f)
        {
            var go = new GameObject("Trail", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.duration = 1;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0, size * spread);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f, size);
            main.startColor = color;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = 200;
            main.useUnscaledTime = true;
            var em = ps.emission;
            em.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = size * 0.15f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0.5f, 0.4f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, 2.2f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.material = Additive();
            var ui = go.AddComponent<UIParticle>();
            ui.scale = 1;
            ps.Play();
            return ps;
        }

        /// <summary>Stops a trail emitting and removes it once its last particles have faded.</summary>
        public static void StopAndRelease(ParticleSystem ps, Transform keepUnder)
        {
            if (ps == null) return;
            ps.transform.SetParent(keepUnder, true);
            ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Object.Destroy(ps.gameObject, 1.5f);
        }
    }
}
