// Rogue Stars modular controls V2: the owner's ButtonMask starter shader, adapted for Unity 6000.6 / built-in RP / linear colour
// space (docs/design/ui-modular-controls.md "Shader"). Changes from the package source: exact sRGB <-> linear conversion instead of
// UnityCG's approximations (the palette blend round-trips to within 1/255), the vertex colour follows the canvas'
// vertexColorAlwaysGammaSpace like UI-Default, _TextureSampleAdd honoured for alpha-8 fonts is not needed (mask A is RGBA32).
// Mask A (the Image sprite, sRGB off): rgb = rim / upper / side weights, a = coverage. Mask B (_MaskB, sRGB off): rgb = lower /
// face / highlight weights. The residual weight is the navy outline. Palette colours are Color properties (themes.json).
Shader "RogueStars/UI/ButtonMask" {
 Properties {
 [PerRendererData] _MainTex ("Mask A", 2D) = "white" {}
 _MaskB ("Mask B", 2D) = "black" {}
 _Outline ("Outline", Color) = (0.114,0.106,0.2,1)
 _Rim ("Rim", Color) = (1,1,1,1)
 _Upper ("Upper", Color) = (1,1,1,1)
 _Side ("Side", Color) = (1,1,1,1)
 _Lower ("Lower", Color) = (1,1,1,1)
 _Face ("Face", Color) = (1,1,1,1)
 _Highlight ("Highlight", Color) = (1,1,1,1)
 _StencilComp ("Stencil Comparison", Float) = 8
 _Stencil ("Stencil ID", Float) = 0
 _StencilOp ("Stencil Operation", Float) = 0
 _StencilWriteMask ("Stencil Write Mask", Float) = 255
 _StencilReadMask ("Stencil Read Mask", Float) = 255
 _ColorMask ("Color Mask", Float) = 15
 [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
 }
 SubShader {
 Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="False" }
 Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
 Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
 Blend One OneMinusSrcAlpha
 ColorMask [_ColorMask]
 Pass {
 Name "Default"
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma target 2.0
 #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
 #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
 #include "UnityCG.cginc"
 #include "UnityUI.cginc"
 struct appdata { float4 vertex:POSITION; float4 color:COLOR; float2 uv:TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
 struct v2f { float4 vertex:SV_POSITION; float4 color:COLOR; float2 uv:TEXCOORD0; float4 mask:TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
 sampler2D _MainTex,_MaskB; float4 _Outline,_Rim,_Upper,_Side,_Lower,_Face,_Highlight; float4 _ClipRect; float _UIMaskSoftnessX,_UIMaskSoftnessY;
 int _UIVertexColorAlwaysGammaSpace;
 // exact sRGB transfer (UnityCG's LinearToGammaSpace / GammaToLinearSpace are approximations, off by up to ~2/255)
 float3 ToSrgb(float3 c) { c=max(c,0); return lerp(c*12.92, 1.055*pow(c,1.0/2.4)-0.055, step(0.0031308,c)); }
 float3 ToLinear(float3 c) { return lerp(c/12.92, pow((c+0.055)/1.055,2.4), step(0.04045,c)); }
 v2f vert(appdata v) {
  v2f o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
  o.vertex=UnityObjectToClipPos(v.vertex); o.uv=v.uv;
  if (_UIVertexColorAlwaysGammaSpace && !IsGammaSpace()) v.color.rgb = UIGammaToLinear(v.color.rgb);
  o.color=v.color;
  float2 pixelSize=o.vertex.w; pixelSize/=abs(mul((float2x2)UNITY_MATRIX_P,_ScreenParams.xy));
  float4 r=clamp(_ClipRect,-2e10,2e10);
  o.mask=float4(v.vertex.xy*2-r.xy-r.zw,0.25/(0.25*float2(_UIMaskSoftnessX,_UIMaskSoftnessY)+abs(pixelSize)));
  return o;
 }
 float4 frag(v2f i):SV_Target {
  float4 a=tex2D(_MainTex,i.uv); float3 b=tex2D(_MaskB,i.uv).rgb;
  float total=dot(a.rgb,float3(1,1,1))+dot(b,float3(1,1,1)); float outline=max(0,1-total);
  // Blend in encoded sRGB to match the vector renderer, then return project-space RGB.
  float3 p0=_Outline.rgb,p1=_Rim.rgb,p2=_Upper.rgb,p3=_Side.rgb,p4=_Lower.rgb,p5=_Face.rgb,p6=_Highlight.rgb;
  #ifndef UNITY_COLORSPACE_GAMMA
  p0=ToSrgb(p0); p1=ToSrgb(p1); p2=ToSrgb(p2); p3=ToSrgb(p3); p4=ToSrgb(p4); p5=ToSrgb(p5); p6=ToSrgb(p6);
  #endif
  float3 rgb=(outline*p0+a.r*p1+a.g*p2+a.b*p3+b.r*p4+b.g*p5+b.b*p6)/max(1,total);
  #ifndef UNITY_COLORSPACE_GAMMA
  rgb=ToLinear(rgb);
  #endif
  float alpha=a.a*i.color.a;
  #ifdef UNITY_UI_CLIP_RECT
  float2 clipMask=saturate((_ClipRect.zw-_ClipRect.xy-abs(i.mask.xy))*i.mask.zw); alpha*=clipMask.x*clipMask.y;
  #endif
  #ifdef UNITY_UI_ALPHACLIP
  clip(alpha-0.001);
  #endif
  return float4(rgb*i.color.rgb*alpha,alpha);
 }
 ENDCG
 }
 }
}
