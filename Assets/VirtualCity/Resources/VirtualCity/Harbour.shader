Shader "VirtualCity/Harbour" {
 Properties { _Centre ("District origin",Vector)=(0,0,0,0) _StreetSun ("Sun and sky on the ground",2D)="white" {} }
 SubShader {
  Tags {"RenderType"="Opaque"}
  Pass {
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.0
   #pragma multi_compile_instancing
   #include "UnityCG.cginc"
   #include "TownSpace.cginc"
   float4 _Centre;
   // Set by TownWorld for the town as a whole: 1 at night. The beam is that of Jack's headlights.
   float _TownNight;
   float4 _TownBeam,_TownBeamTo;
   sampler2D _StreetSun;
   // rgb tint, a: 0 as painted, 1 tinted. _Live 1 for anything that moves through the shade.
   UNITY_INSTANCING_BUFFER_START(Props)
    UNITY_DEFINE_INSTANCED_PROP(float4,_Fleet)
    UNITY_DEFINE_INSTANCED_PROP(float,_Live)
   UNITY_INSTANCING_BUFFER_END(Props)
   struct V {float4 pos:POSITION;float3 normal:NORMAL;float4 color:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct Pixel {float4 pos:SV_POSITION;float3 p:TEXCOORD0;half4 color:COLOR;half3 normal:TEXCOORD1;half4 fleet:TEXCOORD2;half live:TEXCOORD3;};
   Pixel vert(V v){
    Pixel o;
    UNITY_SETUP_INSTANCE_ID(v);
    o.pos=ToScreen(FromEye(v.pos));
    o.p=mul(unity_ObjectToWorld,v.pos).xyz-_Centre.xyz;
    o.normal=UnityObjectToWorldNormal(v.normal);
    o.color=v.color;
    o.fleet=UNITY_ACCESS_INSTANCED_PROP(Props,_Fleet);
    o.live=UNITY_ACCESS_INSTANCED_PROP(Props,_Live);
    return o;
   }
   float hash(float2 p){p=frac(p*float2(.1031,.1030));p+=dot(p,p.yx+33.33);return frac((p.x+p.y)*p.x*7.13);}
   float noise(float2 p){
    float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);
    return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
   }
   // Painted surroundings for glass and bodywork: sky, a soft skyline and the road.
   float3 street(float3 r){
    float az=atan2(r.x,r.z);
    float roof=.10+.05*sin(az*3+.6)+.035*sin(az*7+2);
    float3 sky=lerp(float3(.95,.95,.92),float3(.38,.66,.92),smoothstep(0,.75,r.y));
    float3 up=lerp(float3(.55,.52,.50),sky,smoothstep(roof-.035,roof+.035,r.y));
    return lerp(float3(.30,.31,.34),up,smoothstep(-.10,.02,r.y));
   }
   // The same after dark: violet sky, a bright line of town, lit windows.
   // Fine shows single windows; a car's paint only blurs them.
   float3 nightStreet(float3 r,float fine){
    float az=atan2(r.x,r.z);
    float roof=.12+.06*sin(az*3+.6)+.05*sin(az*7+2);
    float3 sky=lerp(float3(.52,.20,.55),float3(.07,.07,.20),smoothstep(0,.55,r.y));
    float2 cell=floor(float2(az*24,r.y*52));float on=lerp(.42,step(.62,hash(cell+.5)),fine);
    float3 wall=lerp(float3(.12,.09,.22),lerp(float3(1,.72,.36),float3(1,.36,.72),lerp(.4+.4*sin(az*2.3),step(.6,hash(cell+7.3)),fine)),on*.8);
    float3 up=lerp(wall,sky,smoothstep(roof-.03,roof+.03,r.y));
    return lerp(float3(.08,.07,.13),up,smoothstep(-.10,.02,r.y));
   }
   // Two lamps to a block, at its corners. What they give a surface, and w how they shine in a wet one.
   float4 lamps(float3 p,float3 n,float3 mirror){
    float4 sum=0;
    [unroll] for(int s=-1;s<2;s+=2){
     float2 at=s*float2(7.35,7.35),c=28*round((p.xz-at)/28)+at;
     float3 d=float3(c.x,4.2,c.y)-p;float q=dot(d,d);
     float reach=saturate(1-q*q/46000);reach*=reach;d/=sqrt(q);
     float glow=40/(16+q)*reach;
     sum.rgb+=glow*(.25+.75*saturate(dot(n,d)))*float3(1,.70,.38);
     sum.w+=reach*pow(saturate(dot(mirror,d)),42);
    }
    return sum;
   }
   half4 frag(Pixel i):SV_Target{
    float3 p=i.p;
    float3 dir=normalize(_WorldSpaceCameraPos-_Centre.xyz-p);
    float3 n=normalize(i.normal);
    float3 albedo=i.color.rgb;
    float flag=round(i.color.a*255);
    if(i.fleet.a>.5 && (flag==3||flag==11))albedo*=i.fleet.rgb;
    float3 lightDir=float3(-.43,.82,-.38);
    float key=saturate(dot(lightDir,n));
    // Baked once for the ground: r direct sun, g open sky.
    float2 baked=tex2D(_StreetSun,p.xz/180+.5).rg;
    bool ground=p.y<.2 && n.y>.6 && i.live<.5 && flag!=12;
    if(max(abs(p.x),abs(p.z))>89)baked=1;
    float sunlit=ground||i.live>.5?baked.x:1;
    float open=ground?.38+.62*baked.y:1;
    float d=distance(_WorldSpaceCameraPos,p+_Centre.xyz);
    float detail=saturate(1-d/60);
    if(flag==9){
     // Asphalt: grain, worn wheel tracks, old patches and hairline tar.
     float2 lane=abs(p.xz-28*floor(p.xz/28)-14);
     float track=min(lane.x<5?abs(abs(lane.x-1.7)-.75):9,lane.y<5?abs(abs(lane.y-1.7)-.75):9);
     albedo*=.95+.09*noise(p.xz*.22)-.055*(1-smoothstep(.12,.5,track));
     float patch=noise(floor(p.xz/float2(3.1,4.3))*7.7+3);
     albedo*=patch>.86?.91:1;
     float tar=abs(noise(p.xz*.31+9)-.5);
     albedo*=1-.13*detail*(1-smoothstep(.002,.009,tar));
     albedo*=1+(noise(p.xz*21)*.6+noise(p.xz*47)*.4-.5)*.17*saturate(1-d/22);
    }else if(flag==10){
     albedo*=.90+.2*noise(p.xz*1.7+p.y*2.1);
     key=saturate(key*.8+.22);
     if(n.y>.7)albedo*=1+(noise(p.xz*19)-.5)*.26*detail;
    }else if(flag==13)albedo*=.965+.05*noise(p.xz*.7)+.05*noise(p.xz*float2(1.3,6)+2*sin(p.x*.5))*detail;
    else if(flag==11||flag==1)albedo*=(.965+.06*noise(float2(p.x+p.z,p.y)*1.1))*lerp(.9,1,saturate(p.y*.5));
    float3 fill=lerp(float3(.56,.54,.57),float3(.60,.68,.82),n.y*.5+.5);
    fill+=float3(.10,.075,.045)*saturate(-n.y*.5+.35);
    float3 light=fill*open+key*sunlit*float3(.60,.51,.36);
    float night=_TownNight,wet=0;
    float3 mirror=reflect(-dir,n);
    if(night>.5){
     float4 lamp=lamps(p,n,mirror);
     // Signs and shop windows colour everything near the ground.
     float3 neon=lerp(float3(1,.16,.62),float3(.10,.58,1),smoothstep(.34,.66,noise(p.xz*.055+3)))*(.07+.17*exp(-.25*max(p.y,0)));
     light=lerp(float3(.13,.11,.22),float3(.15,.17,.34),n.y*.5+.5)*open+key*sunlit*float3(.09,.11,.20)+lamp.rgb*(.55+.45*open)+neon*(.5+.5*open);
     float3 to=p+_Centre.xyz-_TownBeam.xyz;float ahead=dot(to,_TownBeamTo.xyz);
     float aside=length(to-_TownBeamTo.xyz*ahead)/(1.1+.34*max(ahead,0));
     light+=_TownBeamTo.w*step(.2,ahead)*(1-smoothstep(.35,1,aside))*saturate(1.15-ahead/32)*float3(1.15,1.05,.82);
     wet=lamp.w;
    }
    float3 c=albedo*light+.018*(1-.6*night);
    if(night>.5&&(flag==9||ground)){
     // It has just rained.
     float pool=flag==9?.35+.65*smoothstep(.38,.62,noise(p.xz*.16+5)):.25;
     float grazing=pow(1-saturate(dot(dir,n)),3);
     c+=nightStreet(mirror,0)*pool*(.05+.55*grazing)+wet*pool*float3(1,.70,.40)*(.25+.9*grazing);
    }
    if(flag==1){
     float row=p.y*3.55;
     float2 cell=abs(frac(float2((p.x+p.z)*1.35+.5*fmod(floor(row),2),row))-.5);
     c*=1-.15*smoothstep(.444,.49,max(cell.x,cell.y))*saturate(1.6-d/40);
    }else if(flag==2){
     // Shop and flat windows: sky in the glass, and a different room behind each.
     float3 r=reflect(-dir,n);
     float facing=saturate(dot(dir,n));
     float2 cell=floor(float2((p.x*abs(n.z)+p.z*abs(n.x))/1.3,p.y/1.55));
     float room=hash(cell+floor(n.xz*3));
     float3 inside=albedo*(.42+.5*room)+(room>.8?float3(.30,.20,.07):0);
     float shine=.24+.6*pow(1-facing,3);
     if(night>.5){
      float hue=hash(cell*1.7+4.1),lit=step(.40,room)*(i.live>.5?0:1);
      inside=lerp(albedo*.10+.02,(hue<.62?float3(1,.76,.40):hue<.82?float3(1,.38,.72):float3(.34,.80,1))*(.62+.5*hash(cell+2.6)),lit);
      c=lerp(inside,nightStreet(r,1),shine*.4);
     }else c=lerp(inside,street(r),shine)+.35*pow(saturate(dot(r,lightDir)),60);
    }else if(flag==12){
     // Water: moving facets, sky, and foam where it meets the sand.
     float t=_Time.y;
     float2 q=p.xz*(p.y>-.3?2.4:1);
     float2 w=float2(cos(q.x*.31+t*.9+sin(q.y*.23)),cos(q.y*.37-t*.7+sin(q.x*.19)))*.05
      +float2(cos(q.x*1.3+q.y*.8+t*1.7),cos(q.y*1.1-q.x*.7-t*1.4))*.035;
     w*=saturate(1.25-d/150);
     n=normalize(float3(w.x,1,w.y));
     float3 r=reflect(-dir,n);r.y=max(r.y,.06);
     float fres=.06+.75*pow(1-saturate(dot(dir,n)),4);
     float shore=max(max(p.x-97.6,-77-p.x),max(p.z-77,-97.6-p.z));
     float3 deep=lerp(albedo*1.22+float3(.05,.1,.07),albedo*.78,smoothstep(0,46,shore));
     if(night>.5)deep*=float3(.10,.14,.30);
     c=lerp(deep,night>.5?nightStreet(r,0):street(r),fres)+.9*pow(saturate(dot(r,lightDir)),240);
     if(p.y<-.3){
      float edge=shore+.9*sin(p.x*.21+p.z*.17+t*.5)+.5*noise(p.xz*.9+t*.3);
      float foam=(1-smoothstep(.2,1.5,edge))+.55*(1-smoothstep(.0,.35,abs(edge-3.6-.8*sin(t*.4))));
      c=lerp(c,1-.62*night,saturate(foam*(.55+.6*noise(p.xz*2.6+t*.2)))*.85);
     }
    }else if(flag==14)c=albedo*(1.12+.4*night)+.10;
    else if(flag>2 && flag<9){
     // 3 and 8 gloss paint, 4 metal, 5 lamp, 6 satin. See mercer_gt.py.
     float facing=saturate(dot(dir,n));
     float sun=saturate(dot(reflect(-lightDir,n),dir))*(.25+.75*sunlit);
     float3 around=night>.5?nightStreet(mirror,0)*1.1:street(mirror);
     if(night>.5)sun=max(sun*.3,wet);
     if(flag==3||flag==8){
      c*=.76+.32*facing;
      float coat=.055+.62*pow(1-facing,4);
      c=c*(1-.5*coat)+around*coat+.11*pow(sun,14)+.85*pow(sun,190);
     }else if(flag==4)c=around*(albedo*.62+.36)*(1.06-.2*facing)*(.6+.4*sunlit)+.7*pow(sun,90);
     else if(flag==5)c=albedo*(.86+.2*key+.7*night)+around*(.10+.5*pow(1-facing,3))+.5*pow(sun,60);
     else c+=.10*pow(sun,9)+.05*pow(1-facing,3);
    }
    if(ground && flag==0 && p.y>.12){
     // Paving: flags of three sizes of tone, joints fade with distance.
     float2 cell=p.xz*.88;
     float2 tile=abs(frac(cell)-.5);
     c*=1-.13*smoothstep(.468,.497,max(tile.x,tile.y))*saturate(1.5-d/38);
     c*=.965+.06*hash(floor(cell));
    }
    c=lerp(c,lerp(float3(.86,.91,.93),float3(.26,.15,.40),night),smoothstep(18,300,d)*.80);
    #ifndef UNITY_COLORSPACE_GAMMA
     c=GammaToLinearSpace(saturate(c));
    #endif
    return half4(c,1);
   }
   ENDHLSL
  }
 }
}
