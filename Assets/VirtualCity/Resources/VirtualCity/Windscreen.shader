Shader "VirtualCity/Windscreen" {
 SubShader {
  Tags {"Queue"="Transparent" "RenderType"="Transparent"}
  Cull Off ZWrite Off
  Blend One OneMinusSrcAlpha
  Pass {
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   struct Pixel {float4 pos:SV_POSITION;float3 dir:TEXCOORD0;half3 normal:TEXCOORD1;};
   Pixel vert(appdata_base v){
    Pixel o;o.pos=UnityObjectToClipPos(v.vertex);
    o.dir=_WorldSpaceCameraPos-mul(unity_ObjectToWorld,v.vertex).xyz;
    o.normal=UnityObjectToWorldNormal(v.normal);return o;
   }
   // Light tint, brighter towards the edges where the sky mirrors in it.
   half4 frag(Pixel i):SV_Target{
    float3 d=normalize(i.dir),n=normalize(i.normal);
    n*=dot(n,d)<0?-1:1;
    float facing=saturate(dot(n,d));
    float3 r=reflect(-d,n);
    float mirror=.07+.5*pow(1-facing,4);
    float3 sky=lerp(float3(.93,.955,.96),float3(.42,.66,.90),smoothstep(0,.75,r.y));
    sky=lerp(float3(.45,.46,.48),sky,smoothstep(-.06,.12,r.y));
    float glint=pow(saturate(dot(r,normalize(float3(-.43,.82,-.38)))),160);
    float3 c=sky*mirror+float3(.024,.041,.048)+glint*.55;
    #ifndef UNITY_COLORSPACE_GAMMA
     c=GammaToLinearSpace(saturate(c));
    #endif
    return half4(c,saturate(mirror+.12));
   }
   ENDHLSL
  }
 }
}
