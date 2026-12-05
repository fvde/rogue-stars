using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace RogueStars.Client.World.Terrain
{
    /// <summary>
    /// The 3D board's ground for the map on screen (<see cref="PlanetSurfaceGen"/>): generated on a worker thread when the board
    /// opens (owner 2026-12-03: deterministic from the map, made at run start), turned into meshes when ready, kept for the run.
    /// The shared terrain material and its detail texture (baked at build time; generated in the editor when missing).
    /// </summary>
    public sealed class PlanetGround
    {
        public readonly string Key;
        public readonly PlanetSurfaceSpec Spec;
        private Task<PlanetSurfaceGen.Result> _task;
        public PlanetSurfaceGen.Result Result { get; private set; }
        public Mesh[] Meshes { get; private set; }
        public float Seconds { get; private set; }

        public PlanetGround(string key, PlanetSurfaceSpec spec, List<Vector2> tiles, int seed, float inner, float horizon, bool sync, float back = float.MaxValue, float wrap = 0)
        {
            Key = key; Spec = spec;
            var t0 = System.Diagnostics.Stopwatch.StartNew();
            System.Func<PlanetSurfaceGen.Result> work = () => { var r = PlanetSurfaceGen.Generate(spec, tiles, seed, inner, horizon, back, wrap); Seconds = (float)t0.Elapsed.TotalSeconds; return r; };
            if (sync) Result = work(); else _task = Task.Run(work);
        }

        /// <summary>True once the meshes exist (call on the main thread; builds them the frame the worker finishes).</summary>
        public bool Ready()
        {
            if (Meshes != null) return true;
            if (Result == null)
            {
                if (_task == null || !_task.IsCompleted) return false;
                if (_task.IsFaulted) { Debug.LogException(_task.Exception); _task = null; return false; }
                Result = _task.Result;
            }
            // merged into few meshes (draw calls on a phone): chunks in order until a mesh holds ~60k vertices
            var list = new List<Mesh>();
            var batch = new List<PlanetSurfaceGen.ChunkData>(); int verts = 0;
            void Flush() { if (batch.Count == 0) return; list.Add(PlanetSurfaceGen.ToMesh(PlanetSurfaceGen.Merge(batch), "ground_" + list.Count)); batch.Clear(); verts = 0; }
            foreach (var c in Result.Chunks)
            {
                if (verts + c.Vertices.Length > 60000) Flush();
                batch.Add(c); verts += c.Vertices.Length;
            }
            Flush();
            Meshes = list.ToArray();
            return true;
        }

        public void Dispose()
        {
            if (Meshes == null) return;
            foreach (var m in Meshes) if (m != null) { if (Application.isPlaying) Object.Destroy(m); else Object.DestroyImmediate(m); }
            Meshes = null;
        }
    }

    public static class PlanetSurfaces
    {
        private static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
        private static Shader _shader;
        private static Texture2D _detail;

        /// <summary>The terrain material of a biome with a 3D ground (null: the plain sphere).</summary>
        public static Material Material(string biome)
        {
            if (string.IsNullOrEmpty(biome) || PlanetSurfaceSpec.For(biome) == null) return null;
            if (Mats.TryGetValue(biome, out var m) && m != null) return m;
            if (_shader == null) _shader = Resources.Load<Shader>("Planet/PlanetTerrain");
            if (_shader == null) return null;
            if (_detail == null) _detail = Resources.Load<Texture2D>("Art/Planet/surface_detail");
#if UNITY_EDITOR
            if (_detail == null) _detail = PlanetSurfaceGen.Detail();
#endif
            m = new Material(_shader) { name = "terrain_" + biome };
            if (_detail != null) m.mainTexture = _detail;
            if (PlanetSurfaceSpec.For(biome).Floating) m.SetFloat("_FacetWalls", 1); // walls are cliffs, never smeared sea
            var set = PlanetSurfaceSpec.For(biome).Scenery;
            if (set != null)
            {
                // the biome's ground textures (Art/Lava3D tex_*: repeating, mip-mapped)
                void Tex(string prop, string id) { if (id != null) { var t = Resources.Load<Texture2D>(set.Folder + id); if (t != null) m.SetTexture(prop, t); } }
                m.SetColor("_GlowColor", set.GlowColor); // the hazard liquid's own light, baked beyond the point lights
                Tex("_Basalt", set.Basalt); Tex("_AshTex", set.AshTex); Tex("_CliffTex", set.Cliff); Tex("_CrustTex", set.Crust); Tex("_LavaTex", set.LavaTex); Tex("_PathTex", set.PathTex); Tex("_ZoneTex", set.ZoneTex);
            }
            return Mats[biome] = m;
        }
    }
}
