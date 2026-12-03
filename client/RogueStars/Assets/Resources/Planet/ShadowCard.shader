// Invisible shadow casters of the planet board (owner 2026-12-03: real shadows for the flat art): a sprite's silhouette turned
// towards the sun (alpha cut out), or a rough solid stand-in (the worm). Only a ShadowCaster pass: nothing is drawn, it only
// throws its shadow. Lives in Resources so player builds keep it.
Shader "RogueStars/ShadowCard"
{
    Properties
    {
        [PerRendererData] _MainTex ("Silhouette", 2D) = "white" {}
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
            sampler2D _MainTex; float _Cutoff;
            struct v2f { V2F_SHADOW_CASTER; float2 uv : TEXCOORD1; };
            v2f vert (appdata_base v) { v2f o; o.uv = v.texcoord.xy; TRANSFER_SHADOW_CASTER_NORMALOFFSET(o) return o; }
            float4 frag (v2f i) : SV_Target { clip(tex2D(_MainTex, i.uv).a - _Cutoff); SHADOW_CASTER_FRAGMENT(i) }
            ENDCG
        }
    }
}
