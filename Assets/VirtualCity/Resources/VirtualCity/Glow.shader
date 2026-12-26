Shader "VirtualCity/Glow" {
 // The ring of light at a mission's next stop.
 Properties { _Tone ("Colour",Color)=(1,.3,.6,.8) }
 SubShader {
  Tags {"Queue"="Transparent" "RenderType"="Transparent"}
  Blend SrcAlpha One Cull Off ZWrite Off
  Pass {
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   #include "TownSpace.cginc"
   half4 _Tone;
   struct V {float4 pos:POSITION;half4 color:COLOR;};
   struct Pixel {float4 pos:SV_POSITION;half2 up:TEXCOORD0;};
   Pixel vert(V v){Pixel o;o.pos=ToScreen(FromEye(v.pos));o.up=half2(v.pos.y,atan2(v.pos.z,v.pos.x));return o;}
   half4 frag(Pixel i):SV_Target{
    half rise=1-i.up.x;
    // A bright foot, then bands that climb and fade.
    half band=.5+.5*sin(i.up.x*26-_Time.y*5);
    half a=saturate(rise*rise*(.45+.35*band)+smoothstep(.06,0,i.up.x));
    half3 c=_Tone.rgb;
    #ifndef UNITY_COLORSPACE_GAMMA
     c=GammaToLinearSpace(c);
    #endif
    return half4(c*(1+.8*smoothstep(.06,0,i.up.x)),a*_Tone.a);
   }
   ENDHLSL
  }
 }
}
