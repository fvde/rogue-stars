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

        private static readonly Color[] ConfettiColors =
        {
            new Color32(0xFF, 0x5C, 0x9A, 255), new Color32(0xFF, 0xD0, 0x48, 255), new Color32(0x4C, 0xD0, 0xF0, 255),
            new Color32(0x9B, 0x6B, 0xFF, 255), new Color32(0x6E, 0xE0, 0x7A, 255), new Color32(0xFF, 0x8A, 0x3C, 255),
        };

        /// <summary>
        /// A party (victory, a big reveal; owner 2026-12-01: clean effects instead of the painted confetti): coloured paper
        /// pieces thrown out from the parent's centre that flutter (they turn and flip) and fall, fading at the end. Plain UI
        /// images driven by a tween, so they draw in any UI layer. <paramref name="width"/> = the area's width in UI px.
        /// </summary>
        public static RectTransform Confetti(Transform parent, float width, int count = 70)
        {
            var root = Ui.Rect(parent, "Confetti");
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.sizeDelta = Vector2.zero;
            var le = root.gameObject.AddComponent<UnityEngine.UI.LayoutElement>(); le.ignoreLayout = true;
            if (!Application.isPlaying) return root;
            var rng = new System.Random(System.Environment.TickCount);
            float R(float lo, float hi) => lo + (float)rng.NextDouble() * (hi - lo);
            float gravity = width * 1.1f, life = 2.6f;
            for (int i = 0; i < count; i++)
            {
                var img = Ui.Panel(root, ConfettiColors[i % ConfettiColors.Length], "Piece");
                img.raycastTarget = false;
                var rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(width * R(0.012f, 0.02f), width * R(0.022f, 0.034f));
                float ang = R(0, Mathf.PI * 2), speed = width * R(0.45f, 1.0f);
                var v0 = new Vector2(Mathf.Cos(ang) * speed, Mathf.Abs(Mathf.Sin(ang)) * speed * 1.1f + width * 0.25f); // mostly up and out
                var p0 = new Vector2(R(-1, 1), R(-1, 1)) * width * 0.04f;
                float spin = R(-540, 540), flip = R(4, 9), phase = R(0, 6.28f), delay = R(0, 0.12f), drag = R(1.4f, 2.2f);
                rt.anchoredPosition = p0;
                rt.localScale = Vector3.zero;
                var go = img.gameObject;
                UiTweens.Play(go, "confetti", life + delay, t =>
                {
                    if (rt == null) return;
                    float tt = Mathf.Max(0, t * (life + delay) - delay);
                    // air drag on the throw, gravity pulling down to a slow flutter
                    float k = (1 - Mathf.Exp(-drag * tt)) / drag;
                    var p = p0 + v0 * k + new Vector2(Mathf.Sin(tt * 3 + phase) * width * 0.02f, -gravity * 0.5f * tt * tt / (1 + tt * 0.8f));
                    rt.anchoredPosition = p;
                    rt.localRotation = Quaternion.Euler(0, 0, spin * tt);
                    rt.localScale = new Vector3(Mathf.Cos(tt * flip + phase), 1, 1) * (tt <= 0 ? 0 : 1);
                    float fade = tt > life * 0.75f ? 1 - (tt - life * 0.75f) / (life * 0.25f) : 1;
                    var c = img.color; img.color = new Color(c.r, c.g, c.b, Mathf.Clamp01(fade));
                }, () => Ui.DestroyGo(go));
            }
            Object.Destroy(root.gameObject, life + 0.5f);
            return root;
        }

        /// <summary>
        /// Soft sparkles drifting up around the parent's centre (a glowing reward, a big reveal): small glows that appear, rise
        /// and fade, for <paramref name="oneShot"/> s, or for as long as the parent lives when it is 0 (<paramref name="rate"/>
        /// per second, within <paramref name="radius"/> UI px). Plain UI images, so they draw in any UI layer.
        /// </summary>
        public static RectTransform Sparkles(Transform parent, float radius, Color color, float rate = 10, float oneShot = 0)
        {
            var root = Ui.Rect(parent, "Sparkles");
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            root.sizeDelta = Vector2.zero;
            var le = root.gameObject.AddComponent<UnityEngine.UI.LayoutElement>(); le.ignoreLayout = true;
            if (!Application.isPlaying) return root;
            var glow = ScreenArt.Glow();
            if (glow == null) return root;
            root.gameObject.AddComponent<SparkleEmitter>().Init(glow, radius, color, rate, oneShot);
            return root;
        }

        /// <summary>Spawns the sparkles of <see cref="Sparkles"/> (unscaled time, a capped step).</summary>
        private sealed class SparkleEmitter : MonoBehaviour
        {
            private Sprite _glow; private float _radius, _rate, _left, _acc; private Color _color; private bool _forever;
            private readonly System.Random _rng = new System.Random(System.Environment.TickCount);

            public void Init(Sprite glow, float radius, Color color, float rate, float oneShot)
            {
                _glow = glow; _radius = radius; _color = color; _rate = Mathf.Max(0.1f, rate); _left = oneShot; _forever = oneShot <= 0;
                // a one-shot starts with a little burst
                if (!_forever) for (int i = 0; i < Mathf.CeilToInt(_rate * oneShot * 0.6f); i++) Spawn();
            }

            private float R(float lo, float hi) => lo + (float)_rng.NextDouble() * (hi - lo);

            private void Update()
            {
                float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                if (!_forever)
                {
                    _left -= dt;
                    if (_left <= 0) { if (transform.childCount == 0) Destroy(gameObject); return; }
                }
                _acc += dt * _rate;
                while (_acc >= 1) { _acc -= 1; Spawn(); }
            }

            private void Spawn()
            {
                var img = Ui.Panel(transform, _color, "Spark");
                img.sprite = _glow; img.raycastTarget = false;
                var rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                float size = _radius * R(0.12f, 0.24f);
                rt.sizeDelta = new Vector2(size, size);
                float a = R(0, Mathf.PI * 2), r = _radius * Mathf.Sqrt(R(0.2f, 1f));
                var p0 = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                float rise = _radius * R(0.3f, 0.6f), life = R(0.8f, 1.4f);
                var go = img.gameObject;
                UiTweens.Play(go, "spark", life, t =>
                {
                    if (rt == null) return;
                    rt.anchoredPosition = p0 + new Vector2(0, rise * t);
                    float k = t < 0.3f ? t / 0.3f : 1 - (t - 0.3f) / 0.7f;
                    rt.localScale = Vector3.one * (0.6f + 0.4f * k);
                    img.color = new Color(_color.r, _color.g, _color.b, Mathf.Clamp01(k));
                }, () => Ui.DestroyGo(go));
            }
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
