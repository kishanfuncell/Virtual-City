Shader "VirtualCity/StoryLight" {
 Properties {
  _MainTex("Story diffuse",2D)="white"{}
  _Tint("Story tint",Color)=(1,1,1,1)
  _Lift("Grey over the texture",Color)=(0,0,0,1)
  _Roof("Under the roof of a car",Range(0,1))=0
 }
 SubShader {
  Tags { "RenderType"="Opaque" }
  Pass {
   Cull Back
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   #include "TownSpace.cginc"
   sampler2D _MainTex;
   float4 _MainTex_ST;
   half4 _Tint;
   half4 _Lift;
   half _Roof;
   half _TownNight;
   struct Pixel {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;half3 normal:TEXCOORD1;};
   Pixel vert(appdata_base v){
    Pixel o;
    o.pos=ToScreen(FromEye(v.vertex));
    o.normal=UnityObjectToWorldNormal(v.normal);
    o.uv=TRANSFORM_TEX(v.texcoord,_MainTex);
    return o;
   }
   half4 frag(Pixel i):SV_Target{
    half3 n=normalize(i.normal);
    half3 col=tex2D(_MainTex,i.uv).rgb*_Tint.rgb+_Lift.rgb;
    half key=saturate(dot(n,half3(-.22,.68,-.70))*.68+.32);
    half rim=saturate(dot(n,half3(.81,.39,.43)));
    half3 light=half3(.55,.52,.65)+(key*half3(.63,.61,.52)+rim*rim*half3(.27,.22,.39))*(1-.5*_Roof);
    // Out in the street at night: lamps from above, neon from the side.
    if(_TownNight>.5)light=half3(.40,.34,.56)+key*half3(.42,.36,.30)+rim*rim*half3(.42,.12,.40);
    #ifndef UNITY_COLORSPACE_GAMMA
     light*=light;
    #endif
    return half4(col*light,1);
   }
   ENDHLSL
  }
 }
}
