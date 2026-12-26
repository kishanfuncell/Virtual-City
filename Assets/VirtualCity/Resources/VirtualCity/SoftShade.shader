// A soft contact shadow. The mesh is a flat square from -1 to 1; _Core is the solid part.
Shader "VirtualCity/SoftShade" {
 Properties { _Core ("Solid part of the square",Range(0,.9))=.35 _Depth ("Darkness",Range(0,1))=.5 }
 SubShader {
  Tags {"Queue"="Transparent-10" "RenderType"="Transparent"}
  Blend DstColor Zero ZWrite Off Offset -1,-1
  Pass {
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   #include "TownSpace.cginc"
   float _Core,_Depth;
   struct Pix{float4 pos:SV_POSITION;float2 p:TEXCOORD0;};
   Pix vert(appdata_base v){Pix o;o.pos=ToScreen(FromEye(v.vertex));o.p=v.vertex.xz;return o;}
   half4 frag(Pix i):SV_Target{
    float r=length(max(abs(i.p)-_Core,0))/(1-_Core);
    float a=1-smoothstep(0,1,r);
    return half4(lerp(1,float3(.42,.43,.52),a*_Depth*1.6),1);
   }
   ENDHLSL
  }
 }
}
