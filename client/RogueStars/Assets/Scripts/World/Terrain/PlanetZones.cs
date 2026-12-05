using System;
using System.Collections.Generic;
using UnityEngine;

namespace RogueStars.Client.World.Terrain
{
    /// <summary>What a zone type is for (owner 2026-12-04): the path's own zone, the level's one defining piece, a fluid body, vegetation, a clearing, or one of the biome's other features.</summary>
    public enum ZoneRole { Path, Defining, Fluid, Vegetation, Clearing, Feature }

    /// <summary>
    /// A zone type's ground: its relief (rolling hills), a lift (a plateau with cliff edges; negative a basin), jagged rock, dunes,
    /// terraces; its surface: the second ground texture's share (ash, moss, sand), crust / mud, tone (0 dark and cool .. 0.5 the
    /// texture's own .. 1 light and warm); a fluid zone holds its biome's liquid in its middle.
    /// </summary>
    public sealed class ZoneLook
    {
        public float Relief = 0.5f, Lift, Rough, Dunes, Terraces, Ash = 0.3f, Crust, Tone = 0.5f;
        /// <summary>A ridge's crest height: one long crest along the zone's longest axis, gentle on the path's side, steep (terraced) away from it.</summary>
        public float Ridge;
        /// <summary>The biome's zone texture's share (lava: obsidian, swamp: wet mud, shipwreck: oily plating).</summary>
        public float Special;
        public bool Liquid;

        public static ZoneLook Of(float relief = 0.5f, float lift = 0, float rough = 0, float dunes = 0, float terraces = 0, float ash = 0.3f, float crust = 0, float tone = 0.5f, bool liquid = false, float ridge = 0, float special = 0)
            => new ZoneLook { Relief = relief, Lift = lift, Rough = rough, Dunes = dunes, Terraces = terraces, Ash = ash, Crust = crust, Tone = tone, Liquid = liquid, Ridge = ridge, Special = special };
    }

    /// <summary>One kind of zone a biome can have: its role, name and how often it is picked (the defining one exists once per level).</summary>
    public sealed class ZoneType
    {
        public string Id, Name; public ZoneRole Role; public float Weight = 1;
        /// <summary>The patch sizes it prefers (grid cells = square units): a clearing is small, a lake or forest large.</summary>
        public int MinSize = 0, MaxSize = int.MaxValue;
        public Color Color;
        /// <summary>How the zone's ground looks and is shaped (owner 2026-12-04: "interesting, varied ground, texture and assets per zone").</summary>
        public ZoneLook Look = new ZoneLook();

        public ZoneType With(ZoneLook look) { Look = look; return this; }

        public static ZoneType Of(string id, string name, ZoneRole role, float weight, Color color, int min = 0, int max = int.MaxValue)
            => new ZoneType { Id = id, Name = name, Role = role, Weight = weight, Color = color, MinSize = min, MaxSize = max };

        public static readonly ZoneType PathZone = Of("path", "path", ZoneRole.Path, 0, new Color(0.18f, 0.18f, 0.2f));

        /// <summary>Each biome's zone types (proposals, owner 2026-12-04).</summary>
        public static List<ZoneType> For(string biome)
        {
            switch (biome)
            {
                case "toxic_swamp":
                    return new List<ZoneType>
                    {
                        Of("witch_hill", "witch hut on a crooked hill", ZoneRole.Defining, 1, new Color(0.75f, 0.3f, 0.8f)).With(ZoneLook.Of(relief: 0.4f, ash: 0.5f, tone: 0.35f)),
                        Of("bog", "slime bog", ZoneRole.Fluid, 2.5f, new Color(0.55f, 0.95f, 0.2f), 120).With(ZoneLook.Of(relief: 0.15f, lift: -0.6f, crust: 0.3f, ash: 0.1f, tone: 0.4f, liquid: true, special: 0.7f)),
                        Of("dead_grove", "dead-tree grove", ZoneRole.Vegetation, 2, new Color(0.25f, 0.45f, 0.2f)).With(ZoneLook.Of(relief: 0.7f, ash: 0.7f, tone: 0.35f)),
                        Of("reeds", "reed marsh", ZoneRole.Vegetation, 1.5f, new Color(0.5f, 0.65f, 0.3f)).With(ZoneLook.Of(relief: 0.15f, lift: -0.2f, crust: 0.2f, ash: 0.3f, tone: 0.5f, special: 0.85f)),
                        Of("frog_pond", "frog pond clearing", ZoneRole.Clearing, 1, new Color(0.85f, 0.85f, 0.55f), 0, 260).With(ZoneLook.Of(relief: 0.08f, lift: -0.3f, ash: 0.9f, tone: 0.75f)),
                        Of("mushrooms", "mushroom glade", ZoneRole.Feature, 1.2f, new Color(0.3f, 0.9f, 0.75f)).With(ZoneLook.Of(relief: 0.5f, ash: 0.8f, tone: 0.2f)),
                        Of("gas_vents", "gas vents", ZoneRole.Feature, 1, new Color(0.7f, 0.6f, 0.3f)).With(ZoneLook.Of(relief: 0.25f, crust: 0.5f, ash: 0, tone: 0.55f, special: 0.5f)),
                        Of("mossy_rocks", "mossy rocks", ZoneRole.Feature, 1, new Color(0.5f, 0.55f, 0.5f)).With(ZoneLook.Of(relief: 0.6f, lift: 1.8f, rough: 0.8f, terraces: 0.3f, ash: 0.6f, tone: 0.45f)),
                    };
                case "shipwreck":
                    return new List<ZoneType>
                    {
                        Of("hull", "the crashed hull", ZoneRole.Defining, 1, new Color(0.75f, 0.3f, 0.8f)).With(ZoneLook.Of(relief: 0.3f, crust: 0.6f, tone: 0.35f)),
                        Of("plasma", "plasma pool", ZoneRole.Fluid, 1.5f, new Color(0.6f, 0.35f, 1f), 120).With(ZoneLook.Of(relief: 0.15f, lift: -0.6f, crust: 0.5f, tone: 0.4f, liquid: true)),
                        Of("weeds", "alien weed overgrowth", ZoneRole.Vegetation, 2, new Color(0.35f, 0.65f, 0.35f)).With(ZoneLook.Of(relief: 0.6f, ash: 0.8f, tone: 0.45f)),
                        Of("camp", "scavenger camp", ZoneRole.Clearing, 1, new Color(0.9f, 0.8f, 0.5f), 0, 260).With(ZoneLook.Of(relief: 0.05f, lift: -0.2f, ash: 0.2f, crust: 0.3f, tone: 0.75f)),
                        Of("debris", "debris field", ZoneRole.Feature, 2.5f, new Color(0.55f, 0.5f, 0.45f)).With(ZoneLook.Of(relief: 0.4f, rough: 0.6f, crust: 0.4f, ash: 0.2f, tone: 0.5f)),
                        Of("plates", "hull-plate ridge", ZoneRole.Feature, 1.5f, new Color(0.6f, 0.62f, 0.7f)).With(ZoneLook.Of(relief: 0.3f, ridge: 3.5f, terraces: 1, rough: 0.3f, ash: 0, tone: 0.4f)),
                        Of("cores", "power cores", ZoneRole.Feature, 1, new Color(0.3f, 0.75f, 0.9f)).With(ZoneLook.Of(relief: 0.15f, crust: 0.7f, tone: 0.3f)),
                        Of("antennas", "antenna array", ZoneRole.Feature, 0.8f, new Color(0.85f, 0.55f, 0.3f)).With(ZoneLook.Of(relief: 0.3f, ash: 0.5f, tone: 0.65f)),
                    };
                case "gas_giant":
                    // refinery decks floating over the storm (owner 2026-12-04 pack, 2026-12-05 floating mode): the great extraction rig defines
                    // the level; the storm sea is its fluid; a jelly drift stands in for vegetation (the pack has no plants), a landing pad is
                    // the clearing; the building zones each stand on one square block (PlanetSurfaceSpec.Floating)
                    return new List<ZoneType>
                    {
                        Of("rig", "the great extraction rig", ZoneRole.Defining, 1, new Color(0.75f, 0.3f, 0.8f)).With(ZoneLook.Of(relief: 0.35f, crust: 0.4f, ash: 0.1f, tone: 0.4f, special: 0.6f)),
                        // owner 2026-12-05: "80 % of ground was covered … should be more clouds on such a world": the gas zones weigh most
                        Of("storm", "storm cloud sea", ZoneRole.Fluid, 4, new Color(1f, 0.5f, 0.15f), 120).With(ZoneLook.Of(relief: 0.15f, lift: -0.7f, ash: 0.4f, tone: 0.45f, liquid: true)),
                        // owner 2026-12-05: loose pipes do not work as random scenery; the vegetation stand-in is open gas where jellies drift
                        Of("jelly_drift", "jelly drift", ZoneRole.Vegetation, 3.5f, new Color(0.95f, 0.75f, 0.3f)).With(ZoneLook.Of(relief: 0.2f, ash: 0.4f, tone: 0.5f, liquid: true)),
                        Of("landing_pad", "landing pad", ZoneRole.Clearing, 1, new Color(0.95f, 0.85f, 0.4f), 0, 260).With(ZoneLook.Of(relief: 0.04f, lift: 0.3f, crust: 0.2f, ash: 0, tone: 0.65f, special: 1)),
                        Of("machine_yard", "machinery yard", ZoneRole.Feature, 2, new Color(0.45f, 0.5f, 0.6f)).With(ZoneLook.Of(relief: 0.2f, terraces: 0.5f, crust: 0.4f, ash: 0.1f, tone: 0.45f, special: 0.85f)),
                        Of("cargo_deck", "cargo deck", ZoneRole.Feature, 1.5f, new Color(0.8f, 0.55f, 0.3f)).With(ZoneLook.Of(relief: 0.15f, lift: 0.4f, terraces: 1, crust: 0.3f, ash: 0, tone: 0.55f, special: 0.9f)),
                        Of("crane_yard", "crane yard", ZoneRole.Feature, 1, new Color(0.95f, 0.7f, 0.2f)).With(ZoneLook.Of(relief: 0.25f, crust: 0.3f, ash: 0.2f, tone: 0.5f, special: 0.6f)),
                        Of("vent_stacks", "vent stacks", ZoneRole.Feature, 1, new Color(0.7f, 0.45f, 0.35f)).With(ZoneLook.Of(relief: 0.3f, crust: 0.6f, ash: 0.2f, tone: 0.4f, special: 0.4f)),
                        Of("cloud_shelves", "cloud shelves", ZoneRole.Feature, 1.2f, new Color(1f, 0.8f, 0.6f)).With(ZoneLook.Of(relief: 0.3f, ridge: 3.5f, terraces: 1, ash: 0.8f, tone: 0.65f)),
                    };
                default: // lava
                    return new List<ZoneType>
                    {
                        Of("volcano", "the great volcano", ZoneRole.Defining, 1, new Color(0.75f, 0.3f, 0.8f)).With(ZoneLook.Of(relief: 0.3f, crust: 0.5f, ash: 0.2f, tone: 0.3f)),
                        Of("lava_lake", "lava lake", ZoneRole.Fluid, 2, new Color(1f, 0.45f, 0.1f), 120).With(ZoneLook.Of(relief: 0.2f, lift: -0.7f, crust: 0.6f, ash: 0, tone: 0.3f, liquid: true, special: 0.4f)),
                        Of("charred_forest", "charred forest", ZoneRole.Vegetation, 2, new Color(0.3f, 0.45f, 0.25f)).With(ZoneLook.Of(relief: 0.6f, ash: 0.55f, tone: 0.35f)),
                        Of("ember_meadow", "ember meadow", ZoneRole.Vegetation, 1.2f, new Color(0.75f, 0.6f, 0.3f)).With(ZoneLook.Of(relief: 0.35f, ash: 0.9f, tone: 0.7f)),
                        Of("ash_clearing", "ash clearing (boars gather)", ZoneRole.Clearing, 1, new Color(0.9f, 0.85f, 0.7f), 0, 260).With(ZoneLook.Of(relief: 0.05f, lift: -0.3f, ash: 1, tone: 0.85f)),
                        Of("basalt_ridge", "basalt ridge", ZoneRole.Feature, 1.8f, new Color(0.45f, 0.45f, 0.5f)).With(ZoneLook.Of(relief: 0.3f, ridge: 4.5f, terraces: 1, rough: 0.35f, ash: 0, tone: 0.4f)),
                        Of("vent_field", "vent field", ZoneRole.Feature, 1.5f, new Color(0.8f, 0.5f, 0.35f)).With(ZoneLook.Of(relief: 0.2f, crust: 0.85f, ash: 0.1f, tone: 0.5f)),
                        Of("obsidian", "obsidian field", ZoneRole.Feature, 1, new Color(0.25f, 0.2f, 0.35f)).With(ZoneLook.Of(relief: 0.3f, rough: 1, ash: 0, tone: 0.3f, special: 1)),
                        Of("ash_dunes", "ash dunes", ZoneRole.Feature, 1, new Color(0.7f, 0.68f, 0.65f)).With(ZoneLook.Of(relief: 0.2f, dunes: 1, ash: 1, tone: 0.65f)),
                    };
            }
        }
    }

    /// <summary>
    /// The level's zones as organic patches (owner 2026-12-04). Step 1 paints: the path and a buffer round it is the first zone;
    /// then every unzoned spot of the visible map (in random order) seeds a patch that grows to a random size, cell by cell, its
    /// frontier ordered by distance warped with noise so the shapes are organic; slivers merge into a neighbour. A loop's inside is
    /// its own region and gets its own patches. Step 2 gives each patch a type: the defining one once per level (a big patch in
    /// view ahead of the start), no fluid next to another fluid, the rest by the biome's weights and each type's size range.
    /// </summary>
    public sealed class ZonePatches
    {
        public sealed class Patch
        {
            public int Id; public ZoneType Type;
            /// <summary>Its cells; <see cref="Area"/> in square units.</summary>
            public int Size;
            public float Area => Size * Cell * Cell;
            public Vector2 Centroid; public float MeanPathDistance;
            /// <summary>The patch's longest direction (unit) and its half-length / half-width along and across it (world units).</summary>
            public Vector2 Axis = Vector2.right; public float HalfLength, HalfWidth;
            public readonly HashSet<int> Neighbours = new HashSet<int>();
        }

        /// <summary>Grid cell size (world units); the patches' sizes are in cells.</summary>
        public const float Cell = 0.5f; // owner 2026-12-04: "higher resolution", the transitions were blocky at 1
        /// <summary>Patch sizes (square units): a new patch's target, the smallest kept.</summary>
        public const int MinPatch = 150, MaxPatch = 550, MinKeep = 60;
        private static int CellCount(float area) => Mathf.RoundToInt(area / (Cell * Cell));
        /// <summary>The path's zone: up to this far from a tile centre.</summary>
        public const float PathBuffer = 1.75f;

        public readonly Rect Area;
        public readonly int W, H;
        /// <summary>Patch id per cell (-2 outside the visible map; 0 the path).</summary>
        public readonly int[] Ids;
        public readonly List<Patch> Patches = new List<Patch>();
        /// <summary>Per cell: how far (world units) it lies inside its patch (the distance to the nearest cell of another zone).</summary>
        public float[] EdgeDist;
        /// <summary>Per patch: its cells.</summary>
        public List<int>[] Cells;

        /// <summary>
        /// What the camera can ever show (owner 2026-12-04): its direction is locked (looking along the path, +s) and the player only
        /// pans — up to <paramref name="roam"/> from the nearest tile, <paramref name="backRoam"/> behind the first — so the visible
        /// map is a rectangle: from a little behind the start (the screen's lower edge lies <paramref name="behind"/> behind the
        /// camera's spot) to the last tile + the roam + the horizon; across, the outermost tiles + the roam + the view's half-width at
        /// the horizon (<paramref name="halfWidthPerDistance"/> × the distance from the camera, which stands <paramref name="camBack"/> behind its spot).
        /// </summary>
        public static Rect ViewBounds(IList<Vector2> tiles, float roam = 6, float backRoam = 1.5f, float behind = 5, float horizon = 57, float halfWidthPerDistance = 0.162f, float camBack = 17)
        {
            float s0 = float.MaxValue, s1 = float.MinValue, t0 = float.MaxValue, t1 = float.MinValue;
            foreach (var p in tiles) { s0 = Mathf.Min(s0, p.x); s1 = Mathf.Max(s1, p.x); t0 = Mathf.Min(t0, p.y); t1 = Mathf.Max(t1, p.y); }
            float side = roam + halfWidthPerDistance * (horizon + camBack);
            return Rect.MinMaxRect(s0 - backRoam - behind, t0 - side, s1 + roam + horizon, t1 + side);
        }

        /// <summary>Blocky zones (floating biomes): each patch's rectangle (indexed by patch id; zero for the path's zone).</summary>
        public Rect[] Rects;
        /// <summary>Blocky zones: the rectangle's patch id per cell, the path's buffer included (the path runs over its zone).</summary>
        public int[] RectOf;
        /// <summary>Blocky zones: rectangles of this many square units (owner 2026-12-05: "square in larger blocks").</summary>
        public const float BlockAreaMin = 220, BlockAreaMax = 700, BlockSideMin = 8;

        public ZonePatches(Rect area, Func<float, float, float> pathDistance, List<ZoneType> types, Vector2 start, int seed, bool blocky = false)
        {
            Area = area;
            W = Mathf.CeilToInt(area.width / Cell); H = Mathf.CeilToInt(area.height / Cell);
            Ids = new int[W * H];
            var rng = new System.Random(seed);
            var noiseOff = new Vector3((float)rng.NextDouble() * 500, (float)rng.NextDouble() * 500, 0);
            Patches.Add(new Patch { Id = 0, Type = ZoneType.PathZone });
            var open = new List<int>();
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    var p = Centre(x, y);
                    float d = pathDistance(p.x, p.y);
                    int i = y * W + x;
                    Ids[i] = d <= PathBuffer ? 0 : -1;
                    if (Ids[i] == -1) open.Add(i);
                }
            if (blocky) { Blocky(rng); Measure(pathDistance); Edges(); Assign(types, start, rng); return; }
            // step 1: paint patches from unzoned spots, in random order
            for (int k = open.Count - 1; k > 0; k--) { int j = rng.Next(k + 1); (open[k], open[j]) = (open[j], open[k]); }
            var frontier = new SortedSet<(float cost, int cell)>();
            var dx4 = new[] { 1, -1, 0, 0 }; var dy4 = new[] { 0, 0, 1, -1 };
            foreach (int seedCell in open)
            {
                if (Ids[seedCell] != -1) continue;
                var patch = new Patch { Id = Patches.Count };
                Patches.Add(patch);
                int target = CellCount(rng.Next(MinPatch, MaxPatch + 1));
                var sc = Centre(seedCell % W, seedCell / W);
                frontier.Clear();
                frontier.Add((0, seedCell));
                var queued = new HashSet<int> { seedCell };
                while (frontier.Count > 0 && patch.Size < target)
                {
                    var (_, c) = frontier.Min; frontier.Remove(frontier.Min);
                    if (Ids[c] != -1) continue;
                    Ids[c] = patch.Id; patch.Size++;
                    int cx = c % W, cy = c / W;
                    for (int n = 0; n < 4; n++)
                    {
                        int nx = cx + dx4[n], ny = cy + dy4[n];
                        if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
                        int ni = ny * W + nx;
                        if (Ids[ni] != -1 || !queued.Add(ni)) continue;
                        var np = Centre(nx, ny);
                        // distance from the seed, warped by noise: lobes and bays instead of discs
                        float warp = PlanetSurfaceGen.Fbm(new Vector3(np.x / 7f, np.y / 7f, 0) + noiseOff, 3);
                        float cost = (np - sc).magnitude * (0.45f + 1.3f * warp) + (float)rng.NextDouble() * 0.5f;
                        frontier.Add((cost, ni));
                    }
                }
            }
            for (int pass = 0; pass < 6; pass++) Smooth();
            MergeSlivers();
            Measure(pathDistance);
            Edges();
            Assign(types, start, rng);
        }

        /// <summary>
        /// Step 1 for floating biomes (owner 2026-12-05: "for this biome they shall not be organic, but square in larger blocks"):
        /// the visible map split recursively into rectangles square with the tiles' grid (cut across the longer side at 35–65 %)
        /// until each is under a random target size; each rectangle is one patch, the path's buffer still the path's zone.
        /// </summary>
        private void Blocky(System.Random rng)
        {
            // in the tiles' grid frame (PlanetSurfaceGen.GridUV, 45° in the strip): the walls run with the tiles' edges
            RectOf = new int[Ids.Length];
            float u0 = float.MaxValue, u1 = float.MinValue, v0 = float.MaxValue, v1 = float.MinValue;
            foreach (var c in new[] { new Vector2(Area.xMin, Area.yMin), new Vector2(Area.xMax, Area.yMin), new Vector2(Area.xMin, Area.yMax), new Vector2(Area.xMax, Area.yMax) })
            {
                var g = PlanetSurfaceGen.GridUV(c.x, c.y);
                u0 = Mathf.Min(u0, g.x); u1 = Mathf.Max(u1, g.x); v0 = Mathf.Min(v0, g.y); v1 = Mathf.Max(v1, g.y);
            }
            var rects = new List<Rect> { Rect.MinMaxRect(u0, v0, u1, v1) };
            var done = new List<Rect>();
            while (rects.Count > 0)
            {
                var r = rects[rects.Count - 1]; rects.RemoveAt(rects.Count - 1);
                float target = Mathf.Lerp(BlockAreaMin, BlockAreaMax, (float)rng.NextDouble());
                bool alongU = r.width >= r.height;
                float len = alongU ? r.width : r.height;
                if (r.width * r.height <= target || len < BlockSideMin * 2) { done.Add(r); continue; }
                float cut = Mathf.Clamp(Mathf.Round(len * Mathf.Lerp(0.35f, 0.65f, (float)rng.NextDouble())), BlockSideMin, len - BlockSideMin);
                if (alongU) { rects.Add(new Rect(r.x, r.y, cut, r.height)); rects.Add(Rect.MinMaxRect(r.x + cut, r.y, r.xMax, r.yMax)); }
                else { rects.Add(new Rect(r.x, r.y, r.width, cut)); rects.Add(Rect.MinMaxRect(r.x, r.y + cut, r.xMax, r.yMax)); }
            }
            Rects = new Rect[done.Count + 1];
            int first = Patches.Count;
            foreach (var r in done) { var patch = new Patch { Id = Patches.Count }; Patches.Add(patch); Rects[patch.Id] = r; }
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    var c = Centre(x, y); var g = PlanetSurfaceGen.GridUV(c.x, c.y);
                    int id = first;
                    for (int k = first; k < Patches.Count; k++)
                    {
                        var r = Rects[k];
                        if (g.x >= r.xMin && g.x < r.xMax && g.y >= r.yMin && g.y < r.yMax) { id = k; break; }
                    }
                    int i = y * W + x;
                    RectOf[i] = id;
                    if (Ids[i] != 0) Ids[i] = id;
                }
        }

        /// <summary>
        /// Per cell: walled in by the path (the inside of a fork's loop or a hairpin): not reachable from the map's edge without
        /// crossing the path's zone. Floating biomes leave it open gas (owner 2026-12-05: "if enclosed middle zone in path, it must
        /// be a cloud / fluid zone").
        /// </summary>
        public bool[] Enclosed()
        {
            var reached = new bool[Ids.Length];
            var q = new Queue<int>();
            for (int x = 0; x < W; x++) { Seed(x, 0); Seed(x, H - 1); }
            for (int y = 0; y < H; y++) { Seed(0, y); Seed(W - 1, y); }
            void Seed(int x, int y) { int i = y * W + x; if (Ids[i] != 0 && !reached[i]) { reached[i] = true; q.Enqueue(i); } }
            while (q.Count > 0)
            {
                int i = q.Dequeue(), x = i % W, y = i / W;
                if (x > 0) Seed(x - 1, y);
                if (x < W - 1) Seed(x + 1, y);
                if (y > 0) Seed(x, y - 1);
                if (y < H - 1) Seed(x, y + 1);
            }
            var enclosed = new bool[Ids.Length];
            for (int i = 0; i < Ids.Length; i++) enclosed[i] = Ids[i] != 0 && !reached[i];
            return enclosed;
        }

        /// <summary>Blocky zones: the patch whose rectangle holds the spot (under the path too), or null.</summary>
        public Patch RectAt(float s, float t) { if (RectOf == null) return null; int id = RectOf[IndexAt(s, t)]; return id > 0 ? Patches[id] : null; }

        /// <summary>Each cell's distance to its patch's border (a two-pass chamfer from the cells that touch another zone).</summary>
        private void Edges()
        {
            EdgeDist = new float[Ids.Length];
            Cells = new List<int>[Patches.Count];
            for (int i = 0; i < Cells.Length; i++) Cells[i] = new List<int>();
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x, me = Ids[i];
                    if (me >= 0) Cells[me].Add(i);
                    bool border = x == 0 || y == 0 || x == W - 1 || y == H - 1
                        || Ids[i - 1] != me || Ids[i + 1] != me || Ids[i - W] != me || Ids[i + W] != me;
                    EdgeDist[i] = border ? 0.5f * Cell : float.MaxValue;
                }
            float o = Cell, dg = Cell * 1.4142f;
            for (int y = 1; y < H - 1; y++)
                for (int x = 1; x < W - 1; x++)
                {
                    int i = y * W + x; float v = EdgeDist[i];
                    v = Mathf.Min(v, Mathf.Min(EdgeDist[i - 1] + o, EdgeDist[i - W] + o));
                    v = Mathf.Min(v, Mathf.Min(EdgeDist[i - W - 1] + dg, EdgeDist[i - W + 1] + dg));
                    EdgeDist[i] = v;
                }
            for (int y = H - 2; y >= 1; y--)
                for (int x = W - 2; x >= 1; x--)
                {
                    int i = y * W + x; float v = EdgeDist[i];
                    v = Mathf.Min(v, Mathf.Min(EdgeDist[i + 1] + o, EdgeDist[i + W] + o));
                    v = Mathf.Min(v, Mathf.Min(EdgeDist[i + W + 1] + dg, EdgeDist[i + W - 1] + dg));
                    EdgeDist[i] = v;
                }
        }

        /// <summary>A patch's deepest cell (the furthest from its border): where its centre piece goes.</summary>
        public Vector2 Deepest(Patch p, out float depth)
        {
            int best = -1; depth = 0;
            foreach (int c in Cells[p.Id]) if (EdgeDist[c] > depth) { depth = EdgeDist[c]; best = c; }
            return best < 0 ? p.Centroid : Centre(best % W, best / W);
        }

        public Vector2 CellCentre(int i) => Centre(i % W, i / W);

        public int IndexAt(float s, float t)
        {
            int x = Mathf.Clamp(Mathf.FloorToInt((s - Area.x) / Cell), 0, W - 1), y = Mathf.Clamp(Mathf.FloorToInt((t - Area.y) / Cell), 0, H - 1);
            return y * W + x;
        }

        private Vector2 Centre(int x, int y) => new Vector2(Area.x + (x + 0.5f) * Cell, Area.y + (y + 0.5f) * Cell);

        public int IdAt(float s, float t)
        {
            return Ids[IndexAt(s, t)]; // beyond the view: the nearest zone at its edge
        }

        public Patch At(float s, float t) { int id = IdAt(s, t); return id >= 0 ? Patches[id] : null; }

        /// <summary>Rounds the borders: a cell takes the patch most of its 3×3 neighbours (5+) belong to (never the path's zone, never past the visible map).</summary>
        private void Smooth()
        {
            var next = (int[])Ids.Clone();
            var count = new Dictionary<int, int>();
            for (int y = 1; y < H - 1; y++)
                for (int x = 1; x < W - 1; x++)
                {
                    int me = Ids[y * W + x];
                    if (me <= 0) continue;
                    count.Clear();
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int o = Ids[(y + dy) * W + x + dx];
                            if (o > 0) count[o] = count.TryGetValue(o, out int c) ? c + 1 : 1;
                        }
                    foreach (var kv in count) if (kv.Key != me && kv.Value >= 5) { next[y * W + x] = kv.Key; break; }
                }
            Array.Copy(next, Ids, Ids.Length);
        }

        /// <summary>Patches under <see cref="MinKeep"/> cells join the neighbour they share the longest border with.</summary>
        private void MergeSlivers()
        {
            bool merged = true;
            while (merged)
            {
                merged = false;
                var size = new int[Patches.Count];
                foreach (int id in Ids) if (id > 0) size[id]++;
                for (int p = 1; p < Patches.Count; p++)
                {
                    if (size[p] == 0 || size[p] >= CellCount(MinKeep)) continue;
                    var border = new Dictionary<int, int>();
                    for (int y = 0; y < H; y++)
                        for (int x = 0; x < W; x++)
                        {
                            if (Ids[y * W + x] != p) continue;
                            foreach (var (nx, ny) in new[] { (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1) })
                            {
                                if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
                                int o = Ids[ny * W + nx];
                                if (o > 0 && o != p) border[o] = border.TryGetValue(o, out int b) ? b + 1 : 1;
                            }
                        }
                    if (border.Count == 0) continue; // walled in by the path alone: it stays (a small loop's inside)
                    int best = -1, bl = -1;
                    foreach (var kv in border) if (kv.Value > bl) { bl = kv.Value; best = kv.Key; }
                    for (int i = 0; i < Ids.Length; i++) if (Ids[i] == p) Ids[i] = best;
                    size[best] += size[p]; size[p] = 0;
                    merged = true;
                }
            }
        }

        private void Measure(Func<float, float, float> pathDistance)
        {
            var sum = new Vector2[Patches.Count]; var dsum = new float[Patches.Count];
            foreach (var p in Patches) p.Size = 0;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int id = Ids[y * W + x];
                    if (id < 0) continue;
                    var c = Centre(x, y);
                    Patches[id].Size++; sum[id] += c; dsum[id] += pathDistance(c.x, c.y);
                    if (x + 1 < W) Link(id, Ids[y * W + x + 1]);
                    if (y + 1 < H) Link(id, Ids[(y + 1) * W + x]);
                }
            foreach (var p in Patches)
                if (p.Size > 0) { p.Centroid = sum[p.Id] / p.Size; p.MeanPathDistance = dsum[p.Id] / p.Size; }
            // each patch's principal axis (its covariance's major eigenvector) and extents along / across it
            var cov = new Vector3[Patches.Count]; // xx, xy, yy
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int id = Ids[y * W + x];
                    if (id <= 0) continue;
                    var d = Centre(x, y) - Patches[id].Centroid;
                    cov[id] += new Vector3(d.x * d.x, d.x * d.y, d.y * d.y);
                }
            foreach (var p in Patches)
            {
                if (p.Id == 0 || p.Size == 0) continue;
                var c = cov[p.Id] / p.Size;
                float ang = 0.5f * Mathf.Atan2(2 * c.y, c.x - c.z);
                p.Axis = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                float l1 = (c.x + c.z) * 0.5f + Mathf.Sqrt(Mathf.Max(0, (c.x - c.z) * (c.x - c.z) * 0.25f + c.y * c.y)), l2 = Mathf.Max(0.01f, c.x + c.z - l1);
                p.HalfLength = Mathf.Sqrt(3 * l1); p.HalfWidth = Mathf.Sqrt(3 * l2); // a uniform bar's half-extent from its variance
            }
            // merged patches are gone: drop them from the neighbour sets
            foreach (var p in Patches) p.Neighbours.RemoveWhere(n => Patches[n].Size == 0);
        }

        private void Link(int a, int b)
        {
            if (a < 0 || b < 0 || a == b) return;
            Patches[a].Neighbours.Add(b); Patches[b].Neighbours.Add(a);
        }

        /// <summary>Step 2: each patch's type.</summary>
        private void Assign(List<ZoneType> types, Vector2 start, System.Random rng)
        {
            var live = Patches.FindAll(p => p.Id > 0 && p.Size > 0);
            // the defining piece first, once (owner 2026-12-04): among the last third of the zones along the path, so it looms on the
            // horizon ahead; a big one, near enough to the path's line to stand in the camera's view
            var def = types.Find(t => t.Role == ZoneRole.Defining);
            var bys = new List<Patch>(live);
            bys.Sort((a, b) => a.Centroid.x.CompareTo(b.Centroid.x));
            Patch best = null; float bestScore = float.MinValue;
            for (int i = bys.Count * 2 / 3; i < bys.Count; i++)
            {
                var p = bys[i];
                float score = p.Area * 0.01f - Mathf.Max(0, p.MeanPathDistance - 12) * 1.5f;
                if (score > bestScore) { bestScore = score; best = p; }
            }
            if (def != null && best != null) best.Type = def;
            // then one of each role the level must have, where a patch fits: a fluid, a vegetation, a clearing (the smallest near the path)
            foreach (var role in new[] { ZoneRole.Fluid, ZoneRole.Vegetation, ZoneRole.Clearing })
            {
                var options = types.FindAll(t => t.Role == role);
                if (options.Count == 0) continue;
                var type = options[rng.Next(options.Count)];
                Patch pick = null;
                foreach (var p in live)
                {
                    if (p.Type != null || !Fits(type, p)) continue;
                    if (pick == null || (role == ZoneRole.Clearing ? p.MeanPathDistance < pick.MeanPathDistance : rng.Next(2) == 0)) pick = p;
                }
                if (pick != null) pick.Type = type;
            }
            // the rest in random order: by weight, within each type's sizes, never fluid next to fluid
            for (int k = live.Count - 1; k > 0; k--) { int j = rng.Next(k + 1); (live[k], live[j]) = (live[j], live[k]); }
            foreach (var p in live)
            {
                if (p.Type != null) continue;
                float total = 0;
                foreach (var t in types) if (Fits(t, p)) total += t.Weight;
                float pick = (float)rng.NextDouble() * total;
                foreach (var t in types)
                {
                    if (!Fits(t, p)) continue;
                    if (pick <= t.Weight) { p.Type = t; break; }
                    pick -= t.Weight;
                }
                if (p.Type == null) p.Type = types.Find(t => t.Role == ZoneRole.Vegetation) ?? types[types.Count - 1];
            }
        }

        /// <summary>A type fits a patch: its size, never fluid next to fluid, never the same type as a neighbour (two would read as one zone).</summary>
        private bool Fits(ZoneType t, Patch p)
        {
            if (t.Role == ZoneRole.Defining || t.Role == ZoneRole.Path || p.Area < t.MinSize || p.Area > t.MaxSize) return false;
            // floating biomes (blocky): open gas may run on into more open gas (it is all one sky)
            bool gas = Rects != null && (t.Role == ZoneRole.Fluid || t.Role == ZoneRole.Vegetation);
            foreach (int n in p.Neighbours)
            {
                var o = Patches[n].Type;
                if (o == null || gas) continue;
                if (o == t || (t.Role == ZoneRole.Fluid && o.Role == ZoneRole.Fluid)) return false;
            }
            return true;
        }
    }
}

namespace RogueStars.Client.World.Terrain
{
    /// <summary>
    /// The zones' ground as fields over the patch grid (owner 2026-12-04): each cell takes its zone type's look; a plateau rises from
    /// its border over a few units (cliff edges), a basin sinks, a fluid zone holds its liquid where it is more than ~2 units inside;
    /// the surface values blur across borders so zones hand over softly, the shapes stay crisp.
    /// </summary>
    public sealed class ZoneFields
    {
        public readonly ZonePatches Z;
        private readonly float[] _relief, _lift, _rough, _dunes, _terr, _ash, _crust, _tone, _liquid, _special;
        private readonly Func<float, float, float> _path;

        public ZoneFields(ZonePatches z, Func<float, float, float> pathDistance)
        {
            Z = z; _path = pathDistance;
            int n = z.Ids.Length;
            _relief = new float[n]; _lift = new float[n]; _rough = new float[n]; _dunes = new float[n]; _terr = new float[n];
            _ash = new float[n]; _crust = new float[n]; _tone = new float[n]; _liquid = new float[n]; _special = new float[n];
            for (int i = 0; i < n; i++)
            {
                int id = z.Ids[i];
                var look = id > 0 && z.Patches[id].Type != null ? z.Patches[id].Type.Look : null;
                if (look == null) { _relief[i] = 0.2f; _ash[i] = 0.3f; _tone[i] = 0.5f; continue; } // the path's buffer: calm
                float e = z.EdgeDist[i];
                _relief[i] = look.Relief; _rough[i] = look.Rough; _dunes[i] = look.Dunes; _terr[i] = look.Terraces;
                _ash[i] = look.Ash; _crust[i] = look.Crust; _tone[i] = look.Tone; _special[i] = look.Special;
                _lift[i] = look.Lift > 0 ? look.Lift * Smooth(0.5f, 4f, e) : look.Lift * Smooth(0.5f, 3f, e);
                _liquid[i] = look.Liquid ? Smooth(1.5f, 3.5f, e) : 0;
                if (look.Ridge > 0)
                {
                    // one long crest along the zone's axis: across it a profile, gentle towards the path, steep away from it
                    var p = z.Patches[id]; var q = z.CellCentre(i);
                    var rel = q - p.Centroid;
                    float along = Vector2.Dot(rel, p.Axis), across = Vector2.Dot(rel, new Vector2(-p.Axis.y, p.Axis.x));
                    var probe = p.Centroid + new Vector2(-p.Axis.y, p.Axis.x) * 2;
                    float pathSide = _path(probe.x, probe.y) < _path(p.Centroid.x, p.Centroid.y) ? 1 : -1; // +across leads to the path
                    float hw = Mathf.Max(2.5f, p.HalfWidth);
                    float k = across * pathSide > 0 ? across * pathSide / (hw * 1.1f) : -across * pathSide / (hw * 0.55f);
                    float profile = Mathf.Clamp01(1 - k), ends = Smooth(p.HalfLength, p.HalfLength * 0.6f, Mathf.Abs(along));
                    float crest = look.Ridge * (0.75f + 0.35f * PlanetSurfaceGen.Fbm(new Vector3(along / 5f, id, 0), 2));
                    _lift[i] = Mathf.Max(_lift[i], crest * profile * profile * (3 - 2 * profile) * ends * Smooth(0.3f, 2f, e));
                }
            }
            foreach (var a in new[] { _relief, _rough, _dunes, _terr, _ash, _crust, _tone, _special }) Blur(a, 6);
            Blur(_lift, 2); Blur(_liquid, 2);
        }

        private static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }

        private void Blur(float[] a, int r)
        {
            int W = Z.W, H = Z.H; var b = new float[a.Length];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float s = 0; int c = 0;
                    for (int dx = -r; dx <= r; dx++) { int xx = x + dx; if (xx < 0 || xx >= W) continue; s += a[y * W + xx]; c++; }
                    b[y * W + x] = s / c;
                }
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float s = 0; int c = 0;
                    for (int dy = -r; dy <= r; dy++) { int yy = y + dy; if (yy < 0 || yy >= H) continue; s += b[yy * W + x]; c++; }
                    a[y * W + x] = s / c;
                }
        }

        private float Bi(float[] a, float s, float t)
        {
            float fx = Mathf.Clamp((s - Z.Area.x) / ZonePatches.Cell - 0.5f, 0, Z.W - 1.001f), fy = Mathf.Clamp((t - Z.Area.y) / ZonePatches.Cell - 0.5f, 0, Z.H - 1.001f);
            int x = (int)fx, y = (int)fy; fx -= x; fy -= y; int W = Z.W;
            return Mathf.Lerp(Mathf.Lerp(a[y * W + x], a[y * W + x + 1], fx), Mathf.Lerp(a[(y + 1) * W + x], a[(y + 1) * W + x + 1], fx), fy);
        }

        /// <summary>All of a point's zone values at once, read through a gentle noise warp so zone borders never follow the grid.</summary>
        public struct Values { public float Relief, Lift, Rough, Dunes, Terraces, Ash, Crust, Tone, Liquid, Special; }

        public Values At(float s, float t)
        {
            Warp(ref s, ref t);
            return new Values
            {
                Relief = Bi(_relief, s, t), Lift = Bi(_lift, s, t), Rough = Bi(_rough, s, t), Dunes = Bi(_dunes, s, t), Terraces = Bi(_terr, s, t),
                Ash = Bi(_ash, s, t), Crust = Bi(_crust, s, t), Tone = Bi(_tone, s, t), Liquid = Bi(_liquid, s, t), Special = Bi(_special, s, t),
            };
        }

        /// <summary>Borders wobble by up to ~0.8 units (two octaves of noise at ~4 units).</summary>
        private static void Warp(ref float s, ref float t)
        {
            var p = new Vector3(s / 4f, t / 4f, 7.3f);
            s += (PlanetSurfaceGen.Fbm(p, 2) - 0.5f) * 1.6f;
            t += (PlanetSurfaceGen.Fbm(p + new Vector3(17, 5, 0), 2) - 0.5f) * 1.6f;
        }

        public float Liquid(float s, float t) { Warp(ref s, ref t); return Bi(_liquid, s, t); }
        public float Tone(float s, float t) { Warp(ref s, ref t); return Bi(_tone, s, t); }
        public float Special(float s, float t) { Warp(ref s, ref t); return Bi(_special, s, t); }
    }
}
