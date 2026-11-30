using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.U2D;
using UnityEngine.U2D.Animation;

namespace RogueStars.WormRig.Editor
{
    /// <summary>
    /// Builds the rigged worm proof of concept from <c>Assets/WormRig/worm_rig.json</c> + <c>Parts/*.png</c> (cut by
    /// <c>tools/art/worm_rig_parts.py</c>): skinned sprites (grid mesh, bones and geodesic weights written through the
    /// sprite data providers, no PSB), the bone hierarchy, the prefab, every clip (<see cref="WormClips"/>), the Animator
    /// Controller and the showcase scene. Re-runnable; overwrites its own outputs only.
    /// Batchmode: <c>-executeMethod RogueStars.WormRig.Editor.WormRigBuilder.BuildCli</c>.
    /// </summary>
    public static class WormRigBuilder
    {
        public const string Dir = "Assets/WormRig";
        public const string PrefabPath = Dir + "/Resources/WormRig/Worm.prefab"; // the game loads Resources "WormRig/Worm"
        public const string ControllerPath = Dir + "/Worm.controller";
        public const string ScenePath = Dir + "/WormRigShowcase.unity";
        public const string ClipDir = Dir + "/Clips";

        [Serializable]
        public class RigPart
        {
            public string name, file;
            public int x0, y0, w, h, order;
            public string[] bones;
        }

        [Serializable]
        public class RigBone
        {
            public string name, parent;
            public float hx, hy, tx, ty;
        }

        /// <summary>A face slot (child sprite of the head bone): every state is a same-size sprite Parts/Face/&lt;slot&gt;_&lt;state&gt;.png.</summary>
        [Serializable]
        public class RigFace
        {
            public string slot;
            public int x0, y0, w, h;
            public string[] states;
        }

        [Serializable]
        public class Rig
        {
            public int masterW, masterH, groundX, groundY, ppu;
            public RigPart[] parts;
            public RigBone[] bones;
            public RigFace[] face;
        }

        /// <summary>Antenna springs (secondary motion): bone, stiffness (1/s²), damping ratio, max added angle (degrees).
        /// Stiff and quick to settle: the antennae only flick a little on launches, landings, hits and snaps.</summary>
        static readonly (string bone, float stiffness, float damping, float maxAngle)[] Springs =
        {
            ("antL1", 1400, 0.5f, 6), ("antL2", 1100, 0.45f, 8),
            ("antR1", 1400, 0.5f, 6), ("antR2", 1100, 0.45f, 8),
        };

        /// <summary>Glow sprites for the cast: parent bone and position in master pixels.</summary>
        static readonly (string name, string bone, float x, float y, float scale)[] Glows =
        {
            ("glowL", "hand_L", 252, 735, 1.5f), ("glowR", "hand_R", 992, 735, 1.5f),
            ("glowAL", "antL2", 477, 72, 1.1f), ("glowAR", "antR2", 845, 98, 1.1f),
            ("glowEL", "head", 614, 345, 0.6f), ("glowER", "head", 777, 368, 0.5f),
        };

        public static Rig LoadRig() =>
            JsonUtility.FromJson<Rig>(File.ReadAllText(Path.Combine(Dir, "worm_rig.json")));

        [MenuItem("Tools/Worm Rig/Build")]
        public static void Build()
        {
            Rig rig = LoadRig();
            foreach (RigPart part in rig.parts)
                RigSprite(rig, part);
            foreach (RigFace face in rig.face)
            foreach (string state in face.states)
            {
                string path = $"{Dir}/Parts/Face/{face.slot}_{state}.png";
                AssetDatabase.ImportAsset(path);
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                ConfigureTexture(ti, rig.ppu);
                ti.SaveAndReimport();
            }
            ImportFx(Dir + "/Fx/shadow.png");
            ImportFx(Dir + "/Fx/glow.png");
            GameObject worm = BuildHierarchy(rig);
            var clips = WormClips.Build(worm.transform);
            AnimatorController controller = BuildController(clips);
            worm.GetComponent<Animator>().runtimeAnimatorController = controller;
            PrefabUtility.SaveAsPrefabAsset(worm, PrefabPath);
            UnityEngine.Object.DestroyImmediate(worm);
            BuildScene();
            AssetDatabase.SaveAssets();
            Debug.Log($"[WormRig] built {rig.parts.Length} skinned sprites, {rig.bones.Length} bones, {clips.Count} clips");
        }

        public static void BuildCli()
        {
            try
            {
                Build();
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        // ------------------------------------------------------------------------------------------------ sprites

        public static void ConfigureTexture(TextureImporter ti, float ppu)
        {
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = ppu;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.maxTextureSize = 2048;
            ti.filterMode = FilterMode.Bilinear;
            ti.wrapMode = TextureWrapMode.Clamp;
            var settings = new TextureImporterSettings();
            ti.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            ti.SetTextureSettings(settings);
        }

        static void ImportFx(string path)
        {
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ConfigureTexture(ti, 400);
            ti.SaveAndReimport();
        }

        static Vector2 Px(RigPart p, float mx, float my) => new Vector2(mx - p.x0, p.y0 + p.h - my);

        static float Angle(RigBone b) => Mathf.Atan2(-(b.ty - b.hy), b.tx - b.hx) * Mathf.Rad2Deg;

        public static void RigSprite(Rig rig, RigPart part)
        {
            string path = $"{Dir}/{part.file}";
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ConfigureTexture(ti, rig.ppu);
            ti.SaveAndReimport();

            var factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider dp = factory.GetSpriteEditorDataProviderFromObject(ti);
            dp.InitSpriteEditorDataProvider();
            SpriteRect[] rects = dp.GetSpriteRects();
            SpriteRect rect = rects[0];
            rect.alignment = SpriteAlignment.Center;
            rect.pivot = new Vector2(0.5f, 0.5f);
            dp.SetSpriteRects(rects);
            GUID guid = rect.spriteID;

            // bones: roots in sprite pixels (rect bottom-left), children relative to their parent bone
            var byName = rig.bones.ToDictionary(b => b.name);
            var spriteBones = new List<SpriteBone>();
            var segments = new List<(Vector2 a, Vector2 b)>();
            foreach (string name in part.bones)
            {
                RigBone b = byName[name];
                Vector2 head = Px(part, b.hx, b.hy), tail = Px(part, b.tx, b.ty);
                float angle = Angle(b);
                int parentId = Array.IndexOf(part.bones, b.parent);
                Vector3 position = head;
                Quaternion rotation = Quaternion.Euler(0, 0, angle);
                if (parentId >= 0)
                {
                    RigBone pb = byName[b.parent];
                    Quaternion parentRot = Quaternion.Euler(0, 0, Angle(pb));
                    position = Quaternion.Inverse(parentRot) * (Vector3)(head - Px(part, pb.hx, pb.hy));
                    rotation = Quaternion.Inverse(parentRot) * rotation;
                }
                spriteBones.Add(new SpriteBone
                {
                    name = name,
                    guid = GUID.Generate().ToString(),
                    parentId = parentId,
                    position = position,
                    rotation = rotation,
                    length = (tail - head).magnitude,
                    color = Color.white,
                });
                segments.Add((head, tail));
            }
            dp.GetDataProvider<ISpriteBoneDataProvider>().SetBones(guid, spriteBones);

            var tex = new Texture2D(2, 2);
            tex.LoadImage(File.ReadAllBytes(path));
            var mesh = WormMesh.Build(tex, part.name == "body" ? 18 : 12, segments);
            UnityEngine.Object.DestroyImmediate(tex);
            ISpriteMeshDataProvider meshProvider = dp.GetDataProvider<ISpriteMeshDataProvider>();
            meshProvider.SetVertices(guid, mesh.vertices);
            meshProvider.SetIndices(guid, mesh.indices);
            meshProvider.SetEdges(guid, mesh.edges);
            dp.Apply();
            ti.SaveAndReimport();
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            Debug.Log($"[WormRig] {part.name}: {mesh.vertices.Length} vertices, {mesh.indices.Length / 3} triangles, " +
                      $"{sprite.GetBones().Length} bones");
        }

        // ------------------------------------------------------------------------------------------------ hierarchy

        /// <summary>Height of the spin pivot (the body's middle) above the ground point, in units.</summary>
        public const float SpinHeight = 1.3f;

        static GameObject BuildHierarchy(Rig rig)
        {
            float ppu = rig.ppu;
            Vector3 W(float mx, float my) => new Vector3((mx - rig.groundX) / ppu, (rig.groundY - my) / ppu, 0);

            var worm = new GameObject("Worm");
            worm.AddComponent<Animator>();

            var shadow = new GameObject("Shadow").AddComponent<SpriteRenderer>();
            shadow.transform.SetParent(worm.transform, false);
            shadow.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Dir + "/Fx/shadow.png");
            shadow.transform.localScale = new Vector3(2.6f, 0.45f, 1);
            shadow.transform.localPosition = new Vector3(0.12f, 0.02f, 0);
            shadow.sortingOrder = -10;

            Transform rigT = new GameObject("Rig").transform;
            rigT.SetParent(worm.transform, false);
            Transform spin = new GameObject("Spin").transform;
            spin.SetParent(rigT, false);
            spin.localPosition = new Vector3(0, SpinHeight, 0);
            Transform baseT = new GameObject("Base").transform;
            baseT.SetParent(spin, false);
            baseT.localPosition = new Vector3(0, -SpinHeight, 0);

            var bones = new Dictionary<string, Transform>();
            foreach (RigBone b in rig.bones)
            {
                var t = new GameObject(b.name).transform;
                t.SetParent(string.IsNullOrEmpty(b.parent) ? baseT : bones[b.parent], false);
                t.position = baseT.TransformPoint(W(b.hx, b.hy));
                t.rotation = Quaternion.Euler(0, 0, Angle(b));
                bones[b.name] = t;
            }

            Transform parts = new GameObject("Parts").transform;
            parts.SetParent(baseT, false);
            foreach (RigPart p in rig.parts.OrderBy(p => p.order))
            {
                var go = new GameObject("part_" + p.name);
                go.transform.SetParent(parts, false);
                go.transform.localPosition = W(p.x0 + p.w / 2f, p.y0 + p.h / 2f);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{Dir}/{p.file}");
                sr.sortingOrder = p.order * 10;
                var skin = go.AddComponent<SpriteSkin>();
                skin.SetRootBone(bones[p.bones[0]]);
                skin.SetBoneTransforms(p.bones.Select(n => bones[n]).ToArray());
                skin.alwaysUpdate = true;
            }

            // face layers on the head bone, above the head sprite; random blinks on the eyes
            int faceOrder = rig.parts.First(p => p.name == "head").order * 10 + 1;
            foreach (RigFace f in rig.face)
            {
                var sr = new GameObject(f.slot).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(bones["head"], false);
                sr.transform.position = baseT.TransformPoint(W(f.x0 + f.w / 2f, f.y0 + f.h / 2f));
                sr.transform.rotation = Quaternion.identity;
                string rest = WormClips.FaceSlots.First(s => s.slot == f.slot).rest;
                sr.sprite = WormClips.FaceSprite(f.slot, rest);
                sr.sortingOrder = faceOrder++;
            }
            var blink = worm.AddComponent<WormBlink>();
            string[] eyes = { "eye_L", "eye_R" };
            blink.eyes = eyes.Select(e => bones["head"].Find(e).GetComponent<SpriteRenderer>()).ToArray();
            blink.open = eyes.Select(e => WormClips.FaceSprite(e, "open")).ToArray();
            blink.half = eyes.Select(e => WormClips.FaceSprite(e, "half")).ToArray();
            blink.closed = eyes.Select(e => WormClips.FaceSprite(e, "closed")).ToArray();

            foreach (var (bone, stiffness, damping, maxAngle) in Springs)
            {
                RigBone b = rig.bones.First(x => x.name == bone);
                var spring = bones[bone].gameObject.AddComponent<WormSpring>();
                spring.stiffness = stiffness;
                spring.damping = damping;
                spring.maxAngle = maxAngle;
                spring.length = new Vector2(b.tx - b.hx, b.ty - b.hy).magnitude / ppu;
            }

            Material additive = GlowMaterial();
            foreach (var g in Glows)
            {
                var sr = new GameObject(g.name).AddComponent<SpriteRenderer>();
                sr.transform.SetParent(bones[g.bone], false);
                sr.transform.position = baseT.TransformPoint(W(g.x, g.y));
                sr.transform.localScale = Vector3.one * g.scale;
                sr.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Dir + "/Fx/glow.png");
                sr.sharedMaterial = additive;
                sr.color = new Color(0.55f, 0.95f, 1f, 0); // cyan reads as magic against the pink
                sr.sortingOrder = 200;
            }
            return worm;
        }

        static Material GlowMaterial()
        {
            string path = Dir + "/Fx/GlowAdditive.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) return mat;
            mat = new Material(Shader.Find("Legacy Shaders/Particles/Additive"));
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        // ------------------------------------------------------------------------------------------------ animator

        static AnimatorController BuildController(List<AnimationClip> clips)
        {
            AssetDatabase.DeleteAsset(ControllerPath);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorState idle = null;
            var states = new Dictionary<string, AnimatorState>();
            foreach (AnimationClip clip in clips)
            {
                AnimatorState s = sm.AddState(clip.name);
                s.motion = clip;
                states[clip.name] = s;
                if (clip.name == "idle") idle = s;
            }
            sm.defaultState = idle;
            foreach (AnimationClip clip in clips)
            {
                if (clip.name == "idle") continue;
                controller.AddParameter(clip.name, AnimatorControllerParameterType.Trigger);
                AnimatorStateTransition any = sm.AddAnyStateTransition(states[clip.name]);
                any.AddCondition(AnimatorConditionMode.If, 0, clip.name);
                any.duration = 0.06f;
                any.hasFixedDuration = true;
                any.canTransitionToSelf = true;
                if (clip.isLooping) continue;
                AnimatorStateTransition back = states[clip.name].AddTransition(idle);
                back.hasExitTime = true;
                back.exitTime = 1f;
                back.duration = 0.1f;
                back.hasFixedDuration = true;
            }
            return controller;
        }

        // ------------------------------------------------------------------------------------------------ scene

        static void BuildScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = new GameObject("Main Camera").AddComponent<Camera>();
            cam.tag = "MainCamera";
            cam.orthographic = true;
            cam.orthographicSize = 2.6f;
            cam.transform.position = new Vector3(0.3f, 2.0f, -10);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = BackgroundColor;
            var worm = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
            worm.AddComponent<WormShowcase>();
            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        public static readonly Color BackgroundColor = new Color32(0x1d, 0x26, 0x3b, 0xff);
    }
}
