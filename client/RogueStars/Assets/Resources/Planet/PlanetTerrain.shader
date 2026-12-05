// The 3D run board's ground (PlanetSurfaceGen, made per map): chunks in surface coordinates (x = across the equator t, y = up h,
// z = along it s) wrapped onto the planet of radius _PlanetR. Painted with the biome's textures by the baked masks (colour: R lava,
// G cliff, B crust; uv1: occlusion, lava glow; uv2.x: the path's bed). REAL lighting (owner 2026-12-03): the moving sun with its
// shadow map (ForwardBase), the lava pools' and volcanoes' point lights (ForwardAdd), and the ground casts shadows itself
// (ShadowCaster, bent the same way). Lives in Resources so player builds keep it.
Shader "RogueStars/PlanetTerrain"
{
    Properties
    {
        _MainTex ("Variation noise (grey)", 2D) = "grey" {}
        _Basalt ("Basalt", 2D) = "grey" {}
        _AshTex ("Ash", 2D) = "grey" {}
        _CliffTex ("Cliff", 2D) = "grey" {}
        _CrustTex ("Crust", 2D) = "grey" {}
        _LavaTex ("Lava", 2D) = "white" {}
        _PathTex ("Path", 2D) = "grey" {}
        _ZoneTex ("Zone ground (obsidian, wet mud …)", 2D) = "grey" {}
        _Tiles ("Tile sizes: basalt, ash, cliff, crust", Vector) = (6, 8, 5, 5)
        _Tiles2 ("Tile sizes: lava, path", Vector) = (7, 2.7, 0, 0)
        _PlanetR ("Planet radius", Float) = 100
        _AmbientColor ("Ambient", Color) = (0.36, 0.22, 0.30, 1)
        _GlowColor ("Lava light (baked, beyond the point lights)", Color) = (1.0, 0.42, 0.10, 1)
        _Haze ("Distance haze", Color) = (0.30, 0.16, 0.22, 1)
        _HazeFar ("Haze distance", Float) = 160
        _FacetWalls ("Steep facets are cliffs (floating biomes)", Float) = 0
    }
    CGINCLUDE
    #include "UnityCG.cginc"
    #include "AutoLight.cginc"
    #include "Lighting.cginc"
    sampler2D _MainTex, _Basalt, _AshTex, _CliffTex, _CrustTex, _LavaTex, _PathTex, _ZoneTex;
    float4 _Tiles, _Tiles2;
    float _PlanetR, _HazeFar, _FacetWalls;
    fixed4 _AmbientColor, _GlowColor, _Haze;
    float _RsNight; // 0 day .. 1 night (WorldBoard's sun cycle; a global, never a material property)
    float3 Ambient() { return _AmbientColor.rgb * lerp(float3(1, 1, 1), float3(0.32, 0.4, 0.75), _RsNight); }
    struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv2 : TEXCOORD1; float2 uv3 : TEXCOORD2; float2 uv4 : TEXCOORD3; fixed4 color : COLOR; };

    // the strip point (t, h, s) on the planet and its normal, object space
    void Bend(float3 sp, float3 stripNormal, out float4 pos, out float3 normal)
    {
        float t = sp.x, h = sp.y, s = sp.z;
        float lon = s / _PlanetR, lat = clamp(t / _PlanetR, -1.45, 1.45);
        float sl = sin(lon), cl = cos(lon), sa = sin(lat), ca = cos(lat);
        float3 dir = float3(ca * sl, sa, ca * cl);
        float3 eLon = float3(cl, 0, -sl);
        float3 eLat = float3(-sa * sl, ca, -sa * cl);
        pos = float4(dir * (_PlanetR + h), 1);
        normal = normalize(stripNormal.x * eLat + stripNormal.y * dir + stripNormal.z * eLon);
    }

    // the ground's colour at a strip point (the masks pick the textures)
    // mask.a: the zone's second-texture share (ash, moss, sand); tone: the zone's (0 dark and cool .. 0.5 as painted .. 1 light and warm)
    // paint (uv4.y): 0 the ground; 1 a pipe's steel, 2 its painted flange (floating biomes' pipework, owner 2026-12-05)
    float3 Albedo(float3 sp, float3 stripN, fixed4 mask, float bed, float tone, float zone, float paint, out float lavaAmount, out float3 lavaCol)
    {
        float2 g = float2(sp.z, sp.x);
        // floating: the plating and the deck's grating run square with the tiles' grid (45° in the strip)
        g = lerp(g, float2(sp.z + sp.x, sp.z - sp.x) * 0.70710678, _FacetWalls);
        float3 n = normalize(stripN);
        // floating biomes (owner 2026-12-05): a block's or the deck's wall is one quad from the sea to the top, so the baked
        // masks smear down it; the facet's own steepness makes it a cliff instead
        float3 fn = normalize(cross(ddy(sp), ddx(sp)));
        float wall = _FacetWalls * saturate((0.75 - abs(fn.y)) * 4);
        mask.g = max(mask.g, wall); mask.r *= 1 - wall; bed *= 1 - wall;
        float var1 = tex2D(_MainTex, g / 23.0).r, var2 = tex2D(_MainTex, g / 61.0 + 0.37).r;
        // the zone decides the mix (owner 2026-12-04: varied ground per zone), broken up by noise, the second texture on the flats
        float share = saturate(mask.a * 1.4 - 0.2 + (var1 * 0.6 + var2 * 0.4 - 0.5) * 0.9) * saturate((n.y - 0.7) * 4.0);
        float3 col = lerp(tex2D(_Basalt, g / _Tiles.x).rgb, tex2D(_AshTex, g / _Tiles.y).rgb, share);
        col = lerp(col, tex2D(_CrustTex, g / _Tiles.w).rgb, saturate(mask.b * 1.3));
        col = lerp(col, tex2D(_ZoneTex, g / _Tiles.x).rgb, saturate(zone * 1.3 - 0.15 + (var1 - 0.5) * 0.4)); // the zone's own ground (obsidian, wet mud)
        float3 an = abs(n);
        float wx = an.x / max(1e-4, an.x + an.z);
        float3 cliff = lerp(tex2D(_CliffTex, float2(sp.z, sp.y) / _Tiles.z).rgb, tex2D(_CliffTex, float2(sp.x, sp.y) / _Tiles.z).rgb, wx);
        // a flat wall (floating) is painted along its own run, whatever its heading (islands sit at 45° to the strip)
        float2 run = normalize(float2(-fn.z, fn.x) + float2(1e-5, 0));
        cliff = lerp(cliff, tex2D(_CliffTex, float2(dot(float2(sp.x, sp.z), run), sp.y) / _Tiles.z).rgb, wall);
        col = lerp(col, cliff, saturate(mask.g * 1.4));
        col = lerp(col, tex2D(_PathTex, g / _Tiles2.y).rgb, saturate(bed * 1.2));
        col *= 0.85 + 0.3 * var2;
        if (paint > 0.5)
        {
            float3 steel = float3(0.5, 0.52, 0.58) * (0.9 + 0.2 * var1), band = float3(0.92, 0.42, 0.12);
            col = paint < 1.5 ? steel : band;
            mask.r = 0;
        }
        float3 dark = float3(0.4, 0.4, 0.55), light = float3(1.45, 1.3, 1.08);
        col *= tone < 0.5 ? lerp(dark, float3(1, 1, 1), tone * 2) : lerp(float3(1, 1, 1), light, tone * 2 - 1);
        float2 flow = float2(_Time.y * 0.03, _Time.y * 0.017);
        lavaCol = max(tex2D(_LavaTex, g / _Tiles2.x + flow).rgb, tex2D(_LavaTex, g / (_Tiles2.x * 1.7) - flow * 0.6).rgb * 0.9) * (0.9 + 0.1 * sin(_Time.y * 1.6 + var1 * 9));
        lavaAmount = saturate(mask.r);
        return col;
    }
    ENDCG

    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Cull Back
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            struct v2f { float4 pos : SV_POSITION; float3 sp : TEXCOORD0; float3 sn : TEXCOORD1; fixed4 mask : COLOR; float4 light : TEXCOORD2; float3 wpos : TEXCOORD3; float3 wn : TEXCOORD4; float3 dist : TEXCOORD5; SHADOW_COORDS(6) };
            v2f vert (appdata v)
            {
                v2f o;
                float4 pos; float3 nrm;
                Bend(v.vertex.xyz, v.normal, pos, nrm);
                o.sp = v.vertex.xyz; o.sn = v.normal;
                v.vertex = pos; // the shadow macros read v.vertex
                o.pos = UnityObjectToClipPos(pos);
                o.wpos = mul(unity_ObjectToWorld, pos).xyz;
                o.wn = UnityObjectToWorldNormal(nrm);
                o.mask = v.color;
                o.light = float4(v.uv2.x, v.uv2.y, v.uv3.x, v.uv3.y); // occlusion, glow, bed, the zone's tone
                o.dist = float3(length(UnityObjectToViewPos(pos)), v.uv4.x, v.uv4.y); // the view distance, the zone ground's share, the paint
                TRANSFER_SHADOW(o)
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                float lava; float3 lavaCol;
                float3 col = Albedo(i.sp, i.sn, i.mask, i.light.z, i.light.w, i.dist.y, i.dist.z, lava, lavaCol);
                float3 n = normalize(i.wn);
                UNITY_LIGHT_ATTENUATION(atten, i, i.wpos);
                float sun = saturate(dot(n, normalize(_WorldSpaceLightPos0.xyz))) * atten;
                float up = saturate(normalize(i.sn).y);
                float3 c = col * (Ambient() * (0.6 + 0.4 * up) * i.light.x + _LightColor0.rgb * sun);
                c += col * _GlowColor.rgb * i.light.y * (0.8 + 0.6 * _RsNight); // the lava's own light shows more at night
                c = lerp(c, lavaCol * 1.1, lava);
                // the liquid's shore (owner 2026-12-04): a bright rim where it meets the ground, rippling
                float rim = saturate(lava * (1 - lava) * 4) * (0.75 + 0.25 * sin(_Time.y * 2.3 + i.sp.z * 1.7 + i.sp.x * 1.3));
                c += lavaCol * rim * 0.7;
                c = lerp(c, _Haze.rgb, saturate(i.dist.x / _HazeFar) * 0.6);
                return fixed4(c, 1);
            }
            ENDCG
        }
        Pass
        {
            Tags { "LightMode"="ForwardAdd" }
            Blend One One
            ZWrite Off
            Cull Back
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdadd_fullshadows
            struct v2f { float4 pos : SV_POSITION; float3 sp : TEXCOORD0; float3 sn : TEXCOORD1; fixed4 mask : COLOR; float3 bed : TEXCOORD2; float3 wpos : TEXCOORD3; float3 wn : TEXCOORD4; float2 dist : TEXCOORD5; SHADOW_COORDS(6) };
            v2f vert (appdata v)
            {
                v2f o;
                float4 pos; float3 nrm;
                Bend(v.vertex.xyz, v.normal, pos, nrm);
                o.sp = v.vertex.xyz; o.sn = v.normal;
                v.vertex = pos;
                o.pos = UnityObjectToClipPos(pos);
                o.wpos = mul(unity_ObjectToWorld, pos).xyz;
                o.wn = UnityObjectToWorldNormal(nrm);
                o.mask = v.color;
                o.bed = float3(v.uv3, v.uv4.x); // the path's bed, the zone's tone, the zone ground's share
                o.dist = float2(length(UnityObjectToViewPos(pos)), v.uv4.y);
                TRANSFER_SHADOW(o)
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                float lava; float3 lavaCol;
                float3 col = Albedo(i.sp, i.sn, i.mask, i.bed.x, i.bed.y, i.bed.z, i.dist.y, lava, lavaCol);
                float3 n = normalize(i.wn);
                float3 l = normalize(_WorldSpaceLightPos0.xyz - i.wpos * _WorldSpaceLightPos0.w);
                UNITY_LIGHT_ATTENUATION(atten, i, i.wpos);
                float3 c = col * _LightColor0.rgb * saturate(dot(n, l) * 0.8 + 0.2) * atten * (1 - lava);
                return fixed4(c * (1 - saturate(i.dist.x / _HazeFar) * 0.6), 1);
            }
            ENDCG
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            Cull Back
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_shadowcaster
            struct v2f { V2F_SHADOW_CASTER; };
            v2f vert (appdata v)
            {
                v2f o;
                float4 pos; float3 nrm;
                Bend(v.vertex.xyz, v.normal, pos, nrm);
                v.vertex = pos; v.normal = nrm;
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }
            float4 frag (v2f i) : SV_Target { SHADOW_CASTER_FRAGMENT(i) }
            ENDCG
        }
    }
}
