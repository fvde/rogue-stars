using System;
using System.Collections.Generic;
using RogueStars.Client.App;
using RogueStars.Client.UiKit;
using RogueStars.Client.World.Anim;
using RogueStars.Rules.Content;
using RogueStars.Rules.Core;
using RogueStars.Rules.Systems;
using UnityEngine;

namespace RogueStars.Client.World
{
    /// <summary>Drives a <see cref="CityWorld"/> every frame while its root is active (the screen hides it when covered).</summary>
    public sealed class CityWorldDriver : MonoBehaviour
    {
        public CityWorld World;
        private void Update() { if (World != null && !World.Disposed) World.Tick(Mathf.Min(0.1f, Time.unscaledDeltaTime)); }
        // the planet's mirrors follow everything the diorama and the screen did this frame
        private void LateUpdate() { if (World != null && !World.Disposed) World.PlanetPass(); }
    }

    /// <summary>
    /// The City diorama (City design §8): built like <see cref="WorldBoard"/> — SpriteRenderers on the City's 2 : 1 iso grid (<see cref="CityIso.Cell"/>,
    /// painter's order <see cref="Iso.Order"/>), its own layer far from the scene origin, an orthographic camera rendering into a
    /// RenderTexture shown under the uGUI HUD. Map cell (x, y) of the rules' 20×20 grid sits at iso (H−1−y, W−1−x): the map's top
    /// row is the back-left edge, its first column the back-right edge. The land, streets and contact shadows are ONE baked
    /// texture (<see cref="CityTerrain"/>); buildings, the plaza's fire and saucer, features, lamps, walkers and FX are pooled
    /// sprites within <see cref="SpriteBudget"/>. Walkers and FX stop while the screen is hidden (its root goes inactive).
    /// </summary>
    public sealed partial class CityWorld
    {
        /// <summary>The City's render layer: its planet (camera, sun, every object).</summary>
        public const int Layer = 26;
        /// <summary>Zoom stops (view width in world units): overview and edit (one step in); pinches stay within Min..Max. Owner 2026-11-29: the overview was too far away (was 12.5 / 9 / 6 / 24).</summary>
        public const float OverviewWidth = 9f, EditWidth = 6.5f, MinWidth = 4.5f, MaxWidth = 20f;
        /// <summary>A guard against runaway sprite counts, not a device limit (owner 2026-12-05: "raise it a lot"; was 180 from the flat 2D diorama).</summary>
        public const int SpriteBudget = 600;
        public const int MaxLamps = 10, MaxFx = 36;
        public const float WalkerHeight = 1.05f; // owner 2026-12-05: "aliens larger" (was 0.74)

        private sealed class BuildingView
        {
            public string Uid;
            public GameObject Go;
            public SpriteRenderer Body, Scaffold, Glow;
            /// <summary>Its 3D foundation block on the planet (<see cref="Foundation"/>), rebuilt when its footprint moves.</summary>
            public GameObject Base;
            /// <summary>The building's shader look (sway, glow pulse, smoke...), applied once it is built.</summary>
            public PropFxRef Fx;
            public Sprite Sprite;
            public Vector2 Foot;
            public float Height;
            public int Order;
            public RectInt Rect;
            public bool Active, Built;
            public float Flash;
            public float Bounce;
        }

        private sealed class WalkerView
        {
            public GameObject Go;
            public SpriteRenderer Body, Carry, Hat;
            public string Alien, Goods;
            public Vector2 LastScreen;
            public bool Left;
            /// <summary>The walker's code animation: Move while walking, Idle otherwise, Celebrate on a cheer.</summary>
            public WorldCreature Anim;
            public WalkerState LastState = WalkerState.Waiting;
        }

        private sealed class Fx
        {
            public SpriteRenderer Sr;
            public Vector2 P, V;
            public float T, Life, S0, S1, Gravity, Delay, Spin;
            public Color C;
        }

        private static int _instances;
        public readonly GameObject Root;
        public readonly Camera Cam;
        public RenderTexture Target { get; private set; }
        public float Width { get; private set; } = OverviewWidth;
        public bool Disposed { get; private set; }
        public readonly WalkerSim Sim = new WalkerSim(17);
        public readonly CityRoutes Routes = new CityRoutes();
        /// <summary>World rect of the land and its patches (the camera's pan bounds).</summary>
        public Rect LandBounds { get; private set; }
        public int TerrainBakes { get; private set; }
        public float Darkness { get; private set; }

        private readonly Transform _content;
        private readonly int _gw, _gh;
        private readonly ContentDb _c;
        private SpriteRenderer _fire, _fireGlow, _drill, _ghostBody;
        /// <summary>Sorting order of the campfire's ground decals: above the terrain and the edit grid, under the edit marks and everything standing.</summary>
        public const int PlazaOrder = -29985;
        private Texture2D _terrainTex, _gridTex, _kinds2Tex;
        private string _terrainKey;
        private readonly Dictionary<string, BuildingView> _buildings = new Dictionary<string, BuildingView>();
        private readonly List<SpriteRenderer> _features = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> _lamps = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> _lampGlows = new List<SpriteRenderer>();
        private readonly Dictionary<int, WalkerView> _walkers = new Dictionary<int, WalkerView>();
        private readonly Stack<WalkerView> _walkerPool = new Stack<WalkerView>();
        private readonly List<Fx> _fx = new List<Fx>();
        private readonly Stack<SpriteRenderer> _fxPool = new Stack<SpriteRenderer>();
        private readonly List<SpriteRenderer> _marks = new List<SpriteRenderer>();
        private int _marksUsed;
        private readonly Dictionary<string, BuildingView> _last = new Dictionary<string, BuildingView>();
        private bool _firstWalkerSync = true;
        private float _sparkClock, _dustClock, _fireClock;
        private Vector2 _drillFrom, _drillTo, _drillAt;
        private float _drillT = 1;
        private bool _drillHome;
        private readonly List<int> _flashCells = new List<int>();
        private float _flashLeft;
        private bool _edit;
        /// <summary>Alien generations seen (a bred child walks out of the pen with an eggshell hat).</summary>
        private readonly Dictionary<string, int> _generation = new Dictionary<string, int>();
        private Vector2 _lastFire;

        public CityWorld(ContentDb content)
        {
            _c = content;
            _gw = content.CityTuning.GridWidth;
            _gh = content.CityTuning.GridHeight;
            int n = _instances++;
            Root = new GameObject("CityWorld") { layer = Layer };
            Root.transform.position = new Vector3(-9000 - (n % 8) * 3000, -9000, 0);
            Root.AddComponent<CityWorldDriver>().World = this;
            var camGo = new GameObject("CityCamera") { layer = Layer };
            camGo.transform.SetParent(Root.transform, false);
            camGo.transform.localPosition = new Vector3(0, 0, -50);
            Cam = camGo.AddComponent<Camera>();
            Cam.cullingMask = 1 << Layer;
            Cam.clearFlags = CameraClearFlags.SolidColor;
            Cam.backgroundColor = new Color32(0x24, 0x1C, 0x3E, 255);
            Cam.nearClipPlane = 0.1f;
            Cam.farClipPlane = 200;
            Cam.depth = -49;
            Cam.allowHDR = false;
            Cam.allowMSAA = false;
            Cam.enabled = Application.isPlaying && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
            // the City lives on its planet (CityPlanet): every object is made there, nothing flat is drawn
            BuildPlanet();
            _content = _planetRoot.transform;
            Sim.Delivered += OnDelivered;
            Sim.Social += OnSocial;
            Sim.PairDistance = 0.5f;
            // planned get-togethers on the plaza (owner 2026-12-05: "social events between aliens"): a story at the fire, chats,
            // dances and high fives on the plaza
            Sim.GatherEvery = 14;
            Sim.GatherSpot = kind =>
            {
                var t = _c.CityTuning;
                if (WalkerSim.GatherKinds[kind] == "story") return new Vector2(t.FireX, t.FireY);
                float a = Sim.Random01() * Mathf.PI * 2;
                return new Vector2(t.FireX + Mathf.Cos(a) * 1.9f, t.FireY + Mathf.Sin(a) * 1.9f);
            };
            Sim.Gathered += OnGathered;
        }

        // ---- projection ----------------------------------------------------------------------------------------------------

        /// <summary>World (board-local) position of map point (x, y) on the ground (the City's own 2 : 1 <see cref="CityIso"/>).</summary>
        public Vector2 Pos(float x, float y) => CityIso.Cell((_gh - 1) - y, (_gw - 1) - x) * Spread;

        /// <summary>
        /// The city's cells lie this much further apart than the art's iso step (owner 2026-12-05: "buildings overlap massively,
        /// give city tiles generally a bit of space between them"): the land, streets and paths spread with them, the buildings
        /// keep their size (fitted to the art's footprint, <see cref="CityIso.FootprintWidth"/>), so a gap opens round each.
        /// </summary>
        public const float Spread = 1.3f;

        /// <summary>Painter's order of something standing on map point (x, y).</summary>
        public int Order(float x, float y) => Iso.Order((_gh - 1) - y, (_gw - 1) - x);

        /// <summary>The map point under a world (board-local) position (inverse of <see cref="Pos"/>).</summary>
        public Vector2 ToGrid(Vector2 local)
        {
            var g = CityIso.Grid(local / Spread);
            return new Vector2((_gw - 1) - g.y, (_gh - 1) - g.x);
        }

        public static Vector2Int CellOf(Vector2 grid) => new Vector2Int(Mathf.FloorToInt(grid.x + 0.5f), Mathf.FloorToInt(grid.y + 0.5f));

        /// <summary>World position of a footprint's centre.</summary>
        public Vector2 FootprintCentre(int x, int y, int w, int h) => Pos(x + (w - 1) / 2f, y + (h - 1) / 2f);

        // ---- camera ---------------------------------------------------------------------------------------------------------

        public RenderTexture EnsureTarget(int w, int h)
        {
            float fit = Mathf.Min(1, Mathf.Min(2048f / Mathf.Max(1, w), 4096f / Mathf.Max(1, h)));
            w = Mathf.Max(64, Mathf.RoundToInt(w * fit));
            h = Mathf.Max(64, Mathf.RoundToInt(h * fit));
            if (Target == null || Target.width != w || Target.height != h)
            {
                if (Target != null) { Cam.targetTexture = null; Target.Release(); UnityEngine.Object.DestroyImmediate(Target); }
                Target = new RenderTexture(w, h, 16, RenderTextureFormat.ARGB32) { name = "CityRT", antiAliasing = 1 };
                Target.Create();
                Cam.targetTexture = Target;
            }
            Cam.aspect = (float)w / h;
            ApplyWidth();
            return Target;
        }

        private void ApplyWidth() => PlaceCamera();

        /// <summary>The view's height (map units) at its centre: the width over the screen's aspect.</summary>
        public float ViewHeight => Width / Mathf.Max(0.1f, Cam.aspect);
        /// <summary>The map point the camera looks at.</summary>
        public Vector2 CameraCentre => _viewCentre;

        public void SetView(Vector2 centre, float width)
        {
            _viewCentre = centre;
            Width = Mathf.Clamp(width, MinWidth, MaxWidth);
            PlaceCamera();
        }

        /// <summary>A centre clamped to the land's bounds.</summary>
        public Vector2 ClampCentre(Vector2 c)
        {
            var b = LandBounds;
            if (b.width <= 0) return c;
            return new Vector2(Mathf.Clamp(c.x, b.xMin, b.xMax), Mathf.Clamp(c.y, b.yMin, b.yMax));
        }

        /// <summary>A world point in an overlay of <paramref name="size"/> anchored like the view (top-left origin, y down).</summary>
        public Vector2 ToOverlay(Vector2 local, Vector2 size)
        {
            return PlanetToOverlay(local, size);
        }

        /// <summary>The world point under an overlay point (the <see cref="ToOverlay"/> convention: top-left origin, y negative downward).</summary>
        public Vector2 FromOverlay(Vector2 px, Vector2 size)
        {
            return PlanetFromOverlay(px, size);
        }

        // ---- sync with the state --------------------------------------------------------------------------------------------

        /// <summary>Brings the diorama in line with the state (re-bakes the land only when the layout changed).</summary>
        public void Sync(GameState s, ContentDb c, long nowMs, bool edit)
        {
            _edit = edit;
            Routes.Ensure(s, c);
            var g = Routes.Grid;
            BakeIfChanged(s, c, g);
            SyncPlaza(c);
            SyncFeatures(s, c, g);
            SyncBuildings(s, c, g);
            RedrawFootprintOutlines();
            SyncLamps(s, c);
            SyncDrill(s, c);
            SyncWalkers(s, c);
            SetTime(nowMs);
            UpdateWalkers();
        }

        /// <summary>Cell kinds for the painter.</summary>
        public static CityTerrain.CellKind[] Kinds(GameState s, ContentDb c, CityGrid g)
        {
            int w = g.W, h = g.H;
            var kinds = new CityTerrain.CellKind[w * h];
            var patchOf = new Dictionary<int, CityPatchDef>();
            foreach (var p in c.CityPatches) foreach (var cell in p.Cells) patchOf[cell] = p;
            for (int i = 0; i < kinds.Length; i++)
            {
                if (g.Land[i])
                {
                    kinds[i] = g.Plaza[i] ? CityTerrain.CellKind.Plaza : g.Street[i] ? CityTerrain.CellKind.Street : CityTerrain.CellKind.Land;
                    continue;
                }
                if (patchOf.TryGetValue(i, out var patch))
                    kinds[i] = CitySystem.DigBlockReason(s, c, patch.Id) == null ? CityTerrain.CellKind.RubbleOpen : CityTerrain.CellKind.Rubble;
            }
            foreach (var id in s.City.DugPatches)
            {
                var p = c.CityPatch(id);
                if (p == null) continue;
                foreach (var f in p.Features) if (f.Kind == "spring") kinds[f.Y * w + f.X] = CityTerrain.CellKind.Spring;
            }
            return kinds;
        }

        private void BakeIfChanged(GameState s, ContentDb c, CityGrid g)
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(string.Join(",", s.City.DugPatches)).Append('|').Append(s.City.DigPatchId).Append('|').Append(s.City.FreeDigs).Append('|');
            var streets = new List<int>(s.City.Streets);
            streets.Sort();
            foreach (var st in streets) sb.Append(st).Append(',');
            sb.Append('|');
            foreach (var it in g.Items) sb.Append(it.X).Append(':').Append(it.Y).Append(':').Append(it.W).Append(':').Append(it.H).Append(';');
            // diggable patches change with the wallet only through the block reason (touching land / a dig running)
            string key = sb.ToString();
            if (key == _terrainKey) return;
            _terrainKey = key;
            TerrainBakes++;
            var kinds = Kinds(s, c, g);
            var shadows = new List<RectInt>(); // none painted: the buildings throw real shadows on the planet
            var bounds = CityTerrain.Bounds(kinds, g.W, g.H, Pos);
            LandBounds = Rect.MinMaxRect(bounds.xMin + 1.5f, bounds.yMin + 1f, bounds.xMax - 1.5f, bounds.yMax - 1f);
            // the raw planet's rocks and crystals around your land (the home city art pack), never on it (a cell's margin)
            SyncScenery(bounds, p =>
            {
                var gp = ToGrid(p);
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        var cell = CityWorld.CellOf(gp + new Vector2(dx * 0.6f, dy * 0.6f));
                        if (cell.x < 0 || cell.y < 0 || cell.x >= g.W || cell.y >= g.H) continue;
                        var k = kinds[cell.y * g.W + cell.x];
                        if (k == CityTerrain.CellKind.Land || k == CityTerrain.CellKind.Street || k == CityTerrain.CellKind.Plaza || k == CityTerrain.CellKind.Spring) return true;
                    }
                return false;
            }, key);
            CityCanvas cv;
            if (TexturedLand)
            {
                // the home city art pack: kind maps the CityLand shader turns into the pack's textures
                CityTerrain.PaintKinds(kinds, g.W, g.H, Pos, bounds, out cv, out var kinds2);
                _terrainTex = cv.ToTexture("CityKinds", _terrainTex, true);
                _kinds2Tex = kinds2.ToTexture("CityKinds2", _kinds2Tex, true);
            }
            else
            {
                CityTerrain.Walls = false; // the map lies flat on the planet: no iso walls
                cv = CityTerrain.Paint(kinds, g.W, g.H, Pos, shadows, bounds);
                CityTerrain.Walls = true;
                _terrainTex = cv.ToTexture("CityTerrain", _terrainTex);
            }

            var gv = CityTerrain.Grid(kinds, g.W, g.H, Pos, bounds);
            _gridTex = gv.ToTexture("CityGrid", _gridTex);
            // the land map and the build grid lie on the planet (curved meshes over the baked textures' map rect)
            LayPlanetMaps(new Rect(bounds.min, new Vector2(cv.W / CityTerrain.Ppu, cv.H / CityTerrain.Ppu)),
                new Rect(bounds.min, new Vector2(gv.W / CityTerrain.GridPpu, gv.H / CityTerrain.GridPpu)), _kinds2Tex);
        }

        private void SyncPlaza(ContentDb c)
        {
            var t = c.CityTuning;
            var fire = Pos(t.FireX, t.FireY);
            _lastFire = fire;
            if (_fireGlow != null) return;
            _fireGlow = Sr("FireGlow", CityArt.Glow(), fire + new Vector2(0, 0.35f), 32110);
            _fireGlow.transform.localScale = Vector3.one * 2.6f;
            Campfire(t);
        }

        /// <summary>
        /// The heart of the City (owner 2026-12-05: "get rid of the current plaza entirely and replace it with a cozy fireplace
        /// arrangement, emitting smoke and sparks"): a campfire in a ring of stones on a bed of pebbles, flat stones round it for
        /// the aliens to sit on, moss at its edge; flames licking up, embers drifting, sparks crackling out in bursts, smoke rising.
        /// Approved art only: the City pack's rocks and ground decals, the lava pack's fire particles.
        /// </summary>
        private void Campfire(CityTuningDef t)
        {
            float fx = t.FireX, fy = t.FireY;
            Sprite City(string id) => Resources.Load<Sprite>("Art/City3D/" + id);
            // the ground: pebbles under the fire, moss round the circle's edge
            Decal(City("decal_pebbles"), Pos(fx, fy), 3.2f, PlazaOrder);
            for (int i = 0; i < 4; i++)
            {
                float a = 0.7f + i * Mathf.PI / 2;
                Decal(City("decal_moss"), Pos(fx + Mathf.Cos(a) * 1.6f, fy + Mathf.Sin(a) * 1.6f), 1.9f, PlazaOrder + 1);
            }
            // the fire ring: small stones round the fire
            var small = new[] { City("prop_rock_1"), City("prop_rock_3"), City("prop_rock_4") };
            for (int i = 0; i < 10; i++)
            {
                float a = i * Mathf.PI * 2 / 10;
                var sp = small[i % small.Length];
                if (sp == null) continue;
                Standing("FireStone", sp, Pos(fx + Mathf.Cos(a) * 0.42f, fy + Mathf.Sin(a) * 0.42f), 0.5f, 0.36f, 30000);
            }
            // the seats: flat stones round the circle (the aliens sit by the fire at night: Ring, radius 1.05)
            var seat = City("prop_rock_2");
            if (seat != null)
                for (int i = 0; i < 5; i++)
                {
                    float a = 0.3f + i * Mathf.PI * 2 / 5;
                    Standing("Seat", seat, Pos(fx + Mathf.Cos(a) * 1.5f, fy + Mathf.Sin(a) * 1.5f), 1.05f, 0.62f, 30000);
                }
            // the fire
            var holder = new GameObject("Campfire") { layer = Layer };
            holder.transform.SetParent(_content, false);
            Place(holder.transform, Pos(fx, fy), null, 0.05f);
            FireParticles(holder.transform, "fx_flame", true, new Color(1f, 0.8f, 0.5f), 46, 0.55f, 0.9f, 1.1f, 1.7f, 0.42f, 0.7f, 0.2f, 1, 0.25f, 0.25f, null, 80, 1.6f); // tongues of flame, stretched up
            FireParticles(holder.transform, "fx_flame", true, new Color(1f, 0.5f, 0.2f), 16, 0.35f, 0.55f, 0.3f, 0.6f, 0.75f, 1.05f, 0.26f, 0.8f, 0.5f, 0.1f); // the glowing bed
            FireParticles(holder.transform, "fx_ember", true, new Color(1f, 0.62f, 0.25f), 9, 1.2f, 2.2f, 0.7f, 1.4f, 0.04f, 0.08f, 0.2f, 1, 0.4f, 0.9f);
            FireParticles(holder.transform, "fx_ember", true, new Color(1f, 0.85f, 0.45f), 0, 0.6f, 1.2f, 1.8f, 3.2f, 0.03f, 0.06f, 0.12f, 1, 0.3f, 0.6f,
                new[] { new ParticleSystem.Burst(0.4f, 6, 12, 1, 1.7f), new ParticleSystem.Burst(1.1f, 3, 6, 1, 2.9f) }, 40); // the crackle: sparks in bursts
            FireParticles(holder.transform, "fx_smoke", false, new Color(0.82f, 0.8f, 0.8f), 4, 3.4f, 4.6f, 0.6f, 0.9f, 0.45f, 0.8f, 0.12f, 0.32f, 3.2f, 0.3f);
        }

        /// <summary>A flat piece lying on the ground (a decal), <paramref name="size"/> across, under everything standing.</summary>
        private void Decal(Sprite sprite, Vector2 at, float size, int order)
        {
            if (sprite == null) return;
            var go = new GameObject("Decal:" + sprite.name) { layer = Layer };
            go.transform.SetParent(_content, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            Lit(sr);
            float k = size / Mathf.Max(0.01f, sprite.bounds.size.x);
            go.transform.localScale = new Vector3(k, k, 1);
            PlaceFlat(go.transform, at, 0.02f);
        }

        private static readonly Dictionary<string, Material> FireMats = new Dictionary<string, Material>();

        private void FireParticles(Transform parent, string tex, bool additive, Color color, float rate, float life0, float life1,
            float speed0, float speed1, float size0, float size1, float radius, float alpha, float growTo, float noise,
            ParticleSystem.Burst[] bursts = null, int max = 80, float stretch = 0)
        {
            var go = new GameObject("Fire:" + tex) { layer = Layer };
            go.transform.SetParent(parent, false);
            go.transform.localRotation = Quaternion.LookRotation(Vector3.up); // the cone emits along the holder's up
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.startLifetime = new ParticleSystem.MinMaxCurve(life0, life1);
            m.startSpeed = new ParticleSystem.MinMaxCurve(speed0, speed1);
            m.startSize = new ParticleSystem.MinMaxCurve(size0, size1);
            m.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f);
            m.startColor = color;
            m.maxParticles = max;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 12; shape.radius = radius;
            var e = ps.emission; e.rateOverTime = rate;
            if (bursts != null) e.SetBursts(bursts);
            var col = ps.colorOverLifetime; col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(alpha, 0.15f), new GradientAlphaKey(alpha * 0.6f, 0.6f), new GradientAlphaKey(0, 1) });
            col.color = new ParticleSystem.MinMaxGradient(grad);
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, growTo));
            if (noise > 0) { var n = ps.noise; n.enabled = true; n.strength = noise; n.frequency = 0.8f; }
            var r = go.GetComponent<ParticleSystemRenderer>();
            string key = tex + (additive ? "+" : "");
            if (!FireMats.TryGetValue(key, out var mat) || mat == null)
            {
                mat = new Material(Resources.Load<Shader>("Planet/ParticleSprite")) { mainTexture = Resources.Load<Texture2D>("Art/Lava3D/" + tex), name = "city_" + key };
                mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", additive ? (float)UnityEngine.Rendering.BlendMode.One : (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                FireMats[key] = mat;
            }
            r.sharedMaterial = mat;
            if (stretch > 0) { r.renderMode = ParticleSystemRenderMode.Stretch; r.lengthScale = stretch; r.velocityScale = 0.15f; }
            r.sortingOrder = 32150;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
        }

        private void SyncFeatures(GameState s, ContentDb c, CityGrid g)
        {
            foreach (var f in _features) Destroy(f.transform.parent.gameObject);
            _features.Clear();
            foreach (var p in c.CityPatches)
                foreach (var f in p.Features)
                {
                    var sprite = CityArt.Feature(f.Kind);
                    if (sprite == null) continue;
                    bool dug = s.City.DugPatches.Contains(p.Id);
                    var sr = Standing("Feature:" + f.Kind, sprite, Pos(f.X, f.Y), 1.3f, f.Kind == "crystal" ? 1.5f : 1.2f, Order(f.X, f.Y) + 5);
                    if (!dug) sr.color = new Color(0.62f, 0.58f, 0.7f, 1);
                    _features.Add(sr);
                }
        }

        private void SyncBuildings(GameState s, ContentDb c, CityGrid g)
        {
            var seen = new HashSet<string>();
            var orders = SortOrders(g.Items, Order);
            foreach (var it in g.Items)
            {
                var b = it.Building;
                if (b == null) continue;
                seen.Add(it.Uid);
                if (!_buildings.TryGetValue(it.Uid, out var v))
                {
                    v = new BuildingView { Uid = it.Uid };
                    v.Go = new GameObject("Building:" + it.Uid) { layer = Layer };
                    v.Go.transform.SetParent(_content, false);
                    _buildings[it.Uid] = v;
                }
                var foot = FootprintCentre(it.X, it.Y, it.W, it.H);
                int order = orders[it.Uid];
                bool flip = Mirrored(it.Def, it.W, it.H);
                var sprite = CityArt.Building(it.Def);
                float height = CityArt.BuildingHeight(it.W, it.H); // the stand-in's height and the scaffold's
                float fpW = CityIso.FootprintWidth(it.W, it.H);
                bool refit = v.Sprite != sprite || v.Order != order || v.Foot != foot || v.Body == null || v.Rect.width != it.W || v.Rect.height != it.H || v.Body.flipX != flip;
                bool spriteChanged = v.Sprite != sprite;
                if (refit)
                {
                    if (v.Body == null)
                    {
                        var bodyGo = new GameObject("Body") { layer = Layer };
                        bodyGo.transform.SetParent(v.Go.transform, false);
                        v.Body = bodyGo.AddComponent<SpriteRenderer>();
                        Lit(v.Body);
                        Caster(v.Body, v.Go.transform);
                    }
                    v.Height = FitBuilding(v.Body, sprite, CityArt.HasOwnArt(it.Def), it.W, it.H, flip);
                    // owner 2026-12-05 ("the buildings still look like they are floating"): a stone foundation block under each,
                    // the art's plate standing on its top (its front corner on the block's front corner: still glued to the planet)
                    if (v.Base != null) Destroy(v.Base);
                    v.Base = Foundation(it.X, it.Y, it.W, it.H);
                    Place(v.Go.transform, foot, v.Body, FoundationHeight);
                    v.Body.sortingOrder = order;
                    v.Sprite = sprite;
                    v.Foot = foot;
                    v.Order = order;
                }
                v.Rect = new RectInt(it.X, it.Y, it.W, it.H);
                v.Built = b.Level >= 1;
                // a finished building moves (per blueprint: sway, glow pulse, smoke); a site under construction stays still
                v.Active = CitySystem.IsActive(s, c, b);
                bool timer = b.TimerId != null;
                if (timer && v.Scaffold == null)
                {
                    int size = Mathf.Clamp(Mathf.Max(it.W, it.H), 1, 3);
                    v.Scaffold = new GameObject("Scaffold") { layer = Layer }.AddComponent<SpriteRenderer>();
                    v.Scaffold.gameObject.layer = Layer;
                    v.Scaffold.transform.SetParent(v.Go.transform, false);
                    v.Scaffold.sprite = CityArt.Scaffold(size);
                    Lit(v.Scaffold);
                    var sb = v.Scaffold.sprite.bounds.size;
                    float k = Mathf.Min(fpW * 0.95f / sb.x, height * 1.05f / sb.y);
                    v.Scaffold.transform.localScale = new Vector3(k, k, 1);
                }
                if (v.Scaffold != null)
                {
                    v.Scaffold.gameObject.SetActive(timer);
                    v.Scaffold.sortingOrder = order + 1;
                }
                if (v.Flash <= 0) v.Body.color = Tint(v);
                if (v.Glow == null)
                {
                    v.Glow = new GameObject("Glow") { layer = Layer }.AddComponent<SpriteRenderer>();
                    v.Glow.gameObject.layer = Layer;
                    v.Glow.transform.SetParent(v.Go.transform, false);
                    v.Glow.sprite = CityArt.Glow();
                    v.Glow.sortingOrder = 32100;
                }
                v.Glow.transform.localPosition = new Vector2(0, Mathf.Min(v.Height, height * 1.6f) * 0.35f);
                v.Glow.transform.localScale = Vector3.one * (0.9f + 0.25f * (it.W + it.H));
                _last[it.Uid] = v;
            }
            var gone = new List<string>();
            foreach (var kv in _buildings) if (!seen.Contains(kv.Key)) gone.Add(kv.Key);
            foreach (var uid in gone)
            {
                if (_buildings[uid].Base != null) Destroy(_buildings[uid].Base);
                Destroy(_buildings[uid].Go);
                _buildings.Remove(uid);
            }
        }

        /// <summary>A building's foundation block: this high over the ground (world units), a hair wider than the art's plate.</summary>
        public const float FoundationHeight = 0.3f, FoundationLip = 1.05f;
        /// <summary>World units one repeat of the foundation's stone texture covers (~6 stones across: a stone about a third of a unit).</summary>
        public const float StoneTile = 2f;

        private Material _foundationMat;

        /// <summary>
        /// A building's foundation (owner 2026-12-05: "give each a 3d foundation block to stand on, that casts a shadow as well"):
        /// a stone block on the planet under its footprint — the art's plate size (the cells are <see cref="Spread"/> apart, the
        /// art is not) and a lip — its top <see cref="FoundationHeight"/> over the ground, its walls down into it; lit by the
        /// City's sun, casting and taking real shadows. The art's plate stands on its top (<see cref="FitBuilding"/> spans the
        /// plate over exactly this diamond).
        /// </summary>
        private GameObject Foundation(int x, int y, int w, int h)
        {
            if (_planetRoot == null) return null;
            if (_foundationMat == null)
            {
                _foundationMat = new Material(Resources.Load<Shader>("Planet/PlanetSurface")) { name = "city_foundation" };
                // a masonry plinth (owner 2026-12-05: "more believable, a basic rock / wall texture"): the City pack's flagstones,
                // a little toward the plates' lavender grey
                var stone = Resources.Load<Texture2D>("Art/City3D/tex_street");
                _foundationMat.mainTexture = stone != null ? stone : Texture2D.whiteTexture;
                _foundationMat.color = stone != null ? new Color(0.9f, 0.86f, 0.96f) : new Color(0.74f, 0.71f, 0.82f);
                _foundationMat.SetFloat("_Cutoff", 0f);
                _foundationMat.SetFloat("_Cull", 0f); // both sides: the walls need no winding
            }
            var centre = FootprintCentre(x, y, w, h);
            float k = FoundationLip / Spread;
            Vector2 Corner(float gx, float gy) => centre + (Pos(gx, gy) - centre) * k;
            var flat = new[] { Corner(x - 0.5f, y - 0.5f), Corner(x + w - 0.5f, y - 0.5f), Corner(x + w - 0.5f, y + h - 0.5f), Corner(x - 0.5f, y + h - 0.5f) };
            var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            var top = new Vector3[4]; var bottom = new Vector3[4];
            for (int i = 0; i < 4; i++)
            {
                Ground(PlaneOf(flat[i]), FoundationHeight, out top[i], out _, out _, out _);
                Ground(PlaneOf(flat[i]), -0.15f, out bottom[i], out _, out _, out _);
            }
            Ground(PlaneOf(centre), 0, out _, out var up, out _, out _);
            // the top
            int t0 = verts.Count;
            for (int i = 0; i < 4; i++) { verts.Add(top[i]); norms.Add(up); var pl = PlaneOf(flat[i]); uvs.Add(pl / StoneTile); }
            tris.AddRange(new[] { t0, t0 + 1, t0 + 2, t0, t0 + 2, t0 + 3 });
            // the walls
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4, b0 = verts.Count;
                var wn = Vector3.Cross(top[j] - top[i], up).normalized;
                if (Vector3.Dot(wn, (top[i] + top[j]) / 2 - (top[0] + top[2]) / 2) < 0) wn = -wn;
                float len = (top[j] - top[i]).magnitude;
                verts.Add(top[i]); verts.Add(top[j]); verts.Add(bottom[j]); verts.Add(bottom[i]);
                for (int q = 0; q < 4; q++) norms.Add(wn);
                float hgt = (top[i] - bottom[i]).magnitude / StoneTile, u0 = i * 0.37f; // each wall its own patch of stones
                uvs.Add(new Vector2(u0, hgt)); uvs.Add(new Vector2(u0 + len / StoneTile, hgt)); uvs.Add(new Vector2(u0 + len / StoneTile, 0)); uvs.Add(new Vector2(u0, 0));
                tris.AddRange(new[] { b0, b0 + 1, b0 + 2, b0, b0 + 2, b0 + 3 });
            }
            var mesh = new Mesh { name = "Foundation" };
            mesh.SetVertices(verts); mesh.SetNormals(norms); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            var go = new GameObject("Foundation") { layer = Layer };
            go.transform.SetParent(_planetRoot.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _foundationMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            mr.receiveShadows = true;
            return go;
        }

        private Color Tint(BuildingView v)
        {
            if (!v.Built) return new Color(1, 1, 1, 0.45f);
            if (!v.Active) return new Color(0.7f, 0.7f, 0.76f, 1);
            return Color.white;
        }

        private void SyncLamps(GameState s, ContentDb c)
        {
            var cells = LampCells(s, c);
            while (_lamps.Count < cells.Count)
            {
                var lamp = Sr("Lamp", CityArt.Lamp(false), Vector2.zero, 0);
                Lit(lamp); SelfLight(lamp);
                Caster(lamp, lamp.transform);
                var glow = Sr("LampGlow", CityArt.Glow(), Vector2.zero, 32105);
                glow.transform.localScale = Vector3.one * 0.9f;
                _lamps.Add(lamp);
                _lampGlows.Add(glow);
            }
            for (int i = 0; i < _lamps.Count; i++)
            {
                bool on = i < cells.Count;
                _lamps[i].gameObject.SetActive(on);
                if (!on) { _lampGlows[i].gameObject.SetActive(false); continue; }
                int cell = cells[i];
                float x = cell % _gw + 0.38f, y = cell / _gw - 0.38f;
                var p = Pos(x, y);
                float sh = 0.75f / Mathf.Max(0.01f, _lamps[i].sprite.bounds.size.y);
                _lamps[i].transform.localScale = new Vector3(sh, sh, 1);
                Place(_lamps[i].transform, p, _lamps[i]);
                _lamps[i].sortingOrder = Order(x, y) + 6;
                Place(_lampGlows[i].transform, p, null, 0.62f); // its glow round the lamp's head
            }
        }

        /// <summary>Street cells that get a lamp: every few tiles of the network, at most <see cref="MaxLamps"/>.</summary>
        public static List<int> LampCells(GameState s, ContentDb c)
        {
            var list = new List<int>();
            var sorted = new List<int>(s.City.Streets);
            sorted.Sort();
            int w = c.CityTuning.GridWidth;
            foreach (var cell in sorted)
            {
                int x = cell % w, y = cell / w;
                if ((x * 3 + y * 5) % 7 != 0) continue;
                list.Add(cell);
                if (list.Count >= MaxLamps) break;
            }
            return list;
        }

        private void SyncDrill(GameState s, ContentDb c)
        {
            var patch = c.CityPatch(s.City.DigPatchId);
            if (patch == null)
            {
                if (_drill != null && _drillT >= 1) _drill.transform.parent.gameObject.SetActive(false);
                return;
            }
            var at = PatchCentre(patch);
            if (_drill == null) _drill = Standing("DrillBot", CityArt.DrillBot(), at, 1.0f, 0.9f, 0);
            var holder = _drill.transform.parent;
            holder.gameObject.SetActive(true);
            if (_drillTo != at && _drillT >= 1) { _drillTo = at; _drillFrom = at; _drillAt = at; Place(holder, at, _drill); }
        }

        /// <summary>Dig day: the drill bot drives from the plaza to the patch.</summary>
        public void DriveDrill(CityPatchDef patch)
        {
            if (patch == null) return;
            var at = PatchCentre(patch);
            if (_drill == null) _drill = Standing("DrillBot", CityArt.DrillBot(), _lastFire, 1.0f, 0.9f, 0);
            _drill.transform.parent.gameObject.SetActive(true);
            _drillFrom = _lastFire;
            _drillTo = at;
            _drillT = Application.isPlaying ? 0 : 1;
            _drillAt = Application.isPlaying ? _drillFrom : _drillTo;
            Place(_drill.transform.parent, _drillAt, _drill);
        }

        public Vector2 PatchCentre(CityPatchDef p)
        {
            float sx = 0, sy = 0;
            foreach (var cell in p.Cells) { sx += cell % _gw; sy += cell / _gw; }
            int n = Mathf.Max(1, p.Cells.Count);
            // the cell closest to the average (patches can be bent)
            float ax = sx / n, ay = sy / n;
            int best = p.Cells.Count > 0 ? p.Cells[0] : 0;
            float bd = float.MaxValue;
            foreach (var cell in p.Cells)
            {
                float d = (cell % _gw - ax) * (cell % _gw - ax) + (cell / _gw - ay) * (cell / _gw - ay);
                if (d < bd) { bd = d; best = cell; }
            }
            return Pos(best % _gw, best / _gw);
        }

        // ---- walkers --------------------------------------------------------------------------------------------------------

        /// <summary>Plaza ring around the fireplace (idle aliens wander / sit here).</summary>
        private List<Vector2> Ring(ContentDb c, float r)
        {
            var list = new List<Vector2>();
            float fx = c.CityTuning.FireX, fy = c.CityTuning.FireY;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4;
                list.Add(new Vector2(fx + Mathf.Cos(a) * r, fy + Mathf.Sin(a) * r));
            }
            return list;
        }

        /// <summary>
        /// One walker per working alien (commuting building ⇄ fireplace with its goods; the Launch Pod's residents come and go) and
        /// the idle ones on the plaza (by the fire at night); at most <see cref="WalkerSim.MaxWalkers"/>. A newly assigned alien
        /// starts at the fire and walks into its building (T18); a bred child wears half an eggshell for one lap of the plaza.
        /// </summary>
        public void SyncWalkers(GameState s, ContentDb c)
        {
            var wanted = new List<KeyValuePair<OwnedAlien, string>>();
            var ids = new List<string>(s.Aliens.Owned.Keys);
            ids.Sort(StringComparer.Ordinal);
            foreach (var id in ids)
            {
                var a = s.Aliens.Owned[id];
                string home = null;
                if (!string.IsNullOrEmpty(a.WorkBuildingId))
                {
                    var b = CitySystem.Building(s, a.WorkBuildingId);
                    if (b != null && b.Placed && b.Level >= 1 && Routes.ToFire(b.Uid) != null) home = b.Uid;
                }
                wanted.Add(new KeyValuePair<OwnedAlien, string>(a, home));
                if (wanted.Count >= WalkerSim.MaxWalkers) break;
            }
            var keep = new HashSet<string>();
            foreach (var kv in wanted)
            {
                var a = kv.Key;
                string home = kv.Value;
                keep.Add(a.TypeId);
                var w = Sim.Find(a.TypeId);
                bool newborn = _generation.TryGetValue(a.TypeId, out var gen) && a.Generation > gen;
                _generation[a.TypeId] = a.Generation;
                if (w != null && w.Home == home && w.Mode != WalkerMode.Sit && !newborn)
                {
                    if (home != null) w.Path = RouteFor(home); // the layout may have changed
                    continue;
                }
                if (w != null && !newborn && home == null && w.Home == null) continue;
                if (w != null) Sim.Remove(w);
                w = new Walker { AlienId = a.TypeId, Home = home };
                if (home != null)
                {
                    var def = c.Blueprint(CitySystem.Building(s, home).BlueprintId);
                    w.Mode = WalkerMode.Commute;
                    w.Goods = def?.ProduceCurrency ?? def?.Pull?.TokenCurrency;
                    w.Path = RouteFor(home);
                    float len = WalkerSim.Length(w.Path);
                    w.Speed = 1.0f + Sim.Random01() * 0.3f;
                    w.Lane = (Sim.Random01() - 0.5f) * 0.3f;
                    if (_firstWalkerSync)
                    {
                        w.S = Sim.Random01() * len;
                        w.Dir = Sim.Random01() < 0.5f ? 1 : -1;
                        w.Carrying = w.Dir > 0 && w.Goods != null;
                    }
                    else { w.S = len; w.Dir = -1; } // T18: walks from the fire into its building
                    w.Pos = WalkerSim.At(w.Path, w.S);
                }
                else
                {
                    w.Mode = WalkerMode.Wander;
                    w.Speed = 0.6f + Sim.Random01() * 0.2f;
                    w.Area = new Rect(c.CityTuning.PlazaX - 0.35f, c.CityTuning.PlazaY - 0.35f, c.CityTuning.PlazaSize - 0.3f, c.CityTuning.PlazaSize - 0.3f);
                    w.Avoid = new Vector2(c.CityTuning.FireX, c.CityTuning.FireY);
                    w.AvoidRadius = 0.75f;
                    w.Pos = w.Avoid + new Vector2(Sim.Random01() - 0.5f, Sim.Random01() - 0.5f).normalized * 1.0f;
                    Sim.NextTarget(w);
                }
                if (newborn)
                {
                    // out of the Breeding Pen with half an eggshell for a hat, one lap of the plaza
                    w.Hat = true;
                    w.Mode = WalkerMode.Wander;
                    w.Spots = Ring(c, 1.05f);
                    w.SpotIndex = 0;
                    w.Laps = 0;
                    w.Speed = 0.9f;
                    w.Pos = PenDoor(s, c) ?? w.Spots[0];
                    w.Target = w.Spots[0];
                }
                Sim.Add(w);
            }
            for (int i = Sim.Walkers.Count - 1; i >= 0; i--)
                if (!keep.Contains(Sim.Walkers[i].AlienId)) Sim.Walkers.RemoveAt(i);
            _firstWalkerSync = false;
            ApplyNight(c);
        }

        private Vector2? PenDoor(GameState s, ContentDb c)
        {
            foreach (var b in s.City.Buildings)
                if (b.Placed && b.BlueprintId == "bp_breeding_pen")
                {
                    int door = Routes.Door(b.Uid);
                    if (door >= 0) return new Vector2(door % _gw, door / _gw);
                }
            return null;
        }

        private List<Vector2> RouteFor(string uid)
        {
            var cells = Routes.ToFire(uid);
            var list = new List<Vector2>();
            if (cells == null) return list;
            foreach (var cell in cells) list.Add(new Vector2(cell % _gw, cell / _gw));
            return list;
        }

        /// <summary>At night idle aliens sit around the fire; by day they wander the plaza again.</summary>
        private void ApplyNight(ContentDb c)
        {
            bool night = Darkness > 0.5f;
            var ring = Ring(c, 0.95f);
            int i = 0;
            foreach (var w in Sim.Walkers)
            {
                if (w.Home != null || w.Hat) continue;
                if (night && w.Mode != WalkerMode.Sit)
                {
                    w.Mode = WalkerMode.Sit;
                    w.State = WalkerState.Sitting;
                    w.Pos = ring[(i * 3) % ring.Count];
                    w.FacingLeft = w.Pos.x > c.CityTuning.FireX;
                }
                else if (!night && w.Mode == WalkerMode.Sit)
                {
                    w.Mode = WalkerMode.Wander;
                    w.State = WalkerState.Walking;
                    Sim.NextTarget(w);
                }
                i++;
            }
        }

        private WalkerView ViewFor(Walker w)
        {
            if (_walkers.TryGetValue(w.Id, out var v)) return v;
            v = _walkerPool.Count > 0 ? _walkerPool.Pop() : null;
            if (v == null)
            {
                v = new WalkerView { Go = new GameObject("Walker") { layer = Layer } };
                v.Go.transform.SetParent(_content, false);
                v.Body = new GameObject("Body") { layer = Layer }.AddComponent<SpriteRenderer>();
                v.Body.transform.SetParent(v.Go.transform, false);
                Lit(v.Body);
                Caster(v.Body, v.Go.transform);
                v.Carry = new GameObject("Carry") { layer = Layer }.AddComponent<SpriteRenderer>();
                v.Carry.transform.SetParent(v.Go.transform, false);
                Lit(v.Carry);
                v.Hat = new GameObject("Hat") { layer = Layer }.AddComponent<SpriteRenderer>();
                v.Hat.transform.SetParent(v.Go.transform, false);
                Lit(v.Hat);
                v.Hat.sprite = CityArt.Eggshell();
            }
            v.Go.SetActive(true);
            if (v.Alien != w.AlienId)
            {
                v.Alien = w.AlienId;
                var def = _c.AlienType(w.AlienId);
                var sprite = ArtCatalog.Alien(w.AlienId) ?? HudArt.AlienCritter(def != null ? Theme.FamilyColor(def.Family) : Theme.Good);
                v.Body.sprite = sprite;
                float k = WalkerHeight / Mathf.Max(0.01f, sprite.bounds.size.y);
                v.Body.transform.localScale = new Vector3(k, k, 1);
                v.Body.transform.localPosition = new Vector3(-sprite.bounds.center.x * k, -sprite.bounds.min.y * k, 0);
                v.Anim = WorldCreature.Attach(v.Body, true);
            }
            _walkers[w.Id] = v;
            return v;
        }

        private readonly HashSet<int> _alive = new HashSet<int>();
        private readonly List<int> _dead = new List<int>();

        /// <summary>Places the walker sprites (no allocations per frame: the sets are reused).</summary>
        private void UpdateWalkers()
        {
            var alive = _alive;
            alive.Clear();
            foreach (var w in Sim.Walkers)
            {
                alive.Add(w.Id);
                var v = ViewFor(w);
                if (!w.Visible) { v.Go.SetActive(false); continue; }
                v.Go.SetActive(true);
                var p = w.Pos;
                // a lane offset across the walking direction keeps two walkers on one street apart
                var world = Pos(p.x + w.Lane, p.y - w.Lane);
                float bob = Application.isPlaying ? Mathf.Abs(Mathf.Sin(Time.unscaledTime * 7 + w.Phase)) * 0.04f : 0;
                float lift = w.Hop * 0.22f + (w.State == WalkerState.Walking ? bob : 0);
                Place(v.Go.transform, world, null, lift); // its feet on the ground point (the body's bottom is the holder's origin)
                int order = Order(p.x, p.y) + 7;
                v.Body.sortingOrder = order;
                // face by screen direction while moving; social / cheer face the partner (sim FacingLeft = owner x)
                if (w.State == WalkerState.Walking)
                {
                    float dx = world.x - v.LastScreen.x;
                    if (Mathf.Abs(dx) > 0.002f) v.Left = dx < 0;
                }
                else if (w.State == WalkerState.Sitting) v.Left = world.x > _lastFire.x;
                v.LastScreen = world;
                v.Body.flipX = v.Left;
                if (v.Anim != null)
                {
                    if (w.State == WalkerState.Cheer && v.LastState != WalkerState.Cheer) v.Anim.Play(CreatureClip.Celebrate);
                    else v.Anim.Loop(w.State == WalkerState.Walking ? CreatureClip.Move : CreatureClip.Idle);
                    v.LastState = w.State;
                }
                bool carry = w.Carrying && w.Goods != null && w.State != WalkerState.Inside;
                v.Carry.gameObject.SetActive(carry);
                if (carry && v.Goods != w.Goods)
                {
                    v.Goods = w.Goods;
                    v.Carry.sprite = CityArt.Goods(w.Goods);
                    float ck = 0.3f / Mathf.Max(0.01f, v.Carry.sprite.bounds.size.y);
                    v.Carry.transform.localScale = new Vector3(ck, ck, 1);
                    v.Carry.transform.localPosition = new Vector3(0, WalkerHeight + 0.14f, 0);
                }
                if (carry) v.Carry.sortingOrder = order + 1;
                v.Hat.gameObject.SetActive(w.Hat);
                if (w.Hat)
                {
                    float hk = 0.3f / Mathf.Max(0.01f, v.Hat.sprite.bounds.size.x);
                    v.Hat.transform.localScale = new Vector3(hk, hk, 1);
                    v.Hat.transform.localPosition = new Vector3(0, WalkerHeight * 0.86f, 0);
                    v.Hat.sortingOrder = order + 1;
                    if (w.Laps >= 1)
                    {
                        w.Hat = false;
                        w.Spots = null;
                        if (w.Home != null)
                        {
                            w.Mode = WalkerMode.Commute;
                            w.Path = RouteFor(w.Home);
                            w.S = WalkerSim.Length(w.Path);
                            w.Dir = -1;
                        }
                        else { w.Mode = WalkerMode.Wander; Sim.NextTarget(w); }
                    }
                }
            }
            var dead = _dead;
            dead.Clear();
            foreach (var kv in _walkers) if (!alive.Contains(kv.Key)) dead.Add(kv.Key);
            foreach (var id in dead)
            {
                var v = _walkers[id];
                v.Go.SetActive(false);
                _walkerPool.Push(v);
                _walkers.Remove(id);
            }
        }

        private void OnDelivered(Walker w)
        {
            // the goods pop at the fire: a small burst in the resource's colour
            var at = _lastFire + new Vector2(0, 0.5f);
            Spawn("ring", at, Vector2.zero, 0.45f, 0.2f, 0.6f, Theme.CurrencyColor(w.Goods), 31000);
            Delivered?.Invoke(w.Goods);
        }

        /// <summary>A walker delivered goods at the fire (the screen ticks the bar pill).</summary>
        public event Action<string> Delivered;

        private void OnSocial(Walker a, Walker b, int kind)
        {
            var mid = (a.Pos + b.Pos) / 2;
            var at = Pos(mid.x, mid.y) + new Vector2(0, WalkerHeight + 0.15f);
            var fx = Spawn("bubble:" + WalkerSim.SocialKinds[kind], at, new Vector2(0, 0.12f), Sim.StopTime, 0.2f, 0.55f, Color.white, 32200);
            if (fx != null) fx.Gravity = 0;
            SocialShown++;
        }

        /// <summary>A gathering on the plaza: its bubbles come one after another over its walkers while it lasts.</summary>
        private sealed class GatherShow { public List<Walker> W; public int Kind; public float Left, Next; public int Turn; }
        private readonly List<GatherShow> _gatherings = new List<GatherShow>();

        private void OnGathered(List<Walker> walkers, Vector2 centre, int kind)
        {
            _gatherings.Add(new GatherShow { W = walkers, Kind = kind, Left = Sim.GatherTime, Next = 0.2f });
            GatheringsShown++;
        }

        /// <summary>Each gathering's bubbles: a chat passes between its aliens, a story comes from the teller with cheers at the end,
        /// a dance shows its notes, high fives at each jump.</summary>
        private void UpdateGatherings(float dt)
        {
            for (int k = _gatherings.Count - 1; k >= 0; k--)
            {
                var g = _gatherings[k];
                g.Left -= dt; g.Next -= dt;
                if (g.Left <= 0) { _gatherings.RemoveAt(k); continue; }
                if (g.Next > 0) continue;
                string kind = WalkerSim.GatherKinds[g.Kind];
                var who = kind == "story" ? g.W[0] : g.W[g.Turn % g.W.Count];
                string bubble = kind == "chat" ? (g.Turn % 3 == 2 ? "heart" : "gossip") : kind == "dance" ? "dance" : kind == "highfive" ? "highfive" : g.Left < 1.2f ? "heart" : "gossip";
                if (kind == "story" && g.Left < 1.2f) who = g.W[1 + g.Turn % Mathf.Max(1, g.W.Count - 1)];
                var at = Pos(who.Pos.x, who.Pos.y) + new Vector2(0, WalkerHeight + 0.2f);
                var fx = Spawn("bubble:" + bubble, at, new Vector2(0, 0.1f), 1.1f, 0.22f, 0.5f, Color.white, 32200);
                if (fx != null) fx.Gravity = 0;
                g.Turn++;
                g.Next = kind == "dance" ? 1.4f : kind == "highfive" ? 1.6f : 1.05f;
            }
        }

        /// <summary>Gatherings started (tests / showcase).</summary>
        public int GatheringsShown { get; private set; }

        /// <summary>Social bubbles shown (tests / showcase).</summary>
        public int SocialShown { get; private set; }

        // ---- ticking ----------------------------------------------------------------------------------------------------------

        public void SetTime(long nowMs)
        {
            _lastNow = nowMs;
            float d = CityDayNight.Darkness(nowMs);
            bool flip = (d > 0.5f) != (Darkness > 0.5f);
            Darkness = d;
            bool lit = d > 0.3f;
            for (int i = 0; i < _lamps.Count; i++)
            {
                if (!_lamps[i].gameObject.activeSelf) continue;
                _lamps[i].sprite = CityArt.Lamp(lit);
                _lampGlows[i].gameObject.SetActive(lit);
                _lampGlows[i].color = new Color(1, 1, 1, 0.75f * d);
            }
            foreach (var v in _buildings.Values)
                if (v.Glow != null)
                {
                    bool on = lit && v.Built && v.Active;
                    v.Glow.gameObject.SetActive(on);
                    v.Glow.color = new Color(1, 1, 1, 0.6f * d);
                }
            // the plaza art has its fire glow baked in: the extra glow only lights the night
            if (_fireGlow != null) _fireGlow.color = new Color(1, 1, 1, 0.3f + 0.6f * d); // the campfire's warm light, stronger at night
            if (flip) ApplyNight(_c);
        }

        public void Tick(float dt)
        {
            if (Disposed) return;
            Sim.Step(dt);
            UpdateWalkers();
            UpdateGatherings(dt);
            _fireClock += dt;
            if (_fire != null) _fire.transform.parent.localScale = new Vector3(1, 1 + 0.04f * Mathf.Sin(_fireClock * 11), 1);
            if (_fireGlow != null) _fireGlow.transform.localScale = Vector3.one * (2.6f + 0.15f * Mathf.Sin(_fireClock * 7.3f));
            // the drill bot drives to its patch, then drills (dust puffs)
            if (_drill != null && _drill.gameObject.activeInHierarchy)
            {
                var holder = _drill.transform.parent;
                if (_drillT < 1)
                {
                    _drillT = Mathf.Min(1, _drillT + dt / 2.2f);
                    _drillAt = Vector2.Lerp(_drillFrom, _drillTo, Mathf.SmoothStep(0, 1, _drillT));
                    if (_drillT >= 1 && _drillHome) { _drillHome = false; holder.gameObject.SetActive(false); }
                }
                else _drillAt = _drillTo + new Vector2(Mathf.Sin(_fireClock * 30) * 0.02f, 0);
                Place(holder, _drillAt, _drill);
                var g = ToGrid(_drillAt);
                _drill.sortingOrder = Order(g.x, g.y) + 8;
                _dustClock += dt;
                if (_drillT >= 1 && _dustClock > 0.45f)
                {
                    _dustClock = 0;
                    Spawn("dust", _drillTo + new Vector2(0.35f, 0.1f), new Vector2(UnityEngine.Random.Range(-0.2f, 0.4f), 0.5f), 0.9f, 0.25f, 0.6f, Color.white, 31000);
                }
            }
            // construction: sparks from the scaffolds
            _sparkClock += dt;
            if (_sparkClock > 0.6f)
            {
                _sparkClock = 0;
                foreach (var v in _buildings.Values)
                    if (v.Scaffold != null && v.Scaffold.gameObject.activeSelf)
                        Spawn("spark", v.Foot + new Vector2(UnityEngine.Random.Range(-0.4f, 0.4f), v.Height * UnityEngine.Random.Range(0.3f, 0.8f)),
                            new Vector2(UnityEngine.Random.Range(-0.6f, 0.6f), 0.8f), 0.4f, 0.16f, 0.05f, new Color(1f, 0.85f, 0.35f), 31000).Gravity = 3;
            }
            // building flashes (refused erase) and bounces (just built)
            foreach (var v in _buildings.Values)
            {
                if (v.Flash > 0)
                {
                    v.Flash -= dt;
                    float k = Mathf.Abs(Mathf.Sin(v.Flash * 12));
                    v.Body.color = v.Flash > 0 ? Color.Lerp(Tint(v), new Color(1, 0.3f, 0.3f, 1), k) : Tint(v);
                }
                if (v.Bounce > 0)
                {
                    v.Bounce = Mathf.Max(0, v.Bounce - dt);
                    float t = 1 - v.Bounce / 0.5f;
                    float sy = 1 + 0.18f * Mathf.Sin(t * Mathf.PI) * (1 - t);
                    v.Go.transform.localScale = new Vector3(2 - sy, sy, 1);
                }
                else v.Go.transform.localScale = Vector3.one;
            }
            if (_flashLeft > 0)
            {
                _flashLeft -= dt;
                if (_flashLeft <= 0) { _flashCells.Clear(); RedrawMarks(); }
            }
            UpdateFx(dt);
        }

        // ---- marks: ghost tiles, street previews, the dig frame, red flashes ------------------------------------------------------

        public struct Mark
        {
            public int X, Y;
            public Color Color;
            public bool Ring;
        }

        private readonly List<Mark> _markList = new List<Mark>();

        /// <summary>Tiles drawn flat on the ground (the ghost's footprint, a street stroke, the dig frame).</summary>
        public void SetMarks(IList<Mark> marks)
        {
            _markList.Clear();
            if (marks != null) _markList.AddRange(marks);
            RedrawMarks();
        }

        private void RedrawMarks()
        {
            _marksUsed = 0;
            foreach (var m in _markList) PlaceMark(m.X, m.Y, m.Color, m.Ring);
            foreach (var cell in _flashCells) PlaceMark(cell % _gw, cell / _gw, new Color(1f, 0.25f, 0.25f, 0.8f), false);
            for (int i = _marksUsed; i < _marks.Count; i++) _marks[i].gameObject.SetActive(false);
        }

        private void PlaceMark(int x, int y, Color color, bool ring)
        {
            if (_marksUsed >= _marks.Count) _marks.Add(Sr("Mark", CityArt.Tile(), Vector2.zero, -29980));
            var sr = _marks[_marksUsed++];
            sr.gameObject.SetActive(true);
            sr.sprite = ring ? CityArt.TileRing() : CityArt.Tile();
            sr.color = color;
            float k = ring ? 1 : 0.94f;
            sr.transform.localScale = new Vector3(k, k * 2, 1); // the iso diamond un-squashed: a square cell on the ground
            PlaceFlat(sr.transform, Pos(x, y), 0.06f);
            sr.sortingOrder = ring ? -29970 : -29980;
        }

        /// <summary>Flashes cells and buildings red (a refused erase: what it would cut off).</summary>
        public void Flash(IEnumerable<int> cells, IEnumerable<string> uids)
        {
            _flashCells.Clear();
            if (cells != null) _flashCells.AddRange(cells);
            _flashLeft = 0.9f;
            if (uids != null) foreach (var u in uids) if (_buildings.TryGetValue(u, out var v)) v.Flash = 0.9f;
            RedrawMarks();
        }

        /// <summary>The ghost building over its footprint (null hides it); dims the original while moving it.</summary>
        public void SetGhost(BlueprintDef def, int x, int y, bool rotated, bool ok, string movingUid)
        {
            foreach (var v in _buildings.Values) if (v.Flash <= 0) v.Body.color = v.Uid == movingUid ? new Color(1, 1, 1, 0.25f) : Tint(v);
            if (def == null)
            {
                if (_ghostBody != null) _ghostBody.transform.parent.gameObject.SetActive(false);
                return;
            }
            CityLayout.Footprint(def, rotated, out int w, out int h);
            var foot = FootprintCentre(x, y, w, h);
            if (_ghostBody == null) _ghostBody = Standing("Ghost", CityArt.Building(def), foot, 1, 1, 0);
            var holder = _ghostBody.transform.parent;
            holder.gameObject.SetActive(true);
            FitBuilding(_ghostBody, CityArt.Building(def), CityArt.HasOwnArt(def), w, h, Mirrored(def, w, h));
            Place(holder, foot, _ghostBody);
            _ghostBody.sortingOrder = 31500;
            _ghostBody.color = ok ? new Color(1, 1, 1, 0.82f) : new Color(1, 0.7f, 0.7f, 0.7f);
        }

        // ---- moments ------------------------------------------------------------------------------------------------------------

        /// <summary>T06: the scaffold drops away with a dust poof and confetti, the building bounces in.</summary>
        public void Built(string uid)
        {
            if (!_buildings.TryGetValue(uid, out var v)) return;
            if (v.Scaffold != null)
            {
                var sc = v.Scaffold;
                var fx = Spawn("sprite", v.Foot, new Vector2(0, -0.6f), 0.5f, 1, 1, Color.white, v.Order + 2);
                if (fx != null) { fx.Sr.sprite = sc.sprite; fx.Sr.transform.localScale = sc.transform.localScale; fx.S0 = fx.S1 = sc.transform.localScale.x; fx.Gravity = 4; }
                sc.gameObject.SetActive(false);
            }
            for (int i = 0; i < 6; i++)
                Spawn("poof", v.Foot + new Vector2(UnityEngine.Random.Range(-0.6f, 0.6f), UnityEngine.Random.Range(0, 0.3f)), new Vector2(UnityEngine.Random.Range(-0.5f, 0.5f), 0.4f), 0.7f, 0.3f, 0.8f, new Color(1, 1, 1, 0.9f), 31000);
            Confetti(v.Foot + new Vector2(0, v.Height * 0.8f), 14);
            v.Bounce = 0.5f;
        }

        /// <summary>T07 / level-up party: confetti over the building, nearby walkers hop and cheer; a star-up adds a gold ring.</summary>
        public void Party(string uid, bool starUp = false)
        {
            if (!_buildings.TryGetValue(uid, out var v)) return;
            Confetti(v.Foot + new Vector2(0, v.Height * 0.9f), 18);
            if (starUp) Spawn("ring", v.Foot + new Vector2(0, v.Height * 0.5f), Vector2.zero, 0.9f, 0.4f, 2.6f, Theme.Gold, 31010);
            var g = ToGrid(v.Foot);
            Sim.Cheer(g, 4.5f);
        }

        /// <summary>T09: the stored building shrinks away (the screen flies its card into the tray).</summary>
        public Vector2? Stored(string uid)
        {
            if (!_last.TryGetValue(uid, out var v) || v.Sprite == null) return null;
            var fx = Spawn("sprite", v.Foot, new Vector2(0, 0.3f), 0.45f, v.Body.transform.localScale.x, 0.05f, Color.white, 31000);
            if (fx != null) fx.Sr.sprite = v.Sprite;
            return v.Foot + new Vector2(0, v.Height * 0.5f);
        }

        /// <summary>T10 / dig day: the new patch's rubble crumbles tile by tile from the edge that touched the land (0.05 s each).</summary>
        public void Crumble(CityPatchDef patch, GameState s, ContentDb c)
        {
            if (patch == null) return;
            var order = CrumbleOrder(patch, s, c);
            for (int i = 0; i < order.Count; i++)
            {
                int cell = order[i];
                var at = Pos(cell % _gw, cell / _gw);
                var tile = Spawn("tile", at, Vector2.zero, 0.35f, 0.94f, 0.4f, new Color32(0x8C, 0x80, 0x98, 255), -29975);
                if (tile != null) { tile.Delay = i * 0.05f; tile.Gravity = 0; }
                for (int k = 0; k < 2; k++)
                {
                    var rock = Spawn("rock", at, new Vector2(UnityEngine.Random.Range(-0.8f, 0.8f), UnityEngine.Random.Range(0.6f, 1.3f)), 0.6f, 0.22f, 0.12f, Color.white, 31000);
                    if (rock != null) { rock.Delay = i * 0.05f; rock.Gravity = 4; rock.Spin = UnityEngine.Random.Range(-360, 360); }
                }
            }
            if (_drill != null && Application.isPlaying) { _drillFrom = _drillTo; _drillTo = _lastFire; _drillT = 0; _drillHome = true; }
        }

        /// <summary>Patch cells ordered by distance from the land (the edge that touched the land crumbles first).</summary>
        public static List<int> CrumbleOrder(CityPatchDef patch, GameState s, ContentDb c)
        {
            int w = c.CityTuning.GridWidth;
            var dist = new Dictionary<int, int>();
            var q = new Queue<int>();
            foreach (var cell in patch.Cells)
            {
                int x = cell % w, y = cell / w;
                bool touches = false;
                foreach (var n in new[] { cell + 1, cell - 1, cell + w, cell - w })
                    if (n >= 0 && n < w * c.CityTuning.GridHeight && !patch.Cells.Contains(n) && Math.Abs(n % w - x) + Math.Abs(n / w - y) == 1 && CityLayout.IsLand(s, c, n)) touches = true;
                if (touches) { dist[cell] = 0; q.Enqueue(cell); }
            }
            if (q.Count == 0 && patch.Cells.Count > 0) { dist[patch.Cells[0]] = 0; q.Enqueue(patch.Cells[0]); }
            while (q.Count > 0)
            {
                int cur = q.Dequeue();
                foreach (var n in new[] { cur + 1, cur - 1, cur + w, cur - w })
                {
                    if (!patch.Cells.Contains(n) || dist.ContainsKey(n)) continue;
                    if (Math.Abs(n % w - cur % w) + Math.Abs(n / w - cur / w) != 1) continue;
                    dist[n] = dist[cur] + 1;
                    q.Enqueue(n);
                }
            }
            var list = new List<int>(patch.Cells);
            list.Sort((a, b) => (dist.TryGetValue(a, out var da) ? da : 99).CompareTo(dist.TryGetValue(b, out var db) ? db : 99));
            return list;
        }

        public void Confetti(Vector2 at, int n)
        {
            var colors = new[] { Theme.Gold, Theme.Good, Theme.Purple, Theme.Premium, Theme.Worm, Theme.Accent };
            for (int i = 0; i < n; i++)
            {
                var fx = Spawn("confetti", at, new Vector2(UnityEngine.Random.Range(-1.4f, 1.4f), UnityEngine.Random.Range(1.2f, 2.6f)), 1.1f, 0.14f, 0.12f, colors[i % colors.Length], 31020);
                if (fx != null) { fx.Gravity = 3.5f; fx.Spin = UnityEngine.Random.Range(-540, 540); }
            }
        }

        /// <summary>A short poof at a building (placed, moved).</summary>
        public void Poof(string uid)
        {
            if (!_buildings.TryGetValue(uid, out var v)) return;
            for (int i = 0; i < 4; i++)
                Spawn("poof", v.Foot + new Vector2(UnityEngine.Random.Range(-0.5f, 0.5f), 0.1f), new Vector2(UnityEngine.Random.Range(-0.4f, 0.4f), 0.3f), 0.5f, 0.25f, 0.6f, new Color(1, 1, 1, 0.85f), 31000);
        }

        // ---- FX pool --------------------------------------------------------------------------------------------------------------

        private Fx Spawn(string kind, Vector2 at, Vector2 vel, float life, float s0, float s1, Color color, int order)
        {
            if (_fx.Count >= MaxFx) { Release(_fx[0]); _fx.RemoveAt(0); }
            var sr = _fxPool.Count > 0 ? _fxPool.Pop() : Sr("Fx", null, Vector2.zero, 0);
            sr.gameObject.SetActive(true);
            sr.sprite = kind == "sprite" ? null : kind == "tile" ? CityArt.Tile() : kind.StartsWith("bubble:", StringComparison.Ordinal)
                ? CityArt.SocialBubble(kind.Substring(7)) : CityArt.Fx(kind);
            sr.sortingOrder = order;
            sr.color = color;
            float scale = s0;
            sr.transform.localScale = new Vector3(scale, scale, 1);
            Place(sr.transform, at, null);
            var fx = new Fx { Sr = sr, P = at, V = vel, Life = life, S0 = s0, S1 = s1, C = color, Gravity = 1.2f };
            _fx.Add(fx);
            if (!Application.isPlaying) { } // edit mode: they stay until the next tick (tests count them)
            return fx;
        }

        private void Release(Fx fx)
        {
            if (fx.Sr == null) return;
            fx.Sr.gameObject.SetActive(false);
            _fxPool.Push(fx.Sr);
        }

        private void UpdateFx(float dt)
        {
            for (int i = _fx.Count - 1; i >= 0; i--)
            {
                var f = _fx[i];
                if (f.Delay > 0)
                {
                    f.Delay -= dt;
                    continue;
                }
                f.T += dt;
                if (f.T >= f.Life) { Release(f); _fx.RemoveAt(i); continue; }
                float k = f.T / f.Life;
                f.V.y -= f.Gravity * dt;
                f.P += f.V * dt;
                float pop = k < 0.15f ? Mathf.Lerp(0.6f, 1.1f, k / 0.15f) : 1;
                float s = Mathf.Lerp(f.S0, f.S1, k) * pop;
                f.Sr.transform.localScale = new Vector3(s, s, 1);
                Place(f.Sr.transform, f.P, null);
                if (f.Spin != 0) f.Sr.transform.localRotation *= Quaternion.Euler(0, 0, f.Spin * f.T);
                f.Sr.color = new Color(f.C.r, f.C.g, f.C.b, f.C.a * (k > 0.6f ? 1 - (k - 0.6f) / 0.4f : 1));
            }
        }

        /// <summary>FX alive (tests).</summary>
        public int FxCount => _fx.Count;

        // ---- queries ---------------------------------------------------------------------------------------------------------------

        /// <summary>Where a building's pins sit (world): over its top.</summary>
        public Vector2? PinAnchor(string uid)
        {
            if (!_buildings.TryGetValue(uid, out var v)) return null;
            return v.Foot + new Vector2(0, v.Height * 0.95f);
        }

        /// <summary>The building's body sprite renderer (tests, showcase), or null.</summary>
        public SpriteRenderer BodyOf(string uid) => _buildings.TryGetValue(uid, out var v) ? v.Body : null;

        /// <summary>How high the building stands (world units, ground to top), or 0.</summary>
        public float HeightOf(string uid) => _buildings.TryGetValue(uid, out var v) ? v.Height : 0;

        public Vector2? FootOf(string uid) => _buildings.TryGetValue(uid, out var v) ? v.Foot : (Vector2?)null;

        public bool HasBuilding(string uid) => _buildings.ContainsKey(uid);
        public int BuildingCount => _buildings.Count;
        public bool HasScaffold(string uid) => _buildings.TryGetValue(uid, out var v) && v.Scaffold != null && v.Scaffold.gameObject.activeSelf;
        public bool IsDim(string uid) => _buildings.TryGetValue(uid, out var v) && v.Built && !v.Active;
        public bool DrillVisible => _drill != null && _drill.gameObject.activeInHierarchy;
        public int LampsLit { get { int n = 0; foreach (var g in _lampGlows) if (g.gameObject.activeSelf) n++; return n; } }
        public int WalkersVisible { get { int n = 0; foreach (var v in _walkers.Values) if (v.Go.activeSelf) n++; return n; } }
        public int MarkCount => _marksUsed;

        /// <summary>Active sprite renderers of the diorama (the ≤ <see cref="SpriteBudget"/> budget).</summary>
        public int ActiveSprites
        {
            get
            {
                int n = 0;
                foreach (var sr in Root.GetComponentsInChildren<SpriteRenderer>(false)) if (sr.enabled && sr.sprite != null) n++;
                return n;
            }
        }

        // ---- debug: footprint outlines -------------------------------------------------------------------------------------------

        private readonly List<LineRenderer> _outlines = new List<LineRenderer>();
        private bool _showFootprints;
        private Material _outlineMat;

        /// <summary>
        /// Debug overlay (alignment checks, showcase): every building's footprint diamond (and the plaza's) outlined over the art,
        /// so its foundation plate's corners can be compared with the tile corners.
        /// </summary>
        public bool ShowFootprints
        {
            get => _showFootprints;
            set { _showFootprints = value; RedrawFootprintOutlines(); }
        }

        private void RedrawFootprintOutlines()
        {
            int used = 0;
            if (_showFootprints)
            {
                var rects = new List<RectInt>();
                foreach (var v in _buildings.Values) if (v.Go != null && v.Go.activeSelf) rects.Add(v.Rect);
                var t = _c.CityTuning;
                rects.Add(new RectInt(t.PlazaX, t.PlazaY, t.PlazaSize, t.PlazaSize));
                foreach (var r in rects)
                {
                    if (used >= _outlines.Count)
                    {
                        var go = new GameObject("FootprintOutline") { layer = Layer };
                        go.transform.SetParent(_content, false);
                        var lr = go.AddComponent<LineRenderer>();
                        if (_outlineMat == null) _outlineMat = new Material(Shader.Find("Sprites/Default"));
                        lr.sharedMaterial = _outlineMat;
                        lr.useWorldSpace = false;
                        lr.loop = true;
                        lr.positionCount = 4;
                        lr.widthMultiplier = 0.025f;
                        lr.startColor = lr.endColor = new Color(1f, 0.1f, 0.35f, 1);
                        lr.sortingOrder = 32600;
                        _outlines.Add(lr);
                    }
                    var line = _outlines[used++];
                    line.gameObject.SetActive(true);
                    float x0 = r.x - 0.5f, y0 = r.y - 0.5f, x1 = r.x + r.width - 0.5f, y1 = r.y + r.height - 0.5f;
                    line.SetPosition(0, OnGround(Pos(x0, y0), 0.08f));
                    line.SetPosition(1, OnGround(Pos(x1, y0), 0.08f));
                    line.SetPosition(2, OnGround(Pos(x1, y1), 0.08f));
                    line.SetPosition(3, OnGround(Pos(x0, y1), 0.08f));
                }
            }
            for (int i = used; i < _outlines.Count; i++) _outlines[i].gameObject.SetActive(false);
        }

        // ---- sprite helpers --------------------------------------------------------------------------------------------------------

        private SpriteRenderer Sr(string name, Sprite sprite, Vector2 pos, int order)
        {
            var go = new GameObject(name) { layer = Layer };
            go.transform.SetParent(_content, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            Place(go.transform, pos, null);
            return sr;
        }

        /// <summary>A standing sprite on a holder at <paramref name="foot"/> (its footprint centre on the holder's origin).</summary>
        private SpriteRenderer Standing(string name, Sprite sprite, Vector2 foot, float maxW, float maxH, int order)
        {
            var holder = new GameObject(name) { layer = Layer };
            holder.transform.SetParent(_content, false);
            var go = new GameObject("Sprite") { layer = Layer };
            go.transform.SetParent(holder.transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sortingOrder = order;
            Lit(sr);
            FitStanding(sr, sprite, maxW, maxH);
            Place(holder.transform, foot, sr);
            if (name != "Ghost") Caster(sr, holder.transform);
            return sr;
        }

        /// <summary>
        /// Seats a building on its w × h footprint (the parent's origin = the footprint centre) and returns how high it stands
        /// (world units, ground to top). Own building art: its foundation plate's bottom face, measured on the PNG
        /// (<see cref="CityPlates"/>), is scaled so its left-to-right corners span the footprint diamond's width exactly (an iso
        /// w × h footprint is (w + h) steps wide whatever the rotation; the City's 2 : 1 <see cref="CityIso"/> matches the art's)
        /// and its centre sits on the footprint centre, mirrored on a rotated footprint. No height cap: a tall building overlaps the
        /// row behind it, depth sorting handles it. Art without a measured plate falls back to the import pivot (SpriteContact.FindPlate)
        /// and its width. Stand-ins: fitted into the footprint width × <see cref="CityArt.BuildingHeight"/>.
        /// </summary>
        public static float FitBuilding(SpriteRenderer sr, Sprite sprite, bool own, int w, int h, bool flip = false)
        {
            float fpW = CityIso.FootprintWidth(w, h);
            if (!own || sprite == null)
            {
                FitStanding(sr, sprite, fpW * 0.92f, CityArt.BuildingHeight(w, h), flip);
                return CityArt.BuildingHeight(w, h);
            }
            if (CityPlates.TryGet(sprite, out var plate))
            {
                CityPlates.Fit(plate, sprite, w, h, flip, out var scale, out var offset);
                sr.sprite = sprite;
                sr.flipX = flip;
                sr.transform.localScale = new Vector3(scale.x, scale.y, 1);
                sr.transform.localPosition = offset;
                float px = sprite.rect.width / Mathf.Max(1, plate.FileW);
                return (sprite.rect.height - plate.Centre.y * px) / sprite.pixelsPerUnit * scale.y;
            }
            var b = sprite.bounds;
            float k = fpW / Mathf.Max(0.01f, b.size.x);
            FitStanding(sr, sprite, b.size.x * k, b.size.y * k, flip);
            var c = SpriteContact.Of(sprite);
            return (sprite.rect.height - c.Y) / sprite.pixelsPerUnit * k;
        }

        /// <summary>
        /// The art of a non-square building is drawn for its unrotated footprint (the plate's long edge on the footprint's long side,
        /// <see cref="BlueprintDef.Width"/> × <see cref="BlueprintDef.Height"/> from the art): on a rotated (swapped) footprint it is mirrored.
        /// </summary>
        public static bool Mirrored(BlueprintDef def, int w, int h) => def != null && def.Width != def.Height && w == def.Height && h == def.Width;

        /// <summary>
        /// Painter's order of every building on the grid: by its front tile (<see cref="Order"/> + 5), then lowered so a building
        /// behind another on either grid axis (all of it at smaller x with overlapping y, or at smaller y with overlapping x) is
        /// always drawn first — a long footprint's front tile alone would put a small building beside it behind it.
        /// </summary>
        public static Dictionary<string, int> SortOrders(IList<CityGridItem> items, Func<float, float, int> order)
        {
            int n = items.Count;
            var ord = new int[n];
            for (int i = 0; i < n; i++) ord[i] = order(items[i].X + items[i].W - 1, items[i].Y + items[i].H - 1) + 5;
            for (int pass = 0; pass <= n; pass++)
            {
                bool changed = false;
                for (int i = 0; i < n; i++)
                    for (int j = 0; j < n; j++)
                        if (i != j && Behind(items[i], items[j]) && ord[i] >= ord[j]) { ord[i] = ord[j] - 1; changed = true; }
                if (!changed) break;
            }
            var res = new Dictionary<string, int>(n);
            for (int i = 0; i < n; i++) res[items[i].Uid] = ord[i];
            return res;
        }

        /// <summary>True if footprint a lies behind b (further up the screen along a grid axis) where their screen shapes can overlap.</summary>
        public static bool Behind(CityGridItem a, CityGridItem b)
        {
            bool xBefore = a.X + a.W <= b.X, yBefore = a.Y + a.H <= b.Y;
            bool xOverlap = a.X < b.X + b.W && b.X < a.X + a.W, yOverlap = a.Y < b.Y + b.H && b.Y < a.Y + a.H;
            return (xBefore && (yOverlap || yBefore)) || (yBefore && xOverlap);
        }

        /// <summary>Fits a sprite into maxW × maxH with its ground contact (<see cref="SpriteContact"/>) on the parent's origin (mirrored on <paramref name="flip"/>).</summary>
        public static void FitStanding(SpriteRenderer sr, Sprite sprite, float maxW, float maxH, bool flip = false)
        {
            sr.sprite = sprite;
            sr.flipX = flip;
            if (sprite == null) return;
            var b = sprite.bounds;
            float k = Mathf.Min(maxW / Mathf.Max(0.01f, b.size.x), maxH / Mathf.Max(0.01f, b.size.y));
            sr.transform.localScale = new Vector3(k, k, 1);
            var c = SpriteContact.Of(sprite);
            float ppu = sprite.pixelsPerUnit;
            float cx = (c.X - sprite.pivot.x) / ppu, cy = (c.Y - sprite.pivot.y) / ppu;
            sr.transform.localPosition = new Vector3((flip ? cx : -cx) * k, -cy * k, 0);
        }

        private static void Destroy(GameObject go)
        {
            if (go == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(go);
            else UnityEngine.Object.DestroyImmediate(go);
        }

        public void SetActive(bool on) { if (Root != null) Root.SetActive(on); }

        public void Dispose()
        {
            if (Disposed) return;
            Disposed = true;
            if (Cam != null) Cam.targetTexture = null;
            if (Target != null) { Target.Release(); UnityEngine.Object.DestroyImmediate(Target); Target = null; }
            if (_terrainTex != null) UnityEngine.Object.DestroyImmediate(_terrainTex);
            if (_gridTex != null) UnityEngine.Object.DestroyImmediate(_gridTex);
            if (_kinds2Tex != null) UnityEngine.Object.DestroyImmediate(_kinds2Tex);
            if (_outlineMat != null) UnityEngine.Object.DestroyImmediate(_outlineMat);
            DisposePlanet();
            if (Root != null) Destroy(Root);
        }
    }
}
