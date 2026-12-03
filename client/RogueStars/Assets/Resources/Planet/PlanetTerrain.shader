// The 3D run board's ground (PlanetSurfaceGen): baked strip chunks in surface coordinates (x = across the equator t, y = up h,
// z = along it s within the chunk) wrapped here onto the planet of radius _PlanetR, the chunk placed at _SOffset along the
// equator. The run's path mask (PlanetPathMask, over the strip rectangle _MaskRect) flattens the ground under its tiles only.
// One tiling detail texture tinted by the baked vertex masks (R molten lava, G cliff, B crust); sun-lit; lava glows and flows.
// Lives in Resources so player builds keep it.
Shader "RogueStars/PlanetTerrain"
{
    Properties
    {
        _MainTex ("Detail (grey)", 2D) = "grey" {}
        _PathMask ("Path mask", 2D) = "black" {}
        _MaskRect ("Path mask rect (s0, t0, ds, dt)", Vector) = (0,0,1,1)
        _PlanetR ("Planet radius", Float) = 100
        _SOffset ("Chunk start along the equator", Float) = 0
        _PathDip ("Path ground under the radius", Float) = 0.02
        _Ground ("Ground", Color) = (0.30,0.23,0.20,1)
        _Band ("Path ground", Color) = (0.36,0.28,0.24,1)
        _Cliff ("Cliff", Color) = (0.16,0.12,0.12,1)
        _Crust ("Crust", Color) = (0.55,0.16,0.04,1)
        _Lava ("Lava", Color) = (1.0,0.45,0.08,1)
        _LavaHot ("Lava hot", Color) = (1.0,0.85,0.35,1)
        _Ambient ("Ambient", Range(0,1)) = 0.5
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
            sampler2D _PathMask; float4 _MaskRect; float _PlanetR, _SOffset, _PathDip;
            fixed4 _Ground, _Band, _Cliff, _Crust, _Lava, _LavaHot; float _Ambient;
            float4 _RsSunDir;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 n : TEXCOORD1; fixed4 mask : COLOR; };
            v2f vert (appdata v)
            {
                v2f o;
                float t = v.vertex.x, h = v.vertex.y, s = v.vertex.z + _SOffset;
                float2 mu = float2((s - _MaskRect.x) / _MaskRect.z, (t - _MaskRect.y) / _MaskRect.w);
                float inside = step(0, mu.x) * step(mu.x, 1) * step(0, mu.y) * step(mu.y, 1);
                float flat = tex2Dlod(_PathMask, float4(saturate(mu), 0, 0)).r * inside;
                h = lerp(h, -_PathDip, flat);
                float lon = s / _PlanetR, lat = clamp(t / _PlanetR, -1.45, 1.45);
                float sl = sin(lon), cl = cos(lon), sa = sin(lat), ca = cos(lat);
                float3 dir = float3(ca * sl, sa, ca * cl);
                float3 eLon = float3(cl, 0, -sl);
                float3 eLat = float3(-sa * sl, ca, -sa * cl);
                float4 pos = float4(dir * (_PlanetR + h), 1);
                o.pos = UnityObjectToClipPos(pos);
                o.uv = TRANSFORM_TEX(v.uv + float2(_SOffset / 4, 0), _MainTex);
                float3 nl = normalize(lerp(v.normal, float3(0, 1, 0), flat));
                o.n = UnityObjectToWorldNormal(normalize(nl.x * eLat + nl.y * dir + nl.z * eLon));
                fixed4 m = v.color;
                m.r *= 1 - flat; m.g *= 1 - flat; m.b *= 1 - flat; m.a = flat;
                o.mask = m;
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                float d = tex2D(_MainTex, i.uv).r;
                float d2 = tex2D(_MainTex, i.uv * 0.23 + 0.31).r;
                float3 c = lerp(_Ground.rgb, _Band.rgb, i.mask.a);
                c = lerp(c, _Cliff.rgb, i.mask.g);
                c *= 0.6 + 0.8 * d * (0.7 + 0.6 * d2);
                float3 sun = length(_RsSunDir.xyz) > 0.01 ? normalize(_RsSunDir.xyz) : float3(0.3, 0.8, -0.5);
                float lit = saturate(dot(normalize(i.n), sun));
                c *= _Ambient + (1.1 - _Ambient) * lit;
                float pulse = 0.85 + 0.15 * sin(_Time.y * 1.7 + d2 * 12);
                c = lerp(c, _Crust.rgb * 0.6, i.mask.b * 0.6);
                float crackLine = (1 - smoothstep(0.0, 0.035, abs(d2 - 0.5))) * smoothstep(0.35, 0.6, d);
                c = lerp(c, _Crust.rgb * 1.6 * pulse, crackLine * (0.85 - 0.5 * i.mask.a));
                float flow = tex2D(_MainTex, i.uv * 0.5 + float2(_Time.y * 0.02, _Time.y * 0.013)).r;
                float3 lava = lerp(_Lava.rgb, _LavaHot.rgb, saturate(flow * 1.6 - 0.4)) * pulse;
                c = lerp(c, lava, saturate(i.mask.r));
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
