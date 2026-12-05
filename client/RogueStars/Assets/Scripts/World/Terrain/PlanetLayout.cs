using System;
using System.Collections.Generic;
using UnityEngine;

namespace RogueStars.Client.World.Terrain
{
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
        public float Seed;
        public Vector2 Top => new Vector2(S, T) + Lean * Radius * 0.3f;
    }

    /// <summary>Where a group grows in its zone: scattered, along the fluid's shore, filling the zone, along a plateau's rim, round the landmark's foot, round a clearing's edge, once in the zone's middle.</summary>
    public enum ClusterRole { Scatter, Shore, Fill, Crest, Foot, Rim, Centre }

    /// <summary>
    /// A logical group of scenery (owner: "tree near a lake, rock near a volcano"): an anchor piece and its companions in a ring
    /// round it, grown in the zones it belongs to where it fits (distance to the path, liquid near, slope).
    /// </summary>
    public sealed class SceneCluster
    {
        public string Name;
        /// <summary>The zone types (ids, <see cref="ZoneType"/>) it grows in.</summary>
        public string[] Zones;
        public float Weight = 1;
        /// <summary>(distance to the path, liquid near, slope) → may it grow here.</summary>
        public Func<float, float, float, bool> Fits = (d, wet, slope) => true;
        /// <summary>The gentle dressing right beside the path (low pieces only).</summary>
        public bool Edge;
        /// <summary>Where in its zone it grows: scattered, along the lake's shore, filling the zone's mass (a forest), along the ridge's crest, round the landmark's foot.</summary>
        public ClusterRole Role = ClusterRole.Scatter;
        /// <summary>Shore / crest / fill: the distance between neighbours; scatter: how many per zone.</summary>
        public float Spacing = 4;
        /// <summary>Its anchor pieces carry a light.</summary>
        public bool Lit;
        /// <summary>The members: scenery group, how many (the first member's first piece is the anchor), the ring's radius round the anchor.</summary>
        public List<(string Group, int Min, int Max, float Ring)> Members = new List<(string, int, int, float)>();

        public static SceneCluster Of(string name, string[] zones, float weight, Func<float, float, float, bool> fits, params (string, int, int, float)[] members)
            => Of(name, ClusterRole.Scatter, 4, zones, weight, fits, members);

        public static SceneCluster Of(string name, ClusterRole role, float spacing, string[] zones, float weight, Func<float, float, float, bool> fits, params (string, int, int, float)[] members)
        {
            var c = new SceneCluster { Name = name, Zones = zones, Weight = weight, Role = role, Spacing = spacing };
            if (fits != null) c.Fits = fits;
            c.Members.AddRange(members);
            return c;
        }

        public SceneCluster Lighted() { Lit = true; return this; }
    }

    public enum SpotKind { Bubbles, Vapour, Lamp, Plume }

    /// <summary>A living spot of a zone: bubbles popping on a fluid, steam or mist over it, a light on its shore.</summary>
    public struct AreaSpot { public SpotKind Kind; public float S, T, Size; }
}
