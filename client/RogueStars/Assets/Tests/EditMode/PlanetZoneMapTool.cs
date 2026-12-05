using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using RogueStars.Client.World.Terrain;
using UnityEngine;

namespace RogueStars.Client.Tests
{
    /// <summary>
    /// Tool (explicit, not in the suite): a top-down map of what the ground generator made for each identity — zones, liquid,
    /// height (shaded, contours), the path, the camera's wedge from the start, landmarks and every scenery piece by its logical
    /// group. Writes PNGs + a legend JSON to $ROGUESTARS_SHOTS_DIR.
    /// </summary>
    public class PlanetZoneMapTool
    {
        private const int Px = 4; // pixels per world unit

        private static List<Vector2> WavyPath()
        {
            var tiles = new List<Vector2>();
            for (int i = 0; i < 160; i++) tiles.Add(new Vector2(i * 0.95f, Mathf.Sin(i * 0.12f) * 6));
            return tiles;
        }

        /// <summary>A loop level: an approach, then a ring of tiles round the boss's platform.</summary>
        private static List<Vector2> LoopPath()
        {
            var tiles = new List<Vector2>();
            for (int i = 0; i < 30; i++) tiles.Add(new Vector2(i * 0.95f, 0));
            float R = 8, cx = 29 * 0.95f + R;
            int n = Mathf.RoundToInt(2 * Mathf.PI * R / 0.95f);
            for (int i = 1; i < n; i++) { float a = Mathf.PI + i * 2 * Mathf.PI / n; tiles.Add(new Vector2(cx + Mathf.Cos(a) * R, Mathf.Sin(a) * R)); }
            return tiles;
        }

        /// <summary>Step 1 + 2 of the zones (owner 2026-12-04): the organic patch map with each patch's type, per biome, on a long path and a loop.</summary>
        [Test, Explicit]
        public void DrawPatchMaps()
        {
            string dir = System.Environment.GetEnvironmentVariable("ROGUESTARS_SHOTS_DIR") ?? Path.Combine(Application.temporaryCachePath, "patchmaps");
            Directory.CreateDirectory(dir);
            var json = new StringBuilder("{");
            foreach (var biome in new[] { "lava", "toxic_swamp", "shipwreck" })
                foreach (var (pname, tiles) in new[] { ("long", WavyPath()), ("loop", LoopPath()) })
                {
                    var area = ZonePatches.ViewBounds(tiles);
                    var dist = new PlanetSurfaceGen.DistanceField(tiles, area, 0.5f);
                    var types = ZoneType.For(biome);
                    var z = new ZonePatches(area, dist.At, types, tiles[0], 7);
                    int W = (int)(area.width * Px), H = (int)(area.height * Px);
                    var px = new Color[W * H];
                    for (int y = 0; y < H; y++)
                        for (int x = 0; x < W; x++)
                        {
                            float s = area.x + (x + 0.5f) / Px, t = area.y + (y + 0.5f) / Px;
                            int id = z.IdAt(s, t);
                            Color c;
                            if (id == -2) c = new Color(0.12f, 0.12f, 0.14f);
                            else
                            {
                                var p = z.Patches[id];
                                c = p.Type.Color * (0.88f + 0.12f * ((p.Id * 37) % 10) / 10f);
                                // borders between patches
                                float e = 0.5f / Px * 2;
                                if (z.IdAt(s + e, t) != id || z.IdAt(s - e, t) != id || z.IdAt(s, t + e) != id || z.IdAt(s, t - e) != id) c = Color.black;
                            }
                            if (dist.At(s, t) < 0.6f) c = new Color(0.95f, 0.95f, 0.95f);
                            px[y * W + x] = c;
                        }
                    var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
                    tex.SetPixels(px); tex.Apply();
                    string name = "patches_" + biome + "_" + pname;
                    File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
                    Object.DestroyImmediate(tex);
                    int fluidPairs = 0, defining = 0, samePairs = 0;
                    foreach (var p in z.Patches)
                    {
                        if (p.Size == 0) continue; // merged into a neighbour
                        if (p.Type.Role == ZoneRole.Defining) defining++;
                        foreach (int n in p.Neighbours) if (z.Patches[n].Size > 0 && z.Patches[n].Type == p.Type && n != 0) samePairs++;
                        if (p.Type.Role != ZoneRole.Fluid) continue;
                        foreach (int n in p.Neighbours) if (z.Patches[n].Size > 0 && z.Patches[n].Type.Role == ZoneRole.Fluid) fluidPairs++;
                    }
                    Assert.AreEqual(0, fluidPairs, name + ": fluid next to fluid");
                    Debug.Log("[Patches] " + name + ": same-type neighbours " + samePairs / 2 + ", area " + area);
                    Assert.LessOrEqual(defining, 1, name + ": one defining zone");
                    json.Append("\"" + name + "\":{\"W\":" + W + ",\"H\":" + H + ",\"defining\":" + defining + ",\"patches\":[");
                    bool first = true;
                    foreach (var p in z.Patches)
                    {
                        if (p.Id == 0 || p.Size == 0) continue;
                        if (!first) json.Append(','); first = false;
                        var c = p.Type.Color;
                        json.Append("[\"" + p.Type.Name + "\",\"" + p.Type.Role + "\"," + ((p.Centroid.x - area.x) * Px).ToString("0") + "," + ((area.yMax - p.Centroid.y) * Px).ToString("0") + "," + p.Size
                            + "," + (int)(c.r * 255) + "," + (int)(c.g * 255) + "," + (int)(c.b * 255) + "]");
                    }
                    json.Append("]},");
                }
            json.Length--; json.Append("}");
            File.WriteAllText(Path.Combine(dir, "patches.json"), json.ToString());
        }

        /// <summary>The generated ground, top-down (owner 2026-12-04): zone types (fill), relief (shaded, contours), liquid, the path, landmarks and every piece by its group; a long path and a loop per biome.</summary>
        [Test, Explicit]
        public void DrawZoneMaps()
        {
            string dir = System.Environment.GetEnvironmentVariable("ROGUESTARS_SHOTS_DIR") ?? Path.Combine(Application.temporaryCachePath, "zonemaps");
            Directory.CreateDirectory(dir);
            var json = new StringBuilder("{");
            foreach (var spec in PlanetSurfaceSpec.All)
                foreach (var (pname, tiles) in new[] { ("long", WavyPath()), ("loop", LoopPath()) })
                {
                    var r = PlanetSurfaceGen.Generate(spec, tiles, 5, 6, 57);
                    var a = r.Zones.Area;
                    int W = (int)(a.width * Px), H = (int)(a.height * Px);
                    var px = new Color[W * H];
                    var liquid = spec.Scenery.GlowColor;
                    for (int y = 0; y < H; y++)
                        for (int x = 0; x < W; x++)
                        {
                            float s = a.x + (x + 0.5f) / Px, t = a.y + (y + 0.5f) / Px;
                            var p = r.Zones.At(s, t);
                            var c = p != null && p.Type != null ? p.Type.Color : new Color(0.2f, 0.2f, 0.22f);
                            float h = r.GroundAt(s, t), hx = r.GroundAt(s + 0.3f, t), hy = r.GroundAt(s, t + 0.3f);
                            var n = new Vector3(-(hx - h) / 0.3f, 1, -(hy - h) / 0.3f).normalized;
                            c *= Mathf.Clamp01(0.5f + 0.65f * Vector3.Dot(n, new Vector3(-0.5f, 0.75f, 0.45f).normalized));
                            if (r.LavaAt(s, t) > 0.4f) c = spec.Floating ? Color.Lerp(c, Color.white, 0.45f) : Color.Lerp(c, liquid, 0.85f); // floating: the zones show through a pale gas wash
                            else if (spec.Floating) c *= 0.8f; // floating: the islands and the deck, solid
                            float fr = Mathf.Repeat(h, 2f);
                            if (fr < 0.1f || fr > 1.9f) c *= 0.75f;
                            float e = 1f / Px;
                            int id = r.Zones.IdAt(s, t);
                            if (r.Zones.IdAt(s + e, t) != id || r.Zones.IdAt(s, t + e) != id) c = Color.black;
                            if (r.PathDistance(s, t) < 0.85f) c = new Color(0.95f, 0.95f, 0.95f);
                            px[y * W + x] = c;
                        }
                    void Dot(float s, float t, float rad, Color c, bool ring = false)
                    {
                        int cx = (int)((s - a.x) * Px), cy = (int)((t - a.y) * Px), rr = Mathf.Max(1, (int)(rad * Px));
                        for (int dy = -rr; dy <= rr; dy++)
                            for (int dx = -rr; dx <= rr; dx++)
                            {
                                int d2 = dx * dx + dy * dy;
                                if (d2 > rr * rr || (ring && d2 < (rr - 2) * (rr - 2))) continue;
                                int xx = cx + dx, yy = cy + dy;
                                if (xx >= 0 && xx < W && yy >= 0 && yy < H) px[yy * W + xx] = c;
                            }
                    }
                    foreach (var l in r.Landmarks) Dot(l.S, l.T, l.Radius, Color.magenta, true);
                    var clusterCol = new Dictionary<string, Color>();
                    var counts = new Dictionary<string, int>();
                    foreach (var p in r.Scenery)
                    {
                        string key = p.Cluster ?? "?";
                        if (!clusterCol.TryGetValue(key, out var cc)) clusterCol[key] = cc = Color.HSVToRGB((Mathf.Abs(key.GetHashCode()) % 1000) / 1000f, 0.85f, 1f);
                        counts[key] = counts.TryGetValue(key, out int v) ? v + 1 : 1;
                        Dot(p.S, p.T, Mathf.Max(0.3f, p.Size * 0.3f), Color.black);
                        Dot(p.S, p.T, Mathf.Max(0.2f, p.Size * 0.25f), cc);
                    }
                    var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
                    tex.SetPixels(px); tex.Apply();
                    string name = "ground_" + spec.Biome + "_" + pname;
                    File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
                    Object.DestroyImmediate(tex);
                    json.Append("\"" + name + "\":{\"identity\":\"" + r.Identity.Name + "\",\"pieces\":" + r.Scenery.Count + ",\"clusters\":{");
                    bool first = true;
                    foreach (var kv in clusterCol)
                    {
                        if (!first) json.Append(','); first = false;
                        var c = kv.Value;
                        json.Append("\"" + kv.Key + "\":[" + (int)(c.r * 255) + "," + (int)(c.g * 255) + "," + (int)(c.b * 255) + "," + counts[kv.Key] + "]");
                    }
                    json.Append("},\"patches\":[");
                    first = true;
                    foreach (var p in r.Zones.Patches)
                    {
                        if (p.Id == 0 || p.Size == 0) continue;
                        if (!first) json.Append(','); first = false;
                        var c = p.Type.Color;
                        json.Append("[\"" + p.Type.Name + "\",\"" + p.Type.Role + "\"," + ((p.Centroid.x - a.x) * Px).ToString("0") + "," + ((a.yMax - p.Centroid.y) * Px).ToString("0") + "," + p.Size
                            + "," + (int)(c.r * 255) + "," + (int)(c.g * 255) + "," + (int)(c.b * 255) + "]");
                    }
                    json.Append("]},");
                }
            json.Length--; json.Append("}");
            File.WriteAllText(Path.Combine(dir, "ground.json"), json.ToString());
        }
    }
}
