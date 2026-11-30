using System.Collections.Generic;
using System.Linq;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace RogueStars.WormRig.Editor
{
    /// <summary>
    /// Sprite mesh + skin weights for one part: a grid mesh over the opaque cells of the texture, weighted to the part's
    /// bones by geodesic distance (walked through the opaque cells only), so the curled tail never pulls on the neck and a
    /// bone only bends the flesh it is connected to.
    /// </summary>
    public static class WormMesh
    {
        public struct Result
        {
            public Vertex2DMetaData[] vertices;
            public int[] indices;
            public Vector2Int[] edges;
        }

        const float Falloff = 2f;

        public static Result Build(Texture2D tex, int cell, List<(Vector2 a, Vector2 b)> bones)
        {
            int w = tex.width, h = tex.height;
            Color32[] px = tex.GetPixels32();
            int nx = Mathf.CeilToInt(w / (float)cell), ny = Mathf.CeilToInt(h / (float)cell);
            var kept = new bool[nx, ny];
            for (int j = 0; j < ny; j++)
            for (int i = 0; i < nx; i++)
            {
                int x0 = Mathf.Max(i * cell - 1, 0), x1 = Mathf.Min((i + 1) * cell + 1, w);
                int y0 = Mathf.Max(j * cell - 1, 0), y1 = Mathf.Min((j + 1) * cell + 1, h);
                for (int y = y0; y < y1 && !kept[i, j]; y++)
                for (int x = x0; x < x1; x++)
                    if (px[y * w + x].a > 8) { kept[i, j] = true; break; }
            }

            var vIndex = new Dictionary<Vector2Int, int>();
            var positions = new List<Vector2>();
            var grid = new List<Vector2Int>();
            int V(int gx, int gy)
            {
                var k = new Vector2Int(gx, gy);
                if (vIndex.TryGetValue(k, out int idx)) return idx;
                idx = positions.Count;
                positions.Add(new Vector2(Mathf.Min(gx * cell, w), Mathf.Min(gy * cell, h)));
                grid.Add(k);
                vIndex[k] = idx;
                return idx;
            }

            var indices = new List<int>();
            var edges = new List<Vector2Int>();
            bool K(int i, int j) => i >= 0 && j >= 0 && i < nx && j < ny && kept[i, j];
            for (int j = 0; j < ny; j++)
            for (int i = 0; i < nx; i++)
            {
                if (!kept[i, j]) continue;
                int a = V(i, j), b = V(i + 1, j), c = V(i + 1, j + 1), d = V(i, j + 1);
                indices.AddRange(new[] { a, d, c, a, c, b });
                if (!K(i, j - 1)) edges.Add(new Vector2Int(a, b));
                if (!K(i + 1, j)) edges.Add(new Vector2Int(b, c));
                if (!K(i, j + 1)) edges.Add(new Vector2Int(c, d));
                if (!K(i - 1, j)) edges.Add(new Vector2Int(d, a));
            }

            // geodesic distance (pixels) from every kept cell to every bone segment
            Vector2 Center(int i, int j) => new Vector2((i + 0.5f) * cell, (j + 0.5f) * cell);
            var dist = new float[bones.Count][,];
            for (int bi = 0; bi < bones.Count; bi++)
                dist[bi] = Geodesic(kept, nx, ny, cell, bones[bi], Center);

            float eps = 1.5f * cell;
            var verts = new Vertex2DMetaData[positions.Count];
            for (int vi = 0; vi < positions.Count; vi++)
            {
                Vector2 p = positions[vi];
                int gx = grid[vi].x, gy = grid[vi].y;
                var weights = new List<(int bone, float w)>();
                for (int bi = 0; bi < bones.Count; bi++)
                {
                    float best = float.MaxValue;
                    for (int dj = -1; dj <= 0; dj++)
                    for (int di = -1; di <= 0; di++)
                        if (K(gx + di, gy + dj))
                            best = Mathf.Min(best, dist[bi][gx + di, gy + dj] + (p - Center(gx + di, gy + dj)).magnitude);
                    if (best < float.MaxValue / 2)
                        weights.Add((bi, 1f / Mathf.Pow(best + eps, Falloff)));
                }
                if (weights.Count == 0) weights.Add((0, 1));
                var top = weights.OrderByDescending(x => x.w).Take(4).ToList();
                float sum = top.Sum(x => x.w);
                var bw = new BoneWeight();
                for (int k = 0; k < top.Count; k++)
                {
                    float wk = top[k].w / sum;
                    switch (k)
                    {
                        case 0: bw.boneIndex0 = top[k].bone; bw.weight0 = wk; break;
                        case 1: bw.boneIndex1 = top[k].bone; bw.weight1 = wk; break;
                        case 2: bw.boneIndex2 = top[k].bone; bw.weight2 = wk; break;
                        case 3: bw.boneIndex3 = top[k].bone; bw.weight3 = wk; break;
                    }
                }
                verts[vi] = new Vertex2DMetaData { position = p, boneWeight = bw };
            }
            return new Result { vertices = verts, indices = indices.ToArray(), edges = edges.ToArray() };
        }

        static float[,] Geodesic(bool[,] kept, int nx, int ny, int cell, (Vector2 a, Vector2 b) seg,
            System.Func<int, int, Vector2> center)
        {
            var d = new float[nx, ny];
            for (int j = 0; j < ny; j++)
            for (int i = 0; i < nx; i++)
                d[i, j] = float.MaxValue;
            var open = new SortedSet<(float, int, int)>();
            void Seed(int i, int j, float v)
            {
                if (i < 0 || j < 0 || i >= nx || j >= ny || !kept[i, j] || v >= d[i, j]) return;
                open.Remove((d[i, j], i, j));
                d[i, j] = v;
                open.Add((v, i, j));
            }

            int steps = Mathf.Max(2, Mathf.CeilToInt((seg.b - seg.a).magnitude / (cell / 3f)));
            for (int s = 0; s <= steps; s++)
            {
                Vector2 q = Vector2.Lerp(seg.a, seg.b, s / (float)steps);
                int i = Mathf.FloorToInt(q.x / cell), j = Mathf.FloorToInt(q.y / cell);
                if (i >= 0 && j >= 0 && i < nx && j < ny && kept[i, j])
                    Seed(i, j, (q - center(i, j)).magnitude);
            }
            if (open.Count == 0)
            {
                // bone outside the opaque cells: start from the nearest cells to it
                Vector2 mid = (seg.a + seg.b) / 2;
                for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                    if (kept[i, j]) Seed(i, j, (center(i, j) - mid).magnitude);
            }

            float diag = cell * 1.41421356f;
            while (open.Count > 0)
            {
                var (v, i, j) = open.Min;
                open.Remove(open.Min);
                for (int dj = -1; dj <= 1; dj++)
                for (int di = -1; di <= 1; di++)
                {
                    if (di == 0 && dj == 0) continue;
                    int a = i + di, b = j + dj;
                    if (a < 0 || b < 0 || a >= nx || b >= ny || !kept[a, b]) continue;
                    if (di != 0 && dj != 0 && (!kept[i + di, j] || !kept[i, j + dj])) continue; // no corner cutting
                    Seed(a, b, v + (di != 0 && dj != 0 ? diag : cell));
                }
            }
            return d;
        }
    }
}
