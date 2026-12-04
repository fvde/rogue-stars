using UnityEngine;

namespace RogueStars.WormRig
{
    /// <summary>The rigged worm's clips (states of <c>Worm.controller</c>).</summary>
    public enum WormClip { Idle, Hop, BigJump, Whip, TailSlam, Headbutt, Hit, Cast, Victory }

    /// <summary>
    /// Timing of the clips as <c>Editor/WormClips</c> keys them (seconds at speed 1): length, and the beat a caller syncs
    /// to — an attack's impact, the cast's release, a hop's take-off, the hit's knock-back.
    /// </summary>
    public static class WormClipInfo
    {
        static readonly string[] Names = { "idle", "hop", "bigjump", "whip", "tailslam", "headbutt", "hit", "cast", "victory" };
        static readonly float[] Lengths = { 2.4f, 1.05f, 2.0f, 1.25f, 1.55f, 1.1f, 0.8f, 1.8f, 2.0f };
        static readonly float[] Beats = { 0, 0.2f, 0.5f, 0.5f, 0.8f, 0.44f, 0.04f, 1.36f, 0 };
        static readonly int[] Hashes = new int[Names.Length];

        static WormClipInfo()
        {
            for (int i = 0; i < Names.Length; i++) Hashes[i] = Animator.StringToHash(Names[i]);
        }

        public static string Name(WormClip c) => Names[(int)c];
        public static int StateHash(WormClip c) => Hashes[(int)c];
        public static float Length(WormClip c) => Lengths[(int)c];
        /// <summary>The moment a caller lines up with (impact / release / take-off), seconds into the clip.</summary>
        public static float Beat(WormClip c) => Beats[(int)c];
        public static bool Loops(WormClip c) => c == WormClip.Idle || c == WormClip.Victory;
    }

    /// <summary>
    /// Plays the rigged worm's clips (on the <c>Worm.prefab</c> root, next to its Animator): cross-fades straight to a
    /// state (no triggers, so nothing queues up), optionally from a time into the clip and after a delay; one-shots return
    /// to idle through the controller's exit transitions. <see cref="Speed"/> scales everything (battle ×1/×2/×3),
    /// <see cref="Paused"/> freezes it. No allocations per frame.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public sealed class WormRigActor : MonoBehaviour
    {
        Animator _animator;
        float _speed = 1;
        bool _paused, _frozen;
        // a clip waiting for its delay (seconds of unpaused time, scaled by nothing: callers pass real seconds)
        bool _pending;
        WormClip _pendingClip;
        float _pendingStart, _pendingWait, _freezeIn = -1;

        /// <summary>The last clip started (idle after a one-shot has run out is not tracked).</summary>
        public WormClip Current { get; private set; } = WormClip.Idle;
        /// <summary>Clips started so far (tests).</summary>
        public int Plays { get; private set; }
        readonly int[] _counts = new int[9];
        /// <summary>How often <paramref name="clip"/> was started (tests).</summary>
        public int Count(WormClip clip) => _counts[(int)clip];

        Animator Anim
        {
            get
            {
                if (_animator != null) return _animator;
                _animator = GetComponent<Animator>();
                if (_animator != null) _animator.updateMode = AnimatorUpdateMode.UnscaledTime; // the same clock as the screens
                return _animator;
            }
        }

        public float Speed
        {
            get => _speed;
            set { _speed = Mathf.Max(0, value); Apply(); }
        }

        public bool Paused
        {
            get => _paused;
            set { if (_paused == value) return; _paused = value; Apply(); }
        }

        void Apply()
        {
            if (Anim != null) Anim.speed = _paused || _frozen ? 0 : _tempLeft > 0 ? _tempSpeed : _speed;
        }

        /// <summary>Starts <paramref name="clip"/> at <paramref name="startTime"/> seconds into it (clip time), after
        /// <paramref name="delay"/> real seconds.</summary>
        public void Play(WormClip clip, float startTime = 0, float delay = 0)
        {
            Current = clip;
            Plays++;
            _counts[(int)clip]++;
            _frozen = false;
            _freezeIn = -1;
            _tempLeft = 0;
            Apply();
            if (delay > 0)
            {
                _pending = true;
                _pendingClip = clip;
                _pendingStart = startTime;
                _pendingWait = delay;
                return;
            }
            _pending = false;
            Begin(clip, startTime);
        }

        float _tempSpeed, _tempLeft;

        /// <summary>Plays one clip at its own speed (a board hop timed to the step), then back to <see cref="Speed"/>.</summary>
        public void PlayAtSpeed(WormClip clip, float startTime, float speed)
        {
            Play(clip, startTime);
            _tempSpeed = Mathf.Max(0.01f, speed);
            _tempLeft = Mathf.Max(0.01f, (WormClipInfo.Length(clip) - startTime) / _tempSpeed);
            Apply();
        }

        /// <summary>Holds the pose <paramref name="after"/> real seconds from now (a beaten worm stays down).</summary>
        public void FreezeAfter(float after) => _freezeIn = Mathf.Max(0, after);

        void Begin(WormClip clip, float startTime)
        {
            if (!Application.isPlaying || Anim == null || Anim.runtimeAnimatorController == null) return;
            float t = Mathf.Clamp(startTime, 0, WormClipInfo.Length(clip) - 0.02f);
            Anim.CrossFadeInFixedTime(WormClipInfo.StateHash(clip), 0.06f, 0, t);
        }

        void Awake() => _ = Anim;

        void Update()
        {
            if (_paused) return;
            float dt = Time.unscaledDeltaTime; // the UI clock (screens tick with unscaled time)
            if (_tempLeft > 0)
            {
                _tempLeft -= dt;
                if (_tempLeft <= 0) Apply();
            }
            if (_pending)
            {
                _pendingWait -= dt;
                if (_pendingWait <= 0)
                {
                    _pending = false;
                    Begin(_pendingClip, _pendingStart);
                }
            }
            if (_freezeIn >= 0)
            {
                _freezeIn -= dt;
                if (_freezeIn < 0)
                {
                    _frozen = true;
                    Apply();
                }
            }
        }

        /// <summary>Shows or hides the ground shadow (hidden while seated on a mount).</summary>
        public void ShowShadow(bool on)
        {
            Transform s = transform.Find("Shadow");
            if (s != null) s.gameObject.SetActive(on);
        }

        /// <summary>Puts the whole rig on a render layer (a dedicated camera draws it).</summary>
        /// <summary>The fierce combat face over the idle one (owner 2026-12-04: the worm looks angry in combat).</summary>
        public bool Fierce
        {
            get { var b = GetComponentInChildren<WormBlink>(true); return b != null && b.fierce; }
            set { foreach (var b in GetComponentsInChildren<WormBlink>(true)) b.fierce = value; }
        }

        public void SetLayer(int layer)
        {
            foreach (Transform t in GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }
    }
}
