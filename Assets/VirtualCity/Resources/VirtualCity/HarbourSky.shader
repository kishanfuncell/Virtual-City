Shader "VirtualCity/HarbourSky" {
 SubShader {
 Tags {"Queue"="Background" "RenderType"="Background"}
 Cull Off ZWrite Off
 Pass {
  HLSLPROGRAM
  #pragma vertex vert
  #pragma fragment frag
  #pragma target 3.0
  #include "UnityCG.cginc"
  struct Pix{float4 pos:SV_POSITION;float3 dir:TEXCOORD0;};
  Pix vert(appdata_base v){
   Pix o;o.pos=UnityObjectToClipPos(v.vertex);o.dir=mul(unity_ObjectToWorld,v.vertex).xyz-_WorldSpaceCameraPos;return o;
  }
  float _TownNight;
  float hash(float2 p){p=frac(p*float2(.1031,.1030));p+=dot(p,p.yx+33.33);return frac((p.x+p.y)*p.x*7.13);}
  float noise(float2 p){
   float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);
   return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
  }
  half4 frag(Pix i):SV_Target{
   float3 dir=normalize(i.dir);
   float3 col=lerp(float3(1,.91,.79),float3(.50,.80,.93),smoothstep(-.02,.22,dir.y));
   col=lerp(col,float3(.20,.55,.88),smoothstep(.15,.85,dir.y));
   float glow=saturate(dot(dir,normalize(float3(-.43,.82,-.38))));
   col=lerp(col,float3(1,.97,.85),pow(glow,24)*.5+.5*smoothstep(.9975,.9985,glow));
   // Fair-weather cloud, flat underneath, gone at the horizon.
   if(dir.y>.02){
    float2 q=dir.xz/(dir.y+.16)*1.35+_Time.y*.006;
    float f=noise(q)*.55+noise(q*2.3+7)*.28+noise(q*5.1+3)*.17;
    float g=noise(q+float2(-.10,-.09))*.55+noise((q+float2(-.10,-.09))*2.3+7)*.28+.085;
    float cloud=smoothstep(.52,.74,f)*smoothstep(.02,.16,dir.y);
    float3 white=lerp(float3(.86,.89,.95),float3(1,.985,.95),saturate(.5+(f-g)*3.2));
    col=lerp(col,white,cloud*.9);
   }
   if(_TownNight>.5){
    // Neon on the haze over the bay, stars above it, and a moon where the sun would be.
    col=lerp(float3(.62,.22,.52),float3(.20,.13,.38),smoothstep(-.02,.20,dir.y));
    col=lerp(col,float3(.035,.045,.15),smoothstep(.12,.70,dir.y));
    float2 s=dir.xz/(dir.y+.35)*46;float2 k=floor(s);float2 at=float2(hash(k+1.7),hash(k+9.2))*.7+.15;
    float star=step(.80,hash(k))*(1-smoothstep(.02,.09,length(s-k-at)))*smoothstep(.08,.30,dir.y);
    col+=star*(.45+.55*hash(k+3.3))*(.75+.25*sin(_Time.y*2+hash(k)*40));
    col+=float3(.55,.60,.85)*pow(glow,60)*.45;
    float craters=noise(dir.xy*90)*.16;
    col=lerp(col,float3(.98,.96,.88)-craters,smoothstep(.9972,.9978,glow));
    if(dir.y>.02){
     float2 q=dir.xz/(dir.y+.16)*1.35+_Time.y*.006;
     float f=noise(q)*.55+noise(q*2.3+7)*.28+noise(q*5.1+3)*.17;
     col=lerp(col,lerp(float3(.42,.20,.48),float3(.16,.14,.32),smoothstep(0,.5,dir.y)),smoothstep(.52,.78,f)*smoothstep(.02,.16,dir.y)*.55);
    }
   }
   #ifndef UNITY_COLORSPACE_GAMMA
    col=GammaToLinearSpace(saturate(col));
   #endif
   return half4(col,1);
  }
  ENDHLSL
 }
 }
}
