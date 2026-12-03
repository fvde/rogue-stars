// The 3D run board's ground (PlanetSurfaceGen, made per map): chunks in surface coordinates (x = across the equator t, y = up h,
// z = along it s) wrapped here onto the planet of radius _PlanetR. Lit in the local frame (_SunStrip: the same sun wherever the
// worm is) with the light baked per vertex: colour.a = cast shadow, uv1 = (ambient occlusion, lava glow). Colour rgb = masks
// (R molten lava, G cliff, B crust). One tiling detail texture. Lives in Resources so player builds keep it.
Shader "RogueStars/PlanetTerrain"
{
    Properties
    {
        _MainTex ("Detail (grey)", 2D) = "grey" {}
        _PlanetR ("Planet radius", Float) = 100
        _SunStrip ("Sun (strip frame: across, up, along)", Vector) = (-0.8, 0.45, 0.25, 0)
        _SunColor ("Sun", Color) = (1.0, 0.86, 0.68, 1)
        _AmbientColor ("Ambient", Color) = (0.30, 0.17, 0.22, 1)
        _Ground ("Basalt", Color) = (0.36, 0.30, 0.29, 1)
        _Cliff ("Cliff", Color) = (0.20, 0.16, 0.17, 1)
        _Crust ("Crust", Color) = (0.50, 0.15, 0.05, 1)
        _Lava ("Lava", Color) = (1.0, 0.42, 0.06, 1)
        _LavaHot ("Lava hot", Color) = (1.0, 0.85, 0.35, 1)
        _GlowColor ("Lava light", Color) = (1.0, 0.38, 0.08, 1)
        _Haze ("Distance haze", Color) = (0.22, 0.12, 0.17, 1)
        _HazeFar ("Haze distance", Float) = 140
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
            sampler2D _MainTex; float4 _MainTex_ST;
            float _PlanetR, _HazeFar; float4 _SunStrip;
            fixed4 _SunColor, _AmbientColor, _Ground, _Cliff, _Crust, _Lava, _LavaHot, _GlowColor, _Haze;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 n : TEXCOORD1; fixed4 mask : COLOR; float3 light : TEXCOORD2; float dist : TEXCOORD3; };
            v2f vert (appdata v)
            {
                v2f o;
                float t = v.vertex.x, h = v.vertex.y, s = v.vertex.z;
                float lon = s / _PlanetR, lat = clamp(t / _PlanetR, -1.45, 1.45);
                float3 dir = float3(cos(lat) * sin(lon), sin(lat), cos(lat) * cos(lon));
                float4 pos = float4(dir * (_PlanetR + h), 1);
                o.pos = UnityObjectToClipPos(pos);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.n = v.normal; // strip frame: lit against _SunStrip
                o.mask = v.color;
                o.light = float3(v.color.a, v.uv2.x, v.uv2.y); // shadow, occlusion, glow
                o.dist = length(UnityObjectToViewPos(pos));
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                float d = tex2D(_MainTex, i.uv).r;
                float d2 = tex2D(_MainTex, i.uv * 0.21 + 0.37).r;
                float3 albedo = lerp(_Ground.rgb, _Cliff.rgb, i.mask.g);
                albedo *= 0.45 + 1.1 * d * (0.7 + 0.6 * d2);
                // dark fissures, a few of them glowing
                float crack = 1 - smoothstep(0.0, 0.03, abs(d2 - 0.5));
                albedo *= 1 - crack * 0.55;
                albedo = lerp(albedo, _Crust.rgb * (0.6 + 0.6 * d), i.mask.b * 0.55);
                float3 n = normalize(i.n);
                float sun = saturate(dot(n, normalize(_SunStrip.xyz))) * i.light.x;
                float ao = i.light.y;
                float3 c = albedo * (_AmbientColor.rgb * (0.55 + 0.45 * n.y) * ao + _SunColor.rgb * sun * 1.15);
                c += albedo * _GlowColor.rgb * i.light.z * 1.4 + _GlowColor.rgb * i.light.z * 0.06;
                float pulse = 0.85 + 0.15 * sin(_Time.y * 1.7 + d2 * 12);
                float flow = tex2D(_MainTex, i.uv * 0.5 + float2(_Time.y * 0.02, _Time.y * 0.013)).r;
                float3 lava = lerp(_Lava.rgb, _LavaHot.rgb, saturate(flow * 1.6 - 0.4)) * pulse;
                c += _Lava.rgb * crack * smoothstep(0.55, 0.7, d) * 0.9 * pulse * (1 - i.mask.g);
                c = lerp(c, lava, saturate(i.mask.r));
                c = lerp(c, _Haze.rgb, saturate(i.dist / _HazeFar) * 0.65);
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
