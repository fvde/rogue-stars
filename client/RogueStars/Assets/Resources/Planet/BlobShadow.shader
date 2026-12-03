// A soft contact shadow lying on the 3D board's ground under a standing piece (WorldBoard): darkens what is under it.
Shader "RogueStars/BlobShadow"
{
    Properties { _Strength ("Strength", Range(0,1)) = 0.55 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend DstColor Zero
        ZWrite Off
        Offset -2, -2
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Strength;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert (appdata_base v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy * 2 - 1; return o; }
            fixed4 frag (v2f i) : SV_Target
            {
                float r = length(i.uv);
                float a = (1 - smoothstep(0.25, 1.0, r)) * _Strength;
                return fixed4(1 - a * 0.85, 1 - a * 0.9, 1 - a * 0.8, 1); // a warm-dark multiply
            }
            ENDCG
        }
    }
}
