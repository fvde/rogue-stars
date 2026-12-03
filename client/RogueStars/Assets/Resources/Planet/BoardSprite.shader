// The planet board's own sprites (the worm, bosses, minibosses, pieces on the path), drawn by the board camera over the ground:
// lit by the scene's light without Unity lights (owner 2026-12-03: "give the worm and bosses a natural light source rather than
// hard-coding them brighter"): the ambient and the sun / moon (_RsLight, _RsNight, set by WorldBoard each frame), dimming at
// night; a piece that carries its own light (_SelfLight: the worm, the bosses) stays bright by it. Like Sprites/Default otherwise
// (premultiplied blend, the renderer's colour and flip). Lives in Resources so player builds keep it.
Shader "RogueStars/BoardSprite"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        [PerRendererData] _AlphaTex ("External Alpha", 2D) = "white" {}
        [PerRendererData] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
        [PerRendererData] _SelfLight ("Carries its own light (0..1)", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex SpriteVert
            #pragma fragment frag
            #include "UnitySprites.cginc"
            float _SelfLight, _RsNight;
            float4 _RsLight; // the sun / moon's colour × intensity (WorldBoard)
            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = SampleSpriteTexture(i.texcoord) * i.color;
                float3 ambient = lerp(float3(0.55, 0.45, 0.55), float3(0.16, 0.18, 0.34), _RsNight);
                float3 light = min(ambient + _RsLight.rgb * 0.7, 1.08);
                light = lerp(light, float3(1.06, 1.0, 0.94), _SelfLight); // its own light keeps it bright
                c.rgb *= light * c.a;
                return c;
            }
            ENDCG
        }
    }
}
