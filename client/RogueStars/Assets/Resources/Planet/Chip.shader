// A tile marker's icon on a little 3D chip (owner 2026-12-03): a stone coin standing on the tile, the icon printed on its face
// (uv2.x = 1 on the face), REAL lighting and shadows (it casts and receives). Lives in Resources so player builds keep it.
Shader "RogueStars/Chip"
{
    Properties
    {
        _MainTex ("Icon", 2D) = "white" {}
        _Face ("Chip face", Color) = (0.24, 0.2, 0.3, 1)
        _Rim ("Chip rim", Color) = (0.62, 0.5, 0.36, 1)
        _Ambient ("Ambient", Color) = (0.5, 0.38, 0.48, 1)
        _Tint ("Tint (horizon fade)", Color) = (1,1,1,1)
    }
    CGINCLUDE
    #include "UnityCG.cginc"
    #include "AutoLight.cginc"
    #include "Lighting.cginc"
    sampler2D _MainTex; fixed4 _Face, _Rim, _Ambient, _Tint;
    float _RsNight; // 0 day .. 1 night (WorldBoard's sun cycle; a global, never a material property)
    struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; };
    fixed3 Albedo(float2 uv, float face)
    {
        fixed4 icon = tex2D(_MainTex, uv);
        return face > 0.5 ? lerp(_Face.rgb, icon.rgb, icon.a) : _Rim.rgb;
    }
    ENDCG
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float face : TEXCOORD1; float3 n : TEXCOORD2; float3 wpos : TEXCOORD3; SHADOW_COORDS(4) };
            v2f vert (appdata v)
            {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; o.face = v.uv2.x;
                o.n = UnityObjectToWorldNormal(v.normal); o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
                TRANSFER_SHADOW(o) return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                float3 n = normalize(i.n);
                UNITY_LIGHT_ATTENUATION(atten, i, i.wpos);
                float sun = saturate(dot(n, normalize(_WorldSpaceLightPos0.xyz)) * 0.7 + 0.3) * atten;
                fixed3 c = Albedo(i.uv, i.face) * (_Ambient.rgb * lerp(float3(1, 1, 1), float3(0.32, 0.4, 0.75), _RsNight) + _LightColor0.rgb * sun) * _Tint.rgb;
                return fixed4(c, 1);
            }
            ENDCG
        }
        Pass
        {
            Tags { "LightMode"="ForwardAdd" }
            Blend One One
            ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdadd_fullshadows
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float face : TEXCOORD1; float3 n : TEXCOORD2; float3 wpos : TEXCOORD3; SHADOW_COORDS(4) };
            v2f vert (appdata v)
            {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; o.face = v.uv2.x;
                o.n = UnityObjectToWorldNormal(v.normal); o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
                TRANSFER_SHADOW(o) return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                float3 l = normalize(_WorldSpaceLightPos0.xyz - i.wpos * _WorldSpaceLightPos0.w);
                UNITY_LIGHT_ATTENUATION(atten, i, i.wpos);
                return fixed4(Albedo(i.uv, i.face) * _LightColor0.rgb * saturate(dot(normalize(i.n), l) * 0.8 + 0.2) * atten, 1);
            }
            ENDCG
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_shadowcaster
            struct v2f { V2F_SHADOW_CASTER; };
            v2f vert (appdata_base v) { v2f o; TRANSFER_SHADOW_CASTER_NORMALOFFSET(o) return o; }
            float4 frag (v2f i) : SV_Target { SHADOW_CASTER_FRAGMENT(i) }
            ENDCG
        }
    }
}
