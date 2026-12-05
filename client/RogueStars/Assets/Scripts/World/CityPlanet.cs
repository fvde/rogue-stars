using System.Collections.Generic;
using RogueStars.Client.App;
using RogueStars.Client.World.Terrain;
using UnityEngine;
using UnityEngine.Rendering;

namespace RogueStars.Client.World
{
    /// <summary>
    /// The City is built natively on a 3D planet (owner 2026-12-03: "build the city natively on the 3d planet ... the city may
    /// visually only exist in 3d; the core logic remains untouched"). Its map coordinates (<see cref="CityWorld.Pos"/>, the
    /// rules' grid through the City's 2 : 1 iso) stay the city's logic space; every visual is made on the planet where it
    /// belongs: a map point (x, y) is the ground point (x, 2y) of the city's plane (<see cref="PlaneOf"/>: the iso is an
    /// orthographic look at that plane with depth squashed by 2), bent onto a gently curved raw planet (<see cref="Ground"/>).
    /// <para>Standing things (buildings, aliens, lamps, features, the plaza, FX) stand upright with their bottom edge on their
    /// ground point (<see cref="Place"/>), turned to the camera's view there, lit by the sun (<see cref="Lit"/>), throwing real
    /// shadows (<see cref="Caster"/>); flat things (edit marks) lie on the ground (<see cref="PlaceFlat"/>); the land map and the
    /// build grid are curved meshes. The camera looks down at <see cref="ViewElevation"/>°, about the angle the 2 : 1 art is
    /// drawn for. Per frame only the light moves (<see cref="PlanetPass"/>: the sun, the shadows turned to it).</para>
    /// </summary>
    public sealed partial class CityWorld
    {
        /// <summary>The planet's radius (world units; the city spans about 34 across): a flat, calm curve.</summary>
        public const float PlanetRadius = 45f;
        /// <summary>The camera's angle over the ground (degrees) and its vertical lens.</summary>
        public const float ViewElevation = 32f, PlanetFov = 30f;
        public static readonly Color SpaceColour = new Color32(0x1A, 0x14, 0x30, 255);

        private sealed class ShadowCaster
        {
            public SpriteRenderer Src, Card;
            public Transform Holder, At;
        }

        private GameObject _planetRoot, _sphere;
        private MeshRenderer _land, _gridMesh;
        private Material _landMat, _gridMat, _sphereMat, _litSprite;
        private Texture2D _rawGround;
        private Light _sun;
        private Vector2 _planeOrigin;
        private Vector2 _viewCentre;
        private long _lastNow;
        private Vector3 _sunLocal = new Vector3(0.3f, 0.8f, -0.4f);
        private readonly List<ShadowCaster> _casters = new List<ShadowCaster>();
        private MaterialPropertyBlock _mpb;

        // ---- the planet's geometry ---------------------------------------------------------------------------------------

        /// <summary>A map point on the city's ground plane: (x, 2y), the plaza's centre at (0, 0).</summary>
        public Vector2 PlaneOf(Vector2 flat) => new Vector2(flat.x - _planeOrigin.x, 2 * (flat.y - _planeOrigin.y));

        /// <summary>The map point of a ground-plane point (inverse of <see cref="PlaneOf"/>).</summary>
        public Vector2 FlatOfPlane(Vector2 uv) => new Vector2(uv.x + _planeOrigin.x, uv.y / 2 + _planeOrigin.y);

        private static readonly Vector3 Centre = new Vector3(0, -PlanetRadius, 0);

        /// <summary>
        /// The planet's surface at ground-plane point <paramref name="uv"/> (Root-local; the plaza on top of the planet): its
        /// position (<paramref name="lift"/> above the ground), normal and the plane's east (+u) and north (+v, away from the
        /// camera) there.
        /// </summary>
        public static void Ground(Vector2 uv, float lift, out Vector3 pos, out Vector3 n, out Vector3 east, out Vector3 north)
        {
            float lon = uv.x / PlanetRadius, lat = uv.y / PlanetRadius;
            float cl = Mathf.Cos(lat), sl = Mathf.Sin(lat), co = Mathf.Cos(lon), so = Mathf.Sin(lon);
            n = new Vector3(cl * so, cl * co, sl);
            pos = Centre + n * (PlanetRadius + lift);
            east = new Vector3(co, -so, 0);
            north = new Vector3(-sl * so, -sl * co, cl);
        }

        /// <summary>The ground-plane point of a Root-local direction from the planet's centre (inverse of <see cref="Ground"/>).</summary>
        public static Vector2 PlaneAt(Vector3 n)
        {
            n.Normalize();
            float lat = Mathf.Asin(Mathf.Clamp(n.z, -1, 1)), lon = Mathf.Atan2(n.x, n.y);
            return new Vector2(lon * PlanetRadius, lat * PlanetRadius);
        }

        /// <summary>The planet's surface (Root-local) under a map point, <paramref name="lift"/> above it.</summary>
        public Vector3 OnGround(Vector2 flat, float lift = 0)
        {
            Ground(PlaneOf(flat), lift, out var p, out _, out _, out _);
            return p;
        }

        /// <summary>The camera's view direction over a ground point (its elevation, looking away from the viewer).</summary>
        private static Vector3 ViewAt(Vector3 n, Vector3 north)
        {
            float el = ViewElevation * Mathf.Deg2Rad;
            return (north * Mathf.Cos(el) - n * Mathf.Sin(el)).normalized;
        }

        // ---- placing things ------------------------------------------------------------------------------------------------

        /// <summary>
        /// The city's art is drawn from about 30° above (the iso diamond is twice as wide as deep): a ground depth d shows as d / 2
        /// of the art's height. <see cref="Stand"/> stretches a standing card to the ground's real foreshortening within these limits.
        /// </summary>
        public const float ArtSinElevation = 0.5f;
        /// <summary>How far a ground piece's (the plaza's) height may follow the ground's foreshortening so its floor lies on the ground.</summary>
        public const float GroundMinStretch = 0.3f, GroundMaxStretch = 2.5f;

        /// <summary>A standing card's placement, kept so it follows the camera (<see cref="Stand"/> every frame).</summary>
        private sealed class StandingCard
        {
            public Vector2 Flat;
            public SpriteRenderer Main;
            public float Lift, K = 1;
            public bool Ground;
            /// <summary>Its sprites in the world's order band and their order above the lowest of them (a building's windows, a walker's hat).</summary>
            public SpriteRenderer[] Sprites;
            public int[] Offsets;
            /// <summary>The scale its owner gave it, and the scale last written (a different one now: the owner set a new one).</summary>
            public Vector3 Base, Written;
        }

        private readonly Dictionary<Transform, StandingCard> _standing = new Dictionary<Transform, StandingCard>();

        /// <summary>
        /// Stands <paramref name="t"/> on the planet at map point <paramref name="flat"/>: the bottom edge of <paramref name="main"/>
        /// (its sprite, scaled, in t's own space; null: t's origin) on the ground point under it, <paramref name="lift"/> above it.
        /// Children keep their offsets (up = up). It keeps standing there as the camera moves (<see cref="Stand"/>).
        /// </summary>
        public void Place(Transform t, Vector2 flat, SpriteRenderer main, float lift = 0) => Place(t, flat, main, lift, false);

        /// <summary><see cref="Place"/> for a ground piece (the plaza): its floor follows the ground's foreshortening fully.</summary>
        public void PlaceGround(Transform t, Vector2 flat, SpriteRenderer main) => Place(t, flat, main, 0, true);

        private void Place(Transform t, Vector2 flat, SpriteRenderer main, float lift, bool ground)
        {
            if (t == null) return;
            if (!_standing.TryGetValue(t, out var st)) { st = new StandingCard { Base = t.localScale, Written = t.localScale }; _standing[t] = st; }
            else if (t.localScale != st.Written) st.Base = t.localScale; // its owner set a new scale since (a squash, a flip, a grow)
            st.Ground = ground;
            st.Flat = flat; st.Main = main; st.Lift = lift;
            CaptureSprites(t, st);
            Stand(t, st);
        }

        /// <summary>
        /// Owner 2026-12-03: the buildings turned with the camera (the same iso view anywhere on screen, a rocket drifting off its
        /// pad). A card now faces the camera's actual ray to its ground point (not one fixed view angle), and its height follows how
        /// steeply that ray meets the ground (sin of the angle / <see cref="ArtSinElevation"/>): the art's floor lies on the real
        /// footprint wherever the card is on screen, so cards that stand together on the art's floor stay together.
        /// </summary>
        private void Stand(Transform t, StandingCard st)
        {
            t.localScale = st.Base; // the bottom edge at the intended scale
            var a = BottomOf(t, st.Main);
            // lifted along the ground's up there (a building onto its foundation's top, a walker's hop)
            Ground(PlaneOf(st.Flat + a), st.Lift, out var pos, out var n, out var east, out var north);
            // owner 2026-12-05: a card's turn is fixed to its spot on the planet ("we now see the planet turn under them; their own
            // rotation needs to be fixed relative to the planet surface"): it stands on the ground's up there and faces the view the
            // art is drawn for over that spot — it turns with the planet, never with the camera. Only a ground piece (the plaza)
            // follows the ground's foreshortening in height so its floor lies on the ground; buildings keep the art's size.
            // (a ground piece — the plaza's floor — keeps facing the camera: with its stretch that keeps the floor on the ground from
            // wherever it is seen)
            var rot = st.Ground && Cam != null ? Cam.transform.localRotation : Quaternion.LookRotation(ViewAt(n, north), n);
            float k = 1;
            if (st.Ground)
            {
                // how long the ground's depth looks along the camera's actual line of sight to it (flatter near the horizon)
                var ray = Cam != null ? (pos - Cam.transform.localPosition).normalized : rot * Vector3.forward;
                float depth = Vector3.ProjectOnPlane(north, ray).magnitude;
                k = Mathf.Clamp(depth / ArtSinElevation, GroundMinStretch, GroundMaxStretch);
            }
            var scale = new Vector3(st.Base.x, st.Base.y * k, st.Base.z);
            t.localRotation = rot;
            t.localScale = scale;
            st.Written = scale; st.K = k;
            t.localPosition = pos + rot * new Vector3(-a.x, -a.y * k, 0);
            SortByDepth(st, pos);
        }

        /// <summary>The world's order band (Iso.Order: 30000 − …, a few per object above it); FX, glows and ground marks sit outside it.</summary>
        public const int WorldOrderMin = 20000, WorldOrderMax = 30999;
        /// <summary>Orders per world unit of camera depth (the band holds ~45 units of depth).</summary>
        public const float OrderPerUnit = 20;

        /// <summary>The sprites of a standing card in the world band and their offsets above the lowest (kept when it is re-sorted).</summary>
        private static void CaptureSprites(Transform t, StandingCard st)
        {
            var all = t.GetComponentsInChildren<SpriteRenderer>(true);
            var list = new List<SpriteRenderer>();
            int min = int.MaxValue;
            foreach (var sr in all)
                if (sr.sortingOrder >= WorldOrderMin && sr.sortingOrder <= WorldOrderMax) { list.Add(sr); min = Mathf.Min(min, sr.sortingOrder); }
            st.Sprites = list.ToArray();
            st.Offsets = new int[list.Count];
            for (int i = 0; i < list.Count; i++) st.Offsets[i] = list[i].sortingOrder - min;
        }

        /// <summary>
        /// Owner 2026-12-04 ("fix ordering"): standing things draw by how far their ground contact (the bottom edge) is from the
        /// camera, nearer ones over farther ones — not by their grid cell, which disagrees with the planet's curve and a building's
        /// footprint. The plaza (a ground piece) keeps its own order under everything standing.
        /// </summary>
        private void SortByDepth(StandingCard st, Vector3 ground)
        {
            if (st.Ground || st.Sprites == null || st.Sprites.Length == 0 || Cam == null) return;
            float z = Vector3.Dot(ground - Cam.transform.localPosition, Cam.transform.localRotation * Vector3.forward);
            int baseOrder = Mathf.Clamp(30000 - Mathf.RoundToInt((z - 10) * OrderPerUnit), WorldOrderMin, WorldOrderMax - 20);
            for (int i = 0; i < st.Sprites.Length; i++)
                if (st.Sprites[i] != null) st.Sprites[i].sortingOrder = baseOrder + st.Offsets[i];
        }

        /// <summary>Every standing card faces the camera where it is now (cards of destroyed objects are dropped).</summary>
        private void StandAll()
        {
            _gone.Clear();
            foreach (var kv in _standing)
            {
                if (kv.Key == null) { _gone.Add(kv.Key); continue; }
                Stand(kv.Key, kv.Value);
            }
            foreach (var t in _gone) _standing.Remove(t);
        }

        private readonly List<Transform> _gone = new List<Transform>();

        /// <summary>The height stretch of a standing card now (1: not standing).</summary>
        private float StretchOf(Transform t) => t != null && _standing.TryGetValue(t, out var st) ? st.K : 1;

        /// <summary>The bottom edge's middle of a holder's main sprite, in the holder's parent units (scale applied).</summary>
        private static Vector2 BottomOf(Transform t, SpriteRenderer main)
        {
            if (main == null || main.sprite == null) return Vector2.zero;
            var b = main.sprite.bounds;
            float cx = main.flipX ? -b.center.x : b.center.x;
            if (main.transform == t) return new Vector2(cx * t.localScale.x, b.min.y * t.localScale.y);
            var lt = main.transform;
            var local = (Vector2)lt.localPosition + new Vector2(cx * lt.localScale.x, b.min.y * lt.localScale.y);
            return Vector2.Scale(local, t.localScale);
        }

        /// <summary>Lays <paramref name="t"/> flat on the ground at a map point (its sprite's x across, y away from the camera).</summary>
        public void PlaceFlat(Transform t, Vector2 flat, float lift)
        {
            Ground(PlaneOf(flat), lift, out var p, out var n, out _, out var north);
            t.localPosition = p;
            t.localRotation = Quaternion.LookRotation(-n, north);
        }

        /// <summary>A sprite lit by the City's sun and moon (glows and FX stay as they are: their own light).</summary>
        private void Lit(SpriteRenderer sr)
        {
            if (sr == null || _litSprite == null) return;
            sr.sharedMaterial = _litSprite;
            sr.shadowCastingMode = ShadowCastingMode.Off;
            sr.receiveShadows = false;
        }

        /// <summary>A lit sprite that shines itself (the lamps, the fire): never darker than its art.</summary>
        private void SelfLight(SpriteRenderer sr)
        {
            if (sr == null) return;
            sr.GetPropertyBlock(_mpb);
            _mpb.SetFloat("_SelfLight", 1);
            sr.SetPropertyBlock(_mpb);
        }

        /// <summary>
        /// A real shadow for a standing sprite: its silhouette on an invisible card standing on the holder's ground point, turned
        /// to the sun every frame (<see cref="PlanetPass"/>).
        /// </summary>
        private void Caster(SpriteRenderer src, Transform holder)
        {
            if (src == null || holder == null) return;
            var at = new GameObject("Shadow:" + holder.name) { layer = Layer };
            at.transform.SetParent(_planetRoot.transform, false);
            var card = PlanetSceneView.ShadowCard(at.transform, src.sprite, Layer);
            _casters.Add(new ShadowCaster { Src = src, Card = card, Holder = holder, At = at.transform });
        }

        // ---- building the planet -------------------------------------------------------------------------------------------

        private void BuildPlanet()
        {
            _planeOrigin = FootprintCentre(_c.CityTuning.PlazaX, _c.CityTuning.PlazaY, _c.CityTuning.PlazaSize, _c.CityTuning.PlazaSize);
            _viewCentre = _planeOrigin;
            _planetRoot = new GameObject("Planet") { layer = Layer };
            _planetRoot.transform.SetParent(Root.transform, false);
            _mpb = new MaterialPropertyBlock();

            // the raw planet: a big sphere under the city (its art package's ground, else a generated stand-in)
            _sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _sphere.name = "RawPlanet";
            _sphere.layer = Layer;
            var col = _sphere.GetComponent<Collider>(); if (col != null) Gone(col);
            _sphere.transform.SetParent(_planetRoot.transform, false);
            _sphere.transform.localPosition = Centre;
            _sphere.transform.localScale = Vector3.one * (PlanetRadius - 0.02f) * 2;
            var shader = Resources.Load<Shader>("Planet/PlanetSurface");
            _rawGround = Resources.Load<Texture2D>("Art/City3D/tex_ground") ?? RawGround();
            _sphereMat = new Material(shader) { name = "city_raw_ground", mainTexture = _rawGround };
            _sphereMat.SetFloat("_Cutoff", 0f);
            _sphereMat.mainTextureScale = new Vector2(48, 24);
            var mr = _sphere.GetComponent<MeshRenderer>();
            mr.sharedMaterial = _sphereMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;

            // the city's land map (land, streets, plaza, rubble) and the build grid: curved meshes on the planet. With the home city
            // art pack (owner 2026-12-04) the land is the pack's seamless textures, chosen per spot by the painted kind maps
            var landShader = Resources.Load<Shader>("Planet/CityLand");
            var landTex = City3D("tex_land");
            TexturedLand = landShader != null && landTex != null;
            if (TexturedLand)
            {
                _landMat = new Material(landShader) { name = "city_land_textured" };
                _landMat.SetTexture("_LandTex", landTex);
                _landMat.SetTexture("_StreetTex", City3D("tex_street") ?? landTex);
                _landMat.SetTexture("_PlazaTex", landTex); // owner 2026-12-05: no paved plaza, the campfire stands on the open ground
                _landMat.SetTexture("_WildTex", City3D("tex_wild") ?? _rawGround);
                _landMat.SetTexture("_GardenTex", City3D("tex_garden") ?? landTex);
                _landMat.SetFloat("_Tile", LandTile);
            }
            else _landMat = new Material(shader) { name = "city_land" };
            _landMat.SetFloat("_Cutoff", 0.5f);
            _land = MeshChild("Land", _landMat);
            _gridMat = new Material(shader) { name = "city_grid", color = Color.white };
            _gridMat.SetFloat("_Cutoff", 0.25f);
            _gridMesh = MeshChild("BuildGrid", _gridMat);
            _gridMesh.gameObject.SetActive(false);

            // the sun (the city's own day and night: CityDayNight)
            var sunGo = new GameObject("Sun") { layer = Layer };
            sunGo.transform.SetParent(_planetRoot.transform, false);
            _sun = sunGo.AddComponent<Light>();
            _sun.type = LightType.Directional;
            _sun.cullingMask = 1 << Layer;
            _sun.shadows = LightShadows.Soft;
            _sun.shadowStrength = 0.8f;
            _sun.shadowBias = 0.05f; _sun.shadowNormalBias = 0.3f;

            var sh = Resources.Load<Shader>("Planet/BoardSprite");
            if (sh != null) _litSprite = new Material(sh) { name = "city_sprite_lit" };

            Cam.orthographic = false;
            Cam.fieldOfView = PlanetFov;
            Cam.nearClipPlane = 0.3f;
            Cam.farClipPlane = 400;
            Cam.backgroundColor = SpaceColour;
            Cam.clearFlags = CameraClearFlags.SolidColor;
            WorldBoard.RealLightQuality(true);
            PlaceCamera();
        }

        // ---- the home city art pack's scenery and sky (owner 2026-12-04) ------------------------------------------------------

        private readonly List<GameObject> _scenery = new List<GameObject>();
        private string _sceneryFor;
        private SpriteRenderer _sky;

        /// <summary>Scenery pieces around the city at most (rocks, spires, crystals, decals), within the City's sprite budget.</summary>
        public const int SceneryMax = 16;
        /// <summary>How far past the city map's edge the scenery reaches (flat units).</summary>
        public const float SceneryFar = 6f;

        /// <summary>The scenery's pieces now (tests).</summary>
        public int SceneryCount => _scenery.Count;

        /// <summary>
        /// The raw planet around the city: the pack's rocks, spires and glow crystals standing (lit, with shadows; the crystals glow
        /// at night) and moss / pebble decals lying flat, on a fixed scatter over the map and around it, never on the land that is
        /// yours (<paramref name="onLand"/>: dug land, streets, the plaza and a margin). Rebuilt when the land changes (<paramref name="key"/>).
        /// </summary>
        private void SyncScenery(Rect map, System.Func<Vector2, bool> onLand, string key)
        {
            if (_planetRoot == null || key == _sceneryFor) return;
            _sceneryFor = key;
            foreach (var go in _scenery) if (go != null) Gone(go);
            _scenery.Clear();
            var rocks = Sprites("prop_rock_1", "prop_rock_2", "prop_rock_3", "prop_rock_4");
            var spires = Sprites("prop_spire_1", "prop_spire_2");
            var crystals = Sprites("prop_crystal_1", "prop_crystal_2");
            var decals = Sprites("decal_moss", "decal_pebbles");
            if (rocks.Count + spires.Count + crystals.Count + decals.Count == 0) return;
            var outer = new Rect(map.xMin - SceneryFar, map.yMin - SceneryFar / 2, map.width + 2 * SceneryFar, map.height + SceneryFar);
            const float step = 2.6f;
            // every candidate spot, then the nearest to the plaza first (the budget goes where the player looks)
            var spots = new List<(Vector2 at, int ix, int iy)>();
            for (float y = outer.yMin; y < outer.yMax; y += step / 2)
                for (float x = outer.xMin; x < outer.xMax; x += step)
                {
                    int ix = Mathf.RoundToInt(x * 10), iy = Mathf.RoundToInt(y * 10);
                    if (WorldBoard.Hash(31, ix, iy, 0) > 0.3f) continue; // sparse
                    var at = new Vector2(x + (WorldBoard.Hash(31, ix, iy, 1) - 0.5f) * step, y + (WorldBoard.Hash(31, ix, iy, 2) - 0.5f) * step / 2);
                    if (onLand(at)) continue; // never on your land
                    spots.Add((at, ix, iy));
                }
            spots.Sort((a, b) => (a.at - _planeOrigin).sqrMagnitude.CompareTo((b.at - _planeOrigin).sqrMagnitude));
            int n = 0;
            foreach (var (at, ix, iy) in spots)
            {
                if (n >= SceneryMax) break;
                float pick = WorldBoard.Hash(31, ix, iy, 3), size = WorldBoard.Hash(31, ix, iy, 4);
                bool flip = WorldBoard.Hash(31, ix, iy, 5) > 0.5f;
                if (pick < 0.3f && decals.Count > 0) Decal(decals[(ix + iy & 0x7fffffff) % decals.Count], at, Mathf.Lerp(1.6f, 2.6f, size));
                else if (pick < 0.68f && rocks.Count > 0) Prop(rocks[(ix * 3 + iy & 0x7fffffff) % rocks.Count], at, Mathf.Lerp(0.9f, 1.7f, size), flip, false);
                else if (pick < 0.86f && crystals.Count > 0) Prop(crystals[(ix + iy * 5 & 0x7fffffff) % crystals.Count], at, Mathf.Lerp(0.8f, 1.3f, size), flip, true);
                else if (spires.Count > 0) Prop(spires[(ix + iy & 0x7fffffff) % spires.Count], at, Mathf.Lerp(2.2f, 3.2f, size), flip, false);
                else continue;
                n++;
            }
        }

        private static List<Sprite> Sprites(params string[] ids)
        {
            var list = new List<Sprite>();
            foreach (var id in ids) { var s = Resources.Load<Sprite>("Art/City3D/" + id); if (s != null) list.Add(s); }
            return list;
        }

        /// <summary>A standing piece, <paramref name="height"/> ground units tall, its ground contact on <paramref name="flat"/>.</summary>
        private void Prop(Sprite sprite, Vector2 flat, float height, bool flip, bool glow)
        {
            var holder = new GameObject("Scenery:" + sprite.name) { layer = Layer };
            holder.transform.SetParent(_planetRoot.transform, false);
            var sr = new GameObject("Sprite") { layer = Layer }.AddComponent<SpriteRenderer>();
            sr.transform.SetParent(holder.transform, false);
            sr.sprite = sprite; sr.flipX = flip; sr.sortingOrder = 29000;
            float k = height / Mathf.Max(0.01f, sprite.bounds.size.y);
            sr.transform.localScale = new Vector3(k, k, 1);
            Lit(sr);
            if (glow) SelfLight(sr); // the glow crystals light themselves at night
            Place(holder.transform, flat, sr);
            Caster(sr, holder.transform);
            _scenery.Add(holder);
        }

        /// <summary>A decal lying flat on the raw ground, <paramref name="width"/> ground units wide.</summary>
        private void Decal(Sprite sprite, Vector2 flat, float width)
        {
            var sr = new GameObject("Scenery:" + sprite.name) { layer = Layer }.AddComponent<SpriteRenderer>();
            sr.transform.SetParent(_planetRoot.transform, false);
            sr.sprite = sprite; sr.sortingOrder = -29995;
            float k = width / Mathf.Max(0.01f, sprite.bounds.size.x);
            sr.transform.localScale = new Vector3(k, k, 1);
            Lit(sr);
            PlaceFlat(sr.transform, flat, 0.03f);
            _scenery.Add(sr.gameObject);
        }

        /// <summary>The pack's sky behind the planet (a sprite on the camera's far plane, filling the view), else the plain space colour.</summary>
        private void SyncSky()
        {
            if (Cam == null) return;
            if (_sky == null)
            {
                var sprite = Resources.Load<Sprite>("Art/City3D/sky_city");
                if (sprite == null) return;
                var go = new GameObject("CitySky") { layer = Layer };
                go.transform.SetParent(Cam.transform, false);
                _sky = go.AddComponent<SpriteRenderer>();
                _sky.sprite = sprite;
                _sky.sortingOrder = -32000;
            }
            float far = Cam.farClipPlane * 0.9f;
            float h = 2 * far * Mathf.Tan(Cam.fieldOfView * Mathf.Deg2Rad / 2), w = h * Mathf.Max(0.1f, Cam.aspect);
            var b = _sky.sprite.bounds.size;
            float k = Mathf.Max(w / b.x, h / b.y);
            _sky.transform.localPosition = new Vector3(0, 0, far);
            _sky.transform.localRotation = Quaternion.identity;
            _sky.transform.localScale = new Vector3(k, k, 1);
        }

        /// <summary>Whether the land is drawn with the home city art pack's textures (CityLand shader), else the painted colours.</summary>
        public bool TexturedLand { get; private set; }
        /// <summary>Ground units per tile of the land textures (a cell is ~1.2).</summary>
        public const float LandTile = 3f;

        /// <summary>A texture of the home city art pack (Art/City3D), or null while it is missing.</summary>
        public static Texture2D City3D(string id) => Resources.Load<Texture2D>("Art/City3D/" + id);

        private MeshRenderer MeshChild(string name, Material mat)
        {
            var go = new GameObject(name) { layer = Layer };
            go.transform.SetParent(_planetRoot.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = new Mesh { name = name };
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
            return mr;
        }

        /// <summary>A stand-in for the raw ground until its art lands: dusty ochre-violet soil with soft blotches and specks.</summary>
        private static Texture2D RawGround()
        {
            const int S = 128;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, true) { name = "city_raw_ground", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var px = new Color32[S * S];
            var a = new Color(0.47f, 0.36f, 0.42f); var b = new Color(0.56f, 0.44f, 0.40f);
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float u = x / (float)S * Mathf.PI * 2, v = y / (float)S * Mathf.PI * 2;
                    float k = 0.5f + 0.25f * Mathf.Sin(u * 2 + Mathf.Sin(v * 3)) * Mathf.Cos(v * 2) + 0.15f * Mathf.Sin(u * 5 + v * 3);
                    uint h = (uint)(x * 73856093 ^ y * 19349663); h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                    float speck = (h & 255) < 10 ? -0.1f : (h & 255) > 248 ? 0.07f : 0;
                    var c = Color.Lerp(a, b, Mathf.Clamp01(k)) * (1 + speck);
                    px[y * S + x] = (Color32)new Color(c.r, c.g, c.b, 1);
                }
            tex.SetPixels32(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>The land map and the build grid laid on the planet: curved patches over their textures' map rects.</summary>
        private void LayPlanetMaps(Rect land, Rect grid, Texture2D kinds2 = null)
        {
            _landMat.mainTexture = _terrainTex;
            if (TexturedLand && kinds2 != null) _landMat.SetTexture("_Kinds2", kinds2);
            _gridMat.mainTexture = _gridTex;
            Patch(_land.GetComponent<MeshFilter>().sharedMesh, land, 0.02f);
            Patch(_gridMesh.GetComponent<MeshFilter>().sharedMesh, grid, 0.05f);
        }

        private void Patch(Mesh mesh, Rect flat, float lift)
        {
            const int N = 56;
            var verts = new Vector3[(N + 1) * (N + 1)];
            var norms = new Vector3[verts.Length];
            var uvs = new Vector2[verts.Length];
            var ground = new Vector2[verts.Length]; // the ground plane point (the land textures tile in ground units)
            for (int j = 0; j <= N; j++)
                for (int i = 0; i <= N; i++)
                {
                    float fx = i / (float)N, fy = j / (float)N;
                    var p = new Vector2(flat.xMin + fx * flat.width, flat.yMin + fy * flat.height);
                    Ground(PlaneOf(p), lift, out var pos, out var n, out _, out _);
                    int k = j * (N + 1) + i;
                    verts[k] = pos; norms[k] = n; uvs[k] = new Vector2(fx, fy); ground[k] = PlaneOf(p);
                }
            var tris = new int[N * N * 6];
            int t = 0;
            for (int j = 0; j < N; j++)
                for (int i = 0; i < N; i++)
                {
                    int a = j * (N + 1) + i, b = a + 1, c = a + N + 1, d = c + 1;
                    tris[t++] = a; tris[t++] = c; tris[t++] = b;
                    tris[t++] = b; tris[t++] = c; tris[t++] = d;
                }
            mesh.Clear();
            mesh.vertices = verts; mesh.normals = norms; mesh.uv = uvs; mesh.uv2 = ground; mesh.triangles = tris;
            mesh.RecalculateBounds();
        }

        // ---- camera ---------------------------------------------------------------------------------------------------------

        /// <summary>
        /// The camera over the view's centre: <see cref="ViewElevation"/>° above the ground, looking away from the viewer (+v),
        /// as far back as the view's <see cref="Width"/> asks (the width shown at the centre).
        /// </summary>
        private void PlaceCamera()
        {
            if (_planetRoot == null) return;
            Ground(PlaneOf(_viewCentre), 0, out var focus, out var n, out _, out var north);
            var dir = ViewAt(n, north);
            float hfov = 2 * Mathf.Atan(Mathf.Tan(PlanetFov * Mathf.Deg2Rad / 2) * Mathf.Max(0.1f, Cam.aspect));
            float dist = Width / 2 / Mathf.Tan(hfov / 2);
            Cam.fieldOfView = PlanetFov;
            Cam.transform.localPosition = focus - dir * dist;
            Cam.transform.localRotation = Quaternion.LookRotation(dir, Vector3.ProjectOnPlane(n, dir).normalized);
            SyncSky();
        }

        private Vector2 PlanetToOverlay(Vector2 local, Vector2 size)
        {
            var vp = ViewportOf(OnGround(local));
            return new Vector2(vp.x * size.x, -(1 - vp.y) * size.y);
        }

        /// <summary>A Root-local point's viewport position (0..1, y up), worked out in the city's own frame.</summary>
        private Vector2 ViewportOf(Vector3 local)
        {
            var c = Quaternion.Inverse(Cam.transform.localRotation) * (local - Cam.transform.localPosition);
            float ty = Mathf.Tan(Cam.fieldOfView * Mathf.Deg2Rad / 2), tx = ty * Cam.aspect;
            float z = Mathf.Abs(c.z) < 1e-5f ? 1e-5f : c.z;
            return new Vector2(0.5f + c.x / (z * tx) / 2, 0.5f + c.y / (z * ty) / 2);
        }

        private Vector2 PlanetFromOverlay(Vector2 px, Vector2 size)
        {
            float vx = px.x / Mathf.Max(1, size.x), vy = 1 + px.y / Mathf.Max(1, size.y);
            // in the city's own frame (the camera is Root's child): the world lies thousands of units out, where floats lose
            // a tap's precision
            var o = Cam.transform.localPosition;
            float ty = Mathf.Tan(Cam.fieldOfView * Mathf.Deg2Rad / 2), tx = ty * Cam.aspect;
            var d = (Cam.transform.localRotation * new Vector3((2 * vx - 1) * tx, (2 * vy - 1) * ty, 1)).normalized;
            // the ray against the planet (the nearer hit); past the horizon: the point where it passes closest
            var oc = o - Centre;
            float b = Vector3.Dot(oc, d), cc = oc.sqrMagnitude - PlanetRadius * PlanetRadius, disc = b * b - cc;
            float t = disc >= 0 ? -b - Mathf.Sqrt(disc) : -b;
            var hit = o + d * Mathf.Max(0, t);
            return FlatOfPlane(PlaneAt(hit - Centre));
        }

        // ---- light ----------------------------------------------------------------------------------------------------------

        /// <summary>
        /// The sun over the city by its own clock (CityDayNight: 12 minutes of day, dusk, 5 of night, dawn): a readable sun 35° to
        /// 60° up, arcing over the back of the city from the back-left to the back-right, so the shadows fall towards the viewer
        /// where they show; the moon stands back-right at 40° and the lamps and windows glow.
        /// </summary>
        private void PlanetLight()
        {
            if (_sun == null) return;
            long t = CityDayNight.InCycle(_lastNow);
            float day = CityDayNight.DayMs + CityDayNight.DuskMs;
            float u = Mathf.Clamp01(t / day);
            float dark = Darkness;
            float el = Mathf.Lerp(35 + 25 * Mathf.Sin(u * Mathf.PI), 40, dark);
            float az = dark > 0.5f ? 30 : Mathf.Lerp(-70, 70, u);
            Ground(PlaneOf(_viewCentre), 0, out _, out var n, out var east, out var north);
            float e = el * Mathf.Deg2Rad, a = az * Mathf.Deg2Rad;
            _sunLocal = (Mathf.Sin(e) * n + Mathf.Cos(e) * (Mathf.Sin(a) * east + Mathf.Cos(a) * north)).normalized;
            var sunCol = Color.Lerp(Color.Lerp(new Color(1f, 0.72f, 0.5f), new Color(1f, 0.95f, 0.86f), Mathf.InverseLerp(35, 55, el)), WorldBoard.MoonColor, dark);
            float intensity = Mathf.Lerp(1.15f, 0.42f, dark);
            _sun.transform.localRotation = Quaternion.LookRotation(-_sunLocal, n);
            _sun.color = sunCol; _sun.intensity = intensity;
            _sun.shadowStrength = Mathf.Lerp(0.8f, 0.5f, dark);
            _sun.shadows = GraphicsQuality.Level == GraphicsLevel.High ? LightShadows.Soft : GraphicsQuality.Level == GraphicsLevel.Medium ? LightShadows.Hard : LightShadows.None;
            Shader.SetGlobalFloat("_RsNight", dark);
            Shader.SetGlobalColor("_RsLight", sunCol * intensity);
            Shader.SetGlobalVector("_RsSunDir", Root.transform.TransformDirection(_sunLocal));
            WorldBoard.RealLightQuality(true);
        }

        /// <summary>
        /// Per frame only the light moves: the sun by the clock, every shadow card on its holder's ground point turned to it
        /// (its silhouette's bottom edge on the ground), the build grid with build mode.
        /// </summary>
        public void PlanetPass()
        {
            if (_planetRoot == null || Disposed) return;
            PlanetLight();
            StandAll();
            if (_gridMesh != null && _gridMesh.gameObject.activeSelf != _edit) _gridMesh.gameObject.SetActive(_edit);
            for (int i = _casters.Count - 1; i >= 0; i--)
            {
                var c = _casters[i];
                if (c.Src == null || c.Holder == null)
                {
                    if (c.At != null) Destroy(c.At.gameObject);
                    _casters.RemoveAt(i);
                    continue;
                }
                bool show = c.Src.enabled && c.Src.gameObject.activeInHierarchy && c.Src.sprite != null && c.Src.color.a > 0.5f;
                if (c.At.gameObject.activeSelf != show) c.At.gameObject.SetActive(show);
                if (!show) continue;
                // the ground point under the holder: its main sprite's bottom edge (Place put it there)
                var a = BottomOf(c.Holder, c.Src);
                var ground = c.Holder.localPosition + c.Holder.localRotation * new Vector3(a.x, a.y, 0);
                var gn = (ground - Centre).normalized;
                c.At.localPosition = Centre + gn * PlanetRadius;
                c.Card.sprite = c.Src.sprite;
                var sc = c.Src.transform.lossyScale;
                sc.y /= StretchOf(c.Holder); // the shadow keeps the art's own height (the card's view stretch is not the object's)
                c.Card.transform.localScale = new Vector3(sc.x, sc.y, 1);
                PlanetSceneView.FaceSun(c.Card, Root.transform, gn, _sunLocal, c.Src.flipX);
                var sb = c.Src.sprite.bounds;
                float cx = c.Src.flipX ? -sb.center.x : sb.center.x;
                c.Card.transform.localPosition = c.Card.transform.localRotation * new Vector3(-cx * sc.x, -sb.min.y * sc.y, 0);
            }
        }

        /// <summary>Destroys a component or asset (immediately outside play mode: the edit-mode tests build the City too).</summary>
        private static void Gone(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
        }

        private void DisposePlanet()
        {
            if (_planetRoot == null) return;
            foreach (var mat in new[] { _landMat, _gridMat, _sphereMat, _litSprite }) if (mat != null) Gone(mat);
            if (_rawGround != null && _rawGround.name == "city_raw_ground") Gone(_rawGround);
            _casters.Clear();
            _standing.Clear();
            WorldBoard.RealLightQuality(false);
        }
    }
}
