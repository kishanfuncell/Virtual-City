// Hair edges, glasses and other parts of a person that let light through. Lit like StoryLight.
Shader "VirtualCity/SeeThrough" {
 Properties {
  _MainTex("Diffuse, alpha is what stays",2D)="white"{}
  _Tint("Tint",Color)=(1,1,1,1)
 }
 SubShader {
  Tags {"Queue"="Transparent" "RenderType"="Transparent"}
  Pass {
   Blend SrcAlpha OneMinusSrcAlpha ZWrite Off Cull Back
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   #include "TownSpace.cginc"
   sampler2D _MainTex;
   float4 _MainTex_ST;
   half4 _Tint;
   half _TownNight;
   struct Pixel {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;half3 normal:TEXCOORD1;};
   Pixel vert(appdata_base v){
    Pixel o;
    float3 at=FromEye(v.vertex);o.pos=ToScreen(at-normalize(at)*.002);   // short hair lies on the skin like paint: two millimetres nearer
    o.normal=UnityObjectToWorldNormal(v.normal);
    o.uv=TRANSFORM_TEX(v.texcoord,_MainTex);
    return o;
   }
   half4 frag(Pixel i):SV_Target{
    half3 n=normalize(i.normal);
    half4 col=tex2D(_MainTex,i.uv)*_Tint;
    half key=saturate(dot(n,half3(-.22,.68,-.70))*.68+.32);
    half rim=saturate(dot(n,half3(.81,.39,.43)));
    half3 light=half3(.55,.52,.65)+key*half3(.63,.61,.52)+rim*rim*half3(.27,.22,.39);
    if(_TownNight>.5)light=half3(.40,.34,.56)+key*half3(.42,.36,.30)+rim*rim*half3(.42,.12,.40);
    #ifndef UNITY_COLORSPACE_GAMMA
     light*=light;
    #endif
    return half4(col.rgb*light,col.a);
   }
   ENDHLSL
  }
 }
}
