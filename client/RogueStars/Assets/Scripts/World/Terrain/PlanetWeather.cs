using System.Collections.Generic;
using UnityEngine;

namespace RogueStars.Client.World.Terrain
{
    /// <summary>
    /// One layer of a biome's weather (owner 2026-12-05: "a weather system, with wind or rain blowing into realistic direction,
    /// sometimes changing direction, moving smaller particles"): particles born in a box round the camera's spot that the wind
    /// carries (<see cref="WindShare"/> of it) while they fall (<see cref="Fall"/>, negative rises).
    /// </summary>
    public sealed class WeatherLayer
    {
        public string Name;
        /// <summary>The biome pack's particle (its folder); null = a soft round mote.</summary>
        public string Tex;
        public bool Additive;
        /// <summary>Drawn as a streak along its motion (rain, wind lines) instead of a turned sprite.</summary>
        public bool Streak;
        public float StreakLength = 1;
        public Color Color = Color.white;
        public float Alpha = 0.7f;
        public float Rate = 30, MinSize = 0.05f, MaxSize = 0.12f, MinLife = 3, MaxLife = 5;
        public float Fall, WindShare = 1, Turbulence = 0.3f;
        /// <summary>The emitting box: its centre this high over the ground, this thick, this wide.</summary>
        public float Height = 4, Depth = 6, Spread = 28;
        /// <summary>Comes and goes in showers (its rate follows a slow noise) instead of steadily.</summary>
        public bool Showers;
        /// <summary>Tumbles as it flies (ash, flakes).</summary>
        public bool Tumble;
    }

    /// <summary>A biome's weather: the wind (gusting between <see cref="MinWind"/> and <see cref="MaxWind"/>, turning every ~<see cref="TurnEvery"/> s) and its layers.</summary>
    public sealed class WeatherPreset
    {
        public string Name;
        public float MinWind = 1.5f, MaxWind = 4f, TurnEvery = 25;
        public readonly List<WeatherLayer> Layers = new List<WeatherLayer>();

        public WeatherPreset Add(WeatherLayer l) { Layers.Add(l); return this; }

        /// <summary>
        /// The weather of the biomes with a 3D ground (owner 2026-12-05 asked for a proposal for every biome: the rest are in
        /// docs/design/biome-weather.md and come with their packs).
        /// </summary>
        public static WeatherPreset For(string biome)
        {
            switch (biome)
            {
                case "gas_giant": // ammonia storm winds: fast streaks and fine motes racing over the cloud tops, gas wisps rolling along
                    return new WeatherPreset { Name = "storm winds", MinWind = 3, MaxWind = 8, TurnEvery = 22 }
                        .Add(new WeatherLayer { Name = "motes", Color = new Color(1f, 0.95f, 0.85f), Alpha = 0.85f, Rate = 70, MinSize = 0.144f, MaxSize = 0.306f, MinLife = 4, MaxLife = 6, Height = 3, Depth = 6, Turbulence = 0.5f })
                        .Add(new WeatherLayer { Name = "streaks", Streak = true, StreakLength = 3f, Color = new Color(1f, 0.97f, 0.9f), Alpha = 0.55f, Rate = 30, MinSize = 0.09f, MaxSize = 0.162f, MinLife = 1.2f, MaxLife = 2, WindShare = 1.7f, Height = 3.5f, Depth = 7, Turbulence = 0.1f })
                        .Add(new WeatherLayer { Name = "wisps", Tex = "fx_drift", Alpha = 0.22f, Rate = 3, MinSize = 1.2f, MaxSize = 2.4f, MinLife = 6, MaxLife = 9, WindShare = 0.8f, Height = 1.5f, Depth = 3, Tumble = true });
                case "lava": // hot ash winds: grey flakes tumbling on the wind, embers swept up off the ground
                    return new WeatherPreset { Name = "hot ash winds", MinWind = 1.5f, MaxWind = 4.5f, TurnEvery = 30 }
                        .Add(new WeatherLayer { Name = "ash", Tex = "fx_ash", Color = new Color(0.95f, 0.93f, 0.9f), Alpha = 0.95f, Rate = 60, MinSize = 0.108f, MaxSize = 0.27f, MinLife = 5, MaxLife = 8, Fall = 0.5f, Height = 5, Depth = 6, Tumble = true, Turbulence = 0.4f })
                        .Add(new WeatherLayer { Name = "embers", Additive = true, Color = new Color(1f, 0.55f, 0.2f), Alpha = 1, Rate = 14, MinSize = 0.09f, MaxSize = 0.18f, MinLife = 2, MaxLife = 3.5f, Fall = -0.7f, WindShare = 1.2f, Height = 0.8f, Depth = 1.5f, Turbulence = 0.8f });
                case "toxic_swamp": // poison rain: green showers slanting with the wind, a low mist rolling over the bog
                    return new WeatherPreset { Name = "poison rain", MinWind = 1, MaxWind = 3, TurnEvery = 35 }
                        .Add(new WeatherLayer { Name = "rain", Streak = true, StreakLength = 1.6f, Color = new Color(0.62f, 1f, 0.35f), Alpha = 0.55f, Rate = 240, MinSize = 0.045f, MaxSize = 0.081f, MinLife = 0.8f, MaxLife = 1f, Fall = 9, WindShare = 1.3f, Height = 8, Depth = 2, Showers = true, Turbulence = 0 })
                        .Add(new WeatherLayer { Name = "mist", Tex = "fx_mist", Color = new Color(0.75f, 1f, 0.6f), Alpha = 0.18f, Rate = 3, MinSize = 2f, MaxSize = 3.5f, MinLife = 7, MaxLife = 10, WindShare = 0.5f, Height = 0.8f, Depth = 1.2f, Tumble = true });
                case "shipwreck": // a dust storm with static: grit streaks and dust on the wind, now and then a spark
                    return new WeatherPreset { Name = "dust storm", MinWind = 2.5f, MaxWind = 6.5f, TurnEvery = 20 }
                        .Add(new WeatherLayer { Name = "dust", Tex = "fx_dust", Color = new Color(1f, 0.85f, 0.65f), Alpha = 0.75f, Rate = 70, MinSize = 0.09f, MaxSize = 0.216f, MinLife = 3, MaxLife = 5, Fall = 0.2f, Height = 2.5f, Depth = 4, Turbulence = 0.6f })
                        .Add(new WeatherLayer { Name = "grit", Streak = true, StreakLength = 1.5f, Color = new Color(0.9f, 0.75f, 0.55f), Alpha = 0.35f, Rate = 30, MinSize = 0.045f, MaxSize = 0.09f, MinLife = 1, MaxLife = 1.6f, WindShare = 1.6f, Height = 1.5f, Depth = 2.5f, Showers = true })
                        .Add(new WeatherLayer { Name = "static", Additive = true, Color = new Color(0.75f, 0.5f, 1f), Alpha = 1, Rate = 4, MinSize = 0.09f, MaxSize = 0.162f, MinLife = 0.4f, MaxLife = 0.8f, WindShare = 0.6f, Height = 1.2f, Depth = 2, Turbulence = 1.5f });
                default: return null;
            }
        }
    }

    /// <summary>
    /// The weather round the camera's spot (PlanetSceneView.Tick): its layers' particle systems follow the spot; the wind is one
    /// direction over the ground for every layer, eases to a new heading every so often (50–140° round) and gusts. Off on the
    /// low graphics setting; fewer particles on medium.
    /// </summary>
    public sealed class PlanetWeather
    {
        private readonly WeatherPreset _p;
        private readonly List<(WeatherLayer L, ParticleSystem Ps)> _systems = new List<(WeatherLayer, ParticleSystem)>();
        private float _time, _angle, _target, _nextTurn;
        private readonly System.Random _rng;

        /// <summary>The wind now (heading, radians round the ground's up from the along-equator direction; speed, units / s).</summary>
        public float Heading => _angle;
        public float Speed { get; private set; }

        public PlanetWeather(WeatherPreset preset, int seed, System.Func<WeatherLayer, ParticleSystem> make)
        {
            _p = preset; _rng = new System.Random(seed);
            _angle = _target = (float)_rng.NextDouble() * Mathf.PI * 2;
            _nextTurn = preset.TurnEvery * (0.5f + (float)_rng.NextDouble());
            foreach (var l in preset.Layers) _systems.Add((l, make(l)));
        }

        public void Tick(float dt, Vector3 groundPos, Vector3 n, Vector3 es, Transform frame, float rateScale)
        {
            _time += dt;
            // the wind turns now and then: a new heading 50–140° round, eased in over a few seconds; it wavers a little meanwhile
            if (_time >= _nextTurn)
            {
                float turn = Mathf.Lerp(50, 140, (float)_rng.NextDouble()) * Mathf.Deg2Rad * (_rng.Next(2) == 0 ? -1 : 1);
                _target = _angle + turn;
                _nextTurn = _time + _p.TurnEvery * (0.6f + 0.8f * (float)_rng.NextDouble());
            }
            _angle += (_target - _angle) * (1 - Mathf.Exp(-dt / 3.5f));
            float heading = _angle + (Mathf.PerlinNoise(_time * 0.07f, 1.7f) - 0.5f) * 0.5f;
            float gust = Mathf.PerlinNoise(_time * 0.18f, 4.2f);
            Speed = Mathf.Lerp(_p.MinWind, _p.MaxWind, gust * gust * (3 - 2 * gust));
            var et = Vector3.Cross(n, es).normalized;
            var wind = (Mathf.Cos(heading) * es + Mathf.Sin(heading) * et) * Speed;
            foreach (var (l, ps) in _systems)
            {
                if (ps == null) continue;
                ps.transform.localPosition = groundPos + n * l.Height;
                ps.transform.localRotation = Quaternion.LookRotation(n, es); // the box lies flat over the ground (its depth along up)
                var v = frame.TransformDirection(wind * l.WindShare - n * l.Fall);
                var vel = ps.velocityOverLifetime;
                vel.x = new ParticleSystem.MinMaxCurve(v.x); vel.y = new ParticleSystem.MinMaxCurve(v.y); vel.z = new ParticleSystem.MinMaxCurve(v.z);
                float rate = l.Rate * rateScale * (l.Streak && !l.Showers ? 0.4f + 0.9f * gust : 1);
                if (l.Showers) { float sh = Mathf.PerlinNoise(_time * 0.05f, 9.3f); rate *= 0.3f + 0.7f * Mathf.Clamp01((sh - 0.3f) * 2.5f); } // showers: a drizzle between downpours
                var e = ps.emission; e.rateOverTime = rate;
            }
        }

        public void Destroy()
        {
            foreach (var (_, ps) in _systems) if (ps != null) { if (Application.isPlaying) Object.Destroy(ps.gameObject); else Object.DestroyImmediate(ps.gameObject); }
            _systems.Clear();
        }
    }
}
