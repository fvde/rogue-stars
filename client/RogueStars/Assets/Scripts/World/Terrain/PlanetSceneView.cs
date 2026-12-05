using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RogueStars.Client.World.Terrain
{
    /// <summary>
    /// The living scenery of a 3D board's ground (owner 2026-12-03: "put it all together; critters animated, roaming the map in a
    /// believable way"): the map's placed pieces (<see cref="PlanetScenery"/>) as sprites standing on the curved ground (or lying
    /// on it), each with a soft contact shadow; smoke from vents and volcanoes, glowing crystals, splashing lava pools, embers over
    /// fissures and ash drifting through the air (particles only near the camera); and the biome's critters roaming around the
    /// path (<see cref="Critter"/>). Drawn by the ground camera with depth: hills hide what stands behind them. Positions follow
    /// the terrain shader's wrap (strip s / t / h onto the planet of radius R, the board root's frame).
    /// </summary>
    public sealed class PlanetSceneView
    {
        private sealed class Piece
        {
            public ScenePiece P; public SceneGroup G; public SpriteRenderer Sr; public MeshRenderer Blob;
            public Vector3 Pos, N, ES; public GameObject Fx; public float Phase; public bool Shown, Placed; public SpriteRenderer Card; public Light Lamp, OwnLamp;
        }

        private sealed class Beast { public Critter C; public SpriteRenderer Sr; public MeshRenderer Blob; public SpriteRenderer Card; public float BaseScale; public bool Flip; }

        private sealed class Crater { public Vector3 Pos, N; public float Size; public GameObject Fx; public Light Lamp; }
        private sealed class Spot { public AreaSpot A; public Vector3 Pos, N; public GameObject Fx; public Light Lamp; public float Phase; }
        private readonly List<Spot> _spots = new List<Spot>();

        private readonly Transform _root;
        private readonly int _layer;
        private readonly SceneSet _set;
        private readonly PlanetSurfaceGen.Result _r;
        private readonly CritterGround _ground;
        private readonly List<Piece> _pieces = new List<Piece>();
        private readonly List<Beast> _beasts = new List<Beast>();
        private readonly List<Crater> _craters = new List<Crater>();
        private readonly Dictionary<(int, int), List<Vector3>> _blocks = new Dictionary<(int, int), List<Vector3>>();
        private float _R;
        private ParticleSystem _ash;
        private readonly MaterialPropertyBlock _mpb = new MaterialPropertyBlock();

        /// <summary>Pieces and critters show within this distance of the camera; particles within <see cref="FxRange"/>; critters move within <see cref="LiveRange"/> of the worm's spot.</summary>
        public const float ShowRange = 190, FxRange = 55, LiveRange = 70;
        public static readonly Color Haze = new Color(0.62f, 0.42f, 0.5f, 1);

        public int PieceCount => _pieces.Count;
        /// <summary>Pieces with a sprite now (a streamed board: only those near the worm).</summary>
        public int RealizedCount { get { int n = 0; foreach (var pc in _pieces) if (pc.Sr != null) n++; return n; } }
        public int CritterCount => _beasts.Count;
        public int ActiveFx { get; private set; }

        private static readonly Dictionary<string, Sprite> Sprites = new Dictionary<string, Sprite>();
        private static readonly Dictionary<string, Vector2> Visible = new Dictionary<string, Vector2>(); // the art's opaque size (world units at scale 1)
        private static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
        private static Mesh _quad, _blobMesh;
        private static Material _blobMat;

        /// <summary>
        /// A Looping path's lap along s (0 = none). Then the props stream (owner 2026-12-05: the ground, geometry and tiles stay,
        /// the assets come and go): a piece's sprite and shadow card exist only within <see cref="StreamIn"/> of the worm's spot
        /// along the ring, and go again past <see cref="StreamOut"/>; its particles and lamp already live only near the camera.
        /// </summary>
        private readonly float _wrap;
        public const float StreamIn = 50, StreamOut = 60; // the limb of a radius-27.5 planet is ~43 along the ground from the worm

        public PlanetSceneView(Transform parent, int layer, SceneSet set, PlanetSurfaceGen.Result r, float radius, IList<Vector2> tiles, int seed, float wrap = 0)
        {
            _set = set; _r = r; _R = radius; _layer = layer; _wrap = wrap;
            var go = new GameObject("Scenery") { layer = layer };
            go.transform.SetParent(parent, false);
            _root = go.transform;
            _ground = new CritterGround { Height = r.GroundAt, Lava = r.LavaAt, Slope = r.SlopeAt, PathDistance = r.PathDistance };
            // walkers go round the props and the lava pools, and keep clear of each other
            foreach (var p in r.Scenery)
            {
                var gp = set.Groups[p.Group];
                if (gp.Flat && gp.Fx != SceneFx.Splash) continue; // a crack or crater is walked over; a lava pool is not
                float rad = p.Size * (gp.Flat ? 0.45f : 0.38f);
                var key = (Mathf.FloorToInt(p.S / 4), Mathf.FloorToInt(p.T / 4));
                if (!_blocks.TryGetValue(key, out var l)) _blocks[key] = l = new List<Vector3>();
                l.Add(new Vector3(p.S, p.T, rad));
            }
            _ground.Blocked = (s, t, me) =>
            {
                int cx = Mathf.FloorToInt(s / 4), cy = Mathf.FloorToInt(t / 4);
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                        if (_blocks.TryGetValue((cx + dx, cy + dy), out var l))
                            foreach (var b in l) { float rr = b.z + me; if ((b.x - s) * (b.x - s) + (b.y - t) * (b.y - t) < rr * rr) return true; }
                return false;
            };
            _ground.Crowded = (who, at) =>
            {
                foreach (var b in _beasts)
                {
                    var o = b.C;
                    if (o == who || o.Kind.Flies || who.Kind.Flies) continue;
                    float rr = (o.Kind.Size + who.Kind.Size) * 0.4f;
                    if ((o.Pos - at).sqrMagnitude < rr * rr && (o.Pos - at).sqrMagnitude < (o.Pos - who.Pos).sqrMagnitude) return true; // only blocks when getting closer
                }
                return false;
            };
            foreach (var p in r.Scenery) AddPiece(p);
            foreach (var v in r.Volcanoes) _craters.Add(new Crater { Size = v.z });
            foreach (var a in r.Spots) _spots.Add(new Spot { A = a, Phase = (a.S * 3.7f + a.T * 1.3f) % 6.28f });
            SpawnCritters(tiles, seed);
            Place();
        }

        // ---- art -----------------------------------------------------------------------------------------------------------

        private Sprite Art(string id)
        {
            // keyed by the biome's folder: the packs share ids (prop_landmark, prop_boulder_1 …), each has its own art
            string key = _set.Folder + id;
            if (Sprites.TryGetValue(key, out var s) && s != null) return s;
            s = Resources.Load<Sprite>(key);
            Sprites[key] = s;
            if (s != null && !Visible.ContainsKey(key))
            {
                var o = RogueStars.Client.UiKit.KitArt.OpaqueRect(s);
                Visible[key] = o.width > 0 ? new Vector2(o.width, o.height) / s.pixelsPerUnit : (Vector2)s.bounds.size;
            }
            return s;
        }

        private Vector2 VisibleSize(string id) => Visible.TryGetValue(_set.Folder + id, out var v) ? v : Vector2.one;

        private Material FxMat(string tex, bool additive)
        {
            string key = _set.Folder + tex + (additive ? "+" : ""); // per biome: the packs share particle ids
            if (Mats.TryGetValue(key, out var m) && m != null) return m;
            var shader = Resources.Load<Shader>("Planet/ParticleSprite");
            m = new Material(shader) { mainTexture = Resources.Load<Texture2D>(_set.Folder + tex), name = "fx_" + key };
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            return Mats[key] = m;
        }

        private static Material _glowMat;

        /// <summary>A soft round glow (owner 2026-12-03: fx_glow is a star sparkle and drew a big star on the lava pools).</summary>
        private static Material GlowMat()
        {
            if (_glowMat != null) return _glowMat;
            const int S = 64;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "soft_glow" };
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float d = new Vector2(x + 0.5f - S / 2f, y + 0.5f - S / 2f).magnitude / (S / 2f);
                    float a = Mathf.Clamp01(1 - d); a = a * a * (3 - 2 * a);
                    px[y * S + x] = new Color(1, 1, 1, a * a);
                }
            tex.SetPixels(px); tex.Apply(false);
            _glowMat = new Material(Resources.Load<Shader>("Planet/ParticleSprite")) { mainTexture = tex, name = "fx_soft_glow" };
            _glowMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            _glowMat.SetFloat("_DstBlend", (float)BlendMode.One);
            return _glowMat;
        }

        private static Mesh Quad()
        {
            if (_quad != null) return _quad;
            _quad = new Mesh { name = "scene_quad" };
            _quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(-0.5f, 0.5f, 0) };
            _quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            _quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            return _quad;
        }

        private MeshRenderer Blob(string name)
        {
            if (_blobMesh == null)
            {
                _blobMesh = new Mesh { name = "scene_blob" };
                _blobMesh.vertices = new[] { new Vector3(-0.5f, 0, -0.5f), new Vector3(0.5f, 0, -0.5f), new Vector3(0.5f, 0, 0.5f), new Vector3(-0.5f, 0, 0.5f) };
                _blobMesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
                _blobMesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            }
            if (_blobMat == null) _blobMat = new Material(Resources.Load<Shader>("Planet/BlobShadow"));
            var go = new GameObject(name) { layer = _layer };
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = _blobMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _blobMat; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
            return mr;
        }

        private static Material _spriteMat;

        private SpriteRenderer Sprite(string name, Sprite art, float pull)
        {
            var go = new GameObject(name) { layer = _layer };
            go.transform.SetParent(_root, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = art;
            if (_spriteMat == null) { var sh = Resources.Load<Shader>("Planet/SceneSprite"); if (sh != null) _spriteMat = new Material(sh) { name = "scene_sprite" }; }
            if (_spriteMat != null)
            {
                sr.sharedMaterial = _spriteMat;
                // nearer in depth by about its foot's depth on a slope: the ground never cuts into it, a hill in front still hides it
                sr.GetPropertyBlock(_mpb); _mpb.SetFloat("_Pull", pull); sr.SetPropertyBlock(_mpb);
            }
            return sr;
        }

        public static readonly Color SunTint = new Color(1f, 0.95f, 0.88f, 1), ShadeTint = new Color(0.52f, 0.42f, 0.58f, 1);

        private static Material _cardMat;

        /// <summary>
        /// The invisible stand-in that throws a flat sprite's REAL shadow (owner 2026-12-03): the same silhouette (alpha cut out),
        /// turned towards the sun every frame (<see cref="FaceSun"/>), casting only.
        /// </summary>
        public static SpriteRenderer ShadowCard(Transform under, Sprite art, int layer)
        {
            if (_cardMat == null) { var sh = Resources.Load<Shader>("Planet/ShadowCard"); if (sh != null) _cardMat = new Material(sh) { name = "shadow_card" }; }
            var go = new GameObject("ShadowCard") { layer = layer };
            go.transform.SetParent(under, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = art;
            if (_cardMat != null) sr.sharedMaterial = _cardMat;
            sr.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            sr.receiveShadows = false;
            return sr;
        }

        /// <summary>Turns a shadow card (board-root frame) to face the sun: its silhouette, upright on the ground's normal.</summary>
        public static void FaceSun(SpriteRenderer card, Transform root, Vector3 n, Vector3 sun, bool flip)
        {
            if (card == null) return;
            var towards = Vector3.ProjectOnPlane(sun, n);
            if (towards.sqrMagnitude < 1e-6f) towards = Vector3.ProjectOnPlane(Vector3.forward, n);
            card.transform.rotation = root.rotation * Quaternion.LookRotation(towards.normalized, n);
            card.flipX = flip;
        }

        /// <summary>A critter's shadow card in its own frame: side-view art along its heading (nose first), front-view art across it.</summary>
        public static void FaceHeading(SpriteRenderer card, Transform root, Vector3 n, Vector3 heading, CritterView view)
        {
            if (card == null) return;
            var h = Vector3.ProjectOnPlane(heading, n);
            if (h.sqrMagnitude < 1e-6f) return;
            h.Normalize();
            // a card's right (its art's +x) = Cross(up, forward): forward = Cross(heading, n) puts the art's right along the heading
            var forward = view == CritterView.Side ? Vector3.Cross(h, n) : h;
            card.transform.rotation = root.rotation * Quaternion.LookRotation(forward, n);
            card.flipX = false;
        }

        private Light Lamp(Transform parent, Vector3 pos, float range, int layer)
        {
            var go = new GameObject("Lamp") { layer = layer };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = _set.LightColor; // the biome's own light (lava: a deep red-orange, owner 2026-12-03: stronger, redder)
            l.range = range;
            l.intensity = 2.4f;
            l.shadows = LightShadows.None;
            l.cullingMask = 1 << layer;
            l.renderMode = LightRenderMode.ForcePixel;
            return l;
        }

        // ---- the surface ---------------------------------------------------------------------------------------------------

        /// <summary>A strip point on the planet (the terrain shader's wrap): position, normal, and the along-equator direction.</summary>
        public void Point(float s, float t, float h, out Vector3 pos, out Vector3 n, out Vector3 es)
        {
            float lon = s / _R, lat = Mathf.Clamp(t / _R, -1.45f, 1.45f);
            float sl = Mathf.Sin(lon), cl = Mathf.Cos(lon), sa = Mathf.Sin(lat), ca = Mathf.Cos(lat);
            n = new Vector3(ca * sl, sa, ca * cl);
            pos = n * (_R + h);
            es = new Vector3(cl, 0, -sl);
        }

        /// <summary>The planet's radius changed (the camera knobs): everything moves with it.</summary>
        public void SetRadius(float radius)
        {
            if (Mathf.Abs(radius - _R) < 1e-3f) return;
            _R = radius;
            Place();
        }

        private void Place()
        {
            foreach (var pc in _pieces)
            {
                Point(pc.P.S, pc.P.T, pc.P.H, out pc.Pos, out pc.N, out pc.ES);
                pc.Placed = true;
                if (pc.Blob != null)
                {
                    pc.Blob.transform.localPosition = pc.Pos + pc.N * 0.02f;
                    pc.Blob.transform.localRotation = Quaternion.LookRotation(pc.ES, pc.N);
                }
                if (pc.Sr != null) PlaceFlat(pc);
            }
            foreach (var sp in _spots)
            {
                Point(sp.A.S, sp.A.T, _r.GroundAt(sp.A.S, sp.A.T), out var sp0, out var sn, out _);
                sp.Pos = sp0; sp.N = sn;
            }
            for (int i = 0; i < _craters.Count; i++)
            {
                var v = _r.Volcanoes[i];
                Point(v.x, v.y, _r.GroundAt(v.x, v.y), out var p, out var n, out _);
                _craters[i].Pos = p; _craters[i].N = n;
            }
        }

        private void AddPiece(ScenePiece p)
        {
            var g = _set.Groups[p.Group];
            if (Art(p.Id) == null) return;
            var pc = new Piece { P = p, G = g, Phase = (p.S * 7.1f + p.T * 3.3f) % 6.28f };
            if (_wrap <= 0) Realize(pc); // a streamed board makes its pieces when the worm comes near (Tick)
            _pieces.Add(pc);
        }

        /// <summary>The piece's sprite and its shadow card (a streamed piece: when it comes within <see cref="StreamIn"/>).</summary>
        private void Realize(Piece pc)
        {
            var p = pc.P; var g = pc.G; var art = Art(p.Id);
            var sr = Sprite("Piece:" + p.Id, art, g.Flat ? FlatPull : 0.35f + p.Size * 0.3f);
            var vis = VisibleSize(p.Id);
            float k = g.Flat ? p.Size / Mathf.Max(0.01f, vis.x) : p.Size / Mathf.Max(0.01f, vis.y);
            sr.transform.localScale = new Vector3(k, k, 1);
            sr.flipX = p.Flip;
            pc.Sr = sr;
            pc.Shown = true;
            if (pc.Blob != null) pc.Blob.gameObject.SetActive(true);
            // its real shadow: the silhouette turned to the sun (lying pieces throw none)
            if (!g.Flat) pc.Card = ShadowCard(sr.transform, art, _layer);
            if (pc.Placed) PlaceFlat(pc);
        }

        /// <summary>A streamed piece out of reach: its sprite, shadow card, particles and lamp go (its data stays).</summary>
        private void Unrealize(Piece pc)
        {
            DropFx(pc);
            if (pc.OwnLamp != null) { Kill(pc.OwnLamp.gameObject); pc.OwnLamp = null; }
            if (pc.Sr != null) Kill(pc.Sr.gameObject); // the shadow card is its child
            if (pc.Blob != null) pc.Blob.gameObject.SetActive(false);
            pc.Sr = null; pc.Card = null; pc.Shown = false;
        }

        /// <summary>The worm's distance along the ring to a streamed piece (the lap wraps).</summary>
        private float RingDistance(float s, float spotS)
        {
            float d = Mathf.Abs(Mathf.Repeat(s - spotS, _wrap));
            return Mathf.Min(d, _wrap - d);
        }

        /// <summary>
        /// How much nearer in depth a lying piece (a lava pool, a crack, a crater) is drawn (world units): the ground's bumps and curve
        /// under a decal of 2–3 units reach a few tenths, at 0.05 parts of it fought the ground and flickered as the camera moved
        /// (owner 2026-12-05: "moving the camera causes some ground textures, like lava lake, to flicker"); a hill in front still hides it.
        /// </summary>
        public const float FlatPull = 0.35f;

        /// <summary>A lying piece on the ground, turned at random (standing ones face the camera every frame).</summary>
        private void PlaceFlat(Piece pc)
        {
            if (!pc.G.Flat) return;
            var up = Quaternion.AngleAxis(pc.P.Turn, pc.N) * pc.ES;
            pc.Sr.transform.localPosition = pc.Pos + pc.N * 0.03f;
            pc.Sr.transform.localRotation = Quaternion.LookRotation(-pc.N, up);
        }

        // ---- critters ------------------------------------------------------------------------------------------------------

        /// <summary>Each species' critters spread along the whole path, each living a little to one side of it.</summary>
        private void SpawnCritters(IList<Vector2> tiles, int seed)
        {
            if (tiles.Count == 0) return;
            var sorted = new List<Vector2>(tiles);
            sorted.Sort((a, b) => a.x.CompareTo(b.x));
            var rng = new System.Random(seed ^ 0xC7177E);
            int n = 0;
            foreach (var kind in _set.Critters)
            {
                var art = Art(kind.Id);
                if (art == null) continue;
                int count = Mathf.Max(1, Mathf.RoundToInt(kind.Count * GraphicsQuality.Critters));
                // its homes: in its zones (owner 2026-12-04), the first few together in a clearing when it gathers there; else beside the path
                var homes = new List<Vector2>();
                var z = _r.Zones;
                if (kind.Zones != null && z != null)
                {
                    var spots = new List<Vector2>();
                    foreach (var p in z.Patches)
                    {
                        if (p.Size == 0 || p.Type == null || System.Array.IndexOf(kind.Zones, p.Type.Id) < 0) continue;
                        if (kind.Gathers && p.Type.Role == ZoneRole.Clearing)
                        {
                            var mid = z.Deepest(p, out _);
                            for (int g = 0; g < 4; g++) homes.Add(mid + new Vector2((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f) * 3f);
                            continue;
                        }
                        foreach (int c in z.Cells[p.Id]) if (z.EdgeDist[c] >= 1 && rng.NextDouble() < 0.04) spots.Add(z.CellCentre(c));
                    }
                    for (int k = spots.Count - 1; k > 0; k--) { int j = rng.Next(k + 1); (spots[k], spots[j]) = (spots[j], spots[k]); }
                    homes.AddRange(spots);
                    count = Mathf.Max(count, Mathf.Min(homes.Count, kind.Gathers ? count + 3 : count));
                }
                for (int i = 0, h = 0; i < count; i++)
                {
                    float along = (i + (float)rng.NextDouble()) / count;
                    var at = sorted[Mathf.Clamp((int)(along * sorted.Count), 0, sorted.Count - 1)];
                    Vector2 home = at;
                    var probe = new Critter(kind, at, seed + n * 31);
                    bool placed = false;
                    while (h < homes.Count && !placed) { var c = homes[h++]; if (kind.Flies || probe.CanStand(_ground, c)) { home = c; placed = true; } }
                    if (kind.Zones != null && z != null && !placed) break; // its zones are full (or absent): no stragglers along the path
                    for (int tries = 0; tries < 24 && !placed; tries++)
                    {
                        float side = rng.NextDouble() < 0.5 ? -1 : 1;
                        var c = at + new Vector2((float)(rng.NextDouble() * 10 - 5), side * (float)(kind.Flies ? 5 + rng.NextDouble() * 11 : 3.5 + rng.NextDouble() * 10));
                        if (probe.CanStand(_ground, c)) { home = c; break; }
                    }
                    if (!probe.CanStand(_ground, home)) continue;
                    var c2 = new Critter(kind, home, seed + n * 31);
                    var sr = Sprite("Critter:" + kind.Id, art, 0.5f + kind.Size * 0.5f);
                    float k = kind.Size / Mathf.Max(0.01f, VisibleSize(kind.Id).y);
                    var b = new Beast { C = c2, Sr = sr, BaseScale = k, Card = ShadowCard(sr.transform, art, _layer) };
                    _beasts.Add(b);
                    n++;
                }
            }
        }

        /// <summary>The critters (tests).</summary>
        public IEnumerable<Critter> Critters { get { foreach (var b in _beasts) yield return b.C; } }

        // ---- the frame -----------------------------------------------------------------------------------------------------

        /// <summary>
        /// One frame: pieces face the camera (shown within <see cref="ShowRange"/>, hazier with distance), particles live near it,
        /// the ash drifts round the worm's spot, critters near it roam. Camera and spot in the board root's frame.
        /// </summary>
        private Vector3 _sunNow = Vector3.up;
        private Transform _rootFrame;

        public void Tick(float dt, Vector3 camPos, Quaternion camRot, float spotS, float spotT, Vector3 sun)
        {
            _sunNow = sun;
            _rootFrame = _root.parent;
            var fwd = camRot * Vector3.forward; var right = camRot * Vector3.right;
            int fx = 0, lights = 0;
            foreach (var pc in _pieces)
            {
                if (_wrap > 0)
                {
                    // streamed (a Looping path): made near the worm along the ring, gone again past StreamOut
                    float ring = RingDistance(pc.P.S, spotS);
                    if (pc.Sr == null) { if (ring < StreamIn) Realize(pc); else continue; }
                    else if (ring > StreamOut) { Unrealize(pc); continue; }
                }
                float dist = (pc.Pos - camPos).magnitude;
                bool show = dist < ShowRange;
                if (show != pc.Shown)
                {
                    pc.Shown = show;
                    pc.Sr.gameObject.SetActive(show);
                    if (pc.Blob != null) pc.Blob.gameObject.SetActive(show);
                }
                if (!show) { DropFx(pc); if (pc.OwnLamp != null) { Kill(pc.OwnLamp.gameObject); pc.OwnLamp = null; } continue; }
                if (!pc.G.Flat)
                {
                    pc.Sr.transform.localPosition = pc.Pos;
                    pc.Sr.transform.localRotation = Quaternion.LookRotation(fwd, pc.N);
                }
                pc.Sr.color = Color.Lerp(Color.white, Haze, Mathf.Clamp01((dist - 35) / 150) * 0.6f);
                if (pc.Card != null) FaceSun(pc.Card, _rootFrame, pc.N, _sunNow, pc.P.Flip);
                bool near = (dist < FxRange || (pc.G.Fx == SceneFx.Volcano && dist < FxRange * 2)) && pc.G.Fx != SceneFx.None;
                if (near && fx < GraphicsQuality.MaxFx) { if (pc.Fx == null) MakeFx(pc); fx++; AnimateFx(pc, fwd, dt); }
                else DropFx(pc);
                // a lit piece (mushroom, core, hut, vent …) carries a light within the zones' light budget
                bool lit = pc.P.Lit && dist < FxRange && lights < GraphicsQuality.AreaLights;
                if (lit && pc.OwnLamp == null) pc.OwnLamp = Lamp(_root, pc.Pos + pc.N * Mathf.Max(0.6f, pc.P.Size * 0.5f), 5 + pc.P.Size * 1.5f, _layer);
                if (!lit && pc.OwnLamp != null) { Kill(pc.OwnLamp.gameObject); pc.OwnLamp = null; }
                if (pc.OwnLamp != null) { lights++; pc.OwnLamp.intensity = 1.8f + 0.3f * Mathf.Sin(Time.time * 2.3f + pc.Phase); }
            }
            // the fluids' life: bubbles, steam / mist, shore lights (owner 2026-12-04); the gas plumes have their own budget
            // (owner 2026-12-05: the gas needs activity — the props' smoke must not use it all up)
            int plumes = 0;
            foreach (var sp in _spots)
            {
                float d = (sp.Pos - camPos).magnitude;
                bool near = d < FxRange && (sp.A.Kind == SpotKind.Lamp ? lights < GraphicsQuality.AreaLights
                    : sp.A.Kind == SpotKind.Plume ? plumes < GraphicsQuality.MaxFx / 2 : fx < GraphicsQuality.MaxFx);
                if (near && sp.Fx == null)
                {
                    sp.Fx = new GameObject("Spot") { layer = _layer };
                    sp.Fx.transform.SetParent(_root, false);
                    switch (sp.A.Kind)
                    {
                        case SpotKind.Bubbles:
                            Bubbles(sp.Fx.transform, sp.Pos + sp.N * 0.05f, sp.N);
                            if (_set.Plate != null) Plates(sp.Fx.transform, sp.Pos + sp.N * 0.08f, sp.N);
                            if (_set.Arc != null) Arcs(sp.Fx.transform, sp.Pos + sp.N * 0.3f, sp.N);
                            break;
                        case SpotKind.Vapour: Vapour(sp.Fx.transform, sp.Pos + sp.N * 0.3f, sp.N, sp.A.Size); break;
                        case SpotKind.Plume: Plume(sp.Fx.transform, sp.Pos + sp.N * 0.1f, sp.N, sp.A.Size); break;
                        default: sp.Lamp = Lamp(sp.Fx.transform, sp.Pos + sp.N * 1.2f, 9, _layer); Glow(sp.Fx.transform, sp.Pos + sp.N * 0.3f, 3.5f); break;
                    }
                }
                if (!near && sp.Fx != null) { Kill(sp.Fx); sp.Fx = null; sp.Lamp = null; }
                if (sp.Fx == null) continue;
                if (sp.Lamp != null) { lights++; sp.Lamp.intensity = 2.2f + 0.4f * Mathf.Sin(Time.time * 1.9f + sp.Phase) + 0.15f * Mathf.Sin(Time.time * 6.1f + sp.Phase); }
                else if (sp.A.Kind == SpotKind.Plume) plumes++;
                else fx++;
                var g = sp.Fx.transform.Find("Glow");
                if (g != null)
                {
                    g.localRotation = Quaternion.LookRotation(fwd, sp.N);
                    var mr = g.GetComponent<MeshRenderer>();
                    mr.GetPropertyBlock(_mpb);
                    var bloom = _set.Bloom; bloom.a = 0.45f + 0.15f * Mathf.Sin(Time.time * 1.9f + sp.Phase);
                    _mpb.SetColor("_Color", bloom); // the shore's glow in the biome's colour
                    mr.SetPropertyBlock(_mpb);
                }
            }
            foreach (var cr in _craters)
            {
                bool near = (cr.Pos - camPos).magnitude < FxRange * 2.5f && GraphicsQuality.MaxFx > 0;
                if (near && cr.Fx == null)
                {
                    cr.Fx = VolcanoFx(cr.Pos + cr.N * 0.5f, cr.N, cr.Size * 0.25f, "CraterFx");
                    if (GraphicsQuality.VolcanoLights) cr.Lamp = Lamp(cr.Fx.transform, cr.Pos + cr.N * 2.5f, 22 + cr.Size * 1.5f, _layer); // the crater's lava lights the slopes
                    Glow(cr.Fx.transform, cr.Pos + cr.N * 1.5f, 9 + cr.Size * 0.6f);
                }
                if (cr.Lamp != null) cr.Lamp.intensity = 3.2f + 0.5f * Mathf.Sin(Time.time * 2.3f + cr.Size);
                if (cr.Fx != null) { var g = cr.Fx.transform.Find("Glow"); if (g != null) g.localRotation = Quaternion.LookRotation(fwd, cr.N); }
                if (!near && cr.Fx != null) { Kill(cr.Fx); cr.Fx = null; }
                if (cr.Fx != null) fx++;
            }
            ActiveFx = fx;
            if (_set.Weather != null) WeatherAround(dt, spotS, spotT); // the biome's weather carries its own drift
            else if (GraphicsQuality.Ash) AshAround(spotS, spotT); else if (_ash != null) { Kill(_ash.gameObject); _ash = null; }
            foreach (var b in _beasts) Roam(b, dt, camPos, fwd, right, spotS, spotT);
        }

        private void Roam(Beast b, float dt, Vector3 camPos, Vector3 fwd, Vector3 right, float spotS, float spotT)
        {
            var c = b.C;
            var off = c.Pos - new Vector2(spotS, spotT);
            if (_wrap > 0) off.x = RingDistance(c.Pos.x, spotS); // across the ring's seam too
            bool live = off.magnitude < LiveRange;
            if (b.Sr.gameObject.activeSelf != live) b.Sr.gameObject.SetActive(live);
            if (!live) return;
            c.Step(Mathf.Min(dt, 0.1f), _ground);
            // the highest ground under its feet (it never sinks into a slope between the ground's vertices)
            float gh = _ground.Footing(c.Pos.x, c.Pos.y, c.Kind.Size * 0.3f) + 0.05f;
            Point(c.Pos.x, c.Pos.y, gh + c.Alt + c.Lift, out var pos, out var n, out var es);
            float lat = Mathf.Clamp(c.Pos.y / _R, -1.45f, 1.45f), lon = c.Pos.x / _R;
            var et = new Vector3(-Mathf.Sin(lat) * Mathf.Sin(lon), Mathf.Cos(lat), -Mathf.Sin(lat) * Mathf.Cos(lon)); // across the equator (+t)
            var dir = es * c.Heading.x + et * c.Heading.y;
            float side = Vector3.Dot(dir, right);
            if (Mathf.Abs(side) > 0.15f) b.Flip = (side < 0) != b.C.Kind.FacesLeft; // the art looks right (or left: FacesLeft): mirrored to its walking direction
            b.Sr.flipX = b.Flip;
            b.Sr.transform.localPosition = pos;
            var rot = Quaternion.LookRotation(fwd, n);
            b.Sr.transform.localRotation = Quaternion.AngleAxis(b.Flip ? c.Tilt : -c.Tilt, fwd) * rot;
            b.Sr.transform.localScale = new Vector3(b.BaseScale * c.ScaleX, b.BaseScale * c.ScaleY, 1);
            b.Sr.color = Color.Lerp(Color.white, Haze, Mathf.Clamp01(((pos - camPos).magnitude - 35) / 150) * 0.6f);
            // its real shadow: the silhouette as it moves and squashes, turned the way the critter faces (owner 2026-12-03): side-view
            // art (its nose to the right) stands in the plane of its heading, nose forward; front-view art across it
            FaceHeading(b.Card, _rootFrame, n, c.Kind.FacesLeft ? -dir : dir, c.Kind.View); // a left-looking art's right is its tail
        }

        // ---- particles ------------------------------------------------------------------------------------------------------

        private ParticleSystem Ps(Transform parent, string name, string tex, bool additive, Vector3 pos, Vector3 up, int max)
        {
            var go = new GameObject(name) { layer = _layer };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.LookRotation(up); // the cone emits along local +Z: the ground's up
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.playOnAwake = true;
            main.loop = true;
            main.gravityModifier = 0;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = FxMat(tex, additive);
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12; shape.radius = 0.2f;
            return ps;
        }

        private static ParticleSystem.MinMaxGradient Fade(Color c, float peak)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(c, 0), new GradientColorKey(c, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(peak, 0.15f), new GradientAlphaKey(peak * 0.6f, 0.6f), new GradientAlphaKey(0, 1) });
            return new ParticleSystem.MinMaxGradient(g);
        }

        private void Smoke(Transform parent, Vector3 pos, Vector3 up, float size, float rate, string name)
        {
            var ps = Ps(parent, name, _set.Smoke, false, pos, up, 80);
            var m = ps.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(3f, 5f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.5f * size, 0.9f * size);
            m.startSize = new ParticleSystem.MinMaxCurve(0.6f * size, 1.1f * size);
            m.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f);
            m.startColor = _set.SmokeTint;
            var e = ps.emission; e.rateOverTime = rate;
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.75f);
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0.6f, 1, 2.4f));
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.25f * size; noise.frequency = 0.3f;
            ps.Play();
        }

        private void Embers(Transform parent, Vector3 pos, Vector3 up, float spread, float rate, string name)
        {
            var ps = Ps(parent, name, _set.Ember, true, pos, up, 60);
            var m = ps.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.26f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f);
            m.startColor = _set.EmberTint;
            var shape = ps.shape; shape.radius = spread; shape.angle = 25;
            var e = ps.emission; e.rateOverTime = rate;
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 1);
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, 0.3f));
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.6f; noise.frequency = 0.8f;
            ps.Play();
        }

        private void Splash(Transform parent, Vector3 pos, Vector3 up, float spread, float every, string name)
        {
            var ps = Ps(parent, name, _set.Splash, false, pos, up, 30);
            var m = ps.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.0f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(2.0f, 3.4f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.32f);
            m.startColor = Color.white;
            var shape = ps.shape; shape.radius = spread; shape.angle = 28;
            var e = ps.emission; e.rateOverTime = 0;
            e.SetBursts(new[] { new ParticleSystem.Burst(Random.Range(0f, every), (short)3, (short)6, 0, every) });
            // falls back to the ground: a force against the ground's up (the emitter's local -Z)
            var f = ps.forceOverLifetime; f.enabled = true; f.space = ParticleSystemSimulationSpace.Local; f.z = new ParticleSystem.MinMaxCurve(-7f);
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 1);
            ps.Play();
        }

        /// <summary>Bubbles swelling and popping across a fluid (the biome's bubble art; the splash until it exists).</summary>
        private void Bubbles(Transform parent, Vector3 pos, Vector3 up)
        {
            var ps = Ps(parent, "Bubbles", _set.Bubble ?? _set.Splash, false, pos, up, 24);
            var m = ps.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            m.startColor = Color.white;
            var shape = ps.shape; shape.radius = 2.2f; shape.angle = 5;
            var e = ps.emission; e.rateOverTime = 2.2f;
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 1);
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 0.3f, 1, 1.2f)); // swells, then pops
            ps.Play();
        }

        /// <summary>Cooled crust plates drifting slowly on lava.</summary>
        private void Plates(Transform parent, Vector3 pos, Vector3 up)
        {
            var ps = Ps(parent, "Plates", _set.Plate, false, pos, up, 6);
            var m = ps.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(8f, 12f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.02f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f);
            m.startColor = Color.white;
            var shape = ps.shape; shape.radius = 2.5f; shape.angle = 0;
            var e = ps.emission; e.rateOverTime = 0.4f;
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f); vel.y = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f); vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 1);
            ps.Play();
        }

        /// <summary>Plasma arcs crackling just above the pool.</summary>
        private void Arcs(Transform parent, Vector3 pos, Vector3 up)
        {
            var ps = Ps(parent, "Arcs", _set.Arc, true, pos, up, 6);
            var m = ps.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.25f);
            m.startSpeed = 0;
            m.startSize = new ParticleSystem.MinMaxCurve(0.5f, 1.0f);
            m.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f);
            m.startColor = Color.white;
            var shape = ps.shape; shape.radius = 2.2f; shape.angle = 0;
            var e = ps.emission; e.rateOverTime = 0;
            e.SetBursts(new[] { new ParticleSystem.Burst(Random.Range(0f, 2f), (short)1, (short)2, 0, Random.Range(1.2f, 2.6f)) });
            ps.Play();
        }

        /// <summary>Steam over lava, mist over a bog, haze over plasma: slow wide puffs drifting low over the liquid.</summary>
        private void Vapour(Transform parent, Vector3 pos, Vector3 up, float size)
        {
            var ps = Ps(parent, "Vapour", _set.Vapour ?? _set.Smoke, false, pos, up, 40);
            var m = ps.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.35f);
            m.startSize = new ParticleSystem.MinMaxCurve(1.2f * size, 2.2f * size);
            m.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f);
            var tint = Color.Lerp(_set.SmokeTint, _set.GlowColor, 0.35f); tint.a = 1;
            m.startColor = tint;
            var shape = ps.shape; shape.radius = 2.5f * size; shape.angle = 70;
            var e = ps.emission; e.rateOverTime = 0.8f;
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.35f);
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0.7f, 1, 1.8f));
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.3f; noise.frequency = 0.2f;
            ps.Play();
        }

        /// <summary>A plume rising out of open gas (floating biomes, owner 2026-12-05): puffs welling up, swelling and thinning as they climb, now and then a gust.</summary>
        private void Plume(Transform parent, Vector3 pos, Vector3 up, float size)
        {
            var ps = Ps(parent, "Plume", _set.Vapour ?? _set.Smoke, false, pos, up, 40);
            var m = ps.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(2.8f, 4.5f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.8f * size, 1.6f * size);
            m.startSize = new ParticleSystem.MinMaxCurve(0.5f * size, 0.9f * size);
            m.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f);
            var tint = Color.Lerp(Color.white, _set.GlowColor, 0.12f); tint.a = 1; // pale against the orange gas
            m.startColor = tint;
            m.gravityModifier = -0.02f;
            m.prewarm = true; // already rising when it comes into view
            var shape = ps.shape; shape.radius = 0.6f * size; shape.angle = 12;
            var e = ps.emission; e.rateOverTime = 3.5f;
            e.SetBursts(new[] { new ParticleSystem.Burst(Random.Range(0.5f, 3f), (short)4, (short)7, 0, Random.Range(3f, 6f)) });
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.85f);
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 0.6f, 1, 3.2f));
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.4f; noise.frequency = 0.35f;
            ps.Play();
        }

        private GameObject VolcanoFx(Vector3 pos, Vector3 up, float size, string name)
        {
            var go = new GameObject(name) { layer = _layer };
            go.transform.SetParent(_root, false);
            Smoke(go.transform, pos, up, Mathf.Max(1.2f, size), 2.2f, "Smoke");
            Embers(go.transform, pos, up, 0.4f * size, 5, "Embers");
            return go;
        }

        private void MakeFx(Piece pc)
        {
            var go = new GameObject("Fx") { layer = _layer };
            go.transform.SetParent(_root, false);
            pc.Fx = go;
            float sz = pc.P.Size;
            switch (pc.G.Fx)
            {
                case SceneFx.Smoke: Smoke(go.transform, pc.Pos + pc.N * sz * 0.8f, pc.N, Mathf.Max(0.6f, sz * 0.5f), 1.4f, "Smoke"); break;
                case SceneFx.Volcano:
                    Smoke(go.transform, pc.Pos + pc.N * sz * 0.85f, pc.N, sz * 0.45f, 2.5f, "Smoke");
                    Embers(go.transform, pc.Pos + pc.N * sz * 0.8f, pc.N, 0.3f, 4, "Embers");
                    if (GraphicsQuality.VolcanoLights) pc.Lamp = Lamp(go.transform, pc.Pos + pc.N * sz * 0.9f, 12 + sz * 3, _layer);
                    Glow(go.transform, pc.Pos + pc.N * sz * 0.85f, sz * 1.8f);
                    break;
                case SceneFx.Embers: Embers(go.transform, pc.Pos + pc.N * 0.1f, pc.N, sz * 0.35f, 1.5f, "Embers"); break;
                case SceneFx.Splash:
                    Splash(go.transform, pc.Pos + pc.N * 0.1f, pc.N, sz * 0.25f, Random.Range(1.8f, 4f), "Splash");
                    Glow(go.transform, pc.Pos + pc.N * 0.4f, sz * 2.2f);
                    if (GraphicsQuality.PoolLights) pc.Lamp = Lamp(go.transform, pc.Pos + pc.N * 0.9f, 6 + sz * 3, _layer); // the pool lights its surroundings
                    break;
                case SceneFx.Glow: Glow(go.transform, pc.Pos + pc.N * sz * 0.4f, sz * 1.5f); break;
            }
        }

        /// <summary>A soft additive glow (fx_glow) facing the camera, pulsing with the piece (AnimateFx).</summary>
        private void Glow(Transform parent, Vector3 pos, float size)
        {
            var go = new GameObject("Glow") { layer = _layer };
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = Vector3.one * size;
            go.AddComponent<MeshFilter>().sharedMesh = Quad();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GlowMat();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            // in the biome's colour from the start (owner 2026-12-04: the volcano's crater shone white): a glow nobody animates keeps it
            mr.GetPropertyBlock(_mpb);
            var bloom = _set.Bloom; bloom.a = 0.6f;
            _mpb.SetColor("_Color", bloom);
            mr.SetPropertyBlock(_mpb);
        }

        private void AnimateFx(Piece pc, Vector3 fwd, float dt)
        {
            if (pc.Lamp != null) pc.Lamp.intensity = 2.4f + 0.45f * Mathf.Sin(Time.time * 3.1f + pc.Phase) + 0.2f * Mathf.Sin(Time.time * 7.7f + pc.Phase * 2);
            var glow = pc.Fx.transform.Find("Glow");
            if (glow == null) return;
            pc.Phase += dt * 1.7f;
            glow.localRotation = Quaternion.LookRotation(fwd, pc.N);
            var mr = glow.GetComponent<MeshRenderer>();
            mr.GetPropertyBlock(_mpb);
            var bloom = _set.Bloom; bloom.a = 0.55f + 0.2f * Mathf.Sin(pc.Phase);
            _mpb.SetColor("_Color", bloom); // the bloom round the light, in the biome's colour
            mr.SetPropertyBlock(_mpb);
        }

        private static void DropFx(Piece pc)
        {
            if (pc.Fx == null) return;
            Kill(pc.Fx);
            pc.Fx = null;
        }

        private PlanetWeather _weather;

        /// <summary>The biome's weather round the camera's spot (PlanetWeather): off on the low setting, fewer particles on medium.</summary>
        private void WeatherAround(float dt, float spotS, float spotT)
        {
            if (GraphicsQuality.Level == GraphicsLevel.Low) { _weather?.Destroy(); _weather = null; return; }
            Point(spotS, spotT, _r.GroundAt(spotS, spotT), out var pos, out var n, out var es);
            if (_weather == null) _weather = new PlanetWeather(_set.Weather, Mathf.RoundToInt(spotS * 7 + spotT * 13), WeatherLayerPs);
            _weather.Tick(dt, pos, n, es, _root, GraphicsQuality.Level == GraphicsLevel.High ? 1f : 0.55f);
        }

        /// <summary>One weather layer's particles: born in a flat box round the spot, carried by the wind (velocity set each frame).</summary>
        private ParticleSystem WeatherLayerPs(WeatherLayer l)
        {
            var ps = Ps(_root, "Weather:" + l.Name, l.Tex ?? _set.Ash, l.Additive, Vector3.zero, Vector3.up, Mathf.CeilToInt(l.Rate * l.MaxLife * 1.3f) + 10);
            var r = ps.GetComponent<ParticleSystemRenderer>();
            if (l.Tex == null) r.sharedMaterial = GlowMat(); // a soft round mote
            if (l.Tex == null && !l.Additive)
            {
                // the soft mote blended (not added) for dust and rain
                var key = "weather_mote";
                if (!Mats.TryGetValue(key, out var mm) || mm == null)
                {
                    mm = new Material(GlowMat()) { name = "fx_weather_mote" };
                    mm.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    Mats[key] = mm;
                }
                r.sharedMaterial = mm;
            }
            if (l.Streak)
            {
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.velocityScale = 0.12f * l.StreakLength;
                r.lengthScale = 1.5f;
            }
            var m = ps.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(l.MinLife, l.MaxLife);
            m.startSpeed = 0;
            m.startSize = new ParticleSystem.MinMaxCurve(l.MinSize, l.MaxSize);
            m.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f);
            var c = l.Color; m.startColor = c;
            var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(l.Spread, l.Spread, l.Depth);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            var col = ps.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, l.Alpha);
            if (l.Turbulence > 0) { var noise = ps.noise; noise.enabled = true; noise.strength = l.Turbulence; noise.frequency = 0.4f; }
            if (l.Tumble) { var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f); }
            var e = ps.emission; e.rateOverTime = l.Rate;
            ps.Play();
            return ps;
        }

        /// <summary>Ash drifting down through the air round the worm's spot.</summary>
        private void AshAround(float spotS, float spotT)
        {
            Point(spotS, spotT, _r.GroundAt(spotS, spotT) + 7, out var pos, out var n, out var es);
            if (_ash == null)
            {
                _ash = Ps(_root, "Ash", _set.Ash, false, pos, -n, 260);
                var m = _ash.main;
                m.startLifetime = new ParticleSystem.MinMaxCurve(6, 9);
                m.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.7f);
                m.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.13f);
                m.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f);
                m.startColor = _set.DriftTint;
                var shape = _ash.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(46, 46, 6);
                var e = _ash.emission; e.rateOverTime = 26;
                var col = _ash.colorOverLifetime; col.enabled = true; col.color = Fade(Color.white, 0.8f);
                var noise = _ash.noise; noise.enabled = true; noise.strength = 0.35f; noise.frequency = 0.25f;
                var rot = _ash.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
                _ash.Play();
            }
            _ash.transform.localPosition = pos;
            _ash.transform.localRotation = Quaternion.LookRotation(-n, es); // emits downwards
        }

        public void Destroy()
        {
            _weather?.Destroy(); _weather = null;
            if (_root != null) Kill(_root.gameObject);
        }

        private static void Kill(GameObject go)
        {
            if (go == null) return;
            if (Application.isPlaying) Object.Destroy(go); else Object.DestroyImmediate(go);
        }
    }
}
