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

        /// <summary>
        /// Recomputes the curve of every natural tile of <paramref name="tiles"/> (call when the board is built). The path is cut
        /// into stretches at forks, joins and jumps (those tiles stay on their cells); each stretch's polyline through its cells
        /// is rounded (Chaikin corner cutting, ends fixed) and its tiles are spaced evenly along it, so neighbours keep one
        /// distance on straights and in bends alike (bends run a touch shorter). Each tile turns to the curve's tangent.
        /// </summary>
        public static void Prepare(IList<RunTile> tiles, bool shaped = false)
        {
            Pos.Clear(); Ang.Clear(); Gap.Clear();
            if (tiles == null) return;
            if (shaped)
            {
                // a fixed or loop board (RunTrack): the rules already put every natural tile on its curve, one unit apart, and
                // turned it along the curve (Dir: compass degrees in ground space, 0 = +Y)
                foreach (var t in tiles)
                {
                    if (t.Look != 1 || t.Segment < 0) continue;
                    Pos[t] = new Vector2((float)t.PosX, (float)t.PosY);
                    Ang[t] = Mathf.Repeat(90f - (float)t.Dir + 45f, 90f) - 45f; // a square looks the same every 90°: −45..45
                }
                return;
            }
            var prev = new Dictionary<int, int>();
            var preds = new Dictionary<int, int>();
            foreach (var t in tiles)
                for (int i = 0; i < t.Next.Count; i++)
                {
                    int n = t.Next[i];
                    preds[n] = preds.TryGetValue(n, out int k) ? k + 1 : 1;
                    if (!prev.ContainsKey(n) || i == 0) prev[n] = t.Id;
                }
            Vector2 Cell(RunTile t) => new Vector2(RunBoard.CellX(t), RunBoard.CellY(t));
            RunTile Prev(RunTile t) => t != null && prev.TryGetValue(t.Id, out int p) && p >= 0 && p < tiles.Count ? tiles[p] : null;
            RunTile Next(RunTile t) => t != null && t.Next.Count > 0 && t.Next[0] >= 0 && t.Next[0] < tiles.Count ? tiles[t.Next[0]] : null;
            bool Natural(RunTile t) => t != null && t.Look == 1 && t.Segment >= 0;
            // a stretch runs through tiles with one way in and one way out; forks, joins and jumps end it
            bool Inner(RunTile t) => Natural(t) && t.Next.Count == 1 && (preds.TryGetValue(t.Id, out int k) ? k : 0) == 1 && !t.Jump;
            var done = new HashSet<int>();
            foreach (var t in tiles)
            {
                if (!Inner(t) || done.Contains(t.Id)) continue;
                var p0 = Prev(t);
                if (p0 != null && Inner(p0) && !t.Jump) continue; // not the stretch's first inner tile
                var run = new List<RunTile>();
                var cur = t;
                while (cur != null && Inner(cur) && !done.Contains(cur.Id)) { run.Add(cur); done.Add(cur.Id); var n = Next(cur); if (n == null || n.Jump) break; cur = n; }
                var end = Next(run[run.Count - 1]);
                if (end != null && end.Jump) end = null;
                // the polyline: the anchor before, the stretch's cells, the anchor after
                var pts = new List<Vector2>();
                if (p0 != null) pts.Add(Cell(p0));
                foreach (var r in run) pts.Add(Cell(r));
                if (end != null) pts.Add(Cell(end));
                var curve = Chaikin(pts, 3);
                int first = p0 != null ? 1 : 0;
                int count = run.Count + first + (end != null ? 1 : 0);
                var placed = Resample(curve, count);
                for (int i = 0; i < run.Count; i++) Pos[run[i]] = placed[i + first];
            }
            // anchors and everything else natural: on their cells
            foreach (var t in tiles) if (Natural(t) && !Pos.ContainsKey(t)) Pos[t] = Cell(t);
            Vector2 Place(RunTile t) => t != null && Pos.TryGetValue(t, out var q) ? q : t != null ? Cell(t) : Vector2.zero;
            foreach (var t in tiles)
            {
                if (!Natural(t)) continue;
                var a = Prev(t); var b = Next(t);
                var tan = (b != null ? Place(b) : Place(t)) - (a != null ? Place(a) : Place(t));
                float deg = tan.sqrMagnitude < 1e-6f ? 0 : Mathf.Atan2(tan.y, tan.x) * Mathf.Rad2Deg;
                Ang[t] = Mathf.Repeat(deg + 45, 90) - 45; // a square looks the same every 90°: −45..45
            }
        }

        /// <summary>Chaikin corner cutting, <paramref name="passes"/> times, keeping both end points (rounds every corner).</summary>
        private static List<Vector2> Chaikin(List<Vector2> pts, int passes)
        {
            var cur = pts;
            for (int p = 0; p < passes && cur.Count > 2; p++)
            {
                var nxt = new List<Vector2> { cur[0] };
                for (int i = 0; i < cur.Count - 1; i++)
                {
                    nxt.Add(Vector2.Lerp(cur[i], cur[i + 1], 0.25f));
                    nxt.Add(Vector2.Lerp(cur[i], cur[i + 1], 0.75f));
                }
                nxt.Add(cur[cur.Count - 1]);
                cur = nxt;
            }
            return cur;
        }

        /// <summary><paramref name="count"/> points evenly spaced along the polyline, both ends included.</summary>
        private static List<Vector2> Resample(List<Vector2> line, int count)
        {
            var res = new List<Vector2>();
            if (line.Count == 0 || count <= 0) return res;
            if (count == 1 || line.Count == 1) { res.Add(line[0]); return res; }
            var acc = new float[line.Count];
            for (int i = 1; i < line.Count; i++) acc[i] = acc[i - 1] + Vector2.Distance(line[i - 1], line[i]);
            float total = acc[line.Count - 1];
            int seg = 1;
            for (int k = 0; k < count; k++)
            {
                float want = total * k / (count - 1);
                while (seg < line.Count - 1 && acc[seg] < want) seg++;
                float span = acc[seg] - acc[seg - 1];
                float f = span < 1e-6f ? 0 : (want - acc[seg - 1]) / span;
                res.Add(Vector2.Lerp(line[seg - 1], line[seg], Mathf.Clamp01(f)));
            }
            return res;
        }

        /// <summary>The side of a natural tile's square (cells): one tile size everywhere (owner, 2026-11-30: natural and strict
        /// tiles exactly the same size).</summary>
        public static float Size(RunTile t, float max) => max;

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
