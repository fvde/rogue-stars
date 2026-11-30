using System.Collections.Generic;
using UnityEngine;
using UnityEngine.U2D.Animation;

namespace RogueStars.WormRig
{
    /// <summary>
    /// A hero skin on the rigged worm: the hero's own head (hat, helmet, hood, its painted face), antennae and costume
    /// pieces as skinned sprites on the rig's bones (cut by <c>tools/art/worm_hero_parts.py</c>, built by
    /// <c>Editor/WormHeroSkins</c>). The arms and hands stay the base worm's. <see cref="Apply"/> swaps them onto a worm
    /// instance: parts named like a base part (head, antenna_L/R, body) replace its sprite, new ones (costume_N) are added
    /// under the same Parts node, and the face layers and blinks go off when the hero keeps its painted face.
    /// </summary>
    [CreateAssetMenu(menuName = "Rogue Stars/Worm Hero Skin")]
    public sealed class WormHeroSkin : ScriptableObject
    {
        [System.Serializable]
        public sealed class Part
        {
            public string name;
            public Sprite sprite;
            public Vector3 localPosition;
            public int sortingOrder;
            public string[] bones;
        }

        public string heroId;
        [Tooltip("Keep the rig's face layers (blink, squint ...). Off: the hero's own face is painted into its head.")]
        public bool face;
        public Part[] parts;

        static readonly string[] FaceLayers = { "eye_L", "eye_R", "mouth", "glowEL", "glowER" };

        /// <summary>Puts this skin on a worm built from <c>Worm.prefab</c> (an instance, not the asset).</summary>
        public void Apply(GameObject worm)
        {
            Transform partsRoot = Find(worm.transform, "Parts");
            if (partsRoot == null) return;
            var bones = new Dictionary<string, Transform>();
            foreach (Transform t in worm.GetComponentsInChildren<Transform>(true))
                if (!bones.ContainsKey(t.name)) bones[t.name] = t;

            foreach (Part p in parts)
            {
                if (p.sprite == null) continue;
                Transform existing = partsRoot.Find("part_" + p.name);
                GameObject go;
                SpriteRenderer sr;
                if (existing != null)
                {
                    go = existing.gameObject;
                    sr = go.GetComponent<SpriteRenderer>();
                }
                else
                {
                    go = new GameObject("part_" + p.name) { layer = partsRoot.gameObject.layer };
                    go.transform.SetParent(partsRoot, false);
                    sr = go.AddComponent<SpriteRenderer>();
                }
                go.transform.localPosition = p.localPosition;
                sr.sprite = p.sprite;
                sr.sortingOrder = p.sortingOrder;
                var skin = go.GetComponent<SpriteSkin>() ?? go.AddComponent<SpriteSkin>();
                var list = new Transform[p.bones.Length];
                for (int i = 0; i < list.Length; i++) bones.TryGetValue(p.bones[i], out list[i]);
                skin.SetRootBone(list[0]);
                skin.SetBoneTransforms(list);
                skin.alwaysUpdate = true;
            }

            if (face) return;
            foreach (string layer in FaceLayers)
                if (bones.TryGetValue(layer, out Transform t))
                    t.gameObject.SetActive(false);
            var blink = worm.GetComponent<WormBlink>();
            if (blink != null) blink.enabled = false;
        }

        static Transform Find(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name)
                    return t;
            return null;
        }
    }
}
