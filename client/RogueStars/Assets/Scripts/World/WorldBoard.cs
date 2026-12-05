using System.Linq;
using UnityEngine.Rendering;
using RogueStars.WormRig;
using System;
using System.Collections.Generic;
using RogueStars.Client.Screens;
using RogueStars.Client.UiKit;
using RogueStars.Rules.Content;
using RogueStars.Rules.Systems;
using RogueStars.Client.World.Anim;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.World
{
    /// <summary>Gentle idle bob of a world object (the worm): play mode only.</summary>
    public sealed class WorldBob : MonoBehaviour
    {
        public float Amplitude = 0.06f, Period = 1.4f, Phase;
        private Vector3 _base;
        private bool _has;

        private void OnEnable() { _base = transform.localPosition; _has = true; }

        private void Update()
        {
            if (!_has) return;
            transform.localPosition = _base + new Vector3(0, Amplitude * Mathf.Sin((Time.unscaledTime + Phase) * Mathf.PI * 2 / Period), 0);
        }
    }

    /// <summary>Destroys a world board with the UI object it belongs to (the run screen's root).</summary>
    public sealed class WorldLifetime : MonoBehaviour
    {
        public Action OnGone;
        private void OnDestroy() { OnGone?.Invoke(); WorldBoard.RealLightQuality(false); }

    }

    /// <summary>Runs the board's curved-world pass after every other update, right before the board camera draws.</summary>
    [DefaultExecutionOrder(10000)]
    public sealed class CurvedWorldDriver : MonoBehaviour
    {
        public WorldBoard Board;
        private void LateUpdate()
        {
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            Board?.ApplyCurve();
            BoardTimings.Curve += System.Diagnostics.Stopwatch.GetTimestamp() - t0;
        }
    }

    /// <summary>Accumulated CPU time (Stopwatch ticks) of the board's frame work, for performance probes (tests read and reset it).</summary>
    public static class BoardTimings
    {
        public static long Curve, Scenery, Build;
        public static int Builds;
        public static void Reset() { Curve = Scenery = Build = 0; Builds = 0; }
        public static double Ms(long ticks) => ticks * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
    }

    /// <summary>What one tile of the world board is drawn with (landing tints its top and clears its marker).</summary>
    public sealed class TileView
    {
        public int Id;
        public GameObject Go;
        public SpriteRenderer Base, Top, Marker, MarkerShadow;
        /// <summary>A natural-trail tile's turned block (TrailLayout.TileMesh) instead of <see cref="Base"/>.</summary>
        public MeshRenderer BaseMesh;
        public Color Accent;
        public Vector2 TopCentre;
        public string MarkerId;
        /// <summary>A stat tile's marker colour (green gives, red takes; owner 2026-12-04): its 3D chip's face and rim.</summary>
        public Color? ChipColor;
        /// <summary>The globe (experiment): the tile's art, its turn on the ground (degrees) and size (grid units).</summary>
        public Sprite Art;
        public float Turn, Size = 1;

        /// <summary>The landed look: the top takes the kind's colour, a beaten fight's marker is gone.</summary>
        public void ApplyLanded(bool cleared)
        {
            if (Top != null) Top.color = WorldBoard.LandedTint(Accent);
            else if (Base != null) Base.color = WorldBoard.LandedTint(Accent);
            else if (BaseMesh != null) TrailLayout.Tint(BaseMesh, WorldBoard.LandedTint(Accent));
            if (Marker != null && cleared && WorldBoard.ClearsOnWin(MarkerId))
            {
                Marker.gameObject.SetActive(false);
                if (MarkerShadow != null) MarkerShadow.gameObject.SetActive(false);
            }
        }
    }

    /// <summary>
    /// The run board as a real 2D world (vertical slice): SpriteRenderers on an iso grid seen by an orthographic camera,
    /// painter's-order sorting, rendered into a RenderTexture shown by a RawImage under the uGUI HUD. The rules' grid layout
    /// (RunTile.PosX/PosY/Height, RunSetPiece slots) places tile blocks with their markers standing on them, set pieces in
    /// the loops, scatter props along the edges and the worm. The world lives far from the
    /// scene origin on its own layer (<see cref="Layer"/>), so no other camera sees it.
    /// </summary>
    public sealed class WorldBoard
    {
        /// <summary>Render layer of every board object (only the board camera draws it).</summary>
        public const int Layer = 30;
        /// <summary>
        /// Default width of the view in world units (1080 px of the reference screen: ~5.4 tiles across, 1 unit = 120 px);
        /// the run screen widens it on short screens and while the player zooms out (<see cref="Width"/>).
        /// </summary>
        public const float ViewWidth = 9.0f;
        /// <summary>Width of the view now (world units; <see cref="SetView"/>).</summary>
        public float Width { get; private set; } = ViewWidth;
        /// <summary>The drawn path's extent (tile tops, board-local units) of the last build: the camera's pan bounds.</summary>
        public Rect PathBounds { get; private set; }
        /// <summary>Depth window drawn around the worm (grid x + y behind / ahead).</summary>
        public const int Behind = 22, Ahead = 46;
        /// <summary>Worm height on the board (world units).</summary>
        public const float WormHeight = 1.8f;

        private static int _instances;
        public readonly GameObject Root;
        public readonly Camera Cam;
        public RenderTexture Target { get; private set; }
        private GameObject _content;
        private readonly Vector3 _origin;
        private readonly Dictionary<int, TileView> _tiles = new Dictionary<int, TileView>();
        public IReadOnlyDictionary<int, TileView> Tiles => _tiles;
        public Transform Token { get; private set; }
        public Transform TokenBody { get; private set; }
        public Transform TokenShadow { get; private set; }
        /// <summary>The boss hovering over its tile (owner playtest 2026-11-28): its holder (on the tile top), null without one.</summary>
        public Transform Boss { get; private set; }
        /// <summary>The tile the boss was drawn over by the last build / <see cref="PlaceBoss"/> (−1 none).</summary>
        public int BossTileDrawn { get; private set; } = -1;
        private readonly List<SpriteRenderer> _bossSprites = new List<SpriteRenderer>();
        /// <summary>Minibosses hovering over their lairs by the last build (tile id → enemy id; tests).</summary>
        public readonly Dictionary<int, string> MinibossesDrawn = new Dictionary<int, string>();
        private readonly Dictionary<int, string> _minibossesBefore = new Dictionary<int, string>();
        private SpriteRenderer _tokenSprite;
        /// <summary>The worm's code animation (idle sway; slither while it hops). Null without the hero art.</summary>
        public WorldCreature TokenCreature { get; private set; }
        private SpriteRenderer _vignette;
        /// <summary>Set pieces / scatter props placed by the last build (tests).</summary>
        public readonly List<string> SetPiecesDrawn = new List<string>();
        public int ScatterCount { get; private set; }
        public bool Disposed { get; private set; }

        // ---- experiment (exp/planet-board): a curved world ------------------------------------------------------------------

        /// <summary>
        /// The board as a small planet (owner, 2026-12-01: "a curved world, where the board pieces stand on"): every piece keeps
        /// its flat spot (set by the board code) and is drawn where that spot lies on a sphere under the camera: the arc length
        /// from the planet's top becomes the distance on the screen (r = R sin(s / R)), pieces lean outward with the curve and
        /// shrink a little towards the horizon, never squashed; past the horizon they are hidden. The planet's disc (lit from
        /// the top-left, an atmosphere rim) is drawn behind them, space around it.
        /// </summary>
        public bool Curved;
        /// <summary>Planet radius and centre in units of the view's half height (centre below the middle: the horizon arcs at the top).</summary>
        public float PlanetRadius = 1.1f;
        public Vector2 PlanetCentre = new Vector2(0, -0.3f);
        public static readonly Color SpaceColour = new Color32(0x05, 0x05, 0x10, 255);

        private struct Flat { public Vector3 Pos, BentPos, Scale, BentScale; public Quaternion Rot, BentRot; }
        private readonly Dictionary<Transform, Flat> _flat = new Dictionary<Transform, Flat>();
        private SpriteRenderer _planet;

        /// <summary>The planet's centre and radius (board-local world units) for the camera now.</summary>
        private void Planet(out Vector2 centre, out float radius)
        {
            float hh = ViewHeight / 2;
            centre = CameraCentre + PlanetCentre * hh;
            radius = PlanetRadius * hh;
        }

        /// <summary>
        /// Where a flat board point is drawn on the planet, how much a piece standing there leans (degrees, + = left) and its
        /// scale; false past the horizon.
        /// </summary>
        public bool Bend(Vector2 flat, out Vector2 bent, out float lean, out float scale)
        {
            Planet(out var c, out float R);
            var d = flat - c;
            float s = d.magnitude;
            bent = flat; lean = 0; scale = 1;
            if (s < 1e-5f) return true;
            float ang = s / R;
            if (ang >= Mathf.PI / 2 * 0.97f) return false;
            var dir = d / s;
            bent = c + dir * (R * Mathf.Sin(ang));
            // a piece stands along the planet's normal: it leans sideways with the horizontal curve, shrinks with distance
            lean = -Mathf.Asin(Mathf.Clamp(Mathf.Sin(ang) * dir.x, -1, 1)) * Mathf.Rad2Deg * 0.85f;
            scale = 0.6f + 0.4f * Mathf.Cos(ang);
            return true;
        }

        // ---- experiment: a real 3D globe ---------------------------------------------------------------------------------

        /// <summary>
        /// The board on a real 3D globe (owner, 2026-12-01: "do it" after the 2D curve): a lit sphere mesh seen by a perspective
        /// camera from above and in front; every piece (the flat 2D sprites) stands on the sphere's surface at the point its flat
        /// spot maps to (longitude / latitude from the camera's flat centre), upright along the surface normal and facing the
        /// camera. As the camera follows the worm the mapping moves, so the globe turns under it. Pieces on the far side are
        /// hidden; pins and tap targets are projected through the 3D camera.
        /// </summary>
        public bool Globe;
        /// <summary>Globe radius (world units), how far above the globe's front the worm's spot sits, the camera's pitch.</summary>
        public float GlobeRadius = 16f, GlobeTilt = 18f, GlobePitch = 36f, GlobeZoom = 1.3f;
        private GameObject _globe;
        private Mesh _globeSphereMesh;
        private Material _globeSphereMat;
        /// <summary>The biome of the board on the globe (its baked surface, PlanetSurfaces).</summary>
        private string _globeBiome;
        private Light _sun;
        /// <summary>The ground pass (globe, tile slabs, sun) on its own layer and camera, drawn before the standing sprites.</summary>
        public const int GroundLayer = 27;
        private Camera _groundCam;

        private Vector3 GlobeBase => new Vector3(0, Mathf.Sin(GlobeTilt * Mathf.Deg2Rad), -Mathf.Cos(GlobeTilt * Mathf.Deg2Rad));
        private Vector3 GlobeUp => new Vector3(0, Mathf.Cos(GlobeTilt * Mathf.Deg2Rad), Mathf.Sin(GlobeTilt * Mathf.Deg2Rad));
        /// <summary>The planet stays put (owner, 2026-12-01: the camera moves around it, the ground and tiles never move).</summary>
        private static readonly Vector3 GlobeCentre = Vector3.zero;

        // ---- planetary placement (owner, 2026-12-02: "refactor the way you generate these to planetary placement") ---------
        // The board's climb (grid X + Y, up the screen) runs around the planet's equator, its side spread (X − Y) is the
        // latitude: every tile has one fixed spot for the whole run (no re-anchoring: the old map moved every tile whenever the
        // worm got far, and the path broke up). A bounded board (fixed path, loop) is centred on longitude 0 and the planet is
        // sized so the path covers at most 85% of the equator: its end never meets its start. An endless board wraps; pieces
        // more than half a lap from the camera's spot are hidden.

        /// <summary>The climb coordinate (grid X + Y) at longitude 0.</summary>
        private float _globeA0;
        private string _globeBoard;
        /// <summary>Longest share of the equator a bounded board may cover.</summary>
        public const float GlobeRingShare = 0.85f;
        private const float MinGlobeRadius = 16f;
        private static readonly Vector3 EqU = Vector3.forward, EqV = Vector3.right, Pole = Vector3.Cross(Vector3.forward, Vector3.right);

        /// <summary>World units per unit of climb / side coordinate (a grid step moves one of each: <see cref="GlobeCell"/> long).</summary>
        private static float GlobeH => GlobeCell / 1.41421356f;

        /// <summary>Sizes and centres the planet for a new board (once per run and level).</summary>
        private void PlaceBoard(ActiveRun run, ContentDb content)
        {
            float solved = SolveGlobeCamera();
            string key = run.RunId + "|" + run.LevelId + "|" + solved;
            if (key == _globeBoard) return;
            _globeBoard = key;
            _globeWrap = 0; _globeShear = 0;
            if (run.Tiles.Count == 0) { _globeA0 = 0; GlobeRadius = Mathf.Max(MinGlobeRadius, solved); return; }
            double lo = double.MaxValue, hi = double.MinValue;
            foreach (var t in PlanetTiles(run)) { double a = t.PosX + t.PosY; lo = Math.Min(lo, a); hi = Math.Max(hi, a); }
            _globeA0 = (float)((lo + hi) / 2);
            if (run.LoopRing != null)
            {
                // The Loop (docs/design/looping-path-and-dark-side.md): its stretches are fixed paths in a row round a ring that
                // runs once round the planet, whose lap is the tuned climb (a normal two-dice level's planet). The planet is the
                // ring's for the whole Loop: every stretch lies on it, a whole lap on for every time round (the same spot).
                _globeWrap = (float)content.RunTuning.LoopingLapClimb * GlobeH;
                _globeShear = RunBoard.SeamShift(content.RunTuning.LoopingLapClimb, run.Tiles[0].Look == 0) / (float)content.RunTuning.LoopingLapClimb;
                GlobeRadius = _globeWrap / (2 * Mathf.PI);
                return;
            }
            float length = (float)(hi - lo + 2) * GlobeH;
            GlobeRadius = Mathf.Max(Mathf.Max(MinGlobeRadius, solved), length / (2 * Mathf.PI * GlobeRingShare));
        }

        /// <summary>The Loop's ring's lap along the ground's s (0 otherwise): the planet wraps (the ground closes its seam, the props stream).</summary>
        private float _globeWrap;

        /// <summary>
        /// The tiles the planet is made for: the board's; on The Loop the whole ring (ActiveRun.LoopRing, its halves as laid),
        /// so the planet and its ground stay the same from stretch to stretch.
        /// </summary>
        private static IEnumerable<RunTile> PlanetTiles(ActiveRun run)
        {
            if (run.LoopRing == null) return run.Tiles;
            var all = new List<RunTile>();
            foreach (var h in run.LoopRing) all.AddRange(h.Tiles);
            return all;
        }

        /// <summary>The camera's distance to the worm's spot at full zoom-out (GlobeCamera's solution scaled to the view width).</summary>
        private float _globeCamDistance = 24;
        private GlobeCamera.Solution _globeSolution;

        /// <summary>
        /// The planet radius and camera distance of the current GlobeCamera setup: the view's width (Width × GlobeZoom) spans the
        /// screen at the worm's spot. Returns the radius.
        /// </summary>
        private float SolveGlobeCamera()
        {
            var sol = GlobeCamera.Current();
            if (!sol.Ok) { _globeSolution = default; _globeCamDistance = 24; return MinGlobeRadius; }
            _globeSolution = sol;
            float aspect = Cam != null && Cam.aspect > 0.01f ? Cam.aspect : 0.45f;
            float tanH = aspect * Mathf.Tan(GlobeCamera.VerticalFov * Mathf.Deg2Rad / 2);
            float delta = Mathf.Abs((90 - GlobeCamera.TopAngle) - sol.Pitch) * Mathf.Deg2Rad; // camera→spot vs the view's axis
            _globeCamDistance = Width * GlobeZoom / (2 * tanH * Mathf.Cos(delta));
            return Mathf.Round(sol.RadiusPerDistance * _globeCamDistance * 10) / 10;
        }

        private RogueStars.Client.World.Terrain.PlanetGround _ground;
        private RogueStars.Client.World.Terrain.PlanetSceneView _scene;
        private ActiveRun _lastRun;
        /// <summary>The map's living scenery (tests; null without a 3D ground).</summary>
        public RogueStars.Client.World.Terrain.PlanetSceneView Scenery => _scene;
        /// <summary>The map's generated ground (null until made; tests and tools).</summary>
        public RogueStars.Client.World.Terrain.PlanetSurfaceGen.Result GroundResult => _ground?.Result;
        private readonly List<MeshRenderer> _groundChunks = new List<MeshRenderer>();
        private bool _groundShown;
        /// <summary>Tests: generate the ground on the calling thread (the board opens with it in place).</summary>
        public static bool GroundSync;
        /// <summary>How far the camera may roam from the path (world units; the ground's inner band, owner 2026-12-03).</summary>
        public const float InnerBand = 6f;
        /// <summary>How far the camera's look may go back behind the path's first tile (world units; owner 2026-12-03: no roaming into empty land behind the start).</summary>
        public const float BackRoam = 1.5f;

        /// <summary>
        /// The ground built behind the path's first tile: from the camera's furthest-back spot (<see cref="BackRoam"/>) down to the
        /// screen's lower edge (about half the camera's distance on the ground) and a margin.
        /// </summary>
        private float BackReach => BackRoam + _globeCamDistance * 0.6f + 6;

        /// <summary>The run's tiles in surface coordinates (s along the equator, t across; world units).</summary>
        private List<Vector2> TilesST(ActiveRun run) => TilesST(run.Tiles);

        private List<Vector2> TilesST(IEnumerable<RunTile> tiles)
        {
            var points = new List<Vector2>();
            foreach (var t in tiles)
            {
                var g = new Vector2((float)t.PosX, (float)t.PosY);
                points.Add(GlobeST(g));
            }
            return points;
        }

        /// <summary>
        /// The ground the map must lie flat under (owner 2026-12-03: the boss's platform floated): every tile's centre, and the
        /// whole footprint of the big platforms — miniboss lairs and slots, the fixed path's boss arena, a loop's boss platform —
        /// filled with points, so the path's bed spreads under all of it.
        /// </summary>
        private List<Vector2> GroundPoints(ActiveRun run)
        {
            var planetTiles = new List<RunTile>(PlanetTiles(run));
            var points = TilesST(planetTiles);
            void Fill(Vector2 grid, float radius)
            {
                var c = GlobeST(grid);
                for (float y = -radius; y <= radius; y += 0.6f)
                    for (float x = -radius; x <= radius; x += 0.6f)
                        if (x * x + y * y <= radius * radius) points.Add(c + new Vector2(x, y));
            }
            foreach (var t in planetTiles)
                if (RunBoard.IsBigTile(t))
                {
                    var spec = RogueStars.Client.World.Terrain.PlanetSurfaceSpec.For(_globeBiome);
                    if (spec != null && spec.Floating)
                    {
                        // a floating deck (owner 2026-12-05: "scaffolding"): one clean square plate under the platform, square with the
                        // tiles (the deck lays a DeckHalfWidth plate round each point: these points span the slab less that)
                        var c = GlobeST(new Vector2((float)t.PosX, (float)t.PosY));
                        float half = Mathf.Max(0, (float)RunBoard.TileSide * GlobeCell * BigTileScale * 0.5f - spec.DeckHalfWidth + 0.1f);
                        for (float gu = -half; gu <= half + 1e-3f; gu += Mathf.Max(0.3f, half / 2))
                            for (float gv = -half; gv <= half + 1e-3f; gv += Mathf.Max(0.3f, half / 2))
                                points.Add(c + RogueStars.Client.World.Terrain.PlanetSurfaceGen.FromGridUV(gu, gv));
                    }
                    else Fill(new Vector2((float)t.PosX, (float)t.PosY), BigTileScale * GlobeCell * 0.6f);
                }
            if (run.Shape == BoardShape.Circular && run.BossId != null && run.Tiles.Count > 0)
            {
                RunBoard.Centre(run.Tiles, out double cx, out double cy);
                Fill(new Vector2((float)cx, (float)cy), BossPlatformSide(run, new Vector2((float)cx, (float)cy)) * 0.6f);
            }
            return points;
        }

        /// <summary>The side of a loop's boss platform (world units): it fills the loop's middle, never touching the path.</summary>
        private static float BossPlatformSide(ActiveRun run, Vector2 centre)
        {
            // exact (owner 2026-12-03): the platform's corners (half side × √2) stay RunBoard.Padding clear of every tile's reach
            float room = (float)RunBoard.LoopPlatformRoom(run.Tiles);
            float side = Mathf.Max(0.8f, room) * 1.41421356f; // the largest square fitting a circle of that radius
            return Mathf.Min(side, 4.2f) * GlobeCell;
        }

        /// <summary>The camera's horizon distance at the designed (furthest) view: the ground's outer band reaches it from the inner band.</summary>
        private float GlobeHorizon()
        {
            float d = _globeCamDistance, e = (90 - GlobeCamera.TopAngle) * Mathf.Deg2Rad, R = GlobeRadius - 0.37f;
            float camR = new Vector2(d * Mathf.Cos(e), GlobeRadius + d * Mathf.Sin(e)).magnitude;
            return Mathf.Sqrt(Mathf.Max(0, camR * camR - R * R));
        }

        /// <summary>
        /// Starts the map's ground (PlanetSurfaceGen) when a board opens or grows: shaped by its tiles in two bands — the camera's
        /// roam (<see cref="InnerBand"/>) and everything visible from there (+ the horizon). Made on a worker thread, once per map.
        /// </summary>
        private void StartGround(ActiveRun run)
        {
            // the run first, on every biome: the big tiles and the loop's boss platform read it (owner 2026-12-03: without a 3D
            // ground spec — every biome but lava — slots were small and the boss floated without its platform)
            _lastRun = run;
            var spec = RogueStars.Client.World.Terrain.PlanetSurfaceSpec.For(_globeBiome);
            if (spec == null) { DropGround(); return; }
            float horizon = Mathf.Round(GlobeHorizon() + 10);
            int planetTiles = 0; foreach (var _ in PlanetTiles(run)) planetTiles++;
            string key = run.RunId + "|" + run.LevelId + "|" + planetTiles + "|" + _globeA0 + "|" + horizon + "|" + _globeWrap + "|" + RogueStars.Client.World.Terrain.PlanetSurfaceGen.ForceIdentity;
            if (_ground != null && _ground.Key == key) return;
            DropGround();
            int seed = (run.RunId ?? "").GetHashCode() ^ (run.LevelId ?? "").GetHashCode();
            _ground = new RogueStars.Client.World.Terrain.PlanetGround(key, spec, GroundPoints(run), seed, InnerBand, horizon, GroundSync, BackReach, _globeWrap);
        }

        private void DropGround()
        {
            _ground?.Dispose();
            _ground = null;
            _groundShown = false;
            _scene?.Destroy();
            _scene = null;
            foreach (var r in _groundChunks) if (r != null) r.gameObject.SetActive(false);
        }

        /// <summary>The planet's ground for this biome is still being made (a loading cover hides the bare board meanwhile).</summary>
        public bool GroundPending => Globe && !_groundShown && RogueStars.Client.World.Terrain.PlanetSurfaceSpec.For(_globeBiome) != null;

        /// <summary>Lays the ground's chunks once they are made (one renderer each; the shader bends them onto the planet).</summary>
        private bool ShowGround(float radius)
        {
            if (_ground == null || !_ground.Ready()) return false;
            var mat = RogueStars.Client.World.Terrain.PlanetSurfaces.Material(_globeBiome);
            if (mat == null) return false;
            mat.SetFloat("_PlanetR", radius);
            mat.SetVector("_SunStrip", _ground.Spec.Sun.normalized);
            if (_groundShown) return true;
            _groundShown = true;
            var meshes = _ground.Meshes;
            for (int i = 0; i < meshes.Length; i++)
            {
                if (i == _groundChunks.Count)
                {
                    var go = new GameObject("GroundChunk") { layer = GroundLayer };
                    go.transform.SetParent(Root.transform, false);
                    go.AddComponent<MeshFilter>();
                    var mr = go.AddComponent<MeshRenderer>();
                    _groundChunks.Add(mr);
                }
                var r = _groundChunks[i];
                r.gameObject.SetActive(true);
                r.GetComponent<MeshFilter>().sharedMesh = meshes[i];
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.On; r.receiveShadows = true;
                // its real bounds on the planet (the shader bends it): the sun fits its shadow map round the casters, and a
                // huge box spread the shadow depth so thin that no shadow showed
                meshes[i].bounds = RogueStars.Client.World.Terrain.PlanetSurfaceGen.BentBounds(meshes[i], radius);
            }
            for (int i = meshes.Length; i < _groundChunks.Count; i++) _groundChunks[i].gameObject.SetActive(false);
            Debug.Log("[Planet] ground: " + meshes.Length + " chunks in " + _ground.Seconds.ToString("0.00") + " s");
            // the living scenery (props, particles, critters) of the biome's set on this map's ground
            var set = _ground.Spec.Scenery;
            if (set != null && _lastRun != null)
            {
                int seed = (_lastRun.RunId ?? "").GetHashCode() ^ (_lastRun.LevelId ?? "").GetHashCode();
                _scene = new RogueStars.Client.World.Terrain.PlanetSceneView(Root.transform, GroundLayer, set, _ground.Result, radius, TilesST(_lastRun), seed, _ground.Result.Wrap);
                Debug.Log("[Planet] scenery: " + _scene.PieceCount + " pieces, " + _scene.CritterCount + " critters");
            }
            return true;
        }

        /// <summary>
        /// The flat board point the camera may look at: within <see cref="InnerBand"/> of the nearest tile (owner 2026-12-03: the
        /// inner band bounds the camera; the ground is built to the horizon from anywhere inside it).
        /// </summary>
        public Vector2 ClampToInnerBand(Vector2 flat, ActiveRun run)
        {
            if (!Globe || run == null || run.Tiles.Count == 0) return flat;
            var g = GridOf(flat);
            var p = GlobeST(g);
            var tiles = TilesST(run);
            bool moved = false;
            // never back behind the path's first tile (s runs along the equator: the path's start is its smallest s)
            float sMin = float.MaxValue; foreach (var q in tiles) sMin = Mathf.Min(sMin, q.x);
            if (p.x < sMin - BackRoam) { p.x = sMin - BackRoam; moved = true; }
            Vector2 best = p; float bd = float.MaxValue;
            foreach (var q in tiles) { float d = (q - p).sqrMagnitude; if (d < bd) { bd = d; best = q; } }
            float dist = Mathf.Sqrt(bd);
            if (dist > InnerBand) { p = best + (p - best) * (InnerBand / dist); moved = true; }
            if (!moved) return flat;
            var back = GridOfST(p);
            return Cell(back.x, back.y);
        }

        /// <summary>
        /// A grid point on the ground's surface coordinates (s along the equator from the board's middle climb, t across; world
        /// units). A strict ring of an odd lap (The Loop) closes one lateral cell off (RunBoard.SeamShift): t takes that back
        /// spread over the lap (1/181 of a cell a step, invisible), so the lap meets its start.
        /// </summary>
        private Vector2 GlobeST(Vector2 grid)
        {
            float u = grid.x + grid.y;
            return new Vector2((u - _globeA0) * GlobeH, (grid.x - grid.y - _globeShear * u) * GlobeH);
        }

        /// <summary>The grid point at surface coordinates (the inverse of <see cref="GlobeST"/>).</summary>
        private Vector2 GridOfST(Vector2 st)
        {
            float u = st.x / GlobeH + _globeA0, v = st.y / GlobeH + _globeShear * u;
            return new Vector2((u + v) / 2, (u - v) / 2);
        }

        /// <summary>Lateral cells per climb unit the ring's seam takes back (0 but on The Loop's strict ring of an odd lap).</summary>
        private float _globeShear;

        /// <summary>Longitude (radians, unwrapped) of a grid point.</summary>
        private float GlobeLon(Vector2 grid) => (grid.x + grid.y - _globeA0) * GlobeH / GlobeRadius;

        /// <summary>The surface point and normal (board-local 3D) of a flat board point.</summary>
        public void GlobePoint(Vector2 flat, out Vector3 pos, out Vector3 normal)
        {
            float R = GlobeRadius;
            float u = (flat.x - _flatCentre.x) / R, v = (flat.y - _flatCentre.y) / R;
            normal = (Mathf.Cos(v) * (Mathf.Cos(u) * GlobeBase + Mathf.Sin(u) * Vector3.right) + Mathf.Sin(v) * GlobeUp).normalized;
            pos = GlobeCentre + normal * R;
        }

        /// <summary>The camera's angle over the ground at the worm's spot: fixed by GlobeCamera (45°; kept for the tests).</summary>
        public float GlobeView = 45f;
        /// <summary>The player's zoom: share of the solved camera distance (1 = the designed view; pinching only comes closer, owner 2026-12-03).</summary>
        public float GlobeCloser = 1f;
        public const float MinGlobeCloser = 0.4f;
        /// <summary>The camera's turn around the worm's spot (degrees; drag sideways).</summary>
        public float GlobeYaw;
        /// <summary>Tools and showcases: pulls the camera back along its look (1 = the game's view), e.g. to see a whole Loop's planet.</summary>
        public static float ToolPullBack = 1;
        /// <summary>
        /// The player's gestures on the globe (owner, 2026-12-01): a drag orbits the camera around the worm's spot (sideways turns
        /// it), the spot itself stays; a pinch moves the camera closer (never further than the designed view).
        /// </summary>
        public void OrbitGlobe(float yawDegrees, float viewDegrees, float zoom)
        {
            // the tilt is the solved camera geometry (GlobeCamera): drags only turn; a pinch only comes closer (further breaks the illusion)
            GlobeYaw = Mathf.Repeat(GlobeYaw + yawDegrees + 180, 360) - 180;
            GlobeCloser = Mathf.Clamp(GlobeCloser / Mathf.Max(0.01f, zoom), MinGlobeCloser, 1f);
        }

        /// <summary>The perspective lens: the worm's spot shows about as much board as the flat view's height.</summary>
        private void GlobeLens()
        {
            Cam.orthographic = false;
            Cam.fieldOfView = GlobeCamera.VerticalFov; // a fixed lens (GlobeCamera's solution); the distance is the zoom
            Cam.nearClipPlane = 0.3f;
            Cam.farClipPlane = 300;
            if (_vignette != null) _vignette.gameObject.SetActive(false);
        }

        private Vector2 GlobeOverlay(Vector2 local, Vector2 overlaySize)
        {
            GroundFrame(GridOf(local), out var pos, out _, out _, out _);
            var vp = Cam.WorldToViewportPoint(Root.transform.TransformPoint(pos));
            return new Vector2(vp.x * overlaySize.x, -(1 - vp.y) * overlaySize.y);
        }

        private void GlobePass()
        {
            if (_globe == null)
            {
                _globe = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                _globe.name = "Globe";
                _globe.layer = GroundLayer;
                var col = _globe.GetComponent<Collider>(); if (col != null) UnityEngine.Object.Destroy(col);
                _globe.transform.SetParent(Root.transform, false);
                var mat = new Material(PlanetShader()) { mainTexture = PlanetTexture(), color = Color.white };
                mat.SetFloat("_Cutoff", 0f);
                mat.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Back);
                _globeSphereMesh = _globe.GetComponent<MeshFilter>().sharedMesh;
                _globeSphereMat = mat;
                _globe.GetComponent<MeshRenderer>().sharedMaterial = mat;
                var sunGo = new GameObject("GlobeSun") { layer = GroundLayer };
                sunGo.transform.SetParent(Root.transform, false);
                _sun = sunGo.AddComponent<Light>();
                _sun.type = LightType.Directional;
                _sun.intensity = 1.25f;
                _sun.color = new Color(1f, 0.96f, 0.9f);
                _sun.cullingMask = 1 << GroundLayer;
                // real shadows (owner 2026-12-03): soft, the casters' bias tuned for the stand-ins and the bent ground
                _sun.shadows = LightShadows.Soft;
                _sun.shadowStrength = 0.82f;
                _sun.shadowBias = 0.06f; _sun.shadowNormalBias = 0.3f;
                RealLightQuality(true);
                // the ground camera draws the globe and the slabs first; the board camera then draws the standing sprites over
                // them (colour kept, depth cleared): pieces stand on the tiles like on the flat board, never sunk into them
                var gcGo = new GameObject("GlobeGroundCamera") { layer = GroundLayer };
                gcGo.transform.SetParent(Root.transform, false);
                _groundCam = gcGo.AddComponent<Camera>();
                _groundCam.cullingMask = 1 << GroundLayer;
                _groundCam.clearFlags = CameraClearFlags.SolidColor;
                _groundCam.backgroundColor = SpaceColour;
                _groundCam.depth = Cam.depth - 1;
                _groundCam.allowHDR = false; _groundCam.allowMSAA = false;
                _groundCam.enabled = Cam.enabled;
                Cam.clearFlags = CameraClearFlags.Depth;
                sunGo.transform.localRotation = Quaternion.Euler(40, 35, 0);
                GlobeLens();
            }
            Cam.backgroundColor = SpaceColour;
            // the sphere sits a little under the pieces' feet (the tile blocks hang below their spot): its surface never clips them
            float ground = GlobeRadius - 0.37f; // just under the tile slabs (0.35 deep)
            _globe.transform.localPosition = GlobeCentre;
            ShowGround(ground);
            _globe.GetComponent<MeshRenderer>().enabled = _ground == null; // the biome's ground replaces the plain sphere (space while it is made)
            _globe.transform.localScale = Vector3.one * ground * 2;
            // the camera (GlobeCamera, owner 2026-12-03): over the worm's spot at TopAngle, looking Pitch below the spot's horizon
            // ahead along the path (grid +X+Y, turned by the player's drag), the lens and distance solved so an asset at the lower
            // edge is seen at EdgeAngle and the planet fills the screen up to Fill
            GlobeLens();
            var focus = GridOf(_flatCentre);
            float introW = IntroWeight, roar = IntroRoar;
            if (introW > 0 && Boss != null)
            {
                var bossG = GridOf(_flat.TryGetValue(Boss, out var bfl) ? (Vector2)bfl.Pos : (Vector2)Boss.localPosition);
                focus = Vector2.Lerp(focus, bossG, IntroFocus * introW);
            }
            float focusLon = GlobeLon(focus);
            GroundFrame(focus, out var spot, out var sn, out var sx, out var sy);
            var ahead = Quaternion.AngleAxis(GlobeYaw, sn) * (sx + sy).normalized;
            _aheadGrid = new Vector2(Vector3.Dot(ahead, sx), Vector3.Dot(ahead, sy)).normalized; // the camera's look along the grid
            float elev = (90 - GlobeCamera.TopAngle) * Mathf.Deg2Rad, pitch = _globeSolution.Pitch * Mathf.Deg2Rad;
            float dist = _globeCamDistance * Mathf.Min(GlobeCloser, Mathf.Lerp(1, IntroZoom, introW)) * ToolPullBack;
            var camPos = spot + (Mathf.Sin(elev) * sn - Mathf.Cos(elev) * ahead) * dist;
            if (roar > 0) // the ground shakes as the boss roars
                camPos += (Mathf.PerlinNoise(Time.time * 23, 0.3f) - 0.5f) * 0.5f * roar * Vector3.Cross(sn, ahead).normalized
                        + (Mathf.PerlinNoise(0.7f, Time.time * 23) - 0.5f) * 0.4f * roar * sn;
            var fwd = Mathf.Cos(pitch) * ahead - Mathf.Sin(pitch) * sn;
            var up = Mathf.Sin(pitch) * ahead + Mathf.Cos(pitch) * sn;
            Cam.transform.localPosition = camPos;
            Cam.transform.localRotation = Quaternion.LookRotation(fwd, up);
            // as far as the horizon (the tangent from the camera) and a margin
            float camR = (camPos - GlobeCentre).magnitude;
            float horizon = Mathf.Sqrt(Mathf.Max(0, camR * camR - ground * ground));
            Cam.farClipPlane = Mathf.Max(300, horizon * 1.15f + 60);
            // the sun (real lighting, owner 2026-12-03) moves across the sky in the local frame: across, up, along the equator at the spot
            SunState(SunTime ?? RunSunTime(), out var sunStrip, out var sunCol, out float sunInt, out float night, out float shadowK);
            if (_lastRun != null && _lastRun.Mode == RunMode.DarkSide)
            {
                // the Dark Side (design §4.1): a dark, violet sky and sun; Lights Out darker still
                sunCol = Color.Lerp(sunCol, new Color(0.62f, 0.42f, 1f), 0.7f);
                sunInt *= RunSystem.Dark(_lastRun, "lights_out") ? 0.35f : 0.75f;
                night = Mathf.Max(night, 0.45f);
            }
            float slon = focusLon, slat = GlobeST(focus).y / GlobeRadius;
            var eLon = Mathf.Cos(slon) * EqV - Mathf.Sin(slon) * EqU;
            var eLat = (-Mathf.Sin(slat) * (Mathf.Cos(slon) * EqU + Mathf.Sin(slon) * EqV) + Mathf.Cos(slat) * Pole).normalized;
            _sunWorld = (sunStrip.x * eLat + sunStrip.y * sn + sunStrip.z * eLon).normalized;
            Shader.SetGlobalVector("_RsSunDir", _sunWorld);
            _sun.transform.localRotation = Quaternion.LookRotation(-_sunWorld, sn);
            _sun.color = sunCol; _sun.intensity = sunInt; _sun.shadowStrength = shadowK;
            Shader.SetGlobalFloat("_RsNight", night);
            RealLightQuality(true); // re-applied when the player changes the graphics setting
            _sun.shadows = GraphicsQuality.Level == GraphicsLevel.High ? LightShadows.Soft : GraphicsQuality.Level == GraphicsLevel.Medium ? LightShadows.Hard : LightShadows.None;
            Shader.SetGlobalColor("_RsLight", sunCol * sunInt); // the board's own sprites take the scene's light (BoardSprite)
            if (_scene != null)
            {
                _scene.SetRadius(ground);
                long ts = System.Diagnostics.Stopwatch.GetTimestamp();
                _scene.Tick(Time.deltaTime, camPos, Cam.transform.localRotation, focusLon * GlobeRadius, GlobeST(focus).y, _sunWorld);
                BoardTimings.Scenery += System.Diagnostics.Stopwatch.GetTimestamp() - ts;
            }
            _groundCam.targetTexture = Cam.targetTexture;
            _groundCam.transform.localPosition = camPos;
            _groundCam.transform.localRotation = Cam.transform.localRotation;
            _groundCam.orthographic = false;
            _groundCam.fieldOfView = Cam.fieldOfView;
            _groundCam.aspect = Cam.aspect;
            _groundCam.nearClipPlane = Cam.nearClipPlane; _groundCam.farClipPlane = Cam.farClipPlane;
            NightSky();
            Flybys(camPos);

            DropOrphanSlabs();
            // per frame without garbage (owner 2026-12-04: frame drops while moving; ~5 GCs a second came from these lists)
            _deadKeys.Clear();
            foreach (var kv in _cards) if (kv.Key == null) _deadKeys.Add(kv.Key);
            foreach (var k in _deadKeys) _cards.Remove(k);
            _deadKeys.Clear();
            foreach (var kv in _pieceLamps) if (kv.Key == null) _deadKeys.Add(kv.Key);
            foreach (var k in _deadKeys) { if (_pieceLamps[k] != null) Destroy(_pieceLamps[k].gameObject); _pieceLamps.Remove(k); }
            _litSprites.RemoveWhere(sr => sr == null);
            _deadKeys.Clear();
            foreach (var kv in _chips) if (kv.Key == null) _deadKeys.Add(kv.Key);
            foreach (var k in _deadKeys) { if (_chips[k] != null) Destroy(_chips[k].gameObject); _chips.Remove(k); }
            var root = _content.transform;
            var camFwd = Cam.transform.localRotation * Vector3.forward;
            var camUp = Cam.transform.localRotation * Vector3.up;
            var tiles = _tilesByGo;
            tiles.Clear();
            foreach (var tv in _tiles.Values) if (tv.Go != null) tiles[tv.Go] = tv;
            foreach (var tv in _ringViews) if (tv.Go != null) tiles[tv.Go] = tv;
            TilePress(tiles);
            for (int i = 0; i < root.childCount; i++)
            {
                var t = root.GetChild(i);
                if (t.name == "IslandMask") { t.gameObject.SetActive(false); continue; }
                // what the board code set since the last pass is the piece's flat state, property by property (a moved piece keeps
                // its flat turn and size: taking the whole transform would feed this pass's own lean back in and tumble it)
                if (!_flat.TryGetValue(t, out var f)) f = new Flat { Pos = t.localPosition, Rot = t.localRotation, Scale = t.localScale };
                else
                {
                    if (t.localPosition != f.BentPos) f.Pos = t.localPosition;
                    if (t.localRotation != f.BentRot) f.Rot = t.localRotation;
                    if (t.localScale != f.BentScale) f.Scale = t.localScale;
                }
                // the piece's spot on the path grid (the flat board's iso projection undone), then on the planet
                var g = GridOf(f.Pos);
                if (t == Token) g += WormOnPlatform(g);
                else if (t == Boss && !_loopCentre.HasValue) g += _aheadGrid * BossBackOnArena; // the worm steps in before it
                GroundFrame(g, out var pos, out var n, out var ex, out var ey);
                // the visible cap: seen when (camera - centre) · normal > radius; pieces fade out over the last band before it.
                // More than half a lap away (an endless board's far end): hidden, it would land on tiles near the worm
                float seen = Vector3.Dot(n, camPos - GlobeCentre) - (GlobeRadius - 0.9f);
                // (The Loop's planet wraps: what lies a lap on is near, measured round the lap)
                float dLon = GlobeLon(g) - focusLon;
                if (_globeWrap > 0) dLon = Mathf.Repeat(dLon + Mathf.PI, 2 * Mathf.PI) - Mathf.PI;
                bool front = seen > 0 && Mathf.Abs(dLon) < Mathf.PI * 0.95f;
                float fade = Mathf.Clamp01(seen / HorizonFade);
                FadeSprites(t, fade);
                // a tile the worm stands on sinks a little, and everything on it with it (TilePress)
                _pressOf.TryGetValue(new Vector2Int(Mathf.RoundToInt(g.x), Mathf.RoundToInt(g.y)), out float press);
                pos -= n * press;
                f.BentPos = pos + n * 0.02f;
                // standing pieces face the camera like any sprite and lean with the surface (at most 35°): never upside down
                var pn = Vector3.ProjectOnPlane(n, camFwd);
                float lean = pn.sqrMagnitude > 1e-6f ? Mathf.Clamp(Vector3.SignedAngle(camUp, pn, camFwd), -35, 35) : 0;
                f.BentRot = Quaternion.LookRotation(camFwd, Quaternion.AngleAxis(lean, camFwd) * camUp) * f.Rot;
                f.BentScale = front ? f.Scale * (t == Boss ? 1 + 0.35f * roar : 1) : Vector3.zero;
                t.localPosition = f.BentPos;
                t.localRotation = f.BentRot;
                t.localScale = f.BentScale;
                _flat[t] = f;
                // a tile: its 2D block and plates give way to a real slab lying on the ground (and its plate on top)
                bool isTile = tiles.TryGetValue(t.gameObject, out var view);
                if (t == Boss) Grounded(t); // on its platform / arena on every biome, with or without a 3D ground
                ShadowProxy(t, pos, n, front, isTile ? view : null, camFwd); // lights, chips, shadows on every map, art package or not
                if (isTile && view.Art != null)
                {
                    if (view.Base != null) view.Base.enabled = false;
                    if (view.BaseMesh != null) view.BaseMesh.enabled = false;
                    if (view.Top != null) view.Top.enabled = false;
                    var hl = t.Find("BranchPath"); if (hl != null) hl.gameObject.SetActive(false);
                    var slab = Slab(view);
                    slab.SetActive(front);
                    FadeSlab(slab, fade);
                    bool big = BigTile(view.Id) > 1;
                    slab.transform.localPosition = pos - n * (big ? 0.06f : 0); // a platform a little under its neighbours' tiles
                    slab.transform.localRotation = Quaternion.LookRotation(ey, n) * Quaternion.Euler(0, -view.Turn, 0);
                }
            }
            LoopBossPlatform(camFwd);
        }

        private readonly List<Transform> _deadKeys = new List<Transform>();
        private readonly Dictionary<GameObject, TileView> _tilesByGo = new Dictionary<GameObject, TileView>();
        private Vector3 _sunWorld = new Vector3(0.3f, 0.8f, -0.5f);
        private Vector2 _aheadGrid = new Vector2(0.7071f, 0.7071f);

        /// <summary>How far the worm stands below (toward the camera) a boss / miniboss on their platform (grid units).</summary>
        public const float WormBelowBoss = 0.7f, WormBelowMiniboss = 0.4f;
        /// <summary>A fixed path's boss stands this far back on its arena (away from the camera): with the worm in front, a clear gap.</summary>
        public const float BossBackOnArena = 0.35f;

        /// <summary>
        /// The worm on a big platform (owner 2026-12-03): never on the boss's own spot — it stands a little below it, toward the
        /// camera (a miniboss less so), easing in as the worm arrives on the platform.
        /// </summary>
        private Vector2 WormOnPlatform(Vector2 g)
        {
            var run = _lastRun;
            if (run == null) return Vector2.zero;
            foreach (var t in run.Tiles)
            {
                if (!RunBoard.IsBigTile(t)) continue;
                var c = new Vector2((float)t.PosX, (float)t.PosY);
                float d = (g - c).magnitude;
                if (d > 0.6f) continue;
                float k = 1 - d / 0.6f;
                return -_aheadGrid * (t.TileId == "boss_gate" ? WormBelowBoss : WormBelowMiniboss) * k * k * (3 - 2 * k);
            }
            return Vector2.zero;
        }
        private static readonly RogueStars.Client.World.Terrain.PlanetSurfaceSpec DefaultSunSpec = new RogueStars.Client.World.Terrain.PlanetSurfaceSpec();

        private readonly Dictionary<Transform, SpriteRenderer> _cards = new Dictionary<Transform, SpriteRenderer>();
        private readonly HashSet<SpriteRenderer> _litSprites = new HashSet<SpriteRenderer>();
        private readonly Dictionary<Transform, Light> _pieceLamps = new Dictionary<Transform, Light>();
        private static Material _boardLit;
        private readonly MaterialPropertyBlock _selfMpb = new MaterialPropertyBlock();
        /// <summary>The worm's own light (a warm lantern glow) and a boss's or miniboss's (an ember-red aura): colours.</summary>
        public static readonly Color WormLight = new Color(1f, 0.86f, 0.62f), BossLight = new Color(1f, 0.38f, 0.16f);

        /// <summary>
        /// A board piece's sprites in the scene's light (BoardSprite: dimmer at night and in the boss's dawn), a piece that carries
        /// its own light stays bright by it. Sprites with a special material (flashes, outlines) keep theirs.
        /// </summary>
        private void LightPiece(Transform t, bool self)
        {
            if (_boardLit == null) { var sh = Resources.Load<Shader>("Planet/BoardSprite"); if (sh != null) _boardLit = new Material(sh) { name = "board_lit" }; }
            if (_boardLit == null) return;
            foreach (var sr in t.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (sr.gameObject.layer == GroundLayer) continue;
                if (!_litSprites.Contains(sr))
                {
                    if (sr.sharedMaterial == null || sr.sharedMaterial.shader == null || sr.sharedMaterial.shader.name != "Sprites/Default") continue;
                    sr.sharedMaterial = _boardLit;
                    _litSprites.Add(sr);
                }
                sr.GetPropertyBlock(_selfMpb);
                _selfMpb.SetFloat("_SelfLight", self ? 1 : 0);
                sr.SetPropertyBlock(_selfMpb);
            }
        }

        /// <summary>A hovering piece (the boss) set down on its feet: its lift and bob off, its flat ring plate hidden.</summary>
        private static void Grounded(Transform t)
        {
            foreach (var bob in t.GetComponentsInChildren<WorldBob>(true)) { bob.enabled = false; if (bob.name == "Lift") bob.transform.localPosition = Vector3.zero; }
            foreach (var sr in t.GetComponentsInChildren<SpriteRenderer>(true)) if (sr.name == "BossRing") sr.enabled = false;
        }

        /// <summary>The light a piece carries (a point light over it on the ground layer): it lights the ground and tiles round it.</summary>
        private void PieceLamp(Transform t, Vector3 pos, Vector3 n, bool front, Color color, float height)
        {
            _pieceLamps.TryGetValue(t, out var lamp);
            if (lamp == null)
            {
                var go = new GameObject("CarriedLight") { layer = GroundLayer };
                go.transform.SetParent(Root.transform, false);
                lamp = go.AddComponent<Light>();
                lamp.type = LightType.Point;
                lamp.shadows = LightShadows.None;
                lamp.cullingMask = 1 << GroundLayer;
                lamp.renderMode = LightRenderMode.ForcePixel;
                _pieceLamps[t] = lamp;
            }
            lamp.gameObject.SetActive(front);
            lamp.color = color;
            bool worm = t == Token;
            lamp.range = worm ? 5f : 8f;
            // brighter when the scene is dark (night, the boss's dawn): it is what makes them stand out
            float dark = Shader.GetGlobalFloat("_RsNight");
            lamp.intensity = (worm ? 1.0f : 1.6f) + dark * (worm ? 1.4f : 2.0f) + (worm ? 0 : 0.25f * Mathf.Sin(Time.time * 2.1f) + 6f * IntroRoar);
            if (!worm) lamp.range = 8f + 6f * IntroWeight; // the boss lights up its platform through its dawn
            lamp.transform.localPosition = (t == Token ? t.localPosition : pos) + n * height;
        }
        private readonly Dictionary<Transform, MeshRenderer> _chips = new Dictionary<Transform, MeshRenderer>();
        private MeshRenderer _wormProxy;
        private static readonly Dictionary<Sprite, Mesh> ChipMeshes = new Dictionary<Sprite, Mesh>();
        private static readonly Dictionary<Texture, Material> ChipMats = new Dictionary<Texture, Material>();
        private static Material _solidCard;

        /// <summary>
        /// A board piece's REAL shadow (owner 2026-12-03): the worm throws a rough solid stand-in's (a capsule along the ground's
        /// normal), any other standing piece its sprite's silhouette turned to the sun (PlanetSceneView.ShadowCard); a tile's marker
        /// becomes a little 3D chip with its icon on the face, lit, casting and receiving shadows (<see cref="MarkerChip"/>).
        /// </summary>
        private void ShadowProxy(Transform t, Vector3 pos, Vector3 n, bool front, TileView view, Vector3 camFwd)
        {
            bool bigTile = view != null && BigTile(view.Id) > 1;
            // the board's sprites take the scene's light; the worm, the bosses and the minibosses carry their own (owner 2026-12-03)
            bool carriesLight = t == Token || t == Boss || bigTile;
            LightPiece(t, carriesLight);
            if (carriesLight) PieceLamp(t, pos, n, front, t == Token ? WormLight : BiomeLight.Boss(_globeBiome), t == Token ? 1.3f : 2.2f);
            if (view != null && !bigTile) { MarkerChip(view, n, front && !DarkHidden(view.Id), camFwd); return; }
            if (view != null && view.Marker != null) { view.Marker.enabled = true; if (view.MarkerShadow != null) view.MarkerShadow.enabled = false; } // a (mini)boss stands on its platform
            // the painted 2D contact shadows give way to the real ones
            foreach (var sr in t.GetComponentsInChildren<SpriteRenderer>(false))
                if (sr.name == "Shadow" || sr.name == "Core") sr.enabled = false;
            if (t == Token)
            {
                if (TokenShadow != null) TokenShadow.gameObject.SetActive(false);
                if (_wormProxy == null)
                {
                    var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                    go.name = "WormShadow"; go.layer = GroundLayer;
                    var col = go.GetComponent<Collider>(); if (col != null) UnityEngine.Object.Destroy(col);
                    go.transform.SetParent(Root.transform, false);
                    _wormProxy = go.GetComponent<MeshRenderer>();
                    if (_solidCard == null) { _solidCard = new Material(Resources.Load<Shader>("Planet/ShadowCard")) { mainTexture = Texture2D.whiteTexture, name = "shadow_solid" }; }
                    _wormProxy.sharedMaterial = _solidCard;
                    _wormProxy.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                }
                _wormProxy.gameObject.SetActive(front);
                _wormProxy.transform.localPosition = pos + n * 0.55f;
                _wormProxy.transform.localRotation = Quaternion.FromToRotation(Vector3.up, n);
                _wormProxy.transform.localScale = new Vector3(0.55f, 0.55f, 0.55f); // a capsule 1.1 high, 0.55 wide: the worm's rough body
                return;
            }
            SpriteRenderer main = null; float area = 0;
            foreach (var sr in t.GetComponentsInChildren<SpriteRenderer>(false))
            {
                if (!sr.enabled || sr.sprite == null || sr.gameObject.layer == GroundLayer || sr.name == "Shadow" || sr.name == "Core") continue;
                var b = sr.bounds.size; if (b.x * b.y > area) { area = b.x * b.y; main = sr; }
            }
            _cards.TryGetValue(t, out var card);
            if (main == null || !front) { if (card != null) card.gameObject.SetActive(false); return; }
            if (card == null || card.transform.parent != main.transform) { if (card != null) Destroy(card.gameObject); card = RogueStars.Client.World.Terrain.PlanetSceneView.ShadowCard(main.transform, main.sprite, GroundLayer); _cards[t] = card; }
            card.gameObject.SetActive(true);
            card.sprite = main.sprite;
            RogueStars.Client.World.Terrain.PlanetSceneView.FaceSun(card, Root.transform, n, _sunWorld, main.flipX);
        }

        /// <summary>
        /// A tile's marker on a little 3D chip (owner 2026-12-03): a stone coin standing on the tile, facing the camera, the icon
        /// printed on its face, lit by the sun and the lava, casting and receiving shadows. The flat marker sprite and its painted
        /// shadow hide; the chip follows the marker (its bob, its place) and goes when the marker goes.
        /// </summary>
        /// <summary>
        /// The Dark Side's Fog (contents hidden until the worm is next to them) and Lights Out (only the 3 tiles ahead are seen):
        /// a tile further along the path than that shows no marker.
        /// </summary>
        private bool DarkHidden(int tileId)
        {
            var run = _lastRun;
            if (run == null || run.DarkMods.Count == 0) return false;
            int reach = RunSystem.Dark(run, "fog") ? 1 : RunSystem.Dark(run, "lights_out") ? 3 : -1;
            if (reach < 0 || tileId == run.Position) return false;
            var near = new HashSet<int>();
            var front = new List<int> { run.Position };
            for (int d = 0; d < reach; d++)
            {
                var next = new List<int>();
                foreach (int id in front)
                    if (id >= 0 && id < run.Tiles.Count)
                        foreach (int k in run.Tiles[id].Next) if (near.Add(k)) next.Add(k);
                front = next;
            }
            return !near.Contains(tileId);
        }

        private void MarkerChip(TileView view, Vector3 n, bool front, Vector3 camFwd)
        {
            var m = view.Marker;
            if (m == null || m.sprite == null) return;
            _chips.TryGetValue(m.transform, out var chip);
            bool show = front && m.gameObject.activeInHierarchy;
            if (view.MarkerShadow != null) view.MarkerShadow.enabled = false;
            m.enabled = false;
            if (!show) { if (chip != null) chip.gameObject.SetActive(false); return; }
            if (chip == null)
            {
                var go = new GameObject("MarkerChip") { layer = GroundLayer };
                go.transform.SetParent(Root.transform, false);
                go.AddComponent<MeshFilter>();
                chip = go.AddComponent<MeshRenderer>();
                chip.shadowCastingMode = ShadowCastingMode.On; chip.receiveShadows = true;
                _chips[m.transform] = chip;
            }
            chip.gameObject.SetActive(true);
            chip.GetComponent<MeshFilter>().sharedMesh = ChipMesh(m.sprite);
            chip.sharedMaterial = ChipMaterial(m.sprite.texture, view.ChipColor);
            // owner 2026-12-04 ("why are they positioned so inconsistently?"): every chip the same size, centred on its tile at the same
            // height — the marker's holder (the tile's centre, with its bob), not the icon's own contact point or drawn size
            var holder = m.transform.parent != null ? m.transform.parent : m.transform;
            float d = ChipDiameter * holder.lossyScale.x / Mathf.Max(1e-4f, Root.transform.lossyScale.x);
            var foot = Root.transform.InverseTransformPoint(holder.position);
            chip.transform.localPosition = foot + n * (d * 0.5f + 0.04f);
            chip.transform.localRotation = Quaternion.LookRotation(camFwd, n);
            chip.transform.localScale = Vector3.one * d;
        }

        /// <summary>Every tile marker chip's diameter (tile units): one size, one height for all of them.</summary>
        public const float ChipDiameter = 0.62f;

        /// <summary>A coin (unit diameter, 0.18 thick) whose front face (−z, uv2.x = 1) shows the sprite.</summary>
        private static Mesh ChipMesh(Sprite sprite)
        {
            if (ChipMeshes.TryGetValue(sprite, out var mesh) && mesh != null) return mesh;
            const int seg = 24; const float r = 0.5f, half = 0.09f;
            var tex = sprite.texture; var tr = sprite.textureRect;
            float side = Mathf.Max(tr.width, tr.height) * 1.12f; // the icon inside the face with a margin
            var c = tr.center;
            Vector2 IconUV(float x, float y) => new Vector2((c.x + x * side) / tex.width, (c.y + y * side) / tex.height);
            var v = new List<Vector3>(); var nrm = new List<Vector3>(); var uv = new List<Vector2>(); var uv2 = new List<Vector2>(); var tri = new List<int>();
            // front and back faces
            foreach (var z in new[] { -half, half })
            {
                int centre = v.Count; bool front = z < 0;
                v.Add(new Vector3(0, 0, z)); nrm.Add(new Vector3(0, 0, front ? -1 : 1)); uv.Add(IconUV(0, 0)); uv2.Add(new Vector2(front ? 1 : 0, 0));
                for (int i = 0; i <= seg; i++)
                {
                    float a = i * 2 * Mathf.PI / seg, x = Mathf.Cos(a) * r, y = Mathf.Sin(a) * r;
                    v.Add(new Vector3(x, y, z)); nrm.Add(new Vector3(0, 0, front ? -1 : 1)); uv.Add(IconUV(x, y)); uv2.Add(new Vector2(front ? 1 : 0, 0));
                }
                for (int i = 0; i < seg; i++)
                {
                    // Unity's front faces turn clockwise as the viewer sees them: the face towards −z, the back towards +z
                    if (front) { tri.Add(centre); tri.Add(centre + 2 + i); tri.Add(centre + 1 + i); }
                    else { tri.Add(centre); tri.Add(centre + 1 + i); tri.Add(centre + 2 + i); }
                }
            }
            // the rim
            int rim = v.Count;
            for (int i = 0; i <= seg; i++)
            {
                float a = i * 2 * Mathf.PI / seg; var dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
                v.Add(dir * r + new Vector3(0, 0, -half)); nrm.Add(dir); uv.Add(Vector2.zero); uv2.Add(Vector2.zero);
                v.Add(dir * r + new Vector3(0, 0, half)); nrm.Add(dir); uv.Add(Vector2.zero); uv2.Add(Vector2.zero);
            }
            for (int i = 0; i < seg; i++)
            {
                int a0 = rim + i * 2, b0 = a0 + 2;
                tri.Add(a0); tri.Add(b0); tri.Add(a0 + 1); tri.Add(b0); tri.Add(b0 + 1); tri.Add(a0 + 1); // facing out
            }
            mesh = new Mesh { name = "chip_" + sprite.name };
            mesh.SetVertices(v); mesh.SetNormals(nrm); mesh.SetUVs(0, uv); mesh.SetUVs(1, uv2); mesh.SetTriangles(tri, 0);
            mesh.RecalculateBounds();
            return ChipMeshes[sprite] = mesh;
        }

        private static Material ChipMaterial(Texture tex, Color? color = null)
        {
            var mats = color == null ? ChipMats : color.Value == StatUpColor ? StatUpMats : StatDownMats;
            if (mats.TryGetValue(tex, out var m) && m != null) return m;
            m = new Material(Resources.Load<Shader>("Planet/Chip")) { mainTexture = tex, name = "chip_" + tex.name };
            if (color != null)
            {
                m.SetColor("_Face", color.Value * 0.55f + new Color(0, 0, 0, 0.45f));
                m.SetColor("_Rim", color.Value);
            }
            return mats[tex] = m;
        }

        /// <summary>Stat tiles' chip colours: green gives, red takes (owner 2026-12-04).</summary>
        public static readonly Color StatUpColor = new Color(0.3f, 0.78f, 0.36f), StatDownColor = new Color(0.86f, 0.24f, 0.22f);
        private static readonly Dictionary<Texture, Material> StatUpMats = new Dictionary<Texture, Material>(), StatDownMats = new Dictionary<Texture, Material>();

        // ---- real lighting (owner 2026-12-03) ---------------------------------------------------------------------------------

        private static string _sunRunId;
        private static float _sunEpoch;

        /// <summary>
        /// The sun's clock: a run starts at noon (owner 2026-12-03: "upon starting a run the sun should be at its brightest") and the
        /// day goes on from there; a rebuilt board of the same run keeps its time.
        /// </summary>
        private float RunSunTime()
        {
            string id = _lastRun?.RunId ?? "";
            if (id != _sunRunId) { _sunRunId = id; _sunEpoch = Time.time; }
            return Time.time - _sunEpoch + DayLength * 0.5f;
        }

        /// <summary>Tests and captures: the sun held at this moment of its cycle (null: it moves).</summary>
        public static float? SunTime;

        /// <summary>The day (sunrise to sunset) and the night that follows (seconds; owner 2026-12-03: three minutes, then one).</summary>
        public const float DayLength = 180, NightLength = 60, SunCycle = DayLength + NightLength;
        /// <summary>The boss's dawn: the sun sets fast, a moment of night, then a dramatic sunrise in the biome's colour (seconds).</summary>
        /// <summary>
        /// The boss's dawn, in order (owner 2026-12-03: the worm jumps to the boss right away, then everything else): the worm's
        /// jump (<see cref="IntroJump"/>), the fast sunset, a moment of night, the blood-red sunrise (camera pull, rumble, roar).
        /// </summary>
        public const float IntroJump = 0.9f, IntroSet = 1.4f, IntroNight = 0.7f, IntroRise = 2.3f, IntroLength = IntroJump + IntroSet + IntroNight + IntroRise;
        /// <summary>Seconds into the light show (after the jump; negative while the worm still jumps).</summary>
        private float IntroLightT => Time.time - _introStart - IntroJump;
        private float _introStart = -1;
        private Vector3 _introFrom;
        /// <summary>The worm's jump into the loop's middle during the boss's dawn (seconds after the intro starts, and long).</summary>
        public const float JumpAt = 0f, JumpTime = IntroJump;

        /// <summary>
        /// Before the boss fight (owner 2026-12-03): the standard sun sets in fast forward, night falls for a moment, then a dramatic
        /// sun rises (blood red on lava; per biome). On a loop the worm jumps into the middle to the boss meanwhile.
        /// </summary>
        public void StartBossIntro()
        {
            if (_introStart >= 0) return;
            SunState(SunTime ?? RunSunTime(), out _introFrom, out _, out _, out _, out _);
            _introStart = Time.time;
        }

        /// <summary>The Loop's push: the next stretch's boss gets its own dawn (the board stays, its intro starts over).</summary>
        public void ResetBossIntro() => _introStart = -1;

        public bool BossIntroDone => _introStart >= 0 && Time.time - _introStart >= IntroLength;
        public bool BossIntroRunning => _introStart >= 0;

        /// <summary>The camera's pull to the boss during its dawn (owner 2026-12-03: "slightly zoom into the boss"): share of the designed distance, and the focus's share of the way to the boss.</summary>
        public const float IntroZoom = 0.62f, IntroFocus = 0.7f;

        /// <summary>
        /// 0..1: how far the boss's dawn has taken over the camera: eases in over the sunset, holds, and eases back out over a
        /// second after the fight would have started (the board comes back behind a won fight on a loop).
        /// </summary>
        public float IntroWeight
        {
            get
            {
                if (_introStart < 0) return 0;
                float t = IntroLightT;
                float inK = Mathf.Clamp01(t / IntroSet), outK = Mathf.Clamp01((Time.time - _introStart - IntroLength - 0.5f) / 1f);
                float w = Mathf.Min(inK, 1 - outK);
                return w * w * (3 - 2 * w);
            }
        }

        /// <summary>The boss's roar as the blood-red sun rises: a punch in size (1 = normal), 0 outside it.</summary>
        private float IntroRoar
        {
            get
            {
                if (_introStart < 0) return 0;
                float u = (IntroLightT - IntroSet - IntroNight - 0.15f) / 1.1f;
                if (u <= 0 || u >= 1) return 0;
                return Mathf.Sin(u * Mathf.PI) * (1 + 0.25f * Mathf.Sin(u * 38)); // swells with a shudder
            }
        }

        private static Vector3 Sky(float azDeg, float elDeg)
        {
            float az = azDeg * Mathf.Deg2Rad, el = Mathf.Max(elDeg, 2) * Mathf.Deg2Rad; // the light never comes from under the ground
            return new Vector3(-Mathf.Cos(el) * Mathf.Cos(az), Mathf.Sin(el), Mathf.Cos(el) * Mathf.Sin(az)).normalized;
        }

        private static readonly Vector3 MoonDir = Sky(35, 38);
        public static readonly Color MoonColor = new Color(0.55f, 0.66f, 1f);

        /// <summary>
        /// The light in the local frame (strip axes: across, up, along) at <paramref name="time"/>: the sun rises on one side,
        /// arcs to ~58° and sets on the other in <see cref="DayLength"/> (warm and orange low down), then <see cref="NightLength"/>
        /// of moonlight (cool, soft shadows, the ambient dimmed: <paramref name="night"/> 1); the boss's dawn overrides it.
        /// </summary>
        private void SunState(float time, out Vector3 dir, out Color color, out float intensity, out float night, out float shadow)
        {
            if (_introStart >= 0 && IntroLightT >= 0) // the day's sun stays while the worm jumps
            {
                float t = IntroLightT;
                var dawn = (RogueStars.Client.World.Terrain.PlanetSurfaceSpec.For(_globeBiome)?.Scenery?.Dawn) ?? BiomeLight.Dawn(_globeBiome);
                if (t < IntroSet)
                {
                    // the day's sun sinks to the horizon where it is
                    float k = t / IntroSet;
                    var flat = new Vector3(_introFrom.x, 0, _introFrom.z).normalized;
                    dir = Vector3.Slerp(_introFrom, (flat + Vector3.up * 0.03f).normalized, k);
                    color = Color.Lerp(new Color(1f, 0.85f, 0.7f), new Color(1f, 0.45f, 0.25f), k);
                    intensity = Mathf.Lerp(1.15f, 0.2f, k); night = k * 0.8f; shadow = 0.8f;
                    return;
                }
                if (t < IntroSet + IntroNight)
                {
                    dir = MoonDir; color = MoonColor; intensity = 0.25f; night = 1; shadow = 0.4f;
                    return;
                }
                float r = Mathf.Clamp01((t - IntroSet - IntroNight) / IntroRise);
                float e = r * r * (3 - 2 * r);
                dir = Sky(-95, Mathf.Lerp(-2, 24, e)); // from the horizon to a low, long-shadowed dawn
                color = Color.Lerp(dawn * 0.6f, dawn, e);
                intensity = Mathf.Lerp(0.3f, 1.45f, e); night = 1 - e * 0.85f; shadow = 0.9f;
                return;
            }
            float c = Mathf.Repeat(time, SunCycle);
            if (c < DayLength)
            {
                float u = c / DayLength;
                float el = 62 * Mathf.Sin(u * Mathf.PI) - 4; // under the horizon for a moment at both ends
                dir = Sky(Mathf.Lerp(-100, 100, u), el);
                float up = Mathf.InverseLerp(-4, 10, el);
                color = Color.Lerp(new Color(1f, 0.5f, 0.26f), new Color(1f, 0.94f, 0.84f), Mathf.InverseLerp(5, 40, el));
                intensity = Mathf.Lerp(0.25f, 1.25f, up) * Mathf.Lerp(0.85f, 1, Mathf.InverseLerp(10, 50, el));
                night = 1 - up;
                shadow = Mathf.Lerp(0.4f, 0.82f, up);
                if (el < 0) { dir = MoonDir; color = Color.Lerp(MoonColor, color, up); intensity = Mathf.Max(intensity, 0.3f); }
                return;
            }
            dir = MoonDir; color = MoonColor; intensity = 0.42f; night = 1; shadow = 0.5f;
        }

        /// <summary>Tests: the sun's direction at a moment of the day (strip frame), no boss intro.</summary>
        public static Vector3 SunAt(float time)
        {
            float c = Mathf.Repeat(time, SunCycle);
            if (c >= DayLength) return MoonDir;
            float u = c / DayLength, el = 62 * Mathf.Sin(u * Mathf.PI) - 4;
            return el < 0 ? MoonDir : Sky(Mathf.Lerp(-100, 100, u), el);
        }

        private static bool _qualitySet;
        private static ShadowQuality _qShadows; private static ShadowResolution _qRes; private static float _qDistance; private static int _qCascades, _qPixelLights;

        /// <summary>
        /// While a planet board is open: soft shadows over the visible ground (two cascades, ~80 units) and enough pixel lights for
        /// the lava pools and volcanoes near the camera; the device's own settings come back when it closes.
        /// </summary>
        private static int _qualityVersion = -1;

        internal static void RealLightQuality(bool on)
        {
            if (on && (!_qualitySet || _qualityVersion != GraphicsQuality.Version))
            {
                if (!_qualitySet)
                {
                    _qShadows = QualitySettings.shadows; _qRes = QualitySettings.shadowResolution; _qDistance = QualitySettings.shadowDistance;
                    _qCascades = QualitySettings.shadowCascades; _qPixelLights = QualitySettings.pixelLightCount;
                }
                _qualitySet = true;
                _qualityVersion = GraphicsQuality.Version;
                // the player's graphics setting (Settings: LOW / MEDIUM / HIGH): HIGH soft and sharp (owner 2026-12-03: "somewhat
                // pixelled": a very high resolution map over a shorter distance, four cascades)
                switch (GraphicsQuality.Level)
                {
                    case GraphicsLevel.High:
                        QualitySettings.shadows = ShadowQuality.All;
                        QualitySettings.shadowResolution = ShadowResolution.VeryHigh;
                        QualitySettings.shadowDistance = 70;
                        QualitySettings.shadowCascades = 4;
                        QualitySettings.shadowCascade4Split = new Vector3(0.08f, 0.22f, 0.5f);
                        QualitySettings.pixelLightCount = 8;
                        break;
                    case GraphicsLevel.Medium:
                        QualitySettings.shadows = ShadowQuality.HardOnly;
                        QualitySettings.shadowResolution = ShadowResolution.High;
                        QualitySettings.shadowDistance = 55;
                        QualitySettings.shadowCascades = 2;
                        QualitySettings.shadowCascade2Split = 0.25f;
                        QualitySettings.pixelLightCount = 4;
                        break;
                    default:
                        QualitySettings.shadows = ShadowQuality.Disable;
                        QualitySettings.pixelLightCount = 2;
                        break;
                }
                QualitySettings.shadowProjection = ShadowProjection.StableFit;
            }
            else if (!on && _qualitySet)
            {
                _qualitySet = false;
                QualitySettings.shadows = _qShadows; QualitySettings.shadowResolution = _qRes; QualitySettings.shadowDistance = _qDistance;
                QualitySettings.shadowCascades = _qCascades; QualitySettings.pixelLightCount = _qPixelLights;
            }
        }

        private GameObject _bossPlatform;
        /// <summary>The loop's middle on the path grid (the boss's platform), or null.</summary>
        private Vector2? _loopCentre;

        /// <summary>
        /// A loop's boss stands on a big platform in the loop's middle (owner 2026-12-03); during the boss's dawn the worm jumps
        /// onto it, landing in front of the boss.
        /// </summary>
        private void LoopBossPlatform(Vector3 camFwd)
        {
            var run = _lastRun;
            _loopCentre = null;
            if (run == null || run.Shape != BoardShape.Circular || run.BossId == null || run.Tiles.Count == 0) { if (_bossPlatform != null) _bossPlatform.SetActive(false); return; }
            RunBoard.Centre(run.Tiles, out double cx, out double cy);
            var c = new Vector2((float)cx, (float)cy);
            _loopCentre = c;
            GroundFrame(c, out var pos, out var n, out var ex, out var ey);
            if (_bossPlatform == null)
            {
                var plain = PlainArt();
                if (plain == null) return;
                _bossPlatform = new GameObject("BossPlatform") { layer = GroundLayer };
                _bossPlatform.transform.SetParent(Root.transform, false);
                float side = BossPlatformSide(run, c); // fills the loop's middle, never touches the path
                _bossPlatform.AddComponent<MeshFilter>().sharedMesh = SlabMesh(plain, side);
                var mr = _bossPlatform.AddComponent<MeshRenderer>();
                mr.sharedMaterial = SlabMaterial(plain.texture);
            }
            _bossPlatform.SetActive(true);
            _bossPlatform.transform.localPosition = pos;
            _bossPlatform.transform.localRotation = Quaternion.LookRotation(ey, n);
            // the boss stands on the platform's middle (the flat board set its body's middle there, its feet further down)
            if (Boss != null)
            {
                bool hasB = _flat.TryGetValue(Boss, out var bf);
                Boss.localPosition = pos + n * 0.02f;
                if (hasB) { bf.BentPos = Boss.localPosition; _flat[Boss] = bf; }
                if (_pieceLamps.TryGetValue(Boss, out var bl) && bl != null) bl.transform.localPosition = pos + n * 2.2f;
            }
            // the worm's jump into the middle during the boss's dawn
            if (_introStart >= 0 && Token != null)
            {
                float u = Mathf.Clamp01((Time.time - _introStart - JumpAt) / JumpTime);
                if (u <= 0) return;
                bool hasF = _flat.TryGetValue(Token, out var tf);
                var from = GridOf(hasF ? (Vector2)tf.Pos : (Vector2)Token.localPosition);
                // below the boss on its platform, toward the camera (owner 2026-12-03), well inside the platform's edge
                float half = BossPlatformSide(_lastRun, c) / GlobeCell / 2;
                var land = c - _aheadGrid * Mathf.Min(1.3f, half * 0.6f);
                var g = Vector2.Lerp(from, land, u * u * (3 - 2 * u));
                GroundFrame(g, out var p, out var gn, out _, out _);
                var bent = p + gn * (0.02f + 2.6f * Mathf.Sin(u * Mathf.PI)); // an arc
                Token.localPosition = bent;
                if (hasF) { tf.BentPos = bent; _flat[Token] = tf; }
            }
        }

        /// <summary>How deep a tile sinks under the worm (world units; a slab is 0.35 deep), and its spring (stiffness, damping share).</summary>
        public const float PressDepth = 0.11f, PressStiffness = 170f, PressDamping = 0.5f;
        private readonly Dictionary<GameObject, Vector2> _press = new Dictionary<GameObject, Vector2>(); // tile → (depth, speed)
        private readonly Dictionary<Vector2Int, float> _pressOf = new Dictionary<Vector2Int, float>();

        /// <summary>
        /// The weight of the worm on the path (owner 2026-12-03: "stepping on them should move them slightly down, smooth and
        /// weighty"): the tile under the worm springs down <see cref="PressDepth"/> (a little overshoot, then it settles) and back
        /// up once the worm has hopped on; the worm and the tile's marker go down with it.
        /// </summary>
        private void TilePress(Dictionary<GameObject, TileView> tiles)
        {
            _pressOf.Clear();
            Vector2? worm = null;
            if (Token != null) worm = GridOf(_flat.TryGetValue(Token, out var tf) && Token.localPosition == tf.BentPos ? (Vector2)tf.Pos : (Vector2)Token.localPosition);
            float dt = Mathf.Min(Time.deltaTime, 0.05f), c = 2 * Mathf.Sqrt(PressStiffness) * PressDamping;
            foreach (var kv in tiles)
            {
                var t = kv.Key.transform;
                var flat = _flat.TryGetValue(t, out var ft) ? (Vector2)ft.Pos : (Vector2)t.localPosition;
                var g = GridOf(flat);
                float target = 0;
                if (worm.HasValue) target = PressDepth * Mathf.Clamp01(1 - (worm.Value - g).magnitude / 0.55f);
                _press.TryGetValue(kv.Key, out var p);
                p.y += (PressStiffness * (target - p.x) - c * p.y) * dt;
                p.x += p.y * dt;
                _press[kv.Key] = p;
                if (Mathf.Abs(p.x) > 1e-4f) _pressOf[new Vector2Int(Mathf.RoundToInt(g.x), Mathf.RoundToInt(g.y))] = p.x;
            }
        }

        // ---- the globe's surroundings: horizon fade, the planet's texture and roll, the night sky, flybys -------------------

        /// <summary>The band (world units of "how visible") over which pieces fade out towards the far horizon.</summary>
        public const float HorizonFade = 2.6f;
        private readonly Dictionary<SpriteRenderer, Vector2> _alpha = new Dictionary<SpriteRenderer, Vector2>(); // base alpha, alpha set
        private readonly MaterialPropertyBlock _mpb = new MaterialPropertyBlock();
        private static readonly Color HorizonTint = new Color(0.32f, 0.3f, 0.42f);

        private void FadeSprites(Transform t, float fade)
        {
            foreach (var sr in t.GetComponentsInChildren<SpriteRenderer>(true))
            {
                var c = sr.color;
                if (!_alpha.TryGetValue(sr, out var a) || !Mathf.Approximately(c.a, a.y)) a.x = c.a; // the board code set it: its base
                a.y = a.x * fade;
                c.a = a.y;
                sr.color = c;
                _alpha[sr] = a;
            }
        }

        private void FadeSlab(GameObject slab, float fade)
        {
            var mr = slab.GetComponent<MeshRenderer>();
            mr.GetPropertyBlock(_mpb);
            _mpb.SetColor("_Color", Color.Lerp(HorizonTint, Color.white, fade)); // the far slabs sink into the ground's colour
            mr.SetPropertyBlock(_mpb);
        }

        private static Texture2D _planetTex;

        /// <summary>A rudimentary planet surface (equirectangular, seamless around): dusky rock, darker plains, craters with lit rims.</summary>
        private static Texture2D PlanetTexture()
        {
            if (_planetTex != null) return _planetTex;
            const int W = 512, H = 256;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var px = new Color[W * H];
            var rock = new Color(0.36f, 0.33f, 0.46f); var plain = new Color(0.24f, 0.22f, 0.34f); var dust = new Color(0.46f, 0.42f, 0.55f);
            var rng = new System.Random(7);
            var craters = new List<Vector4>();
            for (int i = 0; i < 70; i++) craters.Add(new Vector4((float)rng.NextDouble(), 0.15f + 0.7f * (float)rng.NextDouble(), 0.012f + 0.05f * (float)Math.Pow(rng.NextDouble(), 2), 0));
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = (float)x / W, v = (float)y / H;
                    // seamless noise: sample on a circle in u
                    float cu = Mathf.Cos(u * 2 * Mathf.PI), su = Mathf.Sin(u * 2 * Mathf.PI);
                    float n = Mathf.PerlinNoise(3 + cu * 1.6f, 5 + su * 1.6f + v * 4) * 0.6f + Mathf.PerlinNoise(11 + cu * 5, 2 + su * 5 + v * 11) * 0.4f;
                    var c = Color.Lerp(plain, rock, Mathf.SmoothStep(0.3f, 0.65f, n));
                    c = Color.Lerp(c, dust, Mathf.Max(0, Mathf.PerlinNoise(cu * 9 + 40, su * 9 + v * 20) - 0.62f) * 1.6f);
                    foreach (var cr in craters)
                    {
                        float du = Mathf.Abs(u - cr.x); du = Mathf.Min(du, 1 - du);
                        float dd = Mathf.Sqrt(du * du * 4 + (v - cr.y) * (v - cr.y)) / cr.z;
                        if (dd < 1) c = Color.Lerp(c, plain * 0.8f, 0.55f * (1 - dd * dd));
                        else if (dd < 1.25f) c = Color.Lerp(c, dust * 1.1f, 0.5f * (1 - (dd - 1) / 0.25f));
                    }
                    c.a = 1;
                    px[y * W + x] = c;
                }
            tex.SetPixels(px);
            tex.Apply(true);
            return _planetTex = tex;
        }

        private SpriteRenderer _sky;

        /// <summary>The home's night sky far behind the globe, filling the ground camera's view.</summary>
        private string _skyId;

        private void NightSky()
        {
            // the biome's own sky (the lava pack's sky_lava), else the night sky
            var set = RogueStars.Client.World.Terrain.PlanetSurfaceSpec.For(_globeBiome)?.Scenery;
            string skyId = set?.Sky != null ? set.Folder + set.Sky : "sky_night";
            if (_sky != null && _skyId != skyId) { if (Application.isPlaying) Destroy(_sky.gameObject); else UnityEngine.Object.DestroyImmediate(_sky.gameObject); _sky = null; }
            if (_sky == null)
            {
                _skyId = skyId;
                var sprite = set?.Sky != null ? Resources.Load<Sprite>(skyId) : null;
                if (sprite == null) sprite = RogueStars.Client.UiKit.ArtCatalog.HubSceneArt("sky_night");
                if (sprite == null) return;
                var go = new GameObject("NightSky") { layer = GroundLayer };
                go.transform.SetParent(_groundCam.transform, false);
                _sky = go.AddComponent<SpriteRenderer>();
                _sky.sprite = sprite;
                _sky.sortingOrder = -32000;
            }
            float far = _groundCam.farClipPlane * 0.95f;
            float h = 2 * far * Mathf.Tan(_groundCam.fieldOfView * Mathf.Deg2Rad / 2), w = h * _groundCam.aspect;
            var b = _sky.sprite.bounds.size;
            float k = Mathf.Max(w / b.x, h / b.y);
            _sky.transform.localPosition = new Vector3(0, 0, far);
            _sky.transform.localRotation = Quaternion.identity;
            _sky.transform.localScale = new Vector3(k, k, 1);
            // the Dark Side (design §4.1): a dark, violet sky
            _sky.color = _lastRun != null && _lastRun.Mode == RunMode.DarkSide ? new Color(0.5f, 0.32f, 0.78f) : Color.white;
        }

        private sealed class Flyby { public SpriteRenderer Sr; public Vector3 From, To; public float T, Dur; public bool Meteor; }
        /// <summary>Where the art's nose points (world, y up; as the home's space life: ships left and a little down, the meteor's rock down-left).</summary>
        private static readonly Vector2 ShipNose = new Vector2(-1, -0.25f), MeteorNose = new Vector2(-1, -0.8f);
        private readonly List<Flyby> _flybys = new List<Flyby>();
        private float _nextFlyby = 10;
        private static readonly string[] FlybyShips = { "ship_shuttle", "ship_courier", "ship_scout_ship", "ship_cargo_ship", "ship_alt_fighter", "ship_alt_interceptor", "ship_fighter" };

        /// <summary>Now and then a meteor or a ship crosses the foreground (in front of the board, near the camera).</summary>
        private void Flybys(Vector3 camPos)
        {
            float dt = Mathf.Min(0.1f, Time.deltaTime);
            _nextFlyby -= dt;
            if (_nextFlyby <= 0)
            {
                _nextFlyby = UnityEngine.Random.Range(14f, 28f); // now and then (owner 2026-12-03: too frequent)
                bool meteor = UnityEngine.Random.value < 0.55f;
                var sprite = RogueStars.Client.UiKit.ArtCatalog.HubSpace(meteor ? "orbit_incoming_meteor" : FlybyShips[UnityEngine.Random.Range(0, FlybyShips.Length)]);
                if (sprite != null)
                {
                    var go = new GameObject(meteor ? "Meteor" : "Ship") { layer = Layer };
                    go.transform.SetParent(Cam.transform, false);
                    var sr = go.AddComponent<SpriteRenderer>();
                    if (_boardLit == null) { var sh = Resources.Load<Shader>("Planet/BoardSprite"); if (sh != null) _boardLit = new Material(sh) { name = "board_lit" }; }
                    if (_boardLit != null) sr.sharedMaterial = _boardLit; // lit by the scene's light like everything else
                    sr.sprite = sprite;
                    sr.sortingOrder = 32600;
                    const float depth = 7;
                    float hh = depth * Mathf.Tan(Cam.fieldOfView * Mathf.Deg2Rad / 2), hw = hh * Cam.aspect;
                    float size = (meteor ? 0.55f : 0.7f) * hw;
                    float k = size / Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y);
                    go.transform.localScale = new Vector3(k, k, 1);
                    bool ltr = UnityEngine.Random.value < 0.5f;
                    float y0 = UnityEngine.Random.Range(-0.2f, 0.7f) * hh;
                    var from = new Vector3((ltr ? -1 : 1) * (hw + size), y0, depth);
                    var to = new Vector3((ltr ? 1 : -1) * (hw + size), meteor ? y0 - hh * 0.9f : y0 + UnityEngine.Random.Range(-0.2f, 0.2f) * hh, depth);
                    _flybys.Add(new Flyby { Sr = sr, From = from, To = to, Meteor = meteor, Dur = meteor ? UnityEngine.Random.Range(1.1f, 1.6f) : UnityEngine.Random.Range(2.4f, 3.4f) });
                }
            }
            for (int i = _flybys.Count - 1; i >= 0; i--)
            {
                var f = _flybys[i];
                if (f.Sr == null) { _flybys.RemoveAt(i); continue; }
                f.T += dt / f.Dur;
                if (f.T >= 1) { Destroy(f.Sr.gameObject); _flybys.RemoveAt(i); continue; }
                var p = Vector3.Lerp(f.From, f.To, f.T);
                float bob = f.Meteor ? 0 : Mathf.Sin(f.T * Mathf.PI * 3) * 0.08f; // a ship bobs a little
                p.y += bob;
                f.Sr.transform.localPosition = p;
                // the art's nose along the flight: a meteor turns fully, a ship flips to face its way and tilts at most 25°
                Vector2 vel = (Vector2)(f.To - f.From) + new Vector2(0, f.Meteor ? 0 : Mathf.Cos(f.T * Mathf.PI * 3) * 0.08f * Mathf.PI * 3);
                bool right = vel.x > 0;
                var nose = f.Meteor ? MeteorNose : ShipNose;
                if (!f.Meteor && right) nose.x = -nose.x;
                f.Sr.flipX = !f.Meteor && right;
                float turn = Vector2.SignedAngle(nose, vel);
                if (!f.Meteor) turn = Mathf.Clamp(turn, -25, 25);
                f.Sr.transform.localRotation = Quaternion.Euler(0, 0, turn);
            }
        }

        /// <summary>
        /// The flat board point under an overlay pixel on the globe (the gestures: drag and pinch hold the point under the
        /// finger): the camera ray hits the sphere, the surface point goes back along the great circle onto the path grid.
        /// Null when the ray misses the planet.
        /// </summary>
        public Vector2? GlobeFlatAt(Vector2 overlayPx, Vector2 overlaySize)
        {
            if (!Globe || overlaySize.x <= 0 || overlaySize.y <= 0) return null;
            var ray = Cam.ViewportPointToRay(new Vector3(overlayPx.x / overlaySize.x, 1 + overlayPx.y / overlaySize.y, 0));
            var o = Root.transform.InverseTransformPoint(ray.origin); var dir = Root.transform.InverseTransformDirection(ray.direction).normalized;
            var c = GlobeCentre; float R = GlobeRadius;
            var oc = o - c;
            float bq = Vector3.Dot(oc, dir), cq = oc.sqrMagnitude - R * R, disc = bq * bq - cq;
            if (disc < 0) return null;
            var hit = o + dir * (-bq - Mathf.Sqrt(disc));
            var grid = GridAt((hit - c) / R, GridOf(_flatCentre));
            return Cell(grid.x, grid.y);
        }

        // ---- the globe's ground: the path grid on the sphere ---------------------------------------------------------------

        /// <summary>Length of one path grid step on the globe (world units).</summary>
        public const float GlobeCell = 1.35f;
        private readonly Dictionary<GameObject, GameObject> _slabs = new Dictionary<GameObject, GameObject>();
        private Transform _slabRoot;

        /// <summary>A flat board point back on the path grid (Cell's iso projection undone; heights read as ground).</summary>
        private static Vector2 GridOf(Vector2 flat)
        {
            var p = flat / Pitch;
            float a = p.x / Iso.StepX, b = p.y / Iso.StepY;
            return new Vector2((a + b) / 2, (b - a) / 2);
        }

        /// <summary>
        /// The globe's ground at a path grid point (planetary placement): climb → longitude, side → latitude. Out: the surface
        /// point, its normal and the grid's X / Y directions there (+X forward-right, +Y forward-left, as on the flat board).
        /// </summary>
        private void GroundFrame(Vector2 grid, out Vector3 pos, out Vector3 up, out Vector3 ex, out Vector3 ey)
        {
            float lon = GlobeLon(grid), lat = GlobeST(grid).y / GlobeRadius;
            var q = Mathf.Cos(lon) * EqU + Mathf.Sin(lon) * EqV;
            up = (Mathf.Cos(lat) * q + Mathf.Sin(lat) * Pole).normalized;
            pos = GlobeCentre + up * GlobeRadius;
            var east = -Mathf.Sin(lon) * EqU + Mathf.Cos(lon) * EqV;
            var right = (-Mathf.Sin(lat) * q + Mathf.Cos(lat) * Pole).normalized;
            ex = (east + right).normalized; ey = (east - right).normalized;
        }

        /// <summary>The grid point at a surface direction (the inverse of <see cref="GroundFrame"/>), the lap nearest <paramref name="near"/>.</summary>
        private Vector2 GridAt(Vector3 up, Vector2 near)
        {
            float lat = Mathf.Asin(Mathf.Clamp(Vector3.Dot(up, Pole), -1, 1));
            float lon = Mathf.Atan2(Vector3.Dot(up, EqV), Vector3.Dot(up, EqU));
            float lap = 2 * Mathf.PI, ref0 = GlobeLon(near);
            lon += lap * Mathf.Round((ref0 - lon) / lap);
            return GridOfST(new Vector2(lon * GlobeRadius, lat * GlobeRadius));
        }

        private readonly List<GameObject> _orphans = new List<GameObject>();

        /// <summary>
        /// Slabs whose tile is gone (the board redraws its tiles as the worm moves): destroyed. They stayed on the planet before
        /// (0.1.707: thousands of stale slabs over a run, the path buried under copies).
        /// </summary>
        private void DropOrphanSlabs()
        {
            _orphans.Clear();
            foreach (var kv in _slabs) if (kv.Key == null) _orphans.Add(kv.Key); // a destroyed tile (Unity's null), still a usable key
            foreach (var tile in _orphans) { if (_slabs[tile] != null) UnityEngine.Object.Destroy(_slabs[tile]); _slabs.Remove(tile); }
        }

        /// <summary>The tile's slab (built once per tile): its art's top diamond on the top face, the wall strips on the sides.</summary>
        /// <summary>
        /// The plain path's art (the most common one) for the big platforms: special tiles' art carries painted props (the start
        /// tile's crystal, a lair's crystals) and platforms never get background assets (owner 2026-12-03).
        /// </summary>
        private Sprite PlainArt()
        {
            var counts = new Dictionary<Sprite, int>();
            Sprite best = null; int most = 0;
            foreach (var tv in _tiles.Values)
            {
                if (tv.Art == null) continue;
                counts.TryGetValue(tv.Art, out int k); counts[tv.Art] = ++k;
                if (k > most) { most = k; best = tv.Art; }
            }
            return best;
        }

        private GameObject Slab(TileView view)
        {
            if (_slabs.TryGetValue(view.Go, out var go) && go != null) return go;
            if (_slabRoot == null) { var r = new GameObject("GlobeTiles") { layer = GroundLayer }; r.transform.SetParent(Root.transform, false); _slabRoot = r.transform; }
            go = new GameObject("Slab:" + view.Id) { layer = GroundLayer };
            go.transform.SetParent(_slabRoot, false);
            float big = BigTile(view.Id);
            var art = big > 1 ? PlainArt() ?? view.Art : view.Art;
            go.AddComponent<MeshFilter>().sharedMesh = SlabMesh(art, view.Size * GlobeCell * big);
            go.AddComponent<MeshRenderer>().sharedMaterial = SlabMaterial(art.texture);
            _slabs[view.Go] = go;
            return go;
        }

        /// <summary>
        /// How much bigger a tile's slab is (owner 2026-12-03): a miniboss lair or slot, the boss's arena and the start
        /// (RunBoard.IsBigTile) are wide platforms the (mini)boss stands on, seen from afar; the path's own tiles run onto their edges.
        /// </summary>
        public const float BigTileScale = (float)RunBoard.BigTileScale;

        private float BigTile(int tileId)
        {
            var run = _lastRun;
            if (run == null || tileId < 0 || tileId >= run.Tiles.Count) return 1;
            var t = run.Tiles[tileId];
            return RunBoard.IsBigTile(t) ? BigTileScale : 1;
        }

        private static readonly Dictionary<Texture, Material> SlabMats = new Dictionary<Texture, Material>();
        private static readonly Dictionary<(Sprite, float), Mesh> SlabMeshes = new Dictionary<(Sprite, float), Mesh>();

        private static Shader _planetShader;

        /// <summary>
        /// The planet's own shader (Resources/Planet/PlanetSurface): player builds strip built-in shaders nothing references, so
        /// Shader.Find("Standard") came back null on the phone and the globe never drew (0.1.706).
        /// </summary>
        public static Shader PlanetShader()
        {
            if (_planetShader == null) _planetShader = Resources.Load<Shader>("Planet/PlanetSurface");
            if (_planetShader == null) throw new InvalidOperationException("Resources/Planet/PlanetSurface shader missing");
            return _planetShader;
        }

        private static Material SlabMaterial(Texture tex)
        {
            if (SlabMats.TryGetValue(tex, out var m) && m != null) return m;
            m = new Material(PlanetShader()) { mainTexture = tex };
            m.SetFloat("_Cutoff", 0.4f);
            m.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            SlabMats[tex] = m;
            return m;
        }

        /// <summary>
        /// A square slab of <paramref name="side"/> (local x = grid X, z = grid Y, y up; top at 0, 0.35 deep): the top face takes
        /// the sprite's top diamond (as TrailLayout.TileMesh maps it), the sides the sprite's left / right wall strips. Double-sided.
        /// </summary>
        private static Mesh SlabMesh(Sprite sprite, float side)
        {
            if (SlabMeshes.TryGetValue((sprite, side), out var mesh) && mesh != null) return mesh;
            var tex = sprite.texture; var rc = sprite.textureRect;
            float w = rc.width, h = rc.height, faceH = w / 1.55f, wallPx = Mathf.Max(0, h - faceH);
            Vector2 UV(float px, float py) => new Vector2((rc.x + px) / tex.width, (rc.y + py) / tex.height);
            var tT = UV(w / 2, h); var tL = UV(0, h - faceH / 2); var tR = UV(w, h - faceH / 2); var tB = UV(w / 2, h - faceH);
            var dL = UV(0, h - faceH / 2 - wallPx); var dR = UV(w, h - faceH / 2 - wallPx); var dB = UV(w / 2, h - faceH - wallPx);
            float s = side / 2, depth = 0.35f;
            // B (−,−) nearest the camera, R (+,−), T (+,+), L (−,+): the diamond's corners of the same names
            var B = new Vector3(-s, 0, -s); var R = new Vector3(s, 0, -s); var T = new Vector3(s, 0, s); var L = new Vector3(-s, 0, s);
            var down = new Vector3(0, -depth, 0);
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                for (int pass = 0; pass < 2; pass++)
                {
                    int o = verts.Count;
                    verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                    uvs.Add(ua); uvs.Add(ub); uvs.Add(uc); uvs.Add(ud);
                    if (pass == 0) { tris.Add(o); tris.Add(o + 1); tris.Add(o + 2); tris.Add(o); tris.Add(o + 2); tris.Add(o + 3); }
                    else { tris.Add(o); tris.Add(o + 2); tris.Add(o + 1); tris.Add(o); tris.Add(o + 3); tris.Add(o + 2); }
                }
            }
            Quad(B, L, T, R, tB, tL, tT, tR); // top
            Quad(L, B, B + down, L + down, tL, tB, dB, dL); // front-left wall
            Quad(B, R, R + down, B + down, tB, tR, dR, dB); // front-right wall
            Quad(R, T, T + down, R + down, tB, tR, dR, dB); // back walls: the same strips
            Quad(T, L, L + down, T + down, tL, tB, dB, dL);
            mesh = new Mesh { name = "Slab" };
            mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            SlabMeshes[(sprite, side)] = mesh;
            return mesh;
        }

        /// <summary>The curved-world pass (CurvedWorldDriver, every frame after the board code moved its pieces).</summary>
        public void ApplyCurve()
        {
            if (Disposed) return;
            if (Globe && _content != null) { GlobePass(); return; }
            if (!Curved || _content == null) { if (_planet != null) _planet.gameObject.SetActive(false); return; }
            var root = _content.transform;
            for (int i = 0; i < root.childCount; i++)
            {
                var t = root.GetChild(i);
                if (t.name == "IslandMask") { t.gameObject.SetActive(false); continue; } // the flat island's backdrop has no place on a planet
                // the board code moved it since the last pass (or it is new): that is its flat state now
                // what the board code set since the last pass is the piece's flat state, property by property (a moved piece keeps
                // its flat turn and size: taking the whole transform would feed this pass's own lean back in and tumble it)
                if (!_flat.TryGetValue(t, out var f)) f = new Flat { Pos = t.localPosition, Rot = t.localRotation, Scale = t.localScale };
                else
                {
                    if (t.localPosition != f.BentPos) f.Pos = t.localPosition;
                    if (t.localRotation != f.BentRot) f.Rot = t.localRotation;
                    if (t.localScale != f.BentScale) f.Scale = t.localScale;
                }
                bool shown = Bend(f.Pos, out var bent, out float lean, out float k);
                f.BentPos = new Vector3(bent.x, bent.y, f.Pos.z);
                f.BentRot = f.Rot * Quaternion.Euler(0, 0, lean);
                f.BentScale = shown ? f.Scale * k : Vector3.zero;
                t.localPosition = f.BentPos;
                t.localRotation = f.BentRot;
                t.localScale = f.BentScale;
                _flat[t] = f;
            }
            if (_flat.Count > root.childCount * 2) { var dead = new List<Transform>(); foreach (var kv in _flat) if (kv.Key == null) dead.Add(kv.Key); foreach (var x in dead) _flat.Remove(x); }
            PlanetDisc();
        }

        /// <summary>The planet's disc behind every piece, sized and placed for the camera now.</summary>
        private void PlanetDisc()
        {
            if (_planet == null)
            {
                var go = new GameObject("Planet") { layer = Layer };
                go.transform.SetParent(Root.transform, false);
                _planet = go.AddComponent<SpriteRenderer>();
                _planet.sprite = PlanetSprite();
                _planet.sortingOrder = -32000;
                Cam.backgroundColor = SpaceColour;
            }
            _planet.gameObject.SetActive(true);
            Cam.backgroundColor = SpaceColour; // the board build sets its own background: space wins on a planet
            Planet(out var c, out float R);
            // the sprite is the disc plus its glow: the disc spans DiscFraction of the sprite's width
            float size = _planet.sprite.bounds.size.x;
            float k = 2 * R / (size * DiscFraction);
            _planet.transform.localPosition = new Vector3(c.x, c.y, 40);
            _planet.transform.localScale = new Vector3(k, k, 1);
        }

        private const float DiscFraction = 0.86f;
        private static Sprite _planetSprite;

        /// <summary>A lit planet disc (the clean board's navy, lighter top-left, darker limb) inside a soft cyan atmosphere glow.</summary>
        private static Sprite PlanetSprite()
        {
            if (_planetSprite != null) return _planetSprite;
            const int n = 512;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n];
            var baseCol = new Color(0.13f, 0.16f, 0.27f);
            var light = new Vector3(-0.45f, 0.55f, 0.7f).normalized;
            var rim = new Color(0.45f, 0.85f, 1f);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2 - 1, v = (y + 0.5f) / n * 2 - 1;
                    float r = Mathf.Sqrt(u * u + v * v) / DiscFraction;
                    Color c;
                    if (r < 1)
                    {
                        var nrm = new Vector3(u / DiscFraction, v / DiscFraction, Mathf.Sqrt(Mathf.Max(0, 1 - r * r)));
                        float lit = Mathf.Max(0, Vector3.Dot(nrm, light));
                        c = baseCol * (0.55f + 0.75f * lit) * Mathf.Lerp(1, 0.6f, Mathf.Pow(r, 6));
                        c = Color.Lerp(c, rim, Mathf.SmoothStep(0, 1, (r - 0.965f) / 0.035f) * 0.7f);
                        c.a = 1;
                    }
                    else
                    {
                        float g = Mathf.Exp(-(r - 1) * 16);
                        c = new Color(rim.r, rim.g, rim.b, g * 0.75f);
                    }
                    px[y * n + x] = c;
                }
            tex.SetPixels32(px);
            tex.Apply();
            _planetSprite = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100);
            return _planetSprite;
        }

        public WorldBoard(string name = "WorldBoard")
        {
            int n = _instances++;
            _origin = new Vector3(5000 + (n % 8) * 3000, -5000, 0);
            Root = new GameObject(name) { layer = Layer };
            Root.transform.position = _origin;
            Root.AddComponent<CurvedWorldDriver>().Board = this;
            var camGo = new GameObject("BoardCamera") { layer = Layer };
            camGo.transform.SetParent(Root.transform, false);
            camGo.transform.localPosition = new Vector3(0, 0, -50);
            Cam = camGo.AddComponent<Camera>();
            Cam.orthographic = true;
            Cam.cullingMask = 1 << Layer;
            Cam.clearFlags = CameraClearFlags.SolidColor;
            Cam.backgroundColor = new Color32(0x5E, 0xB0, 0x92, 255);
            Cam.nearClipPlane = 0.1f;
            Cam.farClipPlane = 200;
            Cam.depth = -50;
            Cam.allowHDR = false;
            Cam.allowMSAA = false;
            Cam.orthographicSize = ViewWidth;
            // a slight vignette over the whole view (frames the diorama; sized in EnsureTarget)
            var vig = new GameObject("Vignette") { layer = Layer };
            vig.transform.SetParent(camGo.transform, false);
            vig.transform.localPosition = new Vector3(0, 0, 10);
            _vignette = vig.AddComponent<SpriteRenderer>();
            _vignette.sprite = IsoArt.Vignette();
            _vignette.sortingOrder = 32700;
            // renders only in play mode on a real graphics device (edit-mode tests and -nographics runs draw nothing)
            Cam.enabled = Application.isPlaying && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;
        }

        /// <summary>The render target at <paramref name="w"/> × <paramref name="h"/> pixels (recreated when the size changes).</summary>
        public RenderTexture EnsureTarget(int w, int h)
        {
            // never more than 2048 × 4096: scale both sides down together, so the target keeps the view's aspect
            float fit = Mathf.Min(1, Mathf.Min(2048f / Mathf.Max(1, w), 4096f / Mathf.Max(1, h)));
            w = Mathf.Max(64, Mathf.RoundToInt(w * fit));
            h = Mathf.Max(64, Mathf.RoundToInt(h * fit));
            if (Target == null || Target.width != w || Target.height != h)
            {
                if (Target != null) { Cam.targetTexture = null; if (_groundCam != null) _groundCam.targetTexture = null; Target.Release(); UnityEngine.Object.DestroyImmediate(Target); }
                Target = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { name = "BoardRT", antiAliasing = 1 };
                Target.Create();
                Cam.targetTexture = Target;
            }
            Cam.aspect = (float)w / h;
            ApplyWidth();
            return Target;
        }

        private void ApplyWidth()
        {
            if (Globe) { GlobeLens(); return; }
            Cam.orthographicSize = Width / Cam.aspect / 2;
            if (_vignette != null && _vignette.sprite != null)
            {
                var vb = _vignette.sprite.bounds.size;
                _vignette.transform.localScale = new Vector3(Width / vb.x, ViewHeight / vb.y, 1);
            }
        }

        /// <summary>Visible height of the view in world units.</summary>
        public float ViewHeight => Cam.orthographicSize * 2;

        /// <summary>Moves the camera (board-local world position of the view centre).</summary>
        public void SetCamera(Vector2 centre)
        {
            _flatCentre = centre;
            if (!Globe) Cam.transform.localPosition = new Vector3(centre.x, centre.y, -50); // the globe places its own camera
        }

        private Vector2 _flatCentre;

        /// <summary>Moves the camera and sets the view's width in world units (zoom).</summary>
        public void SetView(Vector2 centre, float width)
        {
            SetCamera(centre);
            width = Mathf.Max(1, width);
            if (Mathf.Abs(width - Width) < 1e-5f) return;
            Width = width;
            ApplyWidth();
        }
        public Vector2 CameraCentre => _flatCentre;

        /// <summary>
        /// A board-local world point in an overlay rect anchored like the board (top-left origin, y down — the uGUI pins,
        /// popups and tap targets).
        /// </summary>
        public Vector2 ToOverlay(Vector2 local, Vector2 overlaySize)
        {
            if (Globe) return GlobeOverlay(local, overlaySize);
            if (Curved) Bend(local, out local, out _, out _); // pins and tap targets sit where the piece is drawn
            var c = CameraCentre;
            float hw = Width / 2, hh = ViewHeight / 2;
            float vx = (local.x - c.x + hw) / Width, vy = (local.y - c.y + hh) / ViewHeight;
            return new Vector2(vx * overlaySize.x, -(1 - vy) * overlaySize.y);
        }

        public void Dispose()
        {
            if (Disposed) return;
            Disposed = true;
            if (Cam != null) Cam.targetTexture = null;
            if (_groundCam != null) _groundCam.targetTexture = null;
            if (Target != null) { Target.Release(); UnityEngine.Object.DestroyImmediate(Target); Target = null; }
            if (Root != null) Destroy(Root);
        }

        private static void Destroy(GameObject go)
        {
            if (go == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(go);
            else UnityEngine.Object.DestroyImmediate(go);
        }

        // ---- look rules (pure) ---------------------------------------------------------------------------------------

        /// <summary>The landed tile's top tint (multiplied over the face colour).</summary>
        public static Color LandedTint(Color accent)
        {
            // a soft, desaturated wash: landed tiles read as visited without turning the path into a patchwork
            float g = accent.r * 0.3f + accent.g * 0.59f + accent.b * 0.11f;
            return Color.Lerp(Color.white, Color.Lerp(accent, new Color(g, g, g), 0.45f), 0.24f);
        }

        /// <summary>Markers that leave the board once their tile is resolved (a beaten enemy, a taken pickup / chest).</summary>
        public static bool ClearsOnWin(string markerId) =>
            markerId == "enemy" || markerId == "elite" || markerId == "miniboss" || markerId == "reward" || markerId == "chest" || markerId == "mystery"
            || markerId == "stat" || markerId == "coins";


        /// <summary>Grid depth (x + y) of a tile.</summary>
        public static int Depth(RunTile t) => RunBoard.CellX(t) + RunBoard.CellY(t);

        /// <summary>
        /// Tiles drawn around the worm: a depth window from <see cref="Behind"/> behind to <see cref="Ahead"/> ahead.
        /// Hand-built boards (no layout) draw every tile.
        /// </summary>
        public static bool InWindow(ActiveRun run, RunTile t, int centreDepth)
        {
            if (t.Segment < 0 || run.Shape == BoardShape.Circular) return true; // a loop is drawn whole
            int d = Depth(t);
            return d >= centreDepth - Behind && d <= centreDepth + Ahead;
        }

        /// <summary>
        /// Grid cell of a tile: the rules' layout, else (hand-built boards) a staircase along the column index.
        /// </summary>
        public static Vector2Int CellOf(RunTile t)
        {
            if (t.Segment >= 0) return new Vector2Int(RunBoard.CellX(t), RunBoard.CellY(t));
            // a staircase (+X, +Y, +X…); a second lane two cells to the side
            return new Vector2Int((t.X + 1) / 2 + t.Y * 2, t.X / 2);
        }

        /// <summary>
        /// Top-face centre of a tile in board-local world units. The whole path stands on one plinth level: the rules'
        /// raised sections (RunTile.Height, display only) are drawn flat, since a step where the path turns or climbs the
        /// screen reads as one tile cutting into the next instead of a step.
        /// </summary>
        /// <summary>
        /// The grid point a tile is drawn in painter order at: its place on the smoothed curve on a natural trail (the tile
        /// blocks sort by it), else its cell. The worm sorts by the same point, so it is never behind its own tile or in front
        /// of the next one (owner playtest 2026-12-01).
        /// </summary>
        public static Vector2 SortCellOf(RunTile t) => TrailLayout.TryPos(t, out var g) ? g : CellOf(t);

        public static Vector2 TopOf(RunTile t)
        {
            // natural trail (2026-11-30): the tile's place on the smoothed curve (TrailLayout)
            if (TrailLayout.TryPos(t, out var g)) return Cell(g.x, g.y);
            var c = CellOf(t);
            return Cell(c.x, c.y);
        }

        /// <summary>Grid heading index (0 +Y, 1 +X, 2 −Y, 3 −X) of a one-cell step, or −1 when it is none.</summary>
        public static int HeadingOf(Vector2Int step)
        {
            if (Mathf.Abs(step.x) == 2 && step.y == 0 || Mathf.Abs(step.y) == 2 && step.x == 0) step /= 2; // a jump
            if (step.x == 0 && step.y == 1) return 0;
            if (step.x == 1 && step.y == 0) return 1;
            if (step.x == 0 && step.y == -1) return 2;
            if (step.x == -1 && step.y == 0) return 3;
            return -1;
        }

        /// <summary>
        /// The grid heading a tile's arrows point (0 +Y, 1 +X, 2 −Y, 3 −X): from the tile to the next tile in walking order
        /// (its first Next: a fork's first arm), so a corner points the new way. The last tile (or one whose next tile is no
        /// side neighbour) keeps the way the path enters it (from the tile before it, else RunTile.Dir).
        /// </summary>
        public static int PathHeading(RunTile t, IList<RunTile> tiles)
        {
            var c = CellOf(t);
            if (t.Next.Count > 0 && t.Next[0] >= 0 && t.Next[0] < tiles.Count)
            {
                int h = HeadingOf(CellOf(tiles[t.Next[0]]) - c);
                if (h >= 0) return h;
            }
            foreach (var p in tiles)
                if (p != t && p.Next.Count > 0 && p.Next[0] == t.Id)
                {
                    int h = HeadingOf(c - CellOf(p));
                    if (h >= 0) return h;
                }
            return t.Segment >= 0 ? RunBoard.Heading(t) : 1;
        }



        /// <summary>Natural-trail tiles are drawn smaller (gaps of ground between them).</summary>
        public const float NaturalTileScale = GridTileScale; // exactly the strict tile's size (owner, 2026-11-30)
        /// <summary>Board-game tiles: a little space between them too (owner, 2026-11-30), so each reads as its own block.</summary>
        // a tile is a little smaller than a cell so neighbours never touch in either mode, curves included (owner playtest
        // 2026-12-01: tiles bled into each other on natural trails); both modes keep one size
        public const float GridTileScale = (float)RunBoard.TileSide; // the footprint the board's rules keep clear (RunBoard.Reach)

        /// <summary>The gap a jump crosses: a dark chasm on the empty cell between the tile before and <paramref name="t"/>.</summary>
        private void Gap(ActiveRun run, RunTile t)
        {
            RunTile prev = null;
            foreach (var p in run.Tiles) if (p.Next.Contains(t.Id)) { prev = p; break; }
            if (prev == null) return;
            var a = CellOf(prev); var b = CellOf(t);
            var mid = new Vector2((a.x + b.x) / 2f, (a.y + b.y) / 2f);
            var at = (TopOf(prev) + TopOf(t)) / 2f;
            NewSprite("Gap", IsoArt.Chasm(), at - new Vector2(0, Iso.Slab), Iso.Order(mid.x, mid.y) - 2);
        }

        /// <summary>Clean boards (owner, 2026-11-30): tiles and markers only, on <see cref="CleanBackground"/>.</summary>
        public static bool CleanBoard = true;
        public static readonly Color CleanBackground = new Color32(0x1B, 0x1F, 0x33, 255);

        /// <summary>
        /// Board pitch (owner, 2026-11-30): grid cells are this much wider than a tile, so ~15% of a tile's width of ground stays
        /// between neighbours. Tiles keep their size (a tile = one unpitched cell); positions spread out.
        /// </summary>
        public const float Pitch = 1.15f;

        /// <summary>Board-local centre of grid cell (gx, gy): the iso projection spread by <see cref="Pitch"/>.</summary>
        public static Vector2 Cell(float gx, float gy) => Iso.Cell(gx, gy) * Pitch;

        /// <summary>The kind face drawn inset on a biome tile (the tile's own rim stays visible around it).</summary>
        public const float TileInset = 0.62f;

        /// <summary>
        /// A biome tile block (<see cref="ArtCatalog.BoardTiles"/>): scaled to the cell's width, squashed to the board's diamond
        /// (the art's top face is ~1.55 : 1, the grid's 1.45 : 1) and placed so its top-face centre sits on the cell centre.
        /// </summary>
        private SpriteRenderer TileBlock(GameObject parent, Sprite tile, int order, float scale = 1f)
        {
            float wu = tile.rect.width / tile.pixelsPerUnit, hu = tile.rect.height / tile.pixelsPerUnit;
            float sx = Iso.TileW * scale / wu, sy = sx * (1.55f / (Iso.TileW / Iso.TileH));
            // the top face's centre: half the face height (width / 1.55 / 2) below the art's top edge
            float faceFromTop = wu / 1.55f / 2f;
            var go = new GameObject("Block") { layer = Layer };
            go.transform.SetParent(parent.transform, false);
            go.transform.localScale = new Vector3(sx, sy, 1);
            go.transform.localPosition = new Vector3(0, -(hu / 2 - faceFromTop) * sy + (tile.pivot.y / tile.pixelsPerUnit - hu / 2) * sy, 0);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = tile; sr.sortingOrder = order;
            return sr;
        }

        /// <summary>Deterministic 0..1 per cell (scatter props).</summary>
        public static float Hash(int seed, int x, int y, int salt)
        {
            unchecked
            {
                uint h = 2166136261u ^ (uint)seed;
                h = (h ^ (uint)x) * 16777619; h = (h ^ (uint)y) * 16777619; h = (h ^ (uint)salt) * 16777619;
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        /// <summary>The set piece a slot shows: loops get the big ones (the portal well first), hairpins the standing ones.</summary>
        public static string SetPieceFor(RunSetPiece s, int index)
        {
            if (s.Shape == "loop" && s.W >= 2 && s.H >= 2)
                return index % 3 == 0 ? "portal_well" : index % 3 == 1 ? "crystal_spire" : "giant_mushroom";
            var standing = new[] { "giant_mushroom", "crashed_saucer", "alien_tree", "crystal_spire", "ruined_arch", "burrow_mound", "time_clock" };
            return standing[Math.Abs(s.X * 7 + s.Y * 13) % standing.Length];
        }

        // ---- build ---------------------------------------------------------------------------------------------------

        /// <summary>
        /// Rebuilds the board around the worm: tiles in the window (the landing tile of the current move keeps its unlanded
        /// look until <see cref="TileView.ApplyLanded"/>), set pieces, scatter, the token at
        /// <paramref name="tokenTile"/>, fork highlights (<paramref name="branchPaths"/>: option index per tile).
        /// </summary>
        public void Build(ActiveRun run, ContentDb content, int landingId, int tokenTile, IDictionary<int, int> branchPaths, int seed, int bossTile = int.MinValue)
        {
            long tb = System.Diagnostics.Stopwatch.GetTimestamp();
            try { BuildBoard(run, content, landingId, tokenTile, branchPaths, seed, bossTile); }
            finally { BoardTimings.Build += System.Diagnostics.Stopwatch.GetTimestamp() - tb; BoardTimings.Builds++; }
        }

        /// <summary>The Loop's ring beyond the board (<see cref="RingScenery"/>): plain path tiles, no content.</summary>
        private readonly List<TileView> _ringViews = new List<TileView>();

        /// <summary>
        /// The Loop (owner 2026-12-05: the closed loop is visible from the very start): the board is the stretch being walked, an
        /// ordinary fixed path; the rest of the ring (ActiveRun.LoopRing's other halves) is drawn round the planet as plain path
        /// tiles without content, so the path visibly closes. Their ends are left out: the board's own start and arena stand there.
        /// </summary>
        private void RingScenery(ActiveRun run, IReadOnlyList<Sprite> biomeTiles, int seed)
        {
            _ringViews.Clear();
            if (run.LoopRing == null || biomeTiles.Count == 0 || !Globe) return;
            int walked = RunSystem.LoopHalfWalked(run);
            for (int h = 0; h < run.LoopRing.Count; h++)
            {
                if (h == walked) continue;
                var half = run.LoopRing[h];
                foreach (var t in half.Tiles)
                {
                    if (t.Id == 0 || t.Id == half.EndTile) continue;
                    var cell = CellOf(t);
                    var go = new GameObject("Ring:" + h + ":" + t.Id) { layer = Layer };
                    go.transform.SetParent(_content.transform, false);
                    go.transform.localPosition = TopOf(t);
                    _ringViews.Add(new TileView
                    {
                        Id = -1, Go = go, TopCentre = TopOf(t),
                        Art = biomeTiles[(int)(Hash(seed, cell.x, cell.y, 11) * biomeTiles.Count) % biomeTiles.Count],
                        Size = GridTileScale * (RunBoard.IsBigTile(t) ? BigTileScale : 1),
                        Turn = t.Look == 1 ? Mathf.Repeat(90f - (float)t.Dir + 45f, 90f) - 45f : 0,
                    });
                }
            }
        }

        private void BuildBoard(ActiveRun run, ContentDb content, int landingId, int tokenTile, IDictionary<int, int> branchPaths, int seed, int bossTile)
        {
            if (bossTile == int.MinValue) bossTile = run.BossTile;
            if (_content != null) Destroy(_content);
            _content = new GameObject("Content") { layer = Layer };
            _content.transform.SetParent(Root.transform, false);
            _tiles.Clear();
            SetPiecesDrawn.Clear();
            ScatterCount = 0;
            Token = TokenBody = TokenShadow = null;
            TokenCreature = null;
            Boss = null; BossTileDrawn = -1; _bossSprites.Clear();
            // the miniboss the worm is landing on keeps its art until its fight shows (owner 2026-12-04: it turned into the icon as
            // the worm arrived: the rules clear the lair on landing, before the fight's playback)
            _minibossesBefore.Clear();
            foreach (var kv in MinibossesDrawn) _minibossesBefore[kv.Key] = kv.Value;
            MinibossesDrawn.Clear();
            bool bossWaits = run.BossTile >= 0 && !run.BossFought && run.BossId != null && content.RunBosses.ContainsKey(run.BossId);
            var lairs = Lairs(run, content);

            _globeBiome = RunSystem.RunBiome(content, run); // the Loop: its own biome
            var biomeTiles = ArtCatalog.BoardTiles(_globeBiome);
            TrailLayout.Prepare(run.Tiles);
            if (Globe) { PlaceBoard(run, content); StartGround(run); }
            var centre = run.Tiles[Mathf.Clamp(tokenTile, 0, run.Tiles.Count - 1)];
            int cd = Depth(centre);
            var visible = new List<RunTile>();
            foreach (var t in run.Tiles) if (InWindow(run, t, cd)) visible.Add(t);
            var bounds = new Rect(TopOf(centre), Vector2.zero);
            foreach (var t in visible) { var at = TopOf(t); bounds.xMin = Mathf.Min(bounds.xMin, at.x); bounds.xMax = Mathf.Max(bounds.xMax, at.x); bounds.yMin = Mathf.Min(bounds.yMin, at.y); bounds.yMax = Mathf.Max(bounds.yMax, at.y); }
            PathBounds = bounds;

            // the plinth (one level): path cells and set-piece floors; its walls show only where no neighbour stands in front
            var plinth = new Dictionary<Vector2Int, int>();
            if (biomeTiles.Count == 0) foreach (var t in visible) plinth[CellOf(t)] = 0;
            var pathCells = new HashSet<Vector2Int>();
            foreach (var t in visible) pathCells.Add(CellOf(t));
            var slots = new List<KeyValuePair<int, RunSetPiece>>();
            for (int i = 0; i < run.SetPieces.Count; i++)
            {
                var s = run.SetPieces[i];
                int sd = s.X + s.Y;
                if (sd + s.W + s.H < cd - Behind || sd > cd + Ahead) continue;
                slots.Add(new KeyValuePair<int, RunSetPiece>(i, s));
                for (int x = s.X; x < s.X + s.W; x++)
                    for (int y = s.Y; y < s.Y + s.H; y++)
                        plinth[new Vector2Int(x, y)] = 0;
            }
            int Mask(int x, int y) => IsoArt.PlinthMask((a, b) => plinth.ContainsKey(new Vector2Int(a, b)), x, y);

            // the island the diorama stands on (ground, cliff edge) over the dark surround; its distance field places scatter
            // a clean board (owner, 2026-11-30): only the biome tiles and the markers on them, on a plain background (no
            // island, no scatter, no set pieces, no chasms)
            bool clean = CleanBoard && biomeTiles.Count > 0;
            Cam.backgroundColor = clean ? CleanBackground : new Color32(0x5E, 0xB0, 0x92, 255);
            var field = clean ? null : Surround(biomeTiles.Count > 0 ? (ICollection<Vector2Int>)new HashSet<Vector2Int>(plinth.Keys.Concat(pathCells)) : plinth.Keys, seed);
            if (clean) slots.Clear();

            // set-piece slots: floors flush with the plinth and the set piece filling the slot
            foreach (var kv in slots)
            {
                var s = kv.Value;
                for (int x = s.X; x < s.X + s.W; x++)
                    for (int y = s.Y; y < s.Y + s.H; y++)
                        NewSprite("Floor", IsoArt.Block(TileFace.Floor, 0, Mask(x, y)), Cell(x, y) - new Vector2(0, Iso.Slab), Iso.Order(x, y)).transform.localScale = Vector3.one * Pitch;
                string id = SetPieceFor(s, kv.Key);
                var sprite = IsoArt.SetPiece(id, s.X * 73856093 ^ s.Y * 19349663); // a stable variant per slot
                var foot = Cell(s.X + (s.W - 1) / 2f, s.Y + (s.H - 1) / 2f) - new Vector2(0, Iso.Slab);
                float fpW = (s.W + s.H) * Iso.StepX * Pitch;
                var go = new GameObject("SetPiece:" + id) { layer = Layer };
                go.transform.SetParent(_content.transform, false);
                go.transform.localPosition = foot;
                if (IsoArt.IsFlat(id) && ArtCatalog.SliceSetPiece(id) == null)
                {
                    // a flat piece fills the circle inscribed in the slot (its rim meets the path around it)
                    float d = Mathf.Min(s.W, s.H) * 1.414f * 1.1f;
                    Fit(go, sprite, d * Iso.StepX * Pitch, d * Iso.StepY * 1.12f * Pitch, Iso.Order(s.X, s.Y) + 4, false);
                }
                else
                {
                    var piece = Fit(go, sprite, fpW * 0.9f, Mathf.Min(3.0f, 1.1f + (s.W + s.H) * 0.4f), Iso.Order(s.X, s.Y) + 4, true, out float bw);
                    PropFx.Apply(piece, PropFx.LookOfSprite(sprite)); // glow pulse, sway, swirl, smoke by art
                    ContactShadow(go, bw, fpW * 0.35f, fpW * 0.95f, Iso.Order(s.X, s.Y) + 3);
                }
                SetPiecesDrawn.Add(id);
            }


            // scatter on the island around the plinth: dense ground cover along its edges, mid props further out, a few large
            // background pieces at the island's rim (never in front of the path)
            if (field != null) foreach (var cell in field.Cells())
            {
                float d = field.Dist(cell.x, cell.y);
                if (d < 0.5f || d > 4.2f || field.Alpha(cell.x, cell.y) < (d >= 2.5f ? 0.5f : 0.95f)) continue;
                float roll = Hash(seed, cell.x, cell.y, 1), pick = Hash(seed, cell.x, cell.y, 2);
                string sid;
                if (d < 1.5f) { if (roll >= 0.36f) continue; sid = pick < 0.82f ? Pick(SmallScatter, Hash(seed, cell.x, cell.y, 6)) : Pick(MidScatter, Hash(seed, cell.x, cell.y, 6)); }
                else if (d < 2.5f) { if (roll >= 0.16f) continue; sid = pick < 0.5f ? Pick(SmallScatter, Hash(seed, cell.x, cell.y, 6)) : Pick(MidScatter, Hash(seed, cell.x, cell.y, 6)); }
                else
                {
                    if (roll >= 0.13f) continue;
                    sid = pick < 0.6f && !PathBehind(plinth, cell) ? Pick(LargeScatter, Hash(seed, cell.x, cell.y, 6)) : Pick(MidScatter, Hash(seed, cell.x, cell.y, 6));
                }
                var off = new Vector2(Hash(seed, cell.x, cell.y, 3) - 0.5f, Hash(seed, cell.x, cell.y, 4) - 0.5f) * 0.45f;
                var pos = Cell(cell.x + off.x, cell.y + off.y) - new Vector2(0, Iso.Slab + Iso.Wall);
                var go = new GameObject("Scatter:" + sid) { layer = Layer };
                go.transform.SetParent(_content.transform, false);
                go.transform.localPosition = pos;
                float size = IsoArt.ScatterHeight(sid) * (0.85f + 0.3f * Hash(seed, cell.x, cell.y, 7));
                int order = Iso.Order(cell.x + off.x, cell.y + off.y) + 3;
                var sr = Fit(go, IsoArt.Scatter(sid), size * (IsoArt.IsLargeScatter(sid) ? 0.9f : 1.7f), size, order, true, out float bw, Hash(seed, cell.x, cell.y, 5) < 0.5f);
                if (sr.sprite != null) ContactShadow(go, bw, 0.2f, 1.4f, order - 1);
                PropFx.Apply(sr, PropFx.LookOfSprite(sr.sprite));
                ScatterCount++;
            }

            // tiles (no floating "!" markers: owner, 2026-11-26; tile icons speak for themselves)
            foreach (var t in visible)
            {
                var look = RunScreen.LookOf(run, t, content);
                var cat = content.BoardTiles.TryGetValue(t.TileId ?? "", out var td) ? td.Category : TileCategory.Empty;
                var face = IsoArt.FaceOf(td);
                var cell = CellOf(t);
                int order = Iso.Order(cell.x, cell.y);
                var top = TopOf(t);
                var go = new GameObject("Tile:" + t.Id) { layer = Layer };
                go.transform.SetParent(_content.transform, false);
                go.transform.localPosition = top;
                var view = new TileView { Id = t.Id, Go = go, Accent = look.Accent, TopCentre = top };
                bool landed = look.Landed && t.Id != landingId;
                if (biomeTiles.Count > 0)
                {
                    // the owner's biome tile blocks (2026-11-30): a random one per cell, each a free-standing block (no plinth);
                    // the tile kind shows as an inset face (plain stone tiles show the art alone)
                    var tile = biomeTiles[(int)(Hash(seed, cell.x, cell.y, 11) * biomeTiles.Count) % biomeTiles.Count];
                    view.Art = tile;
                    view.Size = GridTileScale;
                    if (t.Look == 1) view.Turn = TrailLayout.Angle(t);
                    if (t.Look == 1 && TrailLayout.TryPos(t, out var gp))
                    {
                        // turned along the curve, drawn in the curve's painter order
                        order = Iso.Order(gp.x, gp.y);
                        view.BaseMesh = TrailLayout.TileMesh(go, tile, TrailLayout.Angle(t), TrailLayout.Size(t, NaturalTileScale), order, Layer);
                    }
                    else view.Base = TileBlock(go, tile, order, GridTileScale);
                    if (t.Jump && !clean) Gap(run, t);
                    if (face != TileFace.Stone)
                    {
                        // the kind plate turns with its trail tile (owner, 2026-11-30)
                        view.Top = view.BaseMesh != null
                            ? TrailLayout.TurnedSprite(go, "Top", IsoArt.Top(face, PathHeading(t, run.Tiles)), TrailLayout.Angle(t), TileInset * TrailLayout.Size(t, NaturalTileScale) / NaturalTileScale, order + 1, Layer)
                            : Child(go, "Top", IsoArt.Top(face, PathHeading(t, run.Tiles)), Vector2.zero, order + 1);
                        if (view.BaseMesh == null) view.Top.transform.localScale = Vector3.one * TileInset;
                    }
                    if (landed && view.Top == null && view.Base != null) view.Base.color = LandedTint(look.Accent);
                    else if (landed && view.Top == null && view.BaseMesh != null) TrailLayout.Tint(view.BaseMesh, LandedTint(look.Accent));
                    else if (landed) view.Top.color = LandedTint(look.Accent);
                }
                else
                {
                    view.Base = Child(go, "Block", IsoArt.Block(face, 0, Mask(cell.x, cell.y)), Vector2.zero, order);
                    // chevrons point to the next tile in walking order (a corner: the new heading)
                    view.Top = Child(go, "Top", IsoArt.Top(face, PathHeading(t, run.Tiles)), Vector2.zero, order + 1);
                    if (landed) view.Top.color = LandedTint(look.Accent);
                }
                if (branchPaths != null && branchPaths.TryGetValue(t.Id, out int opt))
                {
                    var hl = view.BaseMesh != null
                        ? TrailLayout.TurnedSprite(go, "BranchPath", IsoArt.Top(TileFace.Special, 0), TrailLayout.Angle(t), 0.82f * TrailLayout.Size(t, NaturalTileScale), order + 2, Layer)
                        : Child(go, "BranchPath", IsoArt.Top(TileFace.Special, 0), Vector2.zero, order + 2);
                    var bc = RunScreen.BranchColor(opt);
                    hl.color = new Color(bc.r, bc.g, bc.b, look.Option ? 0.85f : 0.55f);
                    if (view.BaseMesh == null) hl.transform.localScale = Vector3.one * 0.82f;
                }
                string marker = IsoArt.MarkerOf(cat);
                if (bossWaits && t.Id == bossTile) marker = null; // the boss's tile: its own content is replaced by the fight
                view.MarkerId = marker;
                if (marker == "miniboss" && (lairs.TryGetValue(t.Id, out var mbId) || t.Id == landingId && _minibossesBefore.TryGetValue(t.Id, out mbId)) && !(landed && look.Cleared))
                {
                    // the run's miniboss hovers over its lair, its own art (no skull marker)
                    var art = ArtCatalog.EnemyOrFamily(mbId, content, out _);
                    if (art != null)
                    {
                        view.Marker = Hover(go, art, MinibossHeight, order, out view.MarkerShadow, "Miniboss:" + mbId);
                        MinibossesDrawn[t.Id] = mbId;
                        _tiles[t.Id] = view;
                        continue;
                    }
                }
                if (marker != null && t.Id != tokenTile && !(landed && look.Cleared && ClearsOnWin(marker)))
                {
                    var mgo = new GameObject("Marker:" + marker) { layer = Layer };
                    mgo.transform.SetParent(go.transform, false);
                    mgo.transform.localPosition = new Vector2(0, -0.02f);
                    bool boss = marker == "boss";
                    var sprite = boss ? IsoArt.BossMarker(content, run.BossId) : marker == "stat" ? IsoArt.StatMarker(td.Stat) : IsoArt.Marker(marker);
                    view.Marker = Fit(mgo, sprite, boss ? IsoArt.BossMarkerWidth : Iso.TileW * 1.05f, IsoArt.MarkerHeight(marker), order + 3, true, out float bw);
                    float drop = IsoArt.PedestalDrop(marker, sprite) * view.Marker.bounds.size.y; // a pedestal's slab centred on the tile
                    if (drop > 0) view.Marker.transform.localPosition -= new Vector3(0, drop / Mathf.Max(0.0001f, mgo.transform.lossyScale.y), 0);
                    if (boss) WorldCreature.Attach(view.Marker); // the boss waiting on its tile breathes
                    else PropFx.Apply(view.Marker, PropFx.LookOfSprite(sprite)); // the portal swirls, event / mystery markers glow
                    view.MarkerShadow = ContactShadow(mgo, bw, Iso.TileW * 0.3f, Iso.TileW * (boss ? 0.95f : 0.72f), order + 2);
                    if (look.Gate) mgo.transform.localScale = Vector3.one * 1.25f;
                    if (marker == "stat")
                    {
                        // ATK / DEF / HP on a green (gain) or red (loss) chip, like the enemies' markers (owner 2026-12-04)
                        view.ChipColor = cat == TileCategory.StatBuff ? StatUpColor : StatDownColor;
                        view.Marker.color = Color.Lerp(Color.white, view.ChipColor.Value, 0.35f); // the flat board: a tint
                    }
                }
                _tiles[t.Id] = view;
            }

            RingScenery(run, biomeTiles, seed);

            // the boss hovering over its tile (drawn wherever it is: off the window it is simply out of view); a loop's boss
            // stands oversized in the middle of the loop until it is fought (owner, 2026-11-30), dim while it sleeps
            bool loopBoss = run.Shape == BoardShape.Circular && !run.BossFought && run.BossId != null && content.RunBosses.ContainsKey(run.BossId);
            if (loopBoss || bossWaits && bossTile >= 0 && bossTile < run.Tiles.Count)
            {
                var bossGo = new GameObject("Boss") { layer = Layer };
                bossGo.transform.SetParent(_content.transform, false);
                Boss = bossGo.transform;
                var ring = Child(bossGo, "BossRing", IsoArt.Top(TileFace.Boss, 0), Vector2.zero, 0);
                ring.color = new Color(1, 1, 1, 0.8f);
                ring.transform.localScale = Vector3.one * 0.94f;
                _bossSprites.Add(ring);
                var bossBody = Hover(bossGo, IsoArt.BossMarker(content, run.BossId), BossHeight, 0, out var bossShadow, "BossBody");
                _bossSprites.Add(bossShadow);
                _bossSprites.Add(bossBody);
                if (loopBoss)
                {
                    RunBoard.Centre(run.Tiles, out double cx, out double cy);
                    float bossScale = Globe ? GlobeLoopBossScale(run, (float)cx, (float)cy) : LoopBossScale;
                    bossGo.transform.localScale = Vector3.one * bossScale;
                    ring.enabled = false; // it stands on the ground inside the loop, not on a tile
                    // its body's middle on the loop's middle (the body hovers HoverLift + its height above its feet)
                    BossFocus = Cell((float)cx, (float)cy);
                    PlaceBoss(BossFocus - new Vector2(0, (HoverLift + BossHeight / 2) * bossScale), new Vector2((float)cx, (float)cy));
                    double full = RogueStars.Rules.Systems.RunSystem.MeterFull(content, run), awakeShare = run.Awakening / full; // a loop's bar is larger
                    bool awake = run.Awakening >= full - 1e-9 || run.Phase == RunPhase.Encounter && run.EncounterKind == "boss";
                    // the planet board lights the scene itself: a sleeping boss is only a touch dimmer there (owner 2026-12-03: it looked dark)
                    float lit = awake ? 1f : Globe ? Mathf.Lerp(0.85f, 1f, (float)awakeShare) : Mathf.Lerp(0.45f, 0.85f, (float)awakeShare);
                    bossBody.color = new Color(lit, lit, lit, 1);
                    LoopMinibosses(run, content, (float)cx, (float)cy, lit);
                    BossTileDrawn = -1;
                }
                else
                {
                    PlaceBoss(TopOf(run.Tiles[bossTile]), SortCellOf(run.Tiles[bossTile])); // the worm's sort cell (owner 2026-12-04: they drew in the wrong order on the boss's tile)
                    BossTileDrawn = bossTile;
                    BossFocus = TopOf(run.Tiles[bossTile]) + new Vector2(0, HoverLift + BossHeight / 2);
                }
            }

            // the worm
            var tokenGo = new GameObject("Token") { layer = Layer };
            tokenGo.transform.SetParent(_content.transform, false);
            Token = tokenGo.transform;
            var shadow = Child(tokenGo, "TokenShadow", IsoArt.SoftShadow(), Vector2.zero, 0);
            shadow.transform.localScale = new Vector3(1.05f, 1.05f, 1);
            TokenShadow = shadow.transform;
            var body = new GameObject("Body") { layer = Layer };
            body.transform.SetParent(tokenGo.transform, false);
            TokenBody = body.transform;
            var hero = ArtCatalog.Hero(run?.Loadout?.HeroId);
            var wormGo = new GameObject("Worm") { layer = Layer };
            wormGo.transform.SetParent(body.transform, false);
            _tokenSprite = hero != null ? Fit(wormGo, hero, 2.4f, WormHeight, 0, true, TokenFlip) : Fit(wormGo, IsoArt.Marker("portal"), 1.6f, 1.2f, 0, true);
            _tokenArt = hero;
            // the rigged worm stands in for the base worm's sprite in the hero's costume (a skin without a rig costume keeps its sprite and code animation)
            TokenRig = hero != null && UiWormRig.ShowsRig(run?.Loadout?.HeroId) ? TokenRigOn(wormGo, run?.Loadout?.HeroId) : null;
            if (TokenRig != null) _tokenSprite.enabled = false;
            if (Application.isPlaying && TokenRig == null) { var bob = wormGo.AddComponent<WorldBob>(); bob.Amplitude = 0.035f; bob.Period = 1.6f; }
            TokenCreature = hero != null && TokenRig == null ? WorldCreature.Attach(_tokenSprite, true) : null;
            ApplyTokenFlip();
            PlaceToken(TopOf(run.Tiles[Mathf.Clamp(tokenTile, 0, run.Tiles.Count - 1)]), SortCellOf(run.Tiles[Mathf.Clamp(tokenTile, 0, run.Tiles.Count - 1)]), Vector2.one);
        }

        // ---- the island and its surround ---------------------------------------------------------------------------------

        /// <summary>Ground-cover scatter (along the plinth), mid props, and large background pieces (the island's rim).</summary>
        public static readonly string[] SmallScatter = { "fern", "flowers", "pebble_glow", "mushrooms", "rock_small", "fern" };
        public static readonly string[] MidScatter = { "bush", "rock_pile", "barrel", "bones", "crystal_small", "rock_small" };
        public static readonly string[] LargeScatter = { "stump", "antenna" };
        /// <summary>Island radius in grid cells around the plinth (before the organic wobble).</summary>
        public const float IslandRadius = 2.6f;

        private static string Pick(string[] ids, float h) => ids[Mathf.Clamp((int)(h * ids.Length), 0, ids.Length - 1)];

        /// <summary>Whether a tall prop on <paramref name="c"/> would stand in front of the path (plinth cells behind it on screen).</summary>
        private static bool PathBehind(Dictionary<Vector2Int, int> plinth, Vector2Int c)
        {
            for (int k = 1; k <= 3; k++)
                for (int s = -1; s <= 1; s++)
                    if (plinth.ContainsKey(new Vector2Int(c.x + k + (s > 0 ? 1 : 0), c.y + k + (s < 0 ? 1 : 0)))) return true;
            return false;
        }

        /// <summary>
        /// A chamfer distance field (grid cells) from the plinth over its bounding box (+6), and the island's alpha: ground
        /// within <see cref="IslandRadius"/> of the plinth, wobbled by noise into an organic outline.
        /// </summary>
        public sealed class IslandField
        {
            private readonly int _x0, _y0, _w, _h, _seed;
            private readonly float[] _d;

            public IslandField(ICollection<Vector2Int> cells, int seed)
            {
                _seed = seed;
                int x0 = int.MaxValue, y0 = int.MaxValue, x1 = int.MinValue, y1 = int.MinValue;
                foreach (var c in cells) { x0 = Math.Min(x0, c.x); y0 = Math.Min(y0, c.y); x1 = Math.Max(x1, c.x); y1 = Math.Max(y1, c.y); }
                if (cells.Count == 0) { x0 = y0 = 0; x1 = y1 = 0; }
                _x0 = x0 - 6; _y0 = y0 - 6; _w = x1 - x0 + 13; _h = y1 - y0 + 13;
                _d = new float[_w * _h];
                for (int i = 0; i < _d.Length; i++) _d[i] = 99;
                foreach (var c in cells) _d[(c.y - _y0) * _w + (c.x - _x0)] = 0;
                const float D = 1.414f;
                for (int y = 0; y < _h; y++)
                    for (int x = 0; x < _w; x++)
                    {
                        float v = _d[y * _w + x];
                        if (x > 0) v = Math.Min(v, _d[y * _w + x - 1] + 1);
                        if (y > 0) v = Math.Min(v, _d[(y - 1) * _w + x] + 1);
                        if (x > 0 && y > 0) v = Math.Min(v, _d[(y - 1) * _w + x - 1] + D);
                        if (x < _w - 1 && y > 0) v = Math.Min(v, _d[(y - 1) * _w + x + 1] + D);
                        _d[y * _w + x] = v;
                    }
                for (int y = _h - 1; y >= 0; y--)
                    for (int x = _w - 1; x >= 0; x--)
                    {
                        float v = _d[y * _w + x];
                        if (x < _w - 1) v = Math.Min(v, _d[y * _w + x + 1] + 1);
                        if (y < _h - 1) v = Math.Min(v, _d[(y + 1) * _w + x] + 1);
                        if (x < _w - 1 && y < _h - 1) v = Math.Min(v, _d[(y + 1) * _w + x + 1] + D);
                        if (x > 0 && y < _h - 1) v = Math.Min(v, _d[(y + 1) * _w + x - 1] + D);
                        _d[y * _w + x] = v;
                    }
            }

            public int X0 => _x0;
            public int Y0 => _y0;
            public int X1 => _x0 + _w - 1;
            public int Y1 => _y0 + _h - 1;

            public IEnumerable<Vector2Int> Cells()
            {
                for (int y = _y0; y < _y0 + _h; y++)
                    for (int x = _x0; x < _x0 + _w; x++)
                        yield return new Vector2Int(x, y);
            }

            /// <summary>Distance (cells) from the plinth at a grid cell (99 outside the field).</summary>
            public float Dist(int x, int y)
            {
                x -= _x0; y -= _y0;
                return x < 0 || y < 0 || x >= _w || y >= _h ? 99 : _d[y * _w + x];
            }

            /// <summary>Bilinear distance at a fractional grid point.</summary>
            public float Dist(float gx, float gy)
            {
                int ix = Mathf.FloorToInt(gx), iy = Mathf.FloorToInt(gy);
                float fx = gx - ix, fy = gy - iy;
                float a = Dist(ix, iy), b = Dist(ix + 1, iy), c = Dist(ix, iy + 1), d = Dist(ix + 1, iy + 1);
                return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
            }

            /// <summary>Island alpha (0..1) at a fractional ground point in grid coordinates.</summary>
            public float Alpha(float gx, float gy)
            {
                float r = IslandRadius + 1.3f * (Mathf.PerlinNoise(gx * 0.27f + (_seed & 255) * 0.37f, gy * 0.27f + 11.3f) - 0.5f) * 2
                          + 0.35f * (Mathf.PerlinNoise(gx * 0.9f + 4.1f, gy * 0.9f + (_seed & 127) * 0.21f) - 0.5f);
                return Mathf.Clamp01((r - Dist(gx, gy)) / 0.16f + 0.5f);
            }
        }

        /// <summary>
        /// The island under the diorama and the dark surround framing it: the tiled backdrop (deep water / rock), a soft drop
        /// shadow and a two-band cliff below the island's front edges, and the tiled ground clipped to the island by a sprite
        /// mask. Returns the distance field (scatter).
        /// </summary>
        private IslandField Surround(ICollection<Vector2Int> cells, int seed)
        {
            var field = new IslandField(cells, seed);
            float drop = Iso.Slab + Iso.Wall;
            // the ground-plane rect of the field's grid box
            float xMin = (field.X0 - field.Y1) * Iso.StepX * Pitch, xMax = (field.X1 - field.Y0) * Iso.StepX * Pitch;
            float yMin = (field.X0 + field.Y0) * Iso.StepY * Pitch - drop, yMax = (field.X1 + field.Y1) * Iso.StepY * Pitch - drop;
            var rect = new Rect(xMin, yMin, xMax - xMin, yMax - yMin);
            var backdrop = NewSprite("Backdrop", IsoArt.Backdrop(), rect.center, -32000);
            backdrop.drawMode = SpriteDrawMode.Tiled;
            backdrop.size = rect.size + new Vector2(40, 40);
            var mask = IsoArt.IslandMask(rect, field.Alpha);
            var shadow = NewSprite("IslandShadow", mask, rect.min + new Vector2(0.18f, -1.05f), -31998);
            shadow.color = new Color(0.02f, 0.06f, 0.1f, 0.45f);
            var cliffLow = NewSprite("CliffLow", mask, rect.min + new Vector2(0, -0.85f), -31997);
            cliffLow.color = new Color32(0x25, 0x4A, 0x52, 255);
            var cliff = NewSprite("Cliff", mask, rect.min + new Vector2(0, -0.42f), -31996);
            cliff.color = new Color32(0x3E, 0x72, 0x6E, 255);
            var ground = NewSprite("Ground", IsoArt.Ground(), rect.center, -31990);
            ground.drawMode = SpriteDrawMode.Tiled;
            ground.size = rect.size;
            ground.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            var maskGo = new GameObject("IslandMask") { layer = Layer };
            maskGo.transform.SetParent(_content.transform, false);
            maskGo.transform.localPosition = rect.min;
            var sm = maskGo.AddComponent<SpriteMask>();
            sm.sprite = mask;
            sm.alphaCutoff = 0.5f;
            sm.isCustomRangeActive = true;
            sm.backSortingOrder = -31991;
            sm.frontSortingOrder = -31990;
            // a lit rim along the island's edge (the mask, nudged up, under the ground)
            var rim = NewSprite("IslandRim", mask, rect.min + new Vector2(0, -0.06f), -31995);
            rim.color = new Color32(0x9C, 0xCC, 0xA4, 255);
            return field;
        }

        /// <summary>The worm art is mirrored (it faces right, the direction it moves; <see cref="WormFacing"/>). Kept across rebuilds.</summary>
        public bool TokenFlip { get; private set; }
        private Sprite _tokenArt;

        /// <summary>Turns the worm to look from <paramref name="fromX"/> towards <paramref name="toX"/> (board x); keeps its ground contact.</summary>
        public void FaceToken(float fromX, float toX)
        {
            bool flip = WormFacing.Flip(fromX, toX, TokenFlip);
            if (flip == TokenFlip) return;
            TokenFlip = flip;
            ApplyTokenFlip();
        }

        /// <summary>The rigged worm on the board (null: the sprite token). Its feet on the token's origin, as tall as the art's worm.</summary>
        public WormRigActor TokenRig { get; private set; }
        private SortingGroup _tokenRigSort;

        private WormRigActor TokenRigOn(GameObject holder, string heroId)
        {
            if (!UiWormRig.Available) return null;
            var go = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("WormRig/Worm"), holder.transform, false);
            go.name = "WormRig";
            WormHeroSkin.Load(heroId)?.Apply(go); // the hero's costume layers
            var actor = go.GetComponent<WormRigActor>() ?? go.AddComponent<WormRigActor>();
            actor.SetLayer(Layer);
            actor.ShowShadow(false); // the board's own contact shadow stays
            float k = WormHeight * UiWormRig.ArtHeight / UiWormRig.RigHeight;
            go.transform.localScale = new Vector3(k, k, 1);
            _tokenRigSort = go.AddComponent<SortingGroup>();
            return actor;
        }

        /// <summary>
        /// One hop of the rigged worm across a step of <paramref name="seconds"/>: the clip's airborne part (take-off to
        /// landing) spans most of the step; the board moves the token underneath it and does not lift it.
        /// </summary>
        public void HopToken(float seconds)
        {
            if (TokenRig == null) return;
            const float crouch = 0.12f, airborne = 0.64f - 0.2f; // hop: take-off 0.2 s, landing 0.64 s
            TokenRig.PlayAtSpeed(WormClip.Hop, crouch, airborne / Mathf.Max(0.05f, seconds * 0.8f));
        }

        private void ApplyTokenFlip()
        {
            if (TokenRig != null)
            {
                // the rig faces right: unmirrored while the (left-facing) art would be mirrored
                var t = TokenRig.transform;
                float rk = Mathf.Abs(t.localScale.x);
                t.localScale = new Vector3(TokenFlip ? rk : -rk, rk, 1);
            }
            if (_tokenSprite == null || _tokenArt == null) return;
            _tokenSprite.flipX = TokenFlip;
            // the contact point stays on the token's origin (flipX mirrors about the sprite pivot; same maths as Fit)
            var c = SpriteContact.Of(_tokenArt);
            float ppu = _tokenArt.pixelsPerUnit;
            float cx = (c.X - _tokenArt.pivot.x) / ppu, cy = (c.Y - _tokenArt.pivot.y) / ppu;
            if (TokenFlip) cx = -cx;
            float k = _tokenSprite.transform.localScale.x;
            _tokenSprite.transform.localPosition = new Vector3(-cx * k, -cy * k, 0);
        }

        /// <summary>Moves the worm (board-local top-face point, fractional grid cell for its draw order, squash scale).</summary>
        public void PlaceToken(Vector2 at, Vector2 cell, Vector2 scale)
        {
            if (Token == null) return;
            Token.localPosition = at + new Vector2(0, 0.02f);
            if (TokenBody != null) TokenBody.localScale = TokenRig != null ? Vector3.one : new Vector3(scale.x, scale.y, 1); // the rig squashes by itself
            int order = Iso.Order(cell.x, cell.y) + 6;
            if (_tokenSprite != null) _tokenSprite.sortingOrder = order;
            if (_tokenRigSort != null) _tokenRigSort.sortingOrder = order;
            var sh = TokenShadow != null ? TokenShadow.GetComponent<SpriteRenderer>() : null;
            if (sh != null) sh.sortingOrder = order - 1;
        }

        /// <summary>Height of the hovering boss / minibosses (world units; the worm is <see cref="WormHeight"/>).</summary>
        public const float BossHeight = 3.75f, MinibossHeight = 2.5f; // owner 2026-12-04: bosses +50%, elites +25% (were 2.5 / 2.0)
        /// <summary>Board-local middle of the boss's body (the camera's point when it pans over to the boss).</summary>
        public Vector2 BossFocus { get; private set; }

        /// <summary>The loop boss's size against a tile boss (it stands in the middle of the loop).</summary>
        public const float LoopBossScale = 2.6f;
        /// <summary>
        /// The loop boss's size on the planet: it stands upright inside the ring, so it is sized to the ring's inner
        /// width (<see cref="GlobeLoopBossFill"/> of it) and never covers the tiles around it; at most <see cref="LoopBossScale"/>.
        /// </summary>
        public static float GlobeLoopBossScale(ActiveRun run, float cx, float cy)
        {
            float inner = float.MaxValue;
            foreach (var t in run.Tiles) if (t.Segment >= 0) inner = Mathf.Min(inner, Vector2.Distance(new Vector2((float)t.PosX, (float)t.PosY), new Vector2(cx, cy)));
            if (inner == float.MaxValue) return 1f;
            // the ring's free middle (a tile's half-width off each side), in world units on the globe
            float free = Mathf.Max(0, 2 * inner - 1) * GlobeCell;
            float width = BossHeight * 1.15f; // the body's width at scale 1 (Hover fits it to height × 1.15)
            return Mathf.Clamp(free * GlobeLoopBossFill / width, 0.8f, LoopBossScale);
        }
        /// <summary>How much of the loop's free middle the boss's body spans on the planet.</summary>
        public const float GlobeLoopBossFill = 0.6f;

        /// <summary>How high a boss / miniboss floats above its tile (its shadow stays on the tile).</summary>
        public const float HoverLift = 0.55f;

        /// <summary>
        /// A creature hovering over a tile (the boss, a miniboss): its contact shadow on the tile, the creature lifted
        /// <see cref="HoverLift"/> above it, bobbing (play mode) and breathing. Returns the creature's sprite.
        /// </summary>
        private static SpriteRenderer Hover(GameObject parent, Sprite art, float height, int order, out SpriteRenderer shadow, string name)
        {
            var holder = new GameObject(name) { layer = Layer };
            holder.transform.SetParent(parent.transform, false);
            var lift = new GameObject("Lift") { layer = Layer };
            lift.transform.SetParent(holder.transform, false);
            lift.transform.localPosition = new Vector3(0, HoverLift, 0);
            var sr = Fit(lift, art, height * 1.15f, height, order + 4, true, out float bw);
            shadow = ContactShadow(holder, bw, Iso.TileW * 0.45f, Iso.TileW * 0.9f, order + 2);
            shadow.color = new Color(1, 1, 1, 0.85f);
            if (Application.isPlaying) { var bob = lift.AddComponent<WorldBob>(); bob.Amplitude = 0.14f; bob.Period = 1.9f; }
            WorldCreature.Attach(sr);
            return sr;
        }

        /// <summary>
        /// The lairs of the run's minibosses ahead and their creature (tile id → enemy id, pure): the k-th lair not beaten yet
        /// along the path meets <see cref="RunSystem.NextMiniboss"/> + k of the run's order.
        /// </summary>
        public static Dictionary<int, string> Lairs(ActiveRun run, ContentDb content)
        {
            var map = new Dictionary<int, string>();
            var level = content.RunLevel(run.LevelId);
            int k = 0;
            foreach (var t in run.Tiles)
            {
                if (t.TileId != "miniboss") continue;
                if (t.Cleared) continue;
                var order = run.MinibossOrder;
                string id = order != null && order.Count > 0 ? order[(run.MinibossesDefeated + k) % order.Count] : level?.MinibossId;
                if (id != null) map[t.Id] = id;
                k++;
            }
            return map;
        }

        /// <summary>
        /// A loop's minibosses that have not come yet wait in its middle beside the boss (owner, 2026-12-01), dim like it; each
        /// leaves when its mark on the meter is reached (RunTuning.LoopMinibossAtMeter). Named "LoopMiniboss:k".
        /// </summary>
        private void LoopMinibosses(ActiveRun run, ContentDb content, float cx, float cy, float lit)
        {
            if (run.Tiles.Exists(t => t.MinibossSlot)) return; // they appear on the loop's miniboss slots now (owner 2026-12-03)
            var level = content.RunLevel(run.LevelId);
            if (level == null || !level.ClockMinibosses) return;
            int waiting = Mathf.Max(0, content.RunTuning.LoopMinibossAtMeter.Count - run.MinibossesSpawned);
            var order = run.MinibossOrder;
            for (int k = 0; k < waiting; k++)
            {
                int n = run.MinibossesSpawned + k;
                string id = order != null && order.Count > 0 ? order[n % order.Count] : level.MinibossId;
                var art = id != null ? ArtCatalog.EnemyOrFamily(id, content, out _) : null;
                if (art == null) continue;
                var go = new GameObject("LoopMiniboss:" + k) { layer = Layer };
                go.transform.SetParent(_content.transform, false);
                float side = k % 2 == 0 ? -1 : 1;
                var cell = new Vector2(cx + side * 1.6f, cy - side * 1.6f); // either side of the boss, on its line across the screen
                go.transform.localPosition = Cell(cell.x, cell.y) - new Vector2(0, 0.4f);
                go.transform.localScale = Vector3.one * 1.5f;
                var body = Hover(go, art, MinibossHeight, Iso.Order(cell.x, cell.y) + 1, out _, "MinibossBody");
                body.color = new Color(lit, lit, lit, 1);
            }
        }

        /// <summary>Moves the hovering boss (board-local tile-top point, fractional grid cell for its draw order).</summary>
        public void PlaceBoss(Vector2 at, Vector2 cell)
        {
            if (Boss == null) return;
            Boss.localPosition = at;
            int order = Iso.Order(cell.x, cell.y);
            // ring on the tile top, shadow, creature: over the tile, under the worm standing on the same tile
            if (_bossSprites.Count > 0 && _bossSprites[0] != null) _bossSprites[0].sortingOrder = order + 2;
            if (_bossSprites.Count > 1 && _bossSprites[1] != null)
            {
                _bossSprites[1].sortingOrder = order + 3;
                foreach (var c in _bossSprites[1].GetComponentsInChildren<SpriteRenderer>(true)) c.sortingOrder = order + 3;
            }
            if (_bossSprites.Count > 2 && _bossSprites[2] != null) _bossSprites[2].sortingOrder = order + 5;
        }

        /// <summary>The boss is drawn over <paramref name="tileId"/> now (after a glide).</summary>
        public void SetBossTile(int tileId) => BossTileDrawn = tileId;

        /// <summary>Lifts the worm's body above its shadow (hop arc) without moving the shadow.</summary>
        public void LiftToken(float lift)
        {
            if (TokenBody != null) TokenBody.localPosition = new Vector3(0, TokenRig != null ? 0 : lift, 0); // the rig's hop clip lifts it
            TokenCreature?.Loop(lift > 0.001f ? CreatureClip.Move : CreatureClip.Idle);
        }

        // ---- sprite helpers ------------------------------------------------------------------------------------------

        private SpriteRenderer NewSprite(string name, Sprite sprite, Vector2 pos, int order)
        {
            var go = new GameObject(name) { layer = Layer };
            go.transform.SetParent(_content.transform, false);
            go.transform.localPosition = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            return sr;
        }

        private static SpriteRenderer Child(GameObject parent, string name, Sprite sprite, Vector2 pos, int order)
        {
            var go = new GameObject(name) { layer = Layer };
            go.transform.SetParent(parent.transform, false);
            go.transform.localPosition = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            return sr;
        }

        /// <summary>
        /// A sprite fitted into <paramref name="maxW"/> × <paramref name="maxH"/> world units on <paramref name="holder"/>;
        /// <paramref name="standing"/>: its footprint centre (<see cref="SpriteContact"/>: above the lowest solid row by half
        /// the base's iso depth, whatever the sprite's pivot or transparent padding) sits on the holder's origin, else centred
        /// on it. <paramref name="baseWidth"/> = the base's width in world units (standing; the contact shadow's size).
        /// </summary>
        private static SpriteRenderer Fit(GameObject holder, Sprite sprite, float maxW, float maxH, int order, bool standing, bool flip = false) =>
            Fit(holder, sprite, maxW, maxH, order, standing, out _, flip);

        private static SpriteRenderer Fit(GameObject holder, Sprite sprite, float maxW, float maxH, int order, bool standing, out float baseWidth, bool flip = false)
        {
            baseWidth = 0;
            var go = new GameObject("Sprite") { layer = Layer };
            go.transform.SetParent(holder.transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            sr.flipX = flip;
            if (sprite == null) return sr;
            var b = sprite.bounds;
            float k = Mathf.Min(maxW / Mathf.Max(0.01f, b.size.x), maxH / Mathf.Max(0.01f, b.size.y));
            go.transform.localScale = new Vector3(k, k, 1);
            if (!standing) { go.transform.localPosition = new Vector3(-b.center.x * k, -b.center.y * k, 0); return sr; }
            var c = SpriteContact.Of(sprite);
            float ppu = sprite.pixelsPerUnit;
            // the contact in the sprite's local units (relative to its pivot); flipX mirrors about the pivot
            float cx = (c.X - sprite.pivot.x) / ppu, cy = (c.Y - sprite.pivot.y) / ppu;
            if (flip) cx = -cx;
            go.transform.localPosition = new Vector3(-cx * k, -cy * k, 0);
            baseWidth = c.Width / ppu * k;
            return sr;
        }

        /// <summary>
        /// The contact shadow of a standing prop: centred on its footprint (the holder's origin), as wide as its base plus a
        /// margin and squashed to the board's iso ratio, so the base sits inside it and it touches the prop.
        /// </summary>
        private static SpriteRenderer ContactShadow(GameObject holder, float baseWidth, float minWidth, float maxWidth, int order)
        {
            float w = Mathf.Max(Mathf.Clamp(baseWidth * 1.18f, minWidth, maxWidth), baseWidth); // never narrower than the base
            var sr = Child(holder, "Shadow", IsoArt.SoftShadow(), Vector2.zero, order);
            var sb = IsoArt.SoftShadow().bounds.size;
            float kx = w / Mathf.Max(0.01f, sb.x);
            float ky = w * (Iso.StepY / Iso.StepX) / Mathf.Max(0.01f, sb.y);
            sr.transform.localScale = new Vector3(kx, ky, 1);
            // a darker core where the base touches the ground (the soft shadow alone reads as a faint haze)
            var core = Child(sr.gameObject, "Core", IsoArt.SoftShadow(), Vector2.zero, order);
            core.transform.localScale = new Vector3(0.68f, 0.68f, 1);
            core.color = new Color(1, 1, 1, 0.75f);
            return sr;
        }

        /// <summary>The standing props' contact (world units, relative to the holder): tests check props sit on their spot.</summary>
        public static Vector2 FootOf(SpriteRenderer sr)
        {
            if (sr == null || sr.sprite == null) return Vector2.zero;
            var c = SpriteContact.Of(sr.sprite);
            float ppu = sr.sprite.pixelsPerUnit;
            float cx = (c.X - sr.sprite.pivot.x) / ppu, cy = (c.Y - sr.sprite.pivot.y) / ppu;
            if (sr.flipX) cx = -cx;
            var t = sr.transform;
            return (Vector2)t.localPosition + new Vector2(cx * t.localScale.x, cy * t.localScale.y);
        }
    }
}
