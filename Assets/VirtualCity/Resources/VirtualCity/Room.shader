Shader "VirtualCity/Room" {
 // Interiors from Rooms.bytes. The light is already in the vertex colours, see Tools/Township/rooms.py.
 // Everything is worked out in room space, so a room looks the same wherever it is placed.
 // The second town has the same rooms in other colours: _Shift turns every hue, in radians.
 Properties { _Dim ("Fade to black",Range(0,1))=0 _Shift ("Turn of the colours",Float)=0 }
 SubShader {
  Tags {"RenderType"="Opaque"}
  Pass {
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.0
   #include "UnityCG.cginc"
   #include "TownSpace.cginc"
   float _Dim,_Shift;
   // Round the grey axis, so that light and dark stay what they are.
   float3 turn(float3 c){
    float s,k;sincos(_Shift,s,k);const float3 g=float3(.57735,.57735,.57735);
    float3 o=saturate(c*k+cross(g,c)*s+g*dot(g,c)*(1-k));
    // Wood and brass keep their own colour.
    float wood=smoothstep(.12,.34,(c.g-c.b)/max(c.r-c.b,.001))*saturate((c.r-c.b)*14)*step(c.g,c.r);
    return lerp(o,c,wood);
   }
   struct V {float4 pos:POSITION;float3 normal:NORMAL;float4 color:COLOR;};
   struct Pixel {float4 pos:SV_POSITION;float3 p:TEXCOORD0;half4 color:COLOR;float3 normal:TEXCOORD1;float3 view:TEXCOORD2;};
   Pixel vert(V v){
    Pixel o;
    o.pos=ToScreen(FromEye(v.pos));
    o.p=v.pos.xyz;
    o.normal=v.normal;
    o.color=v.color;
    o.view=mul(unity_WorldToObject,float4(_WorldSpaceCameraPos,1)).xyz-v.pos.xyz;
    return o;
   }
   float hash(float2 i){return frac(sin(dot(i,float2(12.99,78.23)))*437.5);}
   // A joint of half width h at distance d, softened to the size of a pixel.
   float joint(float d,float h,float px){return saturate((h-d)/px+.5)*min(1,2*h/px);}
   // Brick or tile courses: x the joint, y a tone for each piece.
   float2 courses(float2 q,float2 size,float gap,float px){
    float row=floor(q.y/size.y);
    float2 cell=float2(q.x/size.x+.5*(row-2*floor(row*.5)),q.y/size.y);
    float2 d=(.5-abs(frac(cell)-.5))*size;
    return float2(max(joint(d.x,gap,px),joint(d.y,gap,px)),hash(float2(row,floor(cell.x))));
   }
   half4 frag(Pixel i):SV_Target{
    float3 c=_Shift==0?i.color.rgb:turn(i.color.rgb),p=i.p,n=normalize(i.normal);
    float flag=round(i.color.a*255);
    float away=length(i.view);
    float3 dir=i.view/away;
    float facing=saturate(dot(n,dir));
    float past=max(max(p.z-9,-p.z),abs(p.x)-5);
    if(_Shift!=0 && flag==5 && past>.26){                         // the second town outside the window: night
     float2 at=float2(abs(p.x)>5?p.z:p.x,p.y);
     if(past>.315)c=lerp(float3(.56,.22,.50),float3(.12,.09,.27),saturate((p.y-1)*.62));
     else if(past>.305)c=float3(.10,.07,.19)+.05*c;
     else c=lerp(float3(.17,.12,.29),lerp(float3(1,.80,.46),float3(1,.45,.72),step(.6,sin(at.x*2.1))),smoothstep(.1,.3,sin(at.x*11.3+at.y*17.1)+.35));
    }
    if(flag==8)c*=.90+.42*(1-facing)*(1-facing);                  // cloth: soft edge
    else if(flag==9)c=lerp(c,1,.8*smoothstep(.45,1,facing));      // neon: white core
    else if(flag>0 && flag!=5){
     // A plain painted room to reflect: dark floor, light above, one lamp.
     float3 r=2*dot(n,dir)*n-dir;
     float above=smoothstep(-.35,.6,r.y+.14*sin(r.x*5+r.z*4));
     float lamp=pow(saturate(dot(r,float3(.2801,.8003,-.5302))),28);
     float rim=1-facing;rim*=rim;rim*=rim;
     float px=.0013*away/max(facing,.2);
     float2 q=abs(n.y)>.5?p.xz:float2(abs(n.z)>.5?p.x:p.z,p.y);
     if(flag==1){                                                 // brick
      float2 b=courses(q,float2(.23,.075),.006,px);
      c=c*lerp(.86+.26*b.y,.80,b.x)+.05*b.x;
     }else if(flag==7){                                           // glazed tile
      float2 b=courses(q,float2(.15,.075),.0025,px);
      c=c*(.95+.08*b.y)*(1-.22*b.x)+((.05+.45*rim)*above+.22*lamp)*(.3+.7*c)*(1-b.x);
     }else if(flag==6){                                           // floor boards
      float board=floor(p.x/.145);
      float along=p.z/1.35+hash(float2(board,0));
      float tone=frac(sin(board*7.7+floor(along)*31.7)*437.5);
      float seam=max(joint((.5-abs(frac(p.x/.145)-.5))*.145,.0028,px),joint((.5-abs(frac(along)-.5))*1.35,.0025,px));
      float grain=sin(p.x*160+4*sin(p.z*2.3+tone*20))*sin(p.x*61+tone*9)*saturate(1.3-px*130);
      c=c*(.88+.22*tone+.045*grain)*(1-.45*seam)+(.32*rim*above+.10*lamp)*(.35+.65*c);
     }else if(flag==3)c=c*(.95+.10*above)+((.035+.42*rim)*above+.20*lamp)*(.25+.75*c);  // polished
     else if(flag==4)c=c*(.50+.95*above)+(.55*lamp+.25*rim*above)*(.25+.75*c);          // metal
     else c=c*(.72+.5*above)+(.6*lamp+.4*rim)*(.4+.6*c);                               // glass
    }
    c*=1-_Dim;
    #ifndef UNITY_COLORSPACE_GAMMA
     c=GammaToLinearSpace(saturate(c));
    #endif
    return half4(c,1);
   }
   ENDHLSL
  }
 }
}
