using System;
using System.Collections.Generic;
using UnityEngine;

namespace RogueStars.Client.World.Terrain
{
    /// <summary>
    /// What a stretch of land is (owner 2026-12-04, "clear zones"): open ground, a grove, a rocky field, a lake of the biome's
    /// liquid, a vent field. A map is split into a few big zones; each shapes its ground and gets its own logical groups.
    /// </summary>
    public enum ZoneKind { Open, Grove, Rocks, Lake, Vents }

    /// <summary>A map's defining landmark (owner: "identity comes from key defining pieces"): a big volcano, a crooked hill with a piece on top, a crater with a piece in it.</summary>
    public enum LandmarkKind { Volcano, Hill, Crater }

    /// <summary>
    /// The identity of one generated area (owner 2026-12-04): picked per map at generation time from its biome's list, it decides the
    /// ground's character (smooth mellow hills vs stark rocky peaks), the mix of zones and the landmark that defines it.
    /// </summary>
    public sealed class AreaIdentity
    {
        public string Name;
        /// <summary>Relief (× the biome's plateau height), how terraced (0 smooth rolling .. 1 sharp risers), how ridged (0 round hills .. 1 jagged ridges), the hills' size (× the plateau scale), rubble, liquid channels (0 none).</summary>
        public float Relief = 1, Terraces = 1, Ridged = 0, Scale = 1, Rubble = 1, Channels = 1;
        /// <summary>The zones' mix (weights).</summary>
        public (ZoneKind Kind, float Weight)[] Zones = { (ZoneKind.Open, 1) };
        /// <summary>The zones' size (world units, the Voronoi cell; the camera sees a wedge ~12 units either side of the path).</summary>
        public float ZoneSize = 18;
        public LandmarkKind Landmark = LandmarkKind.Volcano;
        /// <summary>The landmark's size, height (a crater: its rim), how often along the path (0: none) and its middle's distance from the path.</summary>
        public float LandmarkRadius = 9, LandmarkHeight = 13, LandmarkEvery = 55, LandmarkGap = 12;
        /// <summary>The scenery group standing on / in the landmark (null: none) and its size.</summary>
        public string LandmarkProp; public float LandmarkPropSize = 4.5f;
    }

    /// <summary>One placed landmark (strip coordinates): where its piece stands (the hill's crooked top, the crater's middle).</summary>
    public struct Landmark
    {
        public LandmarkKind Kind;
        public float S, T, Radius, Height;
        public Vector2 Lean;
        public Vector2 Top => new Vector2(S, T) + Lean * Radius * 0.3f;
    }

    /// <summary>
    /// A logical group of scenery (owner: "tree near a lake, rock near a volcano"): an anchor piece and its companions in a ring
    /// round it, grown in the zones it belongs to where it fits (distance to the path, liquid near, slope).
    /// </summary>
    public sealed class SceneCluster
    {
        public string Name;
        public ZoneKind[] Zones;
        public float Weight = 1;
        /// <summary>(distance to the path, liquid near, slope) → may it grow here.</summary>
        public Func<float, float, float, bool> Fits = (d, wet, slope) => true;
        /// <summary>The gentle dressing right beside the path (low pieces only).</summary>
        public bool Edge;
        /// <summary>The members: scenery group, how many (the first member's first piece is the anchor), the ring's radius round the anchor.</summary>
        public List<(string Group, int Min, int Max, float Ring)> Members = new List<(string, int, int, float)>();

        public static SceneCluster Of(string name, ZoneKind[] zones, float weight, Func<float, float, float, bool> fits, params (string, int, int, float)[] members)
        {
            var c = new SceneCluster { Name = name, Zones = zones, Weight = weight };
            if (fits != null) c.Fits = fits;
            c.Members.AddRange(members);
            return c;
        }
    }

    /// <summary>
    /// The map's zones: a jittered Voronoi of big cells, each one zone kind by the identity's mix (a lake never at the path).
    /// Weights blend softly across a cell's border; a lake cell holds one blobby lake of the hazard liquid.
    /// </summary>
    public sealed class ZoneMap
    {
        public struct Cell { public int X, Y; public Vector2 Centre; public ZoneKind Kind; public float LakeRadius; }

        private readonly AreaIdentity _id; private readonly int _seed; private readonly Func<float, float, float> _path;
        private readonly Dictionary<(int, int), Cell> _cells = new Dictionary<(int, int), Cell>();
        public float Size => _id.ZoneSize;
        /// <summary>How soft the zones' borders are (world units).</summary>
        public const float Blend = 2f;

        public ZoneMap(AreaIdentity id, int seed, Func<float, float, float> pathDistance) { _id = id; _seed = seed; _path = pathDistance; }

        private static float Hash(int x, int y, int z)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + z * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / (float)0xFFFFFF;
            }
        }

        public Cell At(int x, int y)
        {
            if (_cells.TryGetValue((x, y), out var c)) return c;
            float z = Size;
            c = new Cell { X = x, Y = y, Centre = new Vector2((x + 0.2f + 0.6f * Hash(x, y, _seed)) * z, (y + 0.2f + 0.6f * Hash(x, y, _seed + 1)) * z) };
            c.LakeRadius = z * (0.24f + 0.1f * Hash(x, y, _seed + 2));
            float total = 0;
            foreach (var w in _id.Zones) total += Allowed(w.Kind, c) ? w.Weight : 0;
            float pick = Hash(x, y, _seed + 3) * total;
            c.Kind = ZoneKind.Open;
            foreach (var w in _id.Zones)
            {
                if (!Allowed(w.Kind, c)) continue;
                if (pick <= w.Weight) { c.Kind = w.Kind; break; }
                pick -= w.Weight;
            }
            _cells[(x, y)] = c;
            return c;
        }

        /// <summary>A lake only where it stays clear of the path (its shore at least 3.5 units off, beside the bed).</summary>
        private bool Allowed(ZoneKind k, Cell c) => k != ZoneKind.Lake || _path(c.Centre.x, c.Centre.y) > c.LakeRadius * 1.3f + 3.5f;

        /// <summary>The zone's cell nearest to a point, the second nearest's distance minus the nearest's (how deep inside it is).</summary>
        public Cell Nearest(float s, float t, out float inside)
        {
            int cx = Mathf.FloorToInt(s / Size), cy = Mathf.FloorToInt(t / Size);
            float d1 = float.MaxValue, d2 = float.MaxValue; Cell best = default;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    var c = At(cx + dx, cy + dy);
                    float d = (c.Centre - new Vector2(s, t)).magnitude;
                    if (d < d1) { d2 = d1; d1 = d; best = c; }
                    else if (d < d2) d2 = d;
                }
            inside = d2 - d1;
            return best;
        }

        /// <summary>Each zone kind's share at a point (they add up to 1; soft across borders).</summary>
        public void Weights(float s, float t, float[] w)
        {
            Array.Clear(w, 0, w.Length);
            int cx = Mathf.FloorToInt(s / Size), cy = Mathf.FloorToInt(t / Size);
            float dmin = float.MaxValue;
            var near = new (float d, ZoneKind k)[9]; int n = 0;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    var c = At(cx + dx, cy + dy);
                    float d = (c.Centre - new Vector2(s, t)).magnitude;
                    near[n++] = (d, c.Kind);
                    dmin = Mathf.Min(dmin, d);
                }
            float sum = 0;
            for (int i = 0; i < n; i++) { float e = Mathf.Exp(-(near[i].d - dmin) / Blend); w[(int)near[i].k] += e; sum += e; }
            for (int i = 0; i < w.Length; i++) w[i] /= sum;
        }

        /// <summary>The lake's body at a point (0 dry .. 1 deep in it): a blob round its cell's centre, wobbly, inside its own cell.</summary>
        public float Lake(float s, float t)
        {
            var c = Nearest(s, t, out float inside);
            if (c.Kind != ZoneKind.Lake) return 0;
            var rel = new Vector2(s, t) - c.Centre;
            float ang = Mathf.Atan2(rel.y, rel.x);
            float r = c.LakeRadius * (1 + 0.18f * Mathf.Sin(ang * 3 + c.X) + 0.1f * Mathf.Sin(ang * 5 + c.Y * 2));
            float body = Mathf.Clamp01((r - rel.magnitude) / 3f);
            return body * Mathf.Clamp01(inside / 4f) * Mathf.Clamp01((_path(s, t) - 3.5f) / 1.5f);
        }

        /// <summary>The cells whose centres lie in a rect (scenery walks the zones).</summary>
        public IEnumerable<Cell> CellsIn(Rect r)
        {
            for (int y = Mathf.FloorToInt(r.yMin / Size) - 1; y <= Mathf.FloorToInt(r.yMax / Size); y++)
                for (int x = Mathf.FloorToInt(r.xMin / Size) - 1; x <= Mathf.FloorToInt(r.xMax / Size); x++)
                {
                    var c = At(x, y);
                    if (r.Contains(c.Centre)) yield return c;
                }
        }
    }
}
