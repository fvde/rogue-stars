// The 3D board's standing scenery and critters (PlanetSceneView), REAL lighting (owner 2026-12-03): lit by the moving sun (by the
// ground's normal, softly wrapped: flat art has no normals of its own) and by the lava pools' and volcanoes' point lights. Drawn
// _Pull world units nearer in depth only (it looks the same), so the ground it stands on never cuts into its foot. Its shadow is
// thrown by its ShadowCard. Lives in Resources so player builds keep it.
Shader "RogueStars/SceneSprite"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        [PerRendererData] _AlphaTex ("External Alpha", 2D) = "white" {}
        [PerRendererData] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
        _Pull ("Depth pull (world units)", Float) = 0.8
        _Ambient ("Ambient", Color) = (0.5, 0.38, 0.48, 1)
    }
    CGINCLUDE
    #include "UnityCG.cginc"
    #include "Lighting.cginc"
    #include "UnitySprites.cginc" // _MainTex, the renderer's colour and flip (SpriteRenderer.flipX is applied in the shader)
    float _Pull; fixed4 _Ambient;
    float _RsNight; // 0 day .. 1 night (WorldBoard's sun cycle; a global, never a material property)
    struct appdata_s { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
    struct v2s { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; float3 wpos : TEXCOORD1; float3 up : TEXCOORD2; };
    v2s vert (appdata_s v)
    {
        v2s o;
        v.vertex = UnityFlipSprite(v.vertex.xyz, _Flip);
        float4 vp = float4(UnityObjectToViewPos(v.vertex), 1);
        o.pos = mul(UNITY_MATRIX_P, vp);
        float4 pulled = mul(UNITY_MATRIX_P, vp + float4(0, 0, _Pull, 0)); // view space looks down −z: +z is nearer
        o.pos.z = pulled.z / pulled.w * o.pos.w;
        o.uv = v.uv;
        o.color = v.color * _RendererColor;
        o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
        o.up = normalize(mul((float3x3)unity_ObjectToWorld, float3(0, 1, 0))); // the ground's up where it stands
        return o;
    }
    ENDCG
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True" }
        ZWrite Off
        Cull Off
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            fixed4 frag (v2s i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                clip(c.a - 0.02);
                float sun = saturate(dot(normalize(i.up), normalize(_WorldSpaceLightPos0.xyz)) * 0.6 + 0.4);
                c.rgb *= _Ambient.rgb * lerp(float3(1, 1, 1), float3(0.32, 0.4, 0.75), _RsNight) + _LightColor0.rgb * sun * 0.75;
                return c;
            }
            ENDCG
        }
        Pass
        {
            Tags { "LightMode"="ForwardAdd" }
            Blend SrcAlpha One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdadd
            #include "AutoLight.cginc"
            fixed4 frag (v2s i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                clip(c.a - 0.02);
                UNITY_LIGHT_ATTENUATION(atten, 0, i.wpos);
                c.rgb *= _LightColor0.rgb * atten * 0.9; // a pool's or a volcano's glow on it, from any side
                return c;
            }
            ENDCG
        }
    }
}
