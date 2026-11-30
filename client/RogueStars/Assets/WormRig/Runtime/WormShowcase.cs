using UnityEngine;

namespace RogueStars.WormRig
{
    /// <summary>Showcase driver for the rigged worm proof of concept: plays every clip in turn (or the one picked with the
    /// number keys 1–9), with idle between them. Not used by the game.</summary>
    [RequireComponent(typeof(Animator))]
    public sealed class WormShowcase : MonoBehaviour
    {
        public static readonly string[] Clips =
            { "hop", "bigjump", "whip", "tailslam", "headbutt", "hit", "cast", "victory" };

        [SerializeField] float idleBetween = 1.2f;

        Animator _animator;
        int _next;
        float _wait;
        string _label = "idle";

        void Awake()
        {
            _animator = GetComponent<Animator>();
            _wait = idleBetween;
        }

        void Update()
        {
            for (int i = 0; i < Clips.Length; i++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + i))
                    Play(i);

            _wait -= Time.deltaTime;
            if (_wait > 0) return;
            Play(_next);
        }

        void Play(int index)
        {
            string clip = Clips[index % Clips.Length];
            _animator.SetTrigger(clip);
            _label = clip;
            _next = (index + 1) % Clips.Length;
            float length = 1.5f;
            foreach (AnimationClip c in _animator.runtimeAnimatorController.animationClips)
                if (c.name == clip)
                    length = c.isLooping ? c.length * 2 : c.length;
            _wait = length + idleBetween;
        }

        void OnGUI()
        {
            GUI.Label(new Rect(16, 16, 400, 40), $"Worm rig showcase: {_label}  (1–{Clips.Length} picks a clip)");
        }
    }
}
