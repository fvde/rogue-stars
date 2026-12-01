// Experiment (exp/planet-board): the run board's render texture wrapped onto a planet. Every screen point inside the
// planet's disc (centre _Center, radius _Radius, both in units of the view's half height) shows the flat board at the arc
// length along the sphere (s = R asin(r / R)), so the board bends away towards the edges and the planet turns as the
// camera follows the worm. Outside the disc: space with a few stars and the atmosphere's rim glow. _Over is how much
// wider than the view the board camera renders (the bend samples beyond the view's edges).
Shader "RogueStars/PlanetBend"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Radius ("Planet radius (half heights)", Float) = 1.3
        _Center ("Planet centre (half heights)", Vector) = (0, -0.35, 0, 0)
        _Aspect ("View width / height", Float) = 0.45
        _Over ("Render overscale", Float) = 1.6
        _Space ("Space colour", Color) = (0.01, 0.01, 0.04, 1)
        _Rim ("Atmosphere rim", Color) = (0.45, 0.85, 1, 1)
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata_t { float4 vertex : POSITION; float4 color : COLOR; float2 texcoord : TEXCOORD0; };
            struct v2f { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 texcoord : TEXCOORD0; };

            sampler2D _MainTex;
            fixed4 _Color, _Space, _Rim;
            float _Radius, _Aspect, _Over;
            float4 _Center;

            v2f vert(appdata_t v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.texcoord = v.texcoord;
                o.color = v.color * _Color;
                return o;
            }

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = (i.texcoord - 0.5) * 2;
                p.x *= _Aspect;
                float2 d = p - _Center.xy;
                float r = length(d);
                float R = _Radius;
                if (r >= R)
                {
                    // space: a few stars, the atmosphere's glow hugging the limb
                    float2 cell = floor(i.texcoord * float2(90, 200));
                    float star = step(0.985, hash(cell)) * hash(cell + 7.3);
                    fixed3 c = _Space.rgb + star * 0.8;
                    float glow = exp(-(r - R) * 18);
                    c = lerp(c, _Rim.rgb, glow * 0.85);
                    return fixed4(c, 1) * i.color;
                }
                float s = R * asin(saturate(r / R));
                float2 q = _Center.xy + d * (r > 1e-5 ? s / r : 1);
                float2 uv = q / _Over;
                uv.x /= _Aspect;
                uv = uv * 0.5 + 0.5;
                fixed4 col = tex2D(_MainTex, uv);
                float t = r / R;
                // the planet reads as a ball: a faint blue surface tint, lit from the top-left (sphere normal), the limb darker
                // only the bare ground (the board's clean background colour) takes the planet's blue surface tint
                float bare = 1 - saturate(distance(col.rgb, fixed3(0.106, 0.122, 0.2)) * 10);
                col.rgb += fixed3(0.06, 0.1, 0.17) * bare;
                float3 n = float3(d / R, sqrt(saturate(1 - t * t)));
                float lit = saturate(dot(n, normalize(float3(-0.45, 0.55, 0.7))));
                col.rgb *= lerp(0.82 + 0.25 * lit, 0.6 + 0.6 * lit, bare); // tiles keep their colour, the ground shades fully
                col.rgb *= lerp(1, 0.6, pow(t, 6));
                col.rgb = lerp(col.rgb, _Rim.rgb, smoothstep(0.965, 1, t) * 0.7);
                col.a = 1;
                return col * i.color;
            }
            ENDCG
        }
    }
}
