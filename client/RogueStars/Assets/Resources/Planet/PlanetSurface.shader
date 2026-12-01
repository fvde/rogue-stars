// Experiment (exp/planet-board): the planet's sphere and the tile slabs. Lives in Resources so player builds keep it
// (Shader.Find of built-in Standard / legacy shaders returns null on the phone: they are stripped unless referenced).
Shader "RogueStars/PlanetSurface"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Cutoff ("Alpha cutoff", Range(0,1)) = 0.4
        _Ambient ("Ambient", Range(0,1)) = 0.45
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" "IgnoreProjector"="True" }
        Cull [_Cull]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float4 _MainTex_ST;
            fixed4 _Color; float _Cutoff; float _Ambient;
            float4 _RsSunDir; // world direction towards the sun (WorldBoard sets it)
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 n : TEXCOORD1; };
            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.texcoord, _MainTex);
                o.n = UnityObjectToWorldNormal(v.normal);
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * _Color;
                clip(c.a - _Cutoff);
                float3 sun = length(_RsSunDir.xyz) > 0.01 ? normalize(_RsSunDir.xyz) : float3(0.3, 0.8, -0.5);
                float lit = abs(dot(normalize(i.n), sun)); // double-sided slabs light both faces alike
                c.rgb *= _Ambient + (1.15 - _Ambient) * lit;
                c.a = 1;
                return c;
            }
            ENDCG
        }
    }
}
