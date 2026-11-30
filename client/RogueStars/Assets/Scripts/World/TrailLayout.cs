using System.Collections.Generic;
using RogueStars.Rules.Systems;
using UnityEngine;

namespace RogueStars.Client.World
{
    /// <summary>
    /// The natural trail (owner, 2026-11-30: "draw natural lines and nice curved shapes in isometric space, place the tiles along
    /// those lines and rotate them along the curves"). Tiles of a natural segment (RunTile.Look 1) leave their grid cell for a
    /// smoothed curve through the path: each position is the binomial average (1 4 6 4 1) of the tile and two path neighbours
    /// on either side, in grid (ground) space, so the rules' runs and corners become waves and bends; each tile turns on the
    /// ground to the curve's tangent (<see cref="Angle"/>) and is drawn as a textured mesh (<see cref="TileMesh"/>).
    /// Display only: the rules' cells, topology and set-piece slots stay as they are.
    /// </summary>
    public static class TrailLayout
    {
        private static readonly Dictionary<RunTile, Vector2> Pos = new Dictionary<RunTile, Vector2>();
        private static readonly Dictionary<RunTile, float> Ang = new Dictionary<RunTile, float>();
        private static readonly Dictionary<RunTile, float> Gap = new Dictionary<RunTile, float>();

        /// <summary>Recomputes the curve of every natural tile of <paramref name="tiles"/> (call when the board is built).</summary>
        public static void Prepare(IList<RunTile> tiles)
        {
            Pos.Clear(); Ang.Clear(); Gap.Clear();
            if (tiles == null) return;
            var prev = new Dictionary<int, int>();
            foreach (var t in tiles)
                for (int i = 0; i < t.Next.Count; i++)
                {
                    int n = t.Next[i];
                    // the default way in: a tile's first arm (index 0) wins over the second
                    if (!prev.ContainsKey(n) || i == 0) prev[n] = t.Id;
                }
            Vector2 Cell(RunTile t) => new Vector2(RunBoard.CellX(t), RunBoard.CellY(t));
            RunTile Prev(RunTile t) => t != null && prev.TryGetValue(t.Id, out int p) && p >= 0 && p < tiles.Count ? tiles[p] : null;
            RunTile Next(RunTile t) => t != null && t.Next.Count > 0 && t.Next[0] >= 0 && t.Next[0] < tiles.Count ? tiles[t.Next[0]] : null;
            foreach (var t in tiles)
            {
                if (t.Look != 1 || t.Segment < 0) continue;
                var p1 = Prev(t); var p2 = Prev(p1); var n1 = Next(t); var n2 = Next(n1);
                Vector2 c = Cell(t);
                Vector2 a1 = p1 != null ? Cell(p1) : c, a2 = p2 != null ? Cell(p2) : a1;
                Vector2 b1 = n1 != null ? Cell(n1) : c, b2 = n2 != null ? Cell(n2) : b1;
                Pos[t] = (a2 + 4 * a1 + 6 * c + 4 * b1 + b2) / 16f;
                var tan = (b1 + b2 * 0.5f) - (a1 + a2 * 0.5f);
                float deg = tan.sqrMagnitude < 1e-6f ? 0 : Mathf.Atan2(tan.y, tan.x) * Mathf.Rad2Deg;
                // a square looks the same every 90°: the turn off the grid, −45..45
                deg = Mathf.Repeat(deg + 45, 90) - 45;
                Ang[t] = deg;
            }
            // the room along the curve: the mean distance to the neighbours' curve places (diagonal stretches are tighter)
            Vector2 Place(RunTile t) => t != null && Pos.TryGetValue(t, out var q) ? q : t != null ? Cell(t) : Vector2.zero;
            foreach (var kv in Pos)
            {
                var t = kv.Key; var p0 = kv.Value;
                var a = Prev(t); var b = Next(t);
                float da = a != null ? Vector2.Distance(Place(a), p0) : 1, db = b != null ? Vector2.Distance(Place(b), p0) : 1;
                if (a != null && a.Next.Count > 0 && t.Jump) da = 1; // a jump's gap is meant
                if (b != null && b.Jump) db = 1;
                Gap[t] = Mathf.Min(da, db);
            }
        }

        /// <summary>The side of a natural tile's square (cells): <paramref name="max"/>, smaller where the curve packs tiles
        /// closer, so neighbours never overlap and a sliver of ground stays between them.</summary>
        public static float Size(RunTile t, float max) => Gap.TryGetValue(t, out float g) ? Mathf.Min(max, g * 0.84f) : max;

        /// <summary>The tile's place on the trail (grid units, fractional), if it is a natural tile.</summary>
        public static bool TryPos(RunTile t, out Vector2 ground) => Pos.TryGetValue(t, out ground);

        /// <summary>The tile's turn on the ground (degrees, −45..45; 0 = on the grid).</summary>
        public static float Angle(RunTile t) => Ang.TryGetValue(t, out float a) ? a : 0;

        private static readonly Dictionary<Texture, Material> Mats = new Dictionary<Texture, Material>();

        /// <summary>
        /// An iso tile block turned on the ground by <paramref name="degrees"/>: its top face (the sprite's top diamond) mapped onto
        /// the turned square and the side walls facing the viewer (the sprite's left / right wall strips) hung under its front
        /// edges, so the block keeps its thickness at any angle. <paramref name="scale"/>: the square's side in cells. The mesh's
        /// origin is the top-face centre. Vertex colours tint it (<see cref="Tint"/>).
        /// </summary>
        public static MeshRenderer TileMesh(GameObject parent, Sprite sprite, float degrees, float scale, int order, int layer)
        {
            var tex = sprite.texture;
            var r = sprite.textureRect;
            float w = r.width, h = r.height;
            float faceH = w / 1.55f, wallPx = Mathf.Max(0, h - faceH);
            Vector2 UV(float px, float py) => new Vector2((r.x + px) / tex.width, (r.y + py) / tex.height);
            // the sprite's top diamond (pixels, y up from the rect's bottom) and its wall strips
            var tT = UV(w / 2, h); var tL = UV(0, h - faceH / 2); var tR = UV(w, h - faceH / 2); var tB = UV(w / 2, h - faceH);
            var dL = UV(0, h - faceH / 2 - wallPx); var dR = UV(w, h - faceH / 2 - wallPx); var dB = UV(w / 2, h - faceH - wallPx);
            // world: the turned square's corners in ground units, projected (ground +X → (StepX, StepY), +Y → (−StepX, StepY))
            float s = 0.5f * scale, rad = degrees * Mathf.Deg2Rad, cs = Mathf.Cos(rad), sn = Mathf.Sin(rad);
            Vector2 Proj(float gx, float gy) => new Vector2((gx - gy) * Iso.StepX, (gx + gy) * Iso.StepY);
            Vector2 Corner(float gx, float gy) => Proj(gx * cs - gy * sn, gx * sn + gy * cs);
            // corner order B (−,−), R (+,−), T (+,+), L (−,+): the texture corners of the same names
            var g = new[] { new Vector2(-s, -s), new Vector2(s, -s), new Vector2(s, s), new Vector2(-s, s) };
            var cw = new Vector2[4];
            for (int i = 0; i < 4; i++) cw[i] = Corner(g[i].x, g[i].y);
            var tc = new[] { tB, tR, tT, tL };
            float wallW = wallPx * (Iso.TileH * scale / faceH);
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
            {
                int o = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                uvs.Add(ua); uvs.Add(ub); uvs.Add(uc); uvs.Add(ud);
                tris.Add(o); tris.Add(o + 1); tris.Add(o + 2); tris.Add(o); tris.Add(o + 2); tris.Add(o + 3);
            }
            // walls first (the top face draws over their seams): edges whose outward normal faces the viewer (ground −X−Y side)
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                var mid = (g[i] + g[j]) / 2;
                var n = new Vector2(mid.x * cs - mid.y * sn, mid.x * sn + mid.y * cs);
                if (n.x + n.y >= -1e-4f) continue;
                Vector2 a = cw[i], b = cw[j];
                if (a.x > b.x) { var x = a; a = b; b = x; }
                var down = new Vector2(0, -wallW);
                bool left = (a.x + b.x) / 2 < 0;
                if (left) Quad(a, b, b + down, a + down, tL, tB, dB, dL);
                else Quad(a, b, b + down, a + down, tB, tR, dR, dB);
            }
            Quad(cw[0], cw[1], cw[2], cw[3], tc[0], tc[1], tc[2], tc[3]);
            var mesh = new Mesh { name = "TrailTile" };
            mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
            var cols = new Color[verts.Count];
            for (int i = 0; i < cols.Length; i++) cols[i] = Color.white;
            mesh.colors = cols;
            var go = new GameObject("Block") { layer = layer };
            go.transform.SetParent(parent.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            if (!Mats.TryGetValue(tex, out var mat) || mat == null)
            {
                mat = new Material(Shader.Find("Sprites/Default")) { mainTexture = tex };
                Mats[tex] = mat;
            }
            mr.sharedMaterial = mat;
            mr.sortingOrder = order;
            return mr;
        }

        /// <summary>
        /// A flat iso sprite (a tile's kind plate, a branch highlight) turned on the ground with its tile: the screen-space affine
        /// P·R(<paramref name="degrees"/>)·P⁻¹ (P: the iso projection) × <paramref name="scale"/>, split into rotate · scale ·
        /// rotate on three nested transforms so it stays a plain SpriteRenderer (colour tints keep working).
        /// </summary>
        public static SpriteRenderer TurnedSprite(GameObject parent, string name, Sprite sprite, float degrees, float scale, int order, int layer)
        {
            float rad = degrees * Mathf.Deg2Rad, c = Mathf.Cos(rad), s = Mathf.Sin(rad);
            float px = Iso.StepX, py = Iso.StepY;
            // P = [[px, −px], [py, py]], P⁻¹ = 1/(2 px py) [[py, px], [−py, px]]; A = P R P⁻¹
            float r00 = c, r01 = -s, r10 = s, r11 = c;
            float m00 = px * r00 - px * r10, m01 = px * r01 - px * r11, m10 = py * r00 + py * r10, m11 = py * r01 + py * r11;
            float k = 1f / (2 * px * py);
            float a = k * (m00 * py - m01 * py) * scale, b = k * (m00 * px + m01 * px) * scale;
            float cc = k * (m10 * py - m11 * py) * scale, d = k * (m10 * px + m11 * px) * scale;
            // 2 × 2 SVD: A = R(phi) · diag(s1, s2) · R(theta)
            float E = (a + d) / 2, F = (a - d) / 2, G = (cc + b) / 2, H = (cc - b) / 2;
            float Q = Mathf.Sqrt(E * E + H * H), Rr = Mathf.Sqrt(F * F + G * G);
            float s1 = Q + Rr, s2 = Q - Rr;
            float a1 = Mathf.Atan2(G, F), a2 = Mathf.Atan2(H, E);
            float theta = (a2 - a1) / 2, phi = (a2 + a1) / 2;
            var outer = new GameObject(name) { layer = layer };
            outer.transform.SetParent(parent.transform, false);
            outer.transform.localRotation = Quaternion.Euler(0, 0, phi * Mathf.Rad2Deg);
            var mid = new GameObject("Scale") { layer = layer };
            mid.transform.SetParent(outer.transform, false);
            mid.transform.localScale = new Vector3(s1, s2, 1);
            var inner = new GameObject("Plate") { layer = layer };
            inner.transform.SetParent(mid.transform, false);
            inner.transform.localRotation = Quaternion.Euler(0, 0, theta * Mathf.Rad2Deg);
            var sr = inner.AddComponent<SpriteRenderer>();
            sr.sprite = sprite; sr.sortingOrder = order;
            return sr;
        }

        /// <summary>Tints a <see cref="TileMesh"/> (vertex colours).</summary>
        public static void Tint(MeshRenderer mr, Color c)
        {
            var mf = mr != null ? mr.GetComponent<MeshFilter>() : null;
            if (mf == null || mf.sharedMesh == null) return;
            var cols = new Color[mf.sharedMesh.vertexCount];
            for (int i = 0; i < cols.Length; i++) cols[i] = c;
            mf.sharedMesh.colors = cols;
        }
    }
}
