// Invisible shadow casters of the planet board (owner 2026-12-03: real shadows for the flat art): a sprite's silhouette turned
// towards the sun (alpha cut out), or a rough solid stand-in (the worm). Only a ShadowCaster pass: nothing is drawn, it only
// throws its shadow. Lives in Resources so player builds keep it.
Shader "RogueStars/ShadowCard"
{
    Properties
    {
        [PerRendererData] _MainTex ("Silhouette", 2D) = "white" {}
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        _Cutoff ("Alpha cutoff", Range(0,1)) = 0.35
    }
    SubShader
    {
        Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_shadowcaster
            #include "UnityCG.cginc"
            #include "UnitySprites.cginc" // the sprite's flip (applied in the shader)
            float _Cutoff;
            struct v2c { V2F_SHADOW_CASTER; float2 uv : TEXCOORD1; };
            v2c vert (appdata_base v) { v2c o; v.vertex = UnityFlipSprite(v.vertex.xyz, _Flip); o.uv = v.texcoord.xy; TRANSFER_SHADOW_CASTER_NORMALOFFSET(o) return o; }
            float4 frag (v2c i) : SV_Target { clip(tex2D(_MainTex, i.uv).a - _Cutoff); SHADOW_CASTER_FRAGMENT(i) }
            ENDCG
        }
    }
}
