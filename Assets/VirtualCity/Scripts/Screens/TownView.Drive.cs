using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace VirtualCity
{
    // At the wheel: LEFT and RIGHT under one thumb, UP and DOWN under the other, with a horn and a speedometer.
    // From the driver's seat the car's own dials show the speed, and its hub is the horn.
    public sealed partial class TownView
    {
        // Cells of Resources/VirtualCity/DriveUI.png, pixels from the top left of the sheet.
        static readonly Rect LeftCell=new(0,0,224,224),RightCell=new(232,0,224,224),UpCell=new(464,0,224,224),DownCell=new(696,0,224,224),
            NeedleCell=new(952,0,40,260),DialCell=new(0,232,320,320),
            HornCell=new(328,280,150,150),LeaveCell=new(486,280,150,150),ResetCell=new(644,280,150,150),LookCell=new(802,280,150,150);
        const float SheetWide=1024,SheetTall=552,DialTop=80;
        static Texture2D driveArt;
        readonly Pair steer=new(),pedal=new();      // -1 is LEFT and DOWN, 1 is RIGHT and UP
        RectTransform needle,leaveArt,hub;
        Text speedText;
        float wheelTurn,needleAt,asked,askedFor,keySteer,wanted,stood;     // wheelTurn: -1 full left, 1 full right
        bool honking;

        // Two arrows for one thumb, which may slide from one to the other. The newest finger on them is in charge.
        sealed class Pair
        {
            struct Finger{public int id,way;public bool adopted;}
            readonly List<Finger> fingers=new();
            public RectTransform less,more;
            public Func<Vector2,int> Side;
            public int Way=>fingers.Count>0?fingers[^1].way:0;
            public void Touch(PointerEventData e,bool down)
            {
                int i=fingers.FindIndex(f=>f.id==e.pointerId);
                var f=new Finger{id=e.pointerId,way=Side(e.position)};
                if(i>=0)fingers[i]=f;else if(down)fingers.Add(f);
            }
            public void Lift(PointerEventData e)=>fingers.RemoveAll(f=>f.id==e.pointerId);
            public void Clear()=>fingers.Clear();
            // The page is drawn anew under the fingers. Unity tells the new arrows nothing about them, so the screen itself is asked.
            public void Adopt(){for(int i=0;i<fingers.Count;i++){var f=fingers[i];f.adopted=true;fingers[i]=f;}}
            public void Follow()
            {
                for(int i=fingers.Count-1;i>=0;i--){
                    var f=fingers[i];if(!f.adopted)continue;
                    if(!Keys.Finger(f.id,out var at)){fingers.RemoveAt(i);continue;}
                    f.way=Side(at);fingers[i]=f;
                }
            }
        }
        static RectTransform DrivePart(Transform p,Rect cell,float x,float y,float w,float height)
        {
            if(!driveArt)driveArt=Resources.Load<Texture2D>("VirtualCity/DriveUI");
            var img=Picture(p,driveArt,x,y,w,height);
            img.uvRect=new Rect(cell.x/SheetWide,1-(cell.y+cell.height)/SheetTall,cell.width/SheetWide,cell.height/SheetTall);
            return img.rectTransform;
        }
        static void Pivot(RectTransform r,float px,float py)
        {
            var size=r.sizeDelta;var was=r.pivot;r.pivot=new Vector2(px,py);
            r.anchoredPosition+=new Vector2((px-was.x)*size.x,(py-was.y)*size.y);
        }
        RectTransform Hold(string name,float x,float y,float w,float height,Action<bool> held)
        {
            var pad=Box(controls,x,y,w,height,"00000000");pad.name=name;
            Bind(pad,EventTriggerType.PointerDown,e=>held(true));
            Bind(pad,EventTriggerType.PointerUp,e=>held(false));
            return pad;
        }
        // How high the hub of the wheel stands in the driver's view.
        float HubUp=>375+(h-1280)*(h>1280?.5f:.7f);
        void DrawDriving()
        {
            hub=needle=null;
            if(port.Cockpit)hub=Hold("Horn",0,0,144,144,v=>honking=v);
            else{
                DrawDial(6,h-402);
                DrivePart(controls,HornCell,216,h-338,96,96);Outlined(Label(controls,"HORN",206,h-245,116,30,23,White));
                Hold("Horn",200,h-346,128,136,v=>honking=v);
            }
            // Side by side for the thumb that steers, one above the other for the thumb that drives.
            const float size=156,edge=16,step=170,rise=192,split=edge+step-7;
            float low=h-209,right=720-edge-size,seam=h-212;
            Vector2 At(Vector2 p){RectTransformUtility.ScreenPointToLocalPointInRectangle(controls,p,null,out var at);return new Vector2(at.x-controls.rect.xMin,controls.rect.yMax-at.y);}
            RectTransform Arrow(Pair pair,string name,Rect cell,float x,float y,Rect touch){
                var art=DrivePart(controls,cell,x,y,size,size);Pivot(art,.5f,.5f);
                Outlined(Label(controls,name.ToUpperInvariant(),x,y+158,size,32,24,White));
                var pad=Box(controls,touch.x,touch.y,touch.width,touch.height,"00000000");pad.name=name;
                Bind(pad,EventTriggerType.PointerDown,e=>pair.Touch(e,true));
                Bind(pad,EventTriggerType.Drag,e=>pair.Touch(e,false));
                Bind(pad,EventTriggerType.PointerUp,pair.Lift);
                return art;
            }
            steer.Side=p=>At(p).x<split?-1:1;pedal.Side=p=>At(p).y>seam?-1:1;
            steer.less=Arrow(steer,"Left",LeftCell,edge,low,new Rect(0,h-240,split,240));
            steer.more=Arrow(steer,"Right",RightCell,edge+step,low,new Rect(split,h-240,step+14,240));
            pedal.less=Arrow(pedal,"Down",DownCell,right,low,new Rect(right-36,seam,720-right+36,212));
            pedal.more=Arrow(pedal,"Up",UpCell,right,low-rise,new Rect(right-36,seam-216,720-right+36,216));

            // Out of the car, and back on its wheels.
            leaveArt=DrivePart(controls,LeaveCell,602,124,96,96);Tap(Box(controls,592,118,116,134,"00000000"),"Exit",Ride);
            Outlined(Label(controls,"EXIT",592,216,116,30,23,White));
            DrivePart(controls,ResetCell,614,258,72,72);Tap(Box(controls,600,252,100,110,"00000000"),"Tow",()=>{ResetInput();port.Tow();});
            Outlined(Label(controls,"RESET",600,327,100,26,19,White));
        }
        // The longer an arrow is held, the faster the wheel turns, so a short touch moves the car only
        // a little to the side. When he lets go the wheel comes back and the car runs along the street.
        void SteerByArrows(float dt)
        {
            float ask=Mathf.Abs(keySteer)>.01f?keySteer:steer.Way;
            askedFor=ask*asked>0?askedFor+dt:0;asked=ask;
            bool back=ask==0||ask*wheelTurn<0;
            wheelTurn=Mathf.MoveTowards(wheelTurn,ask==0?port.Straighten:ask,dt*(back?5:1.6f+5*askedFor));
            Sink(steer.less,ask<0,dt);Sink(steer.more,ask>0,dt);
        }
        // UP drives on. DOWN brakes, and once the car has stood for a moment it backs up: there is no gear to change.
        // Pressed while the car stands it backs up at once. Where a mission wants him to stop, DOWN only holds the car.
        void GoByArrows(float key,float dt)
        {
            const float Breath=.5f;
            float ask=key!=0?key:pedal.Way,roll=port.Roll;
            stood=ask>=0||roll>.4f?0:roll<-.4f||wanted>=0?Breath:stood+dt;wanted=ask;
            if(job>=0&&settle>0)stood=Mathf.Min(stood,-.2f);
            bool brake=ask<0&&stood<Breath;
            port.Move=new Vector2(wheelTurn,brake?0:ask);
            port.Brake=brake||Keys.Held(KeyCode.Space);
            Sink(pedal.less,ask<0||port.Brake,dt);Sink(pedal.more,ask>0,dt);
        }
        void DrawDial(float dx,float dy)
        {
            const float ds=176;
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
            SteerByArrows(dt);
            if(hub){
                var full=Full;var at=port.HubView;
                hub.anchoredPosition=new Vector2(full.x+at.x*full.width,-full.y-(1-at.y)*full.height);
            }
            port.Horn(honking||Keys.Held(KeyCode.H));
            float speed=port.Kph;
            leaveArt.GetComponent<RawImage>().color=new Color(1,1,1,speed>3?.45f:1);
            if(!needle)return;
            needleAt=Mathf.Lerp(needleAt,speed,1-Mathf.Exp(-dt*9));
            needle.localRotation=Quaternion.Euler(0,0,130-Mathf.Min(needleAt,DialTop+3)*260/DialTop);
            speedText.text=Mathf.RoundToInt(speed).ToString();
        }
        // White words that stay readable over sand.
        static void Outlined(Text t){var o=t.gameObject.AddComponent<Outline>();o.effectColor=new Color(.03f,.05f,.1f,.85f);o.effectDistance=new Vector2(1.7f,-1.7f);}
        static void Sink(RectTransform arrow,bool down,float dt)
        {
            float k=Mathf.MoveTowards(Mathf.InverseLerp(1,.92f,arrow.localScale.x),down?1:0,dt*14);
            arrow.localScale=Vector3.one*Mathf.Lerp(1,.92f,k);
            arrow.GetComponent<RawImage>().color=Color.Lerp(Color.white,new Color(.66f,.72f,.84f),k);
        }
    }
}
