// The 3D run board's planet ground (PlanetSurfaceGen): one tiling detail texture tinted per surface by the baked vertex masks
// (R molten lava, G cliff, B crust / glowing cracks), sun-lit like PlanetSurface, lava glowing and pulsing. The vertex shader
// flattens the ground under the run's tiles (_PathMask, PlanetPathMask: a latitude / longitude map) to the planet's radius.
// Lives in Resources so player builds keep it.
Shader "RogueStars/PlanetTerrain"
{
    Properties
    {
        _MainTex ("Detail (grey)", 2D) = "grey" {}
        _PathMask ("Path mask (lat/lon)", 2D) = "black" {}
        _PathDip ("Path ground under the radius", Float) = 0.002
        _Ground ("Ground", Color) = (0.30,0.23,0.20,1)
        _Band ("Path band", Color) = (0.36,0.28,0.24,1)
        _Cliff ("Cliff", Color) = (0.16,0.12,0.12,1)
        _Crust ("Crust", Color) = (0.55,0.16,0.04,1)
        _Lava ("Lava", Color) = (1.0,0.45,0.08,1)
        _LavaHot ("Lava hot", Color) = (1.0,0.85,0.35,1)
        _Ambient ("Ambient", Range(0,1)) = 0.5
        _Rim ("Rim glow", Color) = (0.9,0.3,0.1,1)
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
            sampler2D _PathMask; float _PathDip;
            fixed4 _Ground, _Band, _Cliff, _Crust, _Lava, _LavaHot, _Rim; float _Ambient;
            float4 _RsSunDir;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 n : TEXCOORD1; fixed4 mask : COLOR; float3 view : TEXCOORD2; };
            v2f vert (appdata v)
            {
                v2f o;
                float len = length(v.vertex.xyz);
                float3 dir = v.vertex.xyz / max(len, 1e-5);
                float2 ll = float2(atan2(dir.x, dir.z) / 6.2831853, asin(clamp(dir.y, -1, 1)) / 3.1415927 + 0.5);
                ll.x = frac(ll.x);
                float flat = tex2Dlod(_PathMask, float4(ll, 0, 0)).r;
                float h = lerp(len - 1, min(len - 1, 0) * 0.25 - _PathDip, flat);
                float4 pos = float4(dir * (1 + h), 1);
                o.pos = UnityObjectToClipPos(pos);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.n = UnityObjectToWorldNormal(normalize(lerp(v.normal, dir, flat)));
                fixed4 m = v.color;
                m.r *= 1 - flat; m.g *= 1 - flat; m.a = flat;
                o.mask = m;
                o.view = normalize(WorldSpaceViewDir(pos));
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
                float3 n = normalize(i.n);
                float lit = saturate(dot(n, sun));
                c *= _Ambient + (1.1 - _Ambient) * lit;
                // crust: dark-red rock around the lava, and thin glowing cracks along the detail's iso-lines (dimmer on the path)
                float pulse = 0.85 + 0.15 * sin(_Time.y * 1.7 + d2 * 12);
                c = lerp(c, _Crust.rgb * 0.6, i.mask.b * 0.6);
                float crackLine = 1 - smoothstep(0.0, 0.035, abs(d2 - 0.5));
                crackLine *= smoothstep(0.35, 0.6, d);
                c = lerp(c, _Crust.rgb * 1.6 * pulse, crackLine * (0.85 - 0.5 * i.mask.a));
                // molten lava: emissive, hot cores where the detail is bright, slowly flowing
                float flow = tex2D(_MainTex, i.uv * 0.5 + float2(_Time.y * 0.02, _Time.y * 0.013)).r;
                float3 lava = lerp(_Lava.rgb, _LavaHot.rgb, saturate(flow * 1.6 - 0.4)) * pulse;
                c = lerp(c, lava, saturate(i.mask.r));
                // a hot haze along the planet's edge
                float rim = pow(1 - saturate(dot(n, i.view)), 5);
                c += _Rim.rgb * rim * 0.12;
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
