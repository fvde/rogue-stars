using System.Collections.Generic;
using RogueStars.Client.App;
using RogueStars.Client.World.Terrain;
using UnityEngine;
using UnityEngine.Rendering;

namespace RogueStars.Client.World
{
    /// <summary>
    /// The City as a 3D planet (owner 2026-12-03: "convert it into a planet like the other levels ... proper lighting, 3d
    /// everything ... a way more flat raw planet like in the cutscenes"). The flat iso diorama stays the source of truth — its
    /// sync, walkers, marks, ghosts, FX and every screen call are unchanged — but it is no longer drawn: each frame
    /// (<see cref="PlanetPass"/>) its sprites are mirrored onto a gently curved planet, lit by a moving sun, throwing real
    /// shadows, under a perspective camera.
    /// <para>The iso is an orthographic look at a ground plane with depth squashed by 2 (<see cref="CityIso"/>: StepY = StepX / 2),
    /// so a flat point (x, y) is the ground point (x, 2y) of that plane (<see cref="PlaneOf"/>); the plane is bent onto the planet
    /// (<see cref="Ground"/>). Standing sprites stand upright facing the camera with their bottom edge on the ground point under
    /// it; the camera looks down at <see cref="ViewElevation"/>°, about the angle the 2 : 1 art is drawn for, so the art reads as
    /// before. Flat things (the land map, the build grid, edit marks) lie on the ground.</para>
    /// </summary>
    public sealed partial class CityWorld
    {
        /// <summary>The City on its planet (false: the flat diorama, kept for comparison).</summary>
        public static bool Planet = System.Environment.GetEnvironmentVariable("CITY_FLAT") == null;
        public const int PlanetLayer = 26;
        /// <summary>The planet's radius (world units; the city spans about 34 across): a flat, calm curve.</summary>
        public const float PlanetRadius = 45f;
        /// <summary>The camera's angle over the ground (degrees) and its vertical lens.</summary>
        public const float ViewElevation = 32f, PlanetFov = 30f;
        public static readonly Color SpaceColour = new Color32(0x1A, 0x14, 0x30, 255);

        private sealed class Mirror
        {
            public SpriteRenderer Sr, Card;
            public Transform T, ShadowAt;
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
        private readonly Dictionary<SpriteRenderer, Mirror> _mirrors = new Dictionary<SpriteRenderer, Mirror>();
        private readonly List<SpriteRenderer> _sources = new List<SpriteRenderer>();
        private readonly HashSet<SpriteRenderer> _seen = new HashSet<SpriteRenderer>();
        private readonly List<SpriteRenderer> _gone = new List<SpriteRenderer>();
        private MaterialPropertyBlock _mpb;

        private bool PlanetOn => Planet && _planetRoot != null;

        // ---- the planet's geometry ---------------------------------------------------------------------------------------

        /// <summary>A flat (iso, board-local) point on the city's ground plane: (x, 2y), the plaza's centre at (0, 0).</summary>
        public Vector2 PlaneOf(Vector2 flat) => new Vector2(flat.x - _planeOrigin.x, 2 * (flat.y - _planeOrigin.y));

        /// <summary>The flat point of a ground-plane point (inverse of <see cref="PlaneOf"/>).</summary>
        public Vector2 FlatOfPlane(Vector2 uv) => new Vector2(uv.x + _planeOrigin.x, uv.y / 2 + _planeOrigin.y);

        private static readonly Vector3 Centre = new Vector3(0, -PlanetRadius, 0);

        /// <summary>
        /// The planet's surface at ground-plane point <paramref name="uv"/> (Root-local; the plaza at the top of the planet):
        /// its position (<paramref name="lift"/> above the ground), normal and the plane's east (+u) and north (+v, away from the
        /// camera) directions there.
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

        // ---- building the planet -------------------------------------------------------------------------------------------

        private void BuildPlanet()
        {
            if (!Planet || _planetRoot != null) return;
            _planeOrigin = FootprintCentre(_c.CityTuning.PlazaX, _c.CityTuning.PlazaY, _c.CityTuning.PlazaSize, _c.CityTuning.PlazaSize);
            _viewCentre = _planeOrigin;
            _planetRoot = new GameObject("Planet") { layer = PlanetLayer };
            _planetRoot.transform.SetParent(Root.transform, false);
            _mpb = new MaterialPropertyBlock();

            // the raw planet: a big sphere under the city (its art package's ground, else a generated stand-in)
            _sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _sphere.name = "RawPlanet";
            _sphere.layer = PlanetLayer;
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

            // the city's land map (land, streets, plaza, rubble; baked like before) and the build grid on curved meshes
            _landMat = new Material(shader) { name = "city_land" };
            _landMat.SetFloat("_Cutoff", 0.5f);
            _land = MeshChild("Land", _landMat);
            _gridMat = new Material(shader) { name = "city_grid", color = new Color(1f, 1f, 1f, 1f) };
            _gridMat.SetFloat("_Cutoff", 0.25f);
            _gridMesh = MeshChild("BuildGrid", _gridMat);
            _gridMesh.shadowCastingMode = ShadowCastingMode.Off;
            _gridMesh.gameObject.SetActive(false);

            // the sun (the city's own day and night: CityDayNight)
            var sunGo = new GameObject("Sun") { layer = PlanetLayer };
            sunGo.transform.SetParent(_planetRoot.transform, false);
            _sun = sunGo.AddComponent<Light>();
            _sun.type = LightType.Directional;
            _sun.cullingMask = 1 << PlanetLayer;
            _sun.shadows = LightShadows.Soft;
            _sun.shadowStrength = 0.8f;
            _sun.shadowBias = 0.05f; _sun.shadowNormalBias = 0.3f;

            var sh = Resources.Load<Shader>("Planet/BoardSprite");
            if (sh != null) _litSprite = new Material(sh) { name = "city_sprite_lit" };

            // the camera: a perspective lens over the planet; the flat diorama (Layer) is not drawn any more
            Cam.orthographic = false;
            Cam.fieldOfView = PlanetFov;
            Cam.nearClipPlane = 0.3f;
            Cam.farClipPlane = 400;
            Cam.cullingMask = 1 << PlanetLayer;
            Cam.backgroundColor = SpaceColour;
            Cam.clearFlags = CameraClearFlags.SolidColor;
            WorldBoard.RealLightQuality(true);
            PlaceCamera();
        }

        private MeshRenderer MeshChild(string name, Material mat)
        {
            var go = new GameObject(name) { layer = PlanetLayer };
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
                    // tileable blotches (sums of whole waves), and a hashed speck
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

        /// <summary>The land map and the build grid laid on the planet: a curved patch over the baked textures' rect.</summary>
        private void LayPlanetMaps(Rect flatRect)
        {
            if (!PlanetOn) return;
            _landMat.mainTexture = _terrainTex;
            _gridMat.mainTexture = _gridTex;
            Patch(_land.GetComponent<MeshFilter>().sharedMesh, flatRect, 0.02f);
            var gridRect = _grid.sprite != null ? new Rect(flatRect.min, _grid.sprite.bounds.size) : flatRect;
            Patch(_gridMesh.GetComponent<MeshFilter>().sharedMesh, gridRect, 0.05f);
        }

        private void Patch(Mesh mesh, Rect flat, float lift)
        {
            const int N = 56;
            var verts = new Vector3[(N + 1) * (N + 1)];
            var norms = new Vector3[verts.Length];
            var uvs = new Vector2[verts.Length];
            for (int j = 0; j <= N; j++)
                for (int i = 0; i <= N; i++)
                {
                    float fx = i / (float)N, fy = j / (float)N;
                    var p = new Vector2(flat.xMin + fx * flat.width, flat.yMin + fy * flat.height);
                    Ground(PlaneOf(p), lift, out var pos, out var n, out _, out _);
                    int k = j * (N + 1) + i;
                    verts[k] = pos; norms[k] = n; uvs[k] = new Vector2(fx, fy);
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
            mesh.vertices = verts; mesh.normals = norms; mesh.uv = uvs; mesh.triangles = tris;
            mesh.RecalculateBounds();
        }

        // ---- camera ---------------------------------------------------------------------------------------------------------

        private Vector3 _camFwd = Vector3.forward, _camUp = Vector3.up;

        /// <summary>
        /// The camera over the view's centre: <see cref="ViewElevation"/>° above the ground, looking away from the viewer (+v),
        /// as far back as the view's <see cref="Width"/> asks (the width shown at the centre).
        /// </summary>
        private void PlaceCamera()
        {
            if (!PlanetOn) return;
            Ground(PlaneOf(_viewCentre), 0, out var focus, out var n, out _, out var north);
            float el = ViewElevation * Mathf.Deg2Rad;
            var dir = (north * Mathf.Cos(el) - n * Mathf.Sin(el)).normalized;
            float hfov = 2 * Mathf.Atan(Mathf.Tan(PlanetFov * Mathf.Deg2Rad / 2) * Mathf.Max(0.1f, Cam.aspect));
            float dist = Width / 2 / Mathf.Tan(hfov / 2);
            Cam.fieldOfView = PlanetFov;
            Cam.transform.localPosition = focus - dir * dist;
            Cam.transform.localRotation = Quaternion.LookRotation(dir, Vector3.ProjectOnPlane(n, dir).normalized);
            _camFwd = dir;
            _camUp = Cam.transform.localRotation * Vector3.up;
        }

        private Vector2 PlanetToOverlay(Vector2 local, Vector2 size)
        {
            Ground(PlaneOf(local), 0, out var p, out _, out _, out _);
            var vp = Cam.WorldToViewportPoint(Root.transform.TransformPoint(p));
            return new Vector2(vp.x * size.x, -(1 - vp.y) * size.y);
        }

        private Vector2 PlanetFromOverlay(Vector2 px, Vector2 size)
        {
            float vx = px.x / Mathf.Max(1, size.x), vy = 1 + px.y / Mathf.Max(1, size.y);
            var ray = Cam.ViewportPointToRay(new Vector3(vx, vy, 0));
            var o = Root.transform.InverseTransformPoint(ray.origin);
            var d = Root.transform.InverseTransformDirection(ray.direction).normalized;
            // the ray against the planet (the nearer hit); past the horizon: the point where it passes closest
            var oc = o - Centre;
            float b = Vector3.Dot(oc, d), cc = oc.sqrMagnitude - PlanetRadius * PlanetRadius, disc = b * b - cc;
            float t = disc >= 0 ? -b - Mathf.Sqrt(disc) : -b;
            var hit = o + d * Mathf.Max(0, t);
            return FlatOfPlane(PlaneAt(hit - Centre));
        }

        // ---- light ----------------------------------------------------------------------------------------------------------

        /// <summary>
        /// The sun over the city by its own clock (CityDayNight: 12 minutes of day, dusk, 5 of night, dawn): it rises in the east,
        /// arcs over and sets in the west; at night the moon lights the city coolly and the lamps and windows glow.
        /// </summary>
        private void PlanetLight()
        {
            if (_sun == null) return;
            long t = CityDayNight.InCycle(_lastNow);
            float day = CityDayNight.DayMs + CityDayNight.DuskMs;
            float u = Mathf.Clamp01(t / day);
            float dark = Darkness;
            // a readable sun for a city (not a sunrise at the horizon): 35° to 60° up, arcing over the back of the city from the
            // back-left to the back-right, so the shadows fall towards the viewer where they show; the moon stands back-right at 40°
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

        // ---- the mirror pass ------------------------------------------------------------------------------------------------

        /// <summary>
        /// Every frame after the diorama moved: each of its sprites shown on the planet (pooled mirrors), standing ones upright
        /// with their bottom edge on the ground and a real shadow, glows and FX unlit, edit marks flat on the ground.
        /// </summary>
        public void PlanetPass()
        {
            if (!PlanetOn || Disposed) return;
            PlaceCamera();
            PlanetLight();
            if (_gridMesh != null) _gridMesh.gameObject.SetActive(_edit);
            _sources.Clear();
            _content.GetComponentsInChildren(true, _sources);
            _seen.Clear();
            var origin = (Vector2)_content.position;
            foreach (var sr in _sources)
            {
                if (sr == _terrain || sr == _grid) continue;
                _seen.Add(sr);
                if (!_mirrors.TryGetValue(sr, out var m)) _mirrors[sr] = m = NewMirror(sr);
                bool show = sr.enabled && sr.gameObject.activeInHierarchy && sr.sprite != null && sr.color.a > 0.002f;
                if (m.T.gameObject.activeSelf != show) m.T.gameObject.SetActive(show);
                if (m.ShadowAt != null && m.ShadowAt.gameObject.activeSelf != show) m.ShadowAt.gameObject.SetActive(show);
                if (!show) continue;
                var mr = m.Sr;
                mr.sprite = sr.sprite;
                mr.color = sr.color;
                mr.flipX = sr.flipX; mr.flipY = sr.flipY;
                mr.sortingOrder = sr.sortingOrder;
                var scale = sr.transform.lossyScale;
                var pivot = (Vector2)sr.transform.position - origin;
                if (sr.name == "Mark")
                {
                    // flat on the ground: the iso diamond un-squashed (depth × 2)
                    Ground(PlaneOf(pivot), 0.06f, out var p, out var n, out _, out var north);
                    m.T.localPosition = p;
                    m.T.localRotation = Quaternion.LookRotation(-n, north);
                    m.T.localScale = new Vector3(scale.x, scale.y * 2, 1);
                    continue;
                }
                // standing: its bottom edge's middle on the ground under it, upright, facing the camera
                var b = sr.bounds;
                var anchor = new Vector2(b.center.x, b.min.y) - origin;
                Ground(PlaneOf(anchor), 0, out var g, out var gn, out _, out _);
                var upr = Vector3.ProjectOnPlane(gn, _camFwd);
                var rot = Quaternion.LookRotation(_camFwd, upr.sqrMagnitude > 1e-6f ? upr.normalized : _camUp);
                var off = pivot - anchor;
                m.T.localRotation = rot;
                m.T.localScale = new Vector3(scale.x, scale.y, 1);
                m.T.localPosition = g + rot * new Vector3(off.x, off.y, 0);
                if (m.Card != null)
                {
                    // the shadow stands on the ground point itself: the silhouette's bottom edge there, turned to the sun
                    m.ShadowAt.localPosition = g;
                    m.Card.sprite = sr.sprite;
                    m.Card.transform.localScale = new Vector3(scale.x, scale.y, 1);
                    PlanetSceneView.FaceSun(m.Card, Root.transform, gn, _sunLocal, sr.flipX);
                    var sb = sr.sprite.bounds;
                    float cx = sr.flipX ? -sb.center.x : sb.center.x;
                    m.Card.transform.localPosition = m.Card.transform.localRotation * new Vector3(-cx * scale.x, -sb.min.y * scale.y, 0);
                }
            }
            // mirrors of sprites that are gone
            _gone.Clear();
            foreach (var kv in _mirrors) if (kv.Key == null || !_seen.Contains(kv.Key)) _gone.Add(kv.Key);
            foreach (var k in _gone)
            {
                if (_mirrors[k].T != null) Destroy(_mirrors[k].T.gameObject);
                if (_mirrors[k].ShadowAt != null) Destroy(_mirrors[k].ShadowAt.gameObject);
                _mirrors.Remove(k);
            }
        }

        /// <summary>Glows, sparks, dust and confetti: light of their own (unlit, no shadow).</summary>
        private static bool Unlit(SpriteRenderer sr) => sr.name.Contains("Glow") || sr.name == "Fx" || sr.sortingOrder >= 31000 && sr.name != "Body" && sr.name != "Sprite";

        /// <summary>What throws a real shadow: the buildings, the aliens, the features, the lamps, the plaza's pieces.</summary>
        private static bool CastsShadow(SpriteRenderer sr) => !Unlit(sr) && sr.name != "Mark" && sr.name != "Scaffold" && sr.name != "Carry" && sr.name != "Hat";

        private Mirror NewMirror(SpriteRenderer sr)
        {
            var go = new GameObject("3D:" + sr.name) { layer = PlanetLayer };
            go.transform.SetParent(_planetRoot.transform, false);
            var mr = go.AddComponent<SpriteRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            bool unlit = Unlit(sr);
            if (unlit || _litSprite == null) mr.sharedMaterial = sr.sharedMaterial;
            else
            {
                mr.sharedMaterial = _litSprite;
                mr.GetPropertyBlock(_mpb);
                // the windows' glow, the lamps' and the fire's light are their own
                _mpb.SetFloat("_SelfLight", sr.name == "Lamp" || sr.name == "Fire" ? 1 : 0);
                mr.SetPropertyBlock(_mpb);
            }
            var m = new Mirror { Sr = mr, T = go.transform };
            if (sr.name != "Mark" && CastsShadow(sr))
            {
                var at = new GameObject("ShadowAt") { layer = PlanetLayer };
                at.transform.SetParent(_planetRoot.transform, false); // the planet's frame: shown, hidden and destroyed with its mirror
                m.ShadowAt = at.transform;
                m.Card = PlanetSceneView.ShadowCard(at.transform, sr.sprite, PlanetLayer);
            }
            return m;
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
            _mirrors.Clear();
            WorldBoard.RealLightQuality(false);
        }
    }
}
