using System.Collections.Generic;
using UnityEngine;

namespace RogueStars.Client.World.Terrain
{
    /// <summary>
    /// The baked ground strips (PlanetSurfaceBake writes the chunks to Resources at build time) and their terrain material per biome.
    /// A biome without one keeps the plain sphere. In the editor a missing bake is generated on the spot (tests, captures).
    /// </summary>
    public static class PlanetSurfaces
    {
        public sealed class Surface
        {
            public PlanetSurfaceSpec Spec;
            public Mesh[] Chunks;
            public Material Material;
        }

        private static readonly Dictionary<string, Surface> Cache = new Dictionary<string, Surface>();
        private static Shader _shader;
        private static Texture2D _detail;

        public static Surface For(string biome)
        {
            if (string.IsNullOrEmpty(biome)) return null;
            if (Cache.TryGetValue(biome, out var hit)) return hit;
            PlanetSurfaceSpec spec = null;
            foreach (var s in PlanetSurfaceSpec.All) if (s.Biome == biome) spec = s;
            if (spec == null) return Cache[biome] = null;
            if (_shader == null) _shader = Resources.Load<Shader>("Planet/PlanetTerrain");
            if (_shader == null) return Cache[biome] = null;
            int n = PlanetSurfaceGen.ChunkCount(spec);
            var chunks = new Mesh[n];
            for (int i = 0; i < n; i++)
            {
                chunks[i] = Resources.Load<Mesh>(PlanetSurfaceSpec.Key(biome, i));
#if UNITY_EDITOR
                if (chunks[i] == null) chunks[i] = PlanetSurfaceGen.ToMesh(PlanetSurfaceGen.Generate(spec, i), "surface_" + biome + "_" + i);
#endif
                if (chunks[i] == null) return Cache[biome] = null;
                chunks[i].bounds = new Bounds(Vector3.zero, Vector3.one * 100000);
            }
            if (_detail == null) _detail = Resources.Load<Texture2D>("Art/Planet/surface_detail");
#if UNITY_EDITOR
            if (_detail == null) _detail = PlanetSurfaceGen.Detail();
#endif
            var mat = new Material(_shader) { name = "terrain_" + biome };
            if (_detail != null) mat.mainTexture = _detail;
            return Cache[biome] = new Surface { Spec = spec, Chunks = chunks, Material = mat };
        }
    }
}
