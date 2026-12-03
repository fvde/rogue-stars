using System.Collections.Generic;
using UnityEngine;

namespace RogueStars.Client.World.Terrain
{
    /// <summary>
    /// The baked planet surfaces (PlanetSurfaceBake writes them to Resources at build time) and their terrain material per biome.
    /// A biome without one keeps the plain sphere. In the editor a missing bake is generated on the spot (tests, captures).
    /// </summary>
    public static class PlanetSurfaces
    {
        private static readonly Dictionary<string, (Mesh mesh, Material material)> Cache = new Dictionary<string, (Mesh, Material)>();
        private static Shader _shader;
        private static Texture2D _detail;

        public static (Mesh mesh, Material material) For(string biome)
        {
            if (string.IsNullOrEmpty(biome)) return (null, null);
            if (Cache.TryGetValue(biome, out var hit) && hit.mesh != null) return hit;
            PlanetSurfaceSpec spec = null;
            foreach (var s in PlanetSurfaceSpec.All) if (s.Biome == biome) spec = s;
            if (spec == null) return Cache[biome] = (null, null);
            var mesh = Resources.Load<Mesh>(PlanetSurfaceSpec.Key(biome));
#if UNITY_EDITOR
            if (mesh == null) mesh = PlanetSurfaceGen.ToMesh(PlanetSurfaceGen.Generate(spec), "surface_" + biome);
#endif
            if (mesh == null) return Cache[biome] = (null, null);
            if (_shader == null) _shader = Resources.Load<Shader>("Planet/PlanetTerrain");
            if (_shader == null) return Cache[biome] = (null, null);
            if (_detail == null) _detail = Resources.Load<Texture2D>("Art/Planet/surface_detail");
#if UNITY_EDITOR
            if (_detail == null) _detail = PlanetSurfaceGen.Detail();
#endif
            var mat = new Material(_shader) { name = "terrain_" + biome };
            if (_detail != null) mat.mainTexture = _detail;
            mat.mainTextureScale = Vector2.one * 0.5f;
            return Cache[biome] = (mesh, mat);
        }
    }
}
