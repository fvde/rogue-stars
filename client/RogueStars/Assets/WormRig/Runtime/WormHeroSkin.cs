using System.Collections.Generic;
using UnityEngine;
using UnityEngine.U2D.Animation;

namespace RogueStars.WormRig
{
    /// <summary>
    /// A hero's costume on the rigged worm: the owner's costume layers (head wear, body garment, back piece, props) fitted
    /// onto the base worm, which stays whole underneath (its face keeps animating, its arms and hands are its own). Built by
    /// <c>Editor/WormHeroSkins</c> from <c>Assets/WormRig/Heroes/costumes.json</c> (placement per layer: position, scale,
    /// rotation, sorting, how it rides the rig); loaded at runtime from Resources <c>WormRig/Heroes/&lt;hero id&gt;</c>.
    /// <see cref="Apply"/> adds the layers to a worm instance and a <see cref="WormCostume"/> that gives them the body's
    /// hit flash and bobs the floating props.
    /// </summary>
    [CreateAssetMenu(menuName = "Rogue Stars/Worm Hero Skin")]
    public sealed class WormHeroSkin : ScriptableObject
    {
        public const string ResourceDir = "WormRig/Heroes";

        /// <summary>How a layer rides the rig.</summary>
        public enum Kind
        {
            /// <summary>Fixed on one bone (hats, hoods, a prop in a hand).</summary>
            Rigid,
            /// <summary>A skinned mesh on several body bones: bends with the body (the garment).</summary>
            Skinned,
            /// <summary>Hangs from a hinge on a bone and swings behind (a cape: <see cref="WormSpring"/>).</summary>
            Spring,
            /// <summary>Floats beside the worm with a slow bob (pets, beads, sparks).</summary>
            Float,
            /// <summary>Swaps the sprite of base part <c>part_&lt;name&gt;</c> (a copy with the area under the garment
            /// hidden, same bones and skin weights); without a sprite the part is switched off (an arm under its sleeve).</summary>
            Replace,
            /// <summary>Moves base part <c>part_&lt;name&gt;</c> to <see cref="Layer.sortingOrder"/> (no sprite).</summary>
            Reorder,
        }

        [System.Serializable]
        public sealed class Layer
        {
            public string name;
            public Sprite sprite;
            public Kind kind;
            [Tooltip("Parent bone (Rigid, Spring, Float); Skinned layers sit under Parts.")]
            public string bone;
            [Tooltip("Skinned: the bones the mesh is weighted to.")]
            public string[] bones;
            [Tooltip("The holder's place relative to its parent (Spring: the hinge, its x axis hanging down).")]
            public Vector3 localPosition;
            public float localRotation;
            [Tooltip("The sprite's place relative to the holder (zero but for Spring).")]
            public Vector3 spriteOffset;
            public float spriteRotation;
            public int sortingOrder;
            public float stiffness, damping, maxAngle, springLength;
            [Tooltip("Float: bob amplitude (units) and period (seconds).")]
            public float bob, period;
        }

        public string heroId;
        public Layer[] layers;
        [Tooltip("Headwear: the antennae (sprites, springs, tip glows) are off.")]
        public bool hideAntennae;

        /// <summary>The hero's arm rest pose (matching its sleeves as drawn), per side "L" / "R" (see <see cref="WormCostume.Arm"/>).</summary>
        [System.Serializable]
        public sealed class ArmRest
        {
            public string side;
            public float baseUpper, baseFore, upperRest, foreRest, upperLength, foreLength;
        }

        public ArmRest[] arms;

        static readonly string[] Antennae = { "part_antenna_L", "part_antenna_R", "glowAL", "glowAR" };
        static readonly string[] AntennaBones = { "antL1", "antL2", "antR1", "antR2" };

        /// <summary>The costume of hero <paramref name="heroId"/>, or null (base worm / no costume built).</summary>
        public static WormHeroSkin Load(string heroId) =>
            string.IsNullOrEmpty(heroId) ? null : Resources.Load<WormHeroSkin>(ResourceDir + "/" + heroId);

        /// <summary>Puts this costume on a worm built from <c>Worm.prefab</c> (an instance, not the asset).</summary>
        public void Apply(GameObject worm)
        {
            Transform partsRoot = Find(worm.transform, "Parts");
            if (partsRoot == null || layers == null) return;
            var bones = new Dictionary<string, Transform>();
            foreach (Transform t in worm.GetComponentsInChildren<Transform>(true))
                if (!bones.ContainsKey(t.name)) bones[t.name] = t;

            var costume = worm.GetComponent<WormCostume>() ?? worm.AddComponent<WormCostume>();
            Transform body = partsRoot.Find("part_body");
            costume.source = body != null ? body.GetComponent<SpriteRenderer>() : null;
            var tinted = new List<SpriteRenderer>();
            var floats = new List<WormCostume.Bob>();
            int layer = partsRoot.gameObject.layer;

            if (hideAntennae)
            {
                foreach (string n in Antennae)
                    if (bones.TryGetValue(n, out Transform t)) t.gameObject.SetActive(false);
                foreach (string n in AntennaBones)
                    if (bones.TryGetValue(n, out Transform t) && t.TryGetComponent(out WormSpring spring)) spring.enabled = false;
            }

            foreach (Layer l in layers)
            {
                if (l.kind == Kind.Replace || l.kind == Kind.Reorder)
                {
                    Transform part = partsRoot.Find("part_" + l.name);
                    if (part == null || !part.TryGetComponent(out SpriteRenderer baseSr)) continue;
                    if (l.kind == Kind.Reorder) baseSr.sortingOrder = l.sortingOrder;
                    else if (l.sprite != null)
                    {
                        baseSr.sprite = l.sprite;
                        Refresh(part.GetComponent<SpriteSkin>());
                    }
                    else baseSr.enabled = false; // a sleeve tube stands in for the whole arm
                    continue;
                }
                if (l.sprite == null) continue;
                SpriteRenderer sr;
                if (l.kind == Kind.Skinned)
                {
                    var go = new GameObject("costume_" + l.name) { layer = layer };
                    go.transform.SetParent(partsRoot, false);
                    go.transform.localPosition = l.localPosition;
                    go.transform.localRotation = Quaternion.Euler(0, 0, l.localRotation);
                    sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = l.sprite;
                    var skin = go.AddComponent<SpriteSkin>();
                    var list = new Transform[l.bones.Length];
                    for (int i = 0; i < list.Length; i++) bones.TryGetValue(l.bones[i], out list[i]);
                    skin.SetRootBone(list[0]);
                    skin.SetBoneTransforms(list);
                    skin.alwaysUpdate = true;
                    Refresh(skin);
                }
                else
                {
                    if (!bones.TryGetValue(l.bone, out Transform parent)) continue;
                    var holder = new GameObject("costume_" + l.name) { layer = layer }.transform;
                    holder.SetParent(parent, false);
                    holder.localPosition = l.localPosition;
                    holder.localRotation = Quaternion.Euler(0, 0, l.localRotation);
                    var go = new GameObject("sprite") { layer = layer };
                    go.transform.SetParent(holder, false);
                    go.transform.localPosition = l.spriteOffset;
                    go.transform.localRotation = Quaternion.Euler(0, 0, l.spriteRotation);
                    sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = l.sprite;
                    if (l.kind == Kind.Spring)
                    {
                        var spring = holder.gameObject.AddComponent<WormSpring>();
                        spring.stiffness = l.stiffness;
                        spring.damping = l.damping;
                        spring.maxAngle = l.maxAngle;
                        spring.length = l.springLength;
                        spring.holdRest = true;
                        spring.rest = holder.localRotation;
                    }
                    else if (l.kind == Kind.Float)
                    {
                        floats.Add(new WormCostume.Bob
                        {
                            target = holder, rest = l.localPosition, amplitude = l.bob, period = Mathf.Max(0.1f, l.period),
                            phase = floats.Count * 1.7f,
                        });
                    }
                }
                sr.sortingOrder = l.sortingOrder;
                tinted.Add(sr);
            }
            costume.targets = tinted.ToArray();
            var poses = new List<WormCostume.Arm>();
            if (arms != null)
                foreach (ArmRest a in arms)
                {
                    bones.TryGetValue("upper_" + a.side, out Transform upper);
                    bones.TryGetValue("fore_" + a.side, out Transform fore);
                    bones.TryGetValue("hand_" + a.side, out Transform hand);
                    var arm = new WormCostume.Arm
                    {
                        upper = upper, fore = fore, hand = hand, baseUpper = a.baseUpper, baseFore = a.baseFore,
                        upperRest = a.upperRest, foreRest = a.foreRest, upperLength = a.upperLength, foreLength = a.foreLength,
                    };
                    poses.Add(arm);
                }
            costume.arms = poses.ToArray();
            costume.Step(0); // the hero's arm rest pose right away (before the first animated frame)
            costume.bobs = floats.ToArray();
        }

        /// <summary>A SpriteSkin set up after it was enabled (sprite and bones assigned at runtime) validates and registers
        /// with the deformation system on enable: toggle it so it deforms (without this it draws the rest pose).</summary>
        static void Refresh(SpriteSkin skin)
        {
            if (skin == null) return;
            skin.enabled = false;
            skin.enabled = true;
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
