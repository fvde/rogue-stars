using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.U2D;

namespace RogueStars.WormRig.Editor
{
    /// <summary>
    /// Builds a <see cref="WormHeroSkin"/> per hero from <c>Assets/WormRig/Heroes/costumes.json</c> and the costume layers
    /// next to it (<c>Heroes/&lt;id&gt;/*.png</c>, imported by <c>tools/art/worm_hero_costumes.py</c>): each layer keeps its
    /// delivered pixels and gets its fit on the rig as data — centre (rig master px), scale (the sprite's pixels per unit),
    /// rotation, sorting order and how it rides the rig (rigid on a bone, skinned on the body bones with the base parts'
    /// mesh and weight pipeline, a spring-hung cape, a floating prop). Assets go to
    /// <c>Resources/WormRig/Heroes/&lt;id&gt;.asset</c> (the game loads them with <see cref="WormHeroSkin.Load"/>).
    /// <c>CaptureCli</c> renders clips of costumed worms for review (batchmode without -nographics):
    /// <c>WORMRIG_HEROES</c> = hero ids or "base" (comma separated, default all), <c>WORMRIG_CLIPS</c>, <c>WORMRIG_SHOTS_DIR</c>.
    /// </summary>
    public static class WormHeroSkins
    {
        public const string HeroDir = WormRigBuilder.Dir + "/Heroes";
        public const string AssetDir = WormRigBuilder.Dir + "/Resources/" + WormHeroSkin.ResourceDir;

        [Serializable]
        public class CostumeLayer
        {
            public string name, file, kind, bone, weights;
            public string[] bones;
            public float x, y, scale = 1, rot;
            public int order;
            public float stiffness = 260, damping = 0.35f, maxAngle = 10;
            public float bob, period = 2;
        }

        [Serializable]
        public class Costume
        {
            public string hero;
            public CostumeLayer[] layers;
            public CostumeArm[] arms;
        }

        /// <summary>A hero's arm rest pose from its sleeve as drawn: the axis angle (degrees, counter-clockwise from +x, y up)
        /// and length (master px) from the shoulder (the upper bone's head) to the cuff end, where the hand sits.</summary>
        [Serializable]
        public class CostumeArm
        {
            public string side;
            public float angle, length;
        }

        [Serializable]
        class CostumeFile
        {
            public Costume[] heroes;
        }

        public static string AssetPath(string heroId) => $"{AssetDir}/{heroId}.asset";

        public static Costume[] LoadCostumes() =>
            JsonUtility.FromJson<CostumeFile>(File.ReadAllText(Path.Combine(HeroDir, "costumes.json"))).heroes;

        [MenuItem("Tools/Worm Rig/Build Hero Skins")]
        public static void BuildAll()
        {
            BaseMeshes.Clear();
            Directory.CreateDirectory(AssetDir);
            AssetDatabase.Refresh();
            foreach (Costume c in LoadCostumes()) Build(c);
            AssetDatabase.SaveAssets();
        }

        public static WormHeroSkin Build(Costume costume)
        {
            WormRigBuilder.Rig rig = WormRigBuilder.LoadRig();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(WormRigBuilder.PrefabPath);
            GameObject worm = UnityEngine.Object.Instantiate(prefab);
            try
            {
                var all = new Dictionary<string, Transform>();
                foreach (Transform t in worm.GetComponentsInChildren<Transform>(true))
                    if (!all.ContainsKey(t.name)) all[t.name] = t;
                Transform baseT = all["Base"], parts = all["Parts"];
                Vector3 World(float mx, float my) =>
                    baseT.TransformPoint(new Vector3((mx - rig.groundX) / rig.ppu, (rig.groundY - my) / rig.ppu, 0));

                var skin = ScriptableObject.CreateInstance<WormHeroSkin>();
                skin.heroId = costume.hero;
                skin.hideAntennae = costume.layers.Any(l => l.bone == "head"); // headwear: no antennae
                // the hero's arm rest pose first: rigid pieces on the arm bones are placed against it
                skin.arms = (costume.arms ?? new CostumeArm[0]).Select(a =>
                {
                    Transform upper = all["upper_" + a.side], fore = all["fore_" + a.side], hand = all["hand_" + a.side];
                    var rest = new WormHeroSkin.ArmRest
                    {
                        side = a.side, baseUpper = upper.localEulerAngles.z, baseFore = fore.localEulerAngles.z,
                        upperRest = (Quaternion.Inverse(upper.parent.rotation) * Quaternion.Euler(0, 0, a.angle)).eulerAngles.z,
                        foreRest = 0, upperLength = a.length / 2 / rig.ppu, foreLength = a.length / 2 / rig.ppu,
                    };
                    upper.localRotation = Quaternion.Euler(0, 0, rest.upperRest);
                    fore.localRotation = Quaternion.Euler(0, 0, rest.foreRest);
                    fore.localPosition = new Vector3(rest.upperLength, 0, fore.localPosition.z);
                    hand.localPosition = new Vector3(rest.foreLength, 0, hand.localPosition.z);
                    return rest;
                }).ToArray();
                skin.layers = costume.layers.Select(l =>
                {
                    var kind = (WormHeroSkin.Kind)Enum.Parse(typeof(WormHeroSkin.Kind), l.kind, true);
                    if (kind == WormHeroSkin.Kind.Reorder)
                        return new WormHeroSkin.Layer { name = l.name, kind = kind, sortingOrder = l.order };
                    string path = $"{HeroDir}/{costume.hero}/{l.file}";
                    if (kind == WormHeroSkin.Kind.Replace && string.IsNullOrEmpty(l.file))
                        return new WormHeroSkin.Layer { name = l.name, kind = kind }; // the base part is switched off
                    if (kind == WormHeroSkin.Kind.Replace)
                    {
                        // the base part's own canvas, bones and weights; only its pixels under the garment are hidden
                        WormRigBuilder.RigPart p = rig.parts.First(x => x.name == l.name);
                        var same = new CostumeLayer
                        {
                            name = l.name, file = l.file, bones = p.bones, weights = p.name, x = p.x0 + p.w / 2f,
                            y = p.y0 + p.h / 2f, scale = 1,
                        };
                        return new WormHeroSkin.Layer { name = l.name, kind = kind, sprite = SkinnedSprite(rig, path, same) };
                    }
                    Sprite sprite = kind == WormHeroSkin.Kind.Skinned ? SkinnedSprite(rig, path, l) : PlainSprite(rig, path, l);
                    var layer = new WormHeroSkin.Layer
                    {
                        name = l.name, sprite = sprite, kind = kind, bone = l.bone, bones = l.bones, sortingOrder = l.order,
                    };
                    Vector3 centre = World(l.x, l.y);
                    Quaternion rot = Quaternion.Euler(0, 0, l.rot);
                    if (kind == WormHeroSkin.Kind.Skinned)
                    {
                        layer.localPosition = parts.InverseTransformPoint(centre);
                        layer.localRotation = l.rot;
                        return layer;
                    }
                    Transform parent = all[l.bone];
                    Vector3 holderPos = centre;
                    Quaternion holderRot = rot;
                    if (kind == WormHeroSkin.Kind.Spring)
                    {
                        // the hinge: the piece's top centre, its x axis hanging straight down through the piece's centre
                        float half = sprite.rect.height * l.scale / 2 / rig.ppu;
                        holderPos = centre + rot * Vector3.up * half;
                        holderRot = Quaternion.Euler(0, 0, -90);
                        layer.springLength = half;
                        layer.stiffness = l.stiffness;
                        layer.damping = l.damping;
                        layer.maxAngle = l.maxAngle;
                    }
                    if (kind == WormHeroSkin.Kind.Float)
                    {
                        layer.bob = l.bob / rig.ppu;
                        layer.period = l.period;
                    }
                    layer.localPosition = parent.InverseTransformPoint(holderPos);
                    Quaternion localHolder = Quaternion.Inverse(parent.rotation) * holderRot;
                    layer.localRotation = localHolder.eulerAngles.z;
                    layer.spriteOffset = Quaternion.Inverse(holderRot) * (centre - holderPos);
                    layer.spriteRotation = (Quaternion.Inverse(holderRot) * rot).eulerAngles.z;
                    return layer;
                }).ToArray();

                string assetPath = AssetPath(costume.hero);
                var existing = AssetDatabase.LoadAssetAtPath<WormHeroSkin>(assetPath);
                if (existing != null)
                {
                    EditorUtility.CopySerialized(skin, existing);
                    EditorUtility.SetDirty(existing);
                    UnityEngine.Object.DestroyImmediate(skin);
                    skin = existing;
                }
                else
                {
                    AssetDatabase.CreateAsset(skin, assetPath);
                }
                Debug.Log($"[WormRig] hero costume {costume.hero}: {skin.layers.Length} layers");
                return skin;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(worm);
            }
        }

        /// <summary>The delivered pixels at <paramref name="l"/>.scale master px each: pixels per unit = rig ppu / scale.</summary>
        static TextureImporter Import(WormRigBuilder.Rig rig, string path, CostumeLayer l)
        {
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            WormRigBuilder.ConfigureTexture(ti, rig.ppu / l.scale);
            ti.SaveAndReimport();
            return ti;
        }

        static Sprite PlainSprite(WormRigBuilder.Rig rig, string path, CostumeLayer l)
        {
            Import(rig, path, l);
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>A skinned sprite on the body bones: the rig's bones mapped into the piece's own pixels (inverse of its
        /// placement), grid mesh and geodesic weights as for the base parts (<see cref="WormMesh"/>).</summary>
        static Sprite SkinnedSprite(WormRigBuilder.Rig rig, string path, CostumeLayer l)
        {
            TextureImporter ti = Import(rig, path, l);
            var tex = new Texture2D(2, 2);
            tex.LoadImage(File.ReadAllBytes(path));
            int w = tex.width, h = tex.height;
            float rad = -l.rot * Mathf.Deg2Rad, cos = Mathf.Cos(rad), sin = Mathf.Sin(rad);
            // master px (y down) → sprite px (origin bottom-left, y up)
            Vector2 Px(float mx, float my)
            {
                float dx = mx - l.x, dy = l.y - my;
                return new Vector2((dx * cos - dy * sin) / l.scale + w / 2f, (dx * sin + dy * cos) / l.scale + h / 2f);
            }
            float Angle(WormRigBuilder.RigBone b) => Mathf.Atan2(-(b.ty - b.hy), b.tx - b.hx) * Mathf.Rad2Deg - l.rot;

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

            var byName = rig.bones.ToDictionary(b => b.name);
            var spriteBones = new List<SpriteBone>();
            var segments = new List<(Vector2 a, Vector2 b)>();
            foreach (string name in l.bones)
            {
                WormRigBuilder.RigBone b = byName[name];
                Vector2 head = Px(b.hx, b.hy), tail = Px(b.tx, b.ty);
                int parentId = Array.IndexOf(l.bones, b.parent);
                Vector3 position = head;
                Quaternion rotation = Quaternion.Euler(0, 0, Angle(b));
                if (parentId >= 0)
                {
                    WormRigBuilder.RigBone pb = byName[b.parent];
                    Quaternion parentRot = Quaternion.Euler(0, 0, Angle(pb));
                    position = Quaternion.Inverse(parentRot) * (Vector3)(head - Px(pb.hx, pb.hy));
                    rotation = Quaternion.Inverse(parentRot) * rotation;
                }
                spriteBones.Add(new SpriteBone
                {
                    name = name, guid = GUID.Generate().ToString(), parentId = parentId, position = position,
                    rotation = rotation, length = (tail - head).magnitude, color = Color.white,
                });
                segments.Add((head, tail));
            }
            dp.GetDataProvider<ISpriteBoneDataProvider>().SetBones(guid, spriteBones);

            var mesh = WormMesh.Build(tex, l.scale < 1.5f ? 18 : 8, segments);
            UnityEngine.Object.DestroyImmediate(tex);
            if (!string.IsNullOrEmpty(l.weights))
            {
                // the piece moves exactly like the base part under it: its skin weights are sampled from that part's mesh
                Vector2 Master(Vector2 px)
                {
                    float dx = (px.x - w / 2f) * l.scale, dy = (px.y - h / 2f) * l.scale;
                    float r = l.rot * Mathf.Deg2Rad;
                    return new Vector2(l.x + dx * Mathf.Cos(r) - dy * Mathf.Sin(r), l.y - (dx * Mathf.Sin(r) + dy * Mathf.Cos(r)));
                }
                BaseMesh source = LoadBaseMesh(rig, l.weights);
                int[] map = source.bones.Select(b => Array.IndexOf(l.bones, b)).ToArray();
                var dominant = new int[l.bones.Length];
                for (int i = 0; i < mesh.vertices.Length; i++)
                {
                    mesh.vertices[i].boneWeight = source.Sample(Master(mesh.vertices[i].position), map);
                    dominant[mesh.vertices[i].boneWeight.boneIndex0]++;
                }
                Debug.Log($"[WormRig] {path}: weights from {l.weights}, vertices per main bone " +
                          string.Join(" ", l.bones.Select((b, i) => $"{b}={dominant[i]}")) +
                          $" (source mesh {source.pos.Length} vertices, {source.tris.Length / 3} triangles)");
            }
            ISpriteMeshDataProvider meshProvider = dp.GetDataProvider<ISpriteMeshDataProvider>();
            meshProvider.SetVertices(guid, mesh.vertices);
            meshProvider.SetIndices(guid, mesh.indices);
            meshProvider.SetEdges(guid, mesh.edges);
            dp.Apply();
            ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        /// <summary>A base part's skinned mesh in rig master px (y down): vertices, triangles, weights.</summary>
        sealed class BaseMesh
        {
            public string[] bones;
            public Vector2[] pos;
            public BoneWeight[] weights;
            public int[] tris;

            /// <summary>Weights at master point <paramref name="p"/> (barycentric in the containing triangle, else the
            /// nearest vertex), bone indices remapped to the piece's bones.</summary>
            public BoneWeight Sample(Vector2 p, int[] map)
            {
                var acc = new Dictionary<int, float>();
                void One(int idx, float wgt, float f)
                {
                    if (wgt <= 0 || idx < 0 || idx >= map.Length || map[idx] < 0) return;
                    acc.TryGetValue(map[idx], out float cur);
                    acc[map[idx]] = cur + wgt * f;
                }
                void Add(BoneWeight bw, float f)
                {
                    One(bw.boneIndex0, bw.weight0, f); One(bw.boneIndex1, bw.weight1, f);
                    One(bw.boneIndex2, bw.weight2, f); One(bw.boneIndex3, bw.weight3, f);
                }
                bool found = false;
                for (int t = 0; t < tris.Length && !found; t += 3)
                {
                    Vector2 a = pos[tris[t]], b = pos[tris[t + 1]], c = pos[tris[t + 2]];
                    float d = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y);
                    if (Mathf.Abs(d) < 1e-6f) continue;
                    float u = ((b.y - c.y) * (p.x - c.x) + (c.x - b.x) * (p.y - c.y)) / d;
                    float v = ((c.y - a.y) * (p.x - c.x) + (a.x - c.x) * (p.y - c.y)) / d;
                    float q = 1 - u - v;
                    if (u < -1e-4f || v < -1e-4f || q < -1e-4f) continue;
                    Add(weights[tris[t]], u); Add(weights[tris[t + 1]], v); Add(weights[tris[t + 2]], q);
                    found = true;
                }
                if (!found)
                {
                    int best = 0;
                    float bd = float.MaxValue;
                    for (int i = 0; i < pos.Length; i++)
                    {
                        float dd = (pos[i] - p).sqrMagnitude;
                        if (dd < bd) { bd = dd; best = i; }
                    }
                    Add(weights[best], 1);
                }
                var top = acc.OrderByDescending(kv => kv.Value).Take(4).ToArray();
                float sum = Mathf.Max(1e-6f, top.Sum(kv => kv.Value));
                var o = new BoneWeight();
                if (top.Length > 0) { o.boneIndex0 = top[0].Key; o.weight0 = top[0].Value / sum; }
                if (top.Length > 1) { o.boneIndex1 = top[1].Key; o.weight1 = top[1].Value / sum; }
                if (top.Length > 2) { o.boneIndex2 = top[2].Key; o.weight2 = top[2].Value / sum; }
                if (top.Length > 3) { o.boneIndex3 = top[3].Key; o.weight3 = top[3].Value / sum; }
                return o;
            }
        }

        static readonly Dictionary<string, BaseMesh> BaseMeshes = new Dictionary<string, BaseMesh>();

        /// <summary>The base part's mesh as <see cref="WormRigBuilder"/> wrote it (sprite px → master px).</summary>
        static BaseMesh LoadBaseMesh(WormRigBuilder.Rig rig, string partName)
        {
            if (BaseMeshes.TryGetValue(partName, out BaseMesh cached)) return cached;
            WormRigBuilder.RigPart p = rig.parts.First(x => x.name == partName);
            var ti = (TextureImporter)AssetImporter.GetAtPath($"{WormRigBuilder.Dir}/{p.file}");
            var factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider dp = factory.GetSpriteEditorDataProviderFromObject(ti);
            dp.InitSpriteEditorDataProvider();
            GUID guid = dp.GetSpriteRects()[0].spriteID;
            var meshProvider = dp.GetDataProvider<ISpriteMeshDataProvider>();
            Vertex2DMetaData[] verts = meshProvider.GetVertices(guid);
            var mesh = new BaseMesh
            {
                bones = p.bones,
                pos = verts.Select(v => new Vector2(p.x0 + v.position.x, p.y0 + p.h - v.position.y)).ToArray(),
                weights = verts.Select(v => v.boneWeight).ToArray(),
                tris = meshProvider.GetIndices(guid),
            };
            if (mesh.pos.Length == 0) throw new InvalidOperationException($"base part {partName} has no mesh: run the rig build first");
            return BaseMeshes[partName] = mesh;
        }

        public static void BuildCli() => Cli(BuildAll);

        public static void CaptureCli() => Cli(() =>
        {
            BuildAll();
            string dir = Environment.GetEnvironmentVariable("WORMRIG_SHOTS_DIR");
            if (string.IsNullOrEmpty(dir)) dir = Path.GetFullPath("Screenshots/wormheroes");
            string ids = Environment.GetEnvironmentVariable("WORMRIG_HEROES");
            string[] heroes = string.IsNullOrEmpty(ids)
                ? new[] { "base" }.Concat(LoadCostumes().Select(c => c.hero)).ToArray()
                : ids.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            string clips = Environment.GetEnvironmentVariable("WORMRIG_CLIPS");
            string[] only = string.IsNullOrEmpty(clips) ? null : clips.Split(',');
            foreach (string id in heroes)
            {
                WormHeroSkin skin = id == "base" ? null : AssetDatabase.LoadAssetAtPath<WormHeroSkin>(AssetPath(id));
                if (id != "base" && skin == null) throw new FileNotFoundException("no hero costume " + id);
                WormRigCapture.Capture(Path.Combine(dir, id), w => skin?.Apply(w), only);
            }
        });

        static void Cli(Action run)
        {
            try
            {
                run();
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }
    }
}
