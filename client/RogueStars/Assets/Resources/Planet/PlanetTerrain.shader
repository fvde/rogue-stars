// The 3D run board's ground (PlanetSurfaceGen, made per map): chunks in surface coordinates (x = across the equator t, y = up h,
// z = along it s) wrapped here onto the planet of radius _PlanetR. Painted with the biome's textures (the lava pack: basalt, ash on
// the flats, crust, cliff rock on the walls sampled from the side, the cobbled path bed, flowing lava) by the baked masks
// (colour: R lava, G cliff, B crust, A cast shadow; uv1: occlusion, lava glow; uv2.x: the path's bed). Lit in the local frame
// (_SunStrip) with the baked light. Lives in Resources so player builds keep it.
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
        _Tiles ("Tile sizes: basalt, ash, cliff, crust", Vector) = (6, 8, 5, 5)
        _Tiles2 ("Tile sizes: lava, path", Vector) = (7, 2.7, 0, 0)
        _PlanetR ("Planet radius", Float) = 100
        _SunStrip ("Sun (strip frame: across, up, along)", Vector) = (-0.8, 0.45, 0.25, 0)
        _SunColor ("Sun", Color) = (1.0, 0.86, 0.70, 1)
        _AmbientColor ("Ambient", Color) = (0.42, 0.26, 0.32, 1)
        _GlowColor ("Lava light", Color) = (1.0, 0.42, 0.10, 1)
        _Haze ("Distance haze", Color) = (0.30, 0.16, 0.22, 1)
        _HazeFar ("Haze distance", Float) = 160
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        Cull Back
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex, _Basalt, _AshTex, _CliffTex, _CrustTex, _LavaTex, _PathTex;
            float4 _Tiles, _Tiles2, _SunStrip;
            float _PlanetR, _HazeFar;
            fixed4 _SunColor, _AmbientColor, _GlowColor, _Haze;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv2 : TEXCOORD1; float2 uv3 : TEXCOORD2; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float3 sp : TEXCOORD0; float3 n : TEXCOORD1; fixed4 mask : COLOR; float4 light : TEXCOORD2; float dist : TEXCOORD3; };
            v2f vert (appdata v)
            {
                v2f o;
                float t = v.vertex.x, h = v.vertex.y, s = v.vertex.z;
                float lon = s / _PlanetR, lat = clamp(t / _PlanetR, -1.45, 1.45);
                float3 dir = float3(cos(lat) * sin(lon), sin(lat), cos(lat) * cos(lon));
                float4 pos = float4(dir * (_PlanetR + h), 1);
                o.pos = UnityObjectToClipPos(pos);
                o.sp = v.vertex.xyz;
                o.n = v.normal;
                o.mask = v.color;
                o.light = float4(v.color.a, v.uv2.x, v.uv2.y, v.uv3.x); // shadow, occlusion, glow, bed
                o.dist = length(UnityObjectToViewPos(pos));
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                float2 g = float2(i.sp.z, i.sp.x); // the ground's plane: s, t
                float3 n = normalize(i.n);
                float var1 = tex2D(_MainTex, g / 23.0).r, var2 = tex2D(_MainTex, g / 61.0 + 0.37).r;
                float3 basalt = tex2D(_Basalt, g / _Tiles.x).rgb;
                float3 ash = tex2D(_AshTex, g / _Tiles.y).rgb;
                float flat = saturate((n.y - 0.85) * 6.0);
                float3 col = lerp(basalt, ash, smoothstep(0.52, 0.7, var1 * 0.6 + var2 * 0.4) * flat);
                col = lerp(col, tex2D(_CrustTex, g / _Tiles.w).rgb, saturate(i.mask.b * 1.3));
                // the walls: the cliff texture seen from the side (s / h or t / h by the wall's facing), no stretching
                float3 an = abs(n);
                float wx = an.x / max(1e-4, an.x + an.z);
                float3 cliff = lerp(tex2D(_CliffTex, float2(i.sp.z, i.sp.y) / _Tiles.z).rgb, tex2D(_CliffTex, float2(i.sp.x, i.sp.y) / _Tiles.z).rgb, wx);
                col = lerp(col, cliff, saturate(i.mask.g * 1.4));
                col = lerp(col, tex2D(_PathTex, g / _Tiles2.y).rgb, saturate(i.light.w * 1.2));
                col *= 0.85 + 0.3 * var2; // big soft patches
                float sun = saturate(dot(n, normalize(_SunStrip.xyz))) * i.light.x;
                float3 c = col * (_AmbientColor.rgb * (0.6 + 0.4 * n.y) * i.light.y + _SunColor.rgb * sun * 1.25);
                c += col * _GlowColor.rgb * i.light.z * 1.5 + _GlowColor.rgb * i.light.z * 0.05;
                // molten lava: two layers flowing against each other, glowing
                float2 flow = float2(_Time.y * 0.03, _Time.y * 0.017);
                float3 lava = max(tex2D(_LavaTex, g / _Tiles2.x + flow).rgb, tex2D(_LavaTex, g / (_Tiles2.x * 1.7) - flow * 0.6).rgb * 0.9);
                float pulse = 0.9 + 0.1 * sin(_Time.y * 1.6 + var1 * 9);
                c = lerp(c, lava * 1.1 * pulse, saturate(i.mask.r));
                c = lerp(c, _Haze.rgb, saturate(i.dist / _HazeFar) * 0.6);
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
