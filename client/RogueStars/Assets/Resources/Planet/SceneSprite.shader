// The 3D board's standing scenery and critters (PlanetSceneView): a sprite drawn _Pull world units nearer the camera in depth
// only (it looks the same), so the ground it stands on never cuts into its foot on a slope, while a hill in front still hides it.
// Lives in Resources so player builds keep it.
Shader "RogueStars/SceneSprite"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Pull ("Depth pull (world units)", Float) = 0.8
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float _Pull;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            v2f vert (appdata v)
            {
                v2f o;
                float4 vp = float4(UnityObjectToViewPos(v.vertex), 1);
                o.pos = mul(UNITY_MATRIX_P, vp);
                float4 pulled = mul(UNITY_MATRIX_P, vp + float4(0, 0, _Pull, 0)); // view space looks down −z: +z is nearer
                o.pos.z = pulled.z / pulled.w * o.pos.w;
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                clip(c.a - 0.02);
                return c;
            }
            ENDCG
        }
    }
}
