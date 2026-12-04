// The City's land on its planet (owner 2026-12-04, the home city art pack): the painted kind maps say what each spot is, the
// pack's seamless textures say how it looks. _MainTex (linear): R street, G plaza, B unopened land, A coverage (the rest of the
// coverage is settled land); _Kinds2 (linear): R diggable (the unopened land lighter), G garden. The textures tile in ground
// units (TEXCOORD1: the ground plane, x across, y away), so they stay square on the curved planet. Same light as PlanetSurface:
// the sun with its shadow map, point lights, the night tint.
Shader "RogueStars/CityLand"
{
    Properties
    {
        _MainTex ("Kinds (R street, G plaza, B wild, A coverage)", 2D) = "black" {}
        _Kinds2 ("Kinds 2 (R diggable, G garden)", 2D) = "black" {}
        _LandTex ("Settled land", 2D) = "white" {}
        _StreetTex ("Street", 2D) = "white" {}
        _PlazaTex ("Plaza", 2D) = "white" {}
        _WildTex ("Unopened land", 2D) = "white" {}
        _GardenTex ("Garden", 2D) = "white" {}
        _Tile ("Ground units per texture", Float) = 4
        _Cutoff ("Coverage cutoff", Range(0,1)) = 0.5
        _Ambient ("Ambient", Color) = (0.42, 0.30, 0.38, 1)
    }
    CGINCLUDE
    #include "UnityCG.cginc"
    #include "AutoLight.cginc"
    #include "Lighting.cginc"
    sampler2D _MainTex, _Kinds2, _LandTex, _StreetTex, _PlazaTex, _WildTex, _GardenTex;
    float _Tile, _Cutoff; fixed4 _Ambient;
    float _RsNight;
    struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float2 ground : TEXCOORD1; float3 n : TEXCOORD2; float3 wpos : TEXCOORD3; SHADOW_COORDS(4) };
    v2f vert (appdata_full v)
    {
        v2f o;
        o.pos = UnityObjectToClipPos(v.vertex);
        o.uv = v.texcoord.xy;
        o.ground = v.texcoord1.xy / _Tile;
        o.n = UnityObjectToWorldNormal(v.normal);
        o.wpos = mul(unity_ObjectToWorld, v.vertex).xyz;
        TRANSFER_SHADOW(o)
        return o;
    }
    fixed4 Albedo (v2f i)
    {
        fixed4 k = tex2D(_MainTex, i.uv);
        clip(k.a - _Cutoff);
        fixed4 k2 = tex2D(_Kinds2, i.uv);
        float street = k.r, plaza = k.g, wild = k.b, land = max(0, k.a - street - plaza - wild);
        float sum = max(1e-3, street + plaza + wild + land);
        fixed3 wildCol = tex2D(_WildTex, i.ground).rgb * lerp(1, 1.3, saturate(k2.r / max(wild, 1e-3)));
        fixed3 landCol = lerp(tex2D(_LandTex, i.ground).rgb, tex2D(_GardenTex, i.ground).rgb, saturate(k2.g / max(land, 1e-3)));
        fixed3 c = (landCol * land + tex2D(_StreetTex, i.ground).rgb * street + tex2D(_PlazaTex, i.ground).rgb * plaza + wildCol * wild) / sum;
        return fixed4(c, 1);
    }
    ENDCG
    SubShader
    {
        Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = Albedo(i);
                float3 n = normalize(i.n);
                UNITY_LIGHT_ATTENUATION(atten, i, i.wpos);
                float sun = saturate(dot(n, normalize(_WorldSpaceLightPos0.xyz))) * atten;
                c.rgb *= _Ambient.rgb * lerp(float3(1, 1, 1), float3(0.32, 0.4, 0.75), _RsNight) + _LightColor0.rgb * sun;
                return c;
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
            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = Albedo(i);
                float3 n = normalize(i.n);
                float3 l = normalize(_WorldSpaceLightPos0.xyz - i.wpos * _WorldSpaceLightPos0.w);
                UNITY_LIGHT_ATTENUATION(atten, i, i.wpos);
                return fixed4(c.rgb * _LightColor0.rgb * saturate(dot(n, l) * 0.8 + 0.2) * atten, 1);
            }
            ENDCG
        }
    }
}
