using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace VirtualCity
{
    // At the wheel: a steering wheel turned with the thumb takes the place of the walking
    // stick, with a horn in its hub, two pedals, a D/R lever and a speedometer. From the driver's
    // seat two arrows steer; the car's own wheel and dials show what the drawn ones do.
    public sealed partial class TownView
    {
        // Cells of Tools/Township/drive_ui.py, pixels from the top left of a 1024 sheet.
        static readonly Rect WheelCell=new(0,0,512,512),DialCell=new(512,0,320,320),NeedleCell=new(840,0,40,260),
            GasCell=new(0,520,200,400),BrakeCell=new(210,520,240,270),GateCell=new(470,520,150,270),KnobCell=new(640,520,120,120),
            LeaveCell=new(470,800,150,150),RightCell=new(630,800,150,150),LookCell=new(790,800,150,150),KeyCell=new(800,520,150,150),ArrowCell=new(220,798,224,224);
        const float FullLock=112,DialTop=80;
        static Texture2D driveArt;
        RectTransform wheelArt,needle,knob,gasArt,brakeArt,leaveArt,grip,leftArt,rightArt;
        Text speedText,gearText;
        float knobTop,wheelTurn,lastTouch,needleAt,asked,askedFor;
        int wheelPointer=int.MinValue,arrow;     // arrow: -1 left, 1 right
        readonly System.Collections.Generic.List<(int finger,int way)> thumbs=new();  // on the arrows, the newest last and in charge
        bool backing,honking;

        static RectTransform DrivePart(Transform p,Rect cell,float x,float y,float w,float height)
        {
            if(!driveArt)driveArt=Resources.Load<Texture2D>("VirtualCity/DriveUI");
            var img=Picture(p,driveArt,x,y,w,height);
            img.uvRect=new Rect(cell.x/1024,1-(cell.y+cell.height)/1024,cell.width/1024,cell.height/1024);
            return img.rectTransform;
        }
        static void Pivot(RectTransform r,float px,float py)
        {
            var size=r.sizeDelta;var was=r.pivot;r.pivot=new Vector2(px,py);
            r.anchoredPosition+=new Vector2((px-was.x)*size.x,(py-was.y)*size.y);
        }
        void Hold(string name,RectTransform art,float x,float y,float w,float height,System.Action<bool> held)
        {
            var pad=Box(controls,x,y,w,height,"00000000");pad.name=name;
            Bind(pad,EventTriggerType.PointerDown,e=>held(true));
            Bind(pad,EventTriggerType.PointerUp,e=>held(false));
        }
        // How far the wheel turns each way, and how high its hub stands in the driver's view.
        float Lock=>port.Cockpit?TownWorld.CabinLock:FullLock;
        float HubUp=>375+(h-1280)*(h>1280?.5f:.7f);
        void DrawDriving()
        {
            // Wheel. The finger holds the rim wherever it lands and carries it round.
            bool cabin=port.Cockpit;
            wheelArt=needle=null;
            if(cabin){
                // Here the wheel is for the eye and the horn.
                grip=Box(controls,0,0,470,470,"00000000");
            }else{
                const float size=306;float wx=12,wy=h-322;
                Circle(controls,wx-6,wy-2,size+12,"0a123248");
                wheelArt=DrivePart(controls,WheelCell,wx,wy,size,size);Pivot(wheelArt,.5f,.5f);
                grip=Box(controls,wx-8,wy-14,size+22,size+22,"00000000");
            }
            grip.name="Wheel";
            Vector2 From(PointerEventData e){
                RectTransformUtility.ScreenPointToLocalPointInRectangle(grip,e.position,null,out var at);
                return at-grip.rect.center;
            }
            float Clock(Vector2 v)=>Mathf.Atan2(v.x,v.y)*Mathf.Rad2Deg;
            Bind(grip,EventTriggerType.PointerDown,e=>{
                var v=From(e);
                if(v.magnitude<(cabin?66:50)){honking=true;wheelPointer=e.pointerId;lastTouch=float.NaN;return;}
                if(cabin)return;
                wheelPointer=e.pointerId;lastTouch=Clock(v);
            });
            Bind(grip,EventTriggerType.Drag,e=>{
                if(e.pointerId!=wheelPointer||honking)return;
                var v=From(e);if(v.magnitude<34)return;
                float now=Clock(v);
                wheelTurn=Mathf.Clamp(wheelTurn+Mathf.DeltaAngle(lastTouch,now),-Lock,Lock);lastTouch=now;
            });
            Bind(grip,EventTriggerType.PointerUp,e=>{if(e.pointerId==wheelPointer){wheelPointer=int.MinValue;honking=false;}});
            leftArt=rightArt=null;
            if(cabin)DrawArrows();

            // Lever: forward or back, one tap.
            float gx=cabin?597:323,gy=h-(cabin?Mathf.Max(490,HubUp+115):214);
            DrivePart(controls,GateCell,gx,gy,94,169);
            Label(controls,"D",gx,gy+20,94,50,32,"7f90ae");Label(controls,"R",gx,gy+99,94,50,32,"7f90ae");
            knob=DrivePart(controls,KnobCell,gx+10,gy+8,74,74);knobTop=knob.anchoredPosition.y;
            gearText=Label(knob,"D",0,-1,74,74,38,White);
            var lever=Box(controls,gx-3,gy-6,100,181,"00000000");Tap(lever,"Gear",()=>backing=!backing);

            // Pedals sink towards their hinge at the bottom.
            brakeArt=DrivePart(controls,BrakeCell,427,h-215,145,163);Pivot(brakeArt,.5f,0);
            gasArt=DrivePart(controls,GasCell,582,h-301,124,248);Pivot(gasArt,.5f,0);
            Outlined(Label(controls,"BRAKE",427,h-51,145,32,24,White));Outlined(Label(controls,"GAS",582,h-51,124,32,24,White));
            Hold("BRAKE",brakeArt,420,h-226,157,226,v=>braking=v);
            Hold("GAS",gasArt,578,h-314,142,314,v=>gas=v);

            // Speedometer.
            if(!cabin)DrawDial();

            // Out of the car, and back on its wheels.
            leaveArt=DrivePart(controls,LeaveCell,602,124,96,96);Tap(Box(controls,592,118,116,134,"00000000"),"Exit",Ride);
            Outlined(Label(controls,"EXIT",592,216,116,30,23,White));
            DrivePart(controls,RightCell,614,258,72,72);Tap(Box(controls,600,252,100,110,"00000000"),"Tow",()=>{ResetInput();port.Tow();});
            Outlined(Label(controls,"RESET",600,327,100,26,19,White));
        }
        // Side by side for one thumb, which may slide from one to the other.
        void DrawArrows()
        {
            const float size=156,edge=16,step=170;
            void Aim(PointerEventData e,bool down){
                RectTransformUtility.ScreenPointToLocalPointInRectangle(controls,e.position,null,out var at);
                int i=thumbs.FindIndex(t=>t.finger==e.pointerId);
                if(i<0&&down){thumbs.Add(default);i=thumbs.Count-1;}
                if(i>=0)thumbs[i]=(e.pointerId,at.x-controls.rect.xMin<edge+step-7?-1:1);
                arrow=thumbs.Count>0?thumbs[^1].way:0;
            }
            RectTransform Arrow(string name,float x,bool turned){
                var art=DrivePart(controls,ArrowCell,x,h-209,size,size);
                if(turned){var img=art.GetComponent<RawImage>();var uv=img.uvRect;img.uvRect=new Rect(uv.xMax,uv.y,-uv.width,uv.height);}
                Outlined(Label(controls,name.ToUpperInvariant(),x,h-51,size,32,24,White));
                var pad=Box(controls,x-(turned?7:edge),h-240,step+(turned?14:2),240,"00000000");pad.name=name;
                Bind(pad,EventTriggerType.PointerDown,e=>Aim(e,true));
                Bind(pad,EventTriggerType.Drag,e=>Aim(e,false));
                Bind(pad,EventTriggerType.PointerUp,e=>{thumbs.RemoveAll(t=>t.finger==e.pointerId);Aim(e,false);});
                return art;
            }
            leftArt=Arrow("Left",edge,false);rightArt=Arrow("Right",edge+step,true);
        }
        // The longer an arrow is held, the faster the wheel turns, so a short touch moves the car only
        // a little to the side. When he lets go the wheel comes back and the car runs along the street.
        void SteerByArrows(float dt)
        {
            float ask=Mathf.Abs(keySteer)>.01f?keySteer:arrow;
            askedFor=ask*asked>0?askedFor+dt:0;asked=ask;
            bool back=ask==0||ask*wheelTurn<0;
            wheelTurn=Mathf.MoveTowards(wheelTurn,(ask==0?port.Straighten:ask)*Lock,dt*Lock*(back?5:1.6f+5*askedFor));
            Sink(leftArt,ask<0,dt);Sink(rightArt,ask>0,dt);
        }
        void DrawDial()
        {
            float dx=531,dy=h-500,ds=176;
            DrivePart(controls,DialCell,dx,dy,ds,ds);
            for(int k=0;k<5;k++){
                float a=(-130+65*k)*Mathf.Deg2Rad;
                Label(controls,(k*20).ToString(),dx+ds/2+Mathf.Sin(a)*46-20,dy+ds/2-Mathf.Cos(a)*46-12,40,24,18,k>3?"ff8d8f":"c9d6ea");
            }
            speedText=Label(controls,"0",dx,dy+ds*.60f,ds,44,40,White);
            Label(controls,"km/h",dx,dy+ds*.80f,ds,22,16,"9fb2d0");
            needle=DrivePart(controls,NeedleCell,dx+ds/2-11,dy+ds/2-71.5f,22,143);Pivot(needle,.5f,.5f);
        }
        void RefreshDriving(float dt)
        {
            if(leftArt)SteerByArrows(dt);
            else if(wheelPointer==int.MinValue||honking)
                wheelTurn=Mathf.MoveTowards(wheelTurn,Mathf.Abs(keySteer)>.01f?keySteer*Lock:0,dt*Lock*3.8f);
            if(wheelArt)wheelArt.localRotation=Quaternion.Euler(0,0,-wheelTurn);
            else{
                var full=Full;var hub=port.HubView;
                grip.anchoredPosition=new Vector2(full.x+hub.x*full.width,-full.y-(1-hub.y)*full.height);
            }
            port.Horn(honking||Keys.Held(KeyCode.H));
            float to=backing?gateLow:0;
            knob.anchoredPosition=new Vector2(knob.anchoredPosition.x,Mathf.MoveTowards(knob.anchoredPosition.y,knobTop-to,dt*700));
            gearText.text=backing?"R":"D";
            Sink(gasArt,port.Move.y!=0,dt);Sink(brakeArt,port.Brake,dt);
            float speed=port.Kph;
            leaveArt.GetComponent<RawImage>().color=new Color(1,1,1,speed>3?.45f:1);
            if(!needle)return;
            needleAt=Mathf.Lerp(needleAt,speed,1-Mathf.Exp(-dt*9));
            needle.localRotation=Quaternion.Euler(0,0,130-Mathf.Min(needleAt,DialTop+3)*260/DialTop);
            speedText.text=Mathf.RoundToInt(speed).ToString();
        }
        // White words that stay readable over sand.
        static void Outlined(Text t){var o=t.gameObject.AddComponent<Outline>();o.effectColor=new Color(.03f,.05f,.1f,.85f);o.effectDistance=new Vector2(1.7f,-1.7f);}
        const float gateLow=79;
        float keySteer;
        static void Sink(RectTransform pedal,bool down,float dt)
        {
            var goal=down?new Vector3(.96f,.90f,1):Vector3.one;
            pedal.localScale=Vector3.MoveTowards(pedal.localScale,goal,dt*1.4f);
            float k=Mathf.InverseLerp(1,.90f,pedal.localScale.y);
            pedal.GetComponent<RawImage>().color=Color.Lerp(Color.white,new Color(.66f,.72f,.84f),k);
        }
    }
}
