using UnityEngine;

namespace RogueStars.WormRig
{
    /// <summary>
    /// Random idle blinks for the worm's eye layers: every few seconds (randomised, sometimes a double blink) the eyes go
    /// half → closed → closed → half. Only while the clip shows the open eyes — keyed expressions (squint, happy, focus…)
    /// always win. Runs after the Animator has written the eye sprites for the frame.
    /// </summary>
    public sealed class WormBlink : MonoBehaviour
    {
        public SpriteRenderer[] eyes;
        public Sprite[] open, half, closed;

        [Tooltip("Seconds between blinks (random in this range).")]
        public Vector2 interval = new Vector2(1.8f, 4.5f);

        [Range(0, 1)] public float doubleBlinkChance = 0.2f;
        public int seed;

        const float Frame = 1f / 30f;
        System.Random _rng;
        float _wait = -1, _phase = -1;
        bool _double;

        public void ResetState(int newSeed, float firstWait = -1)
        {
            seed = newSeed;
            _rng = new System.Random(newSeed);
            _wait = firstWait >= 0 ? firstWait : Next();
            _phase = -1;
        }

        float Next() => Mathf.Lerp(interval.x, interval.y, (float)_rng.NextDouble());

        void LateUpdate() => Step(Time.deltaTime);

        public void Step(float dt)
        {
            if (eyes == null || eyes.Length == 0) return;
            if (_rng == null) ResetState(seed == 0 ? System.Environment.TickCount : seed);
            for (int i = 0; i < eyes.Length; i++)
                if (eyes[i].sprite != open[i])
                {
                    _phase = -1; // an expression is keyed: no blink now, keep counting down
                    _wait = Mathf.Max(_wait - dt, 0.4f);
                    return;
                }

            if (_phase < 0)
            {
                _wait -= dt;
                if (_wait > 0) return;
                _phase = 0;
                _double = _rng.NextDouble() < doubleBlinkChance;
            }
            else
            {
                _phase += dt;
            }

            // half, closed, closed, half (+ a second one for a double blink)
            int frame = Mathf.FloorToInt(_phase / Frame + 1e-3f);
            int length = _double ? 9 : 4;
            if (frame >= length)
            {
                _phase = -1;
                _wait = Next();
                return;
            }
            int f = frame % 5;
            Sprite[] pick = f == 4 ? open : f == 0 || f == 3 ? half : closed;
            for (int i = 0; i < eyes.Length; i++) eyes[i].sprite = pick[i];
        }
    }
}
