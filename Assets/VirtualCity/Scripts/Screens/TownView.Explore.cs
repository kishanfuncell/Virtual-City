using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using static VirtualCity.TownLedger;

namespace VirtualCity
{
    public sealed partial class TownView
    {
        TownWorld port;
        RectTransform controls,strip,thumb,mapCar,talkButton,driveButton,panel;
        Text hint,location,driveLabel,talkLabel;
        Vector2 stick;
        int pin=-1,line,choice,stickPointer;
        float noteUntil;
        string note;
        void EnterPort()
        {
            if(port)return;
            job=-1;closing=pausing=false;script=null;
            port=new GameObject("Port Mercer").AddComponent<TownWorld>();
            try{port.SetupPort(Full.width/Full.height);}
            catch{
                port.ShutdownPort();port=null;
                throw;
            }
            pin=-1;mapOpen=false;
            DrawExplore();
        }
        void ResetInput()
        {
            stick=Vector2.zero;honking=false;stickPointer=int.MinValue;wheelTurn=stood=0;steer.Clear();pedal.Clear();
            if(port){port.Move=port.Look=Vector2.zero;port.Brake=port.Sprint=false;port.Horn(false);}
        }
        void OnApplicationFocus(bool focused){if(!focused)ResetInput();}
        static void Bind(RectTransform r,EventTriggerType kind,Action<PointerEventData> action)
        {
            r.GetComponent<Graphic>().raycastTarget=true;
            var events=r.GetComponent<EventTrigger>();
            if(!events)events=r.gameObject.AddComponent<EventTrigger>();
            var e=new EventTrigger.Entry{eventID=kind};
            e.callback.AddListener(data=>action((PointerEventData)data));
            events.triggers.Add(e);
        }
        void DrawExplore()
        {
            // A goal is reached or the view changes on the road: fingers on the arrows stay in charge.
            if(port.Driving&&!port.InTransit&&!port.Serving&&!mapOpen&&!closing&&!pausing&&steer.less){honking=false;steer.Adopt();pedal.Adopt();}
            else ResetInput();
            Clear(page);Clear(stage);
            page=RectAt(root,"Explore Mercer",0,0,720,h);
            if(port.Talking>=0){OpenStory();DrawConversation();return;}
            if(mapOpen){DrawMap();return;}
            backplate.GetComponent<Image>().color=C("0d1426");
            // The street fills the screen to its edges; the buttons keep to the safe area.
            Bleed(true);var full=Full;
            port.ResizePort(full.width/full.height);port.Page(full.height,Mathf.Max(h-(port.Cockpit?HubUp:625),full.height*.45f)-full.y);
            Picture(page,port.ScreenFeed,full.x,full.y,full.width,full.height);
            DrawEdges(full);
            controls=RectAt(page,"On the street",0,0,720,h);
            var pan=Box(controls,full.x,full.y,full.width,full.height,"00000000");pan.name="Look";
            Bind(pan,EventTriggerType.Drag,e=>port.Look+=e.delta*(.19f/canvas.scaleFactor));
            var top=Box(controls,19,22,682,83,"10182bef",23);
            bool indoors=port.Inside>=0;
            var back=Box(top,9,9,112,65,Card,16);
            if(job>=0)Tap(back,"Pause",Pause);else Tap(back,"List",ShowMissions);
            Label(back,job>=0?"II":"‹ Map",0,0,112,63,28);
            Label(top,indoors?Place(port.Inside).ToUpperInvariant():CityBook.Towns[Town].name.ToUpperInvariant(),138,6,372,40,32,White,TextAnchor.MiddleLeft);
            location=Label(top,"",139,44,386,30,22,Mint,TextAnchor.MiddleLeft);
            var mode=Box(top,534,10,138,63,"35496a",15);Tap(mode,"View",Switch);
            DrivePart(mode,LookCell,5,5,53,53);Label(mode,"View",60,0,70,63,26,White);
            radar=null;
            if(!indoors)DrawRadar();
            DrawJob();DrawCall();
            talkButton=driveButton=null;
            if(port.Driving)DrawDriving();
            else{
                var basePad=Box(controls,479,h-266,204,204,"111b34ad",102);basePad.name="Steer";
                Box(basePad,5,5,194,194,"ffffff28",97);
                thumb=Box(basePad,65,65,74,74,"fff8eaea",37);
                void Aim(PointerEventData e){
                    if(stickPointer!=e.pointerId)return;
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(basePad,e.position,null,out var point);
                    stick=Vector2.ClampMagnitude(point/76,1);
                    if(stick.magnitude<.09f)stick=Vector2.zero;
                }
                Bind(basePad,EventTriggerType.PointerDown,e=>{stickPointer=e.pointerId;Aim(e);});
                Bind(basePad,EventTriggerType.Drag,Aim);
                Bind(basePad,EventTriggerType.PointerUp,e=>{if(stickPointer==e.pointerId){stick=Vector2.zero;stickPointer=int.MinValue;}});
                talkButton=Btn(controls,"Talk",20,h-160,178,94,Act);talkLabel=talkButton.GetComponentInChildren<Text>();
                driveButton=Btn(controls,"Drive",20,h-270,178,89,Ride,Mint);driveLabel=driveButton.GetComponentInChildren<Text>();
            }
            // At the wheel it is a word now and then: under the car, or high on the windscreen.
            strip=port.Cockpit?Box(controls,20,h-HubUp-350,370,57,"10182bdc",26):port.Driving?Box(controls,188,h-404,356,57,"10182bdc",26):Box(controls,145,h-331,430,57,"10182bdc",26);
            hint=Label(strip,"",8,0,strip.sizeDelta.x-16,56,port.Driving?23:25);
            RefreshExplore();
            DrawResult();
        }
        // Like in the cinema: two dark edges while the buttons are away and the camera has the picture to itself.
        RectTransform lid,sill;
        float shut;
        void DrawEdges(Rect full)
        {
            lid=Box(page,full.x,full.y,full.width,0,"060a14");sill=Box(page,full.x,full.y+full.height,full.width,0,"060a14");
            lid.pivot=new Vector2(.5f,1);sill.pivot=new Vector2(.5f,0);Edges(0);
        }
        void Edges(float dt)
        {
            shut=Mathf.MoveTowards(shut,port.InTransit||port.Serving?1:0,dt*3.4f);
            if(!lid)return;
            lid.sizeDelta=sill.sizeDelta=new Vector2(lid.sizeDelta.x,Mathf.SmoothStep(0,1,shut)*Full.height*.075f);
        }
        void RefreshExplore()
        {
            if(port.Talking>=0||mapOpen||!controls)return;
            if(port.Strolling){controls.gameObject.SetActive(false);return;}
            RefreshJob();
            var p=port.Where;
            if(radar)RefreshRadar();
            location.text=port.Inside>=0?Quarter(0)+"   /   INDOORS":job<0&&pin>=0?Called(Host(pin))+"   /   "+Place(pin)+"   "+Mathf.RoundToInt((TownWorld.Doors[pin]-p).magnitude)+" m":
                Mathf.Max(Mathf.Abs(p.x),Mathf.Abs(p.z))>63?Quarter(1):p.z>13?Quarter(2):p.z<-14?Quarter(3):Quarter(0);
            if(port.Driving){
                RefreshDriving(Time.unscaledDeltaTime);
                strip.gameObject.SetActive(Time.unscaledTime<noteUntil);
            }else{
                thumb.anchoredPosition=new Vector2(102,-102)+stick*64;
                bool photo=InFrame>=0;ShowAction(talkButton,photo||port.Nearest>=0||port.AtExit);ShowAction(driveButton,(port.NearCar||port.CanTake)&&!port.Hailing);
                talkLabel.text=photo?"Photo":port.AtExit?"Leave":port.Inside>=0?"Talk":"Enter";
                driveLabel.text=port.CanTake?"Take car":"Drive";
                hint.text=photo?"Take the photo":port.AtExit?"Back to the street":port.Nearest>=0?Called(Host(port.Nearest))+"   /   "+Place(port.Nearest):
                    port.Hailing?"Stopping the car...":port.CanTake?port.RideName+"   •   Take it":port.NearCar?port.CarName+"   •   Drive":
                    "Drag to look   •   Push stick to run";
            }
            if(port.Notice!=null){note=port.Notice;port.Notice=null;noteUntil=Time.unscaledTime+2;}
            if(Time.unscaledTime<noteUntil)hint.text=note;
        }
        static string Quarter(int i)=>(Town==0?new[]{"OLD TOWN","WATERFRONT","NORTH QUARTER","FOUNTAIN PARK"}:new[]{"NEON ROW","BAY SHORE","UPPER BAY","SOUTH BAY"})[i];
        static void ShowAction(RectTransform button,bool show)
        {
            button.gameObject.SetActive(show);
            button.parent.GetChild(button.GetSiblingIndex()-1).gameObject.SetActive(show);
        }
        void Switch(){port.ToggleView();DrawExplore();}
        void Ride(){
            ResetInput();note=port.UseCar();noteUntil=note==null?0:Time.unscaledTime+2;
            DrawExplore();
        }
        // The button on the right: through a door, or a word with whoever lives behind it.
        void Act()
        {
            int shot=InFrame;
            if(shot>=0)Shoot(shot);
            else if(port.AtExit)GoOut();
            else if(port.Nearest<0)return;
            else if(port.Inside>=0)Talk();
            else GoIn(port.Nearest);
        }
        void Talk()
        {
            if(port.Nearest<0||port.Inside<0)return;
            port.BeginTalk();line=shown=beat=0;
            script=job>=0&&Current.kind==StepKind.Meet&&Current.place==port.Inside&&Current.talk.Length>0?Current.talk:null;
            DrawExplore();
        }
        static int Axis(KeyCode positive,KeyCode negative)=>(Keys.Held(positive)?1:0)-(Keys.Held(negative)?1:0);
        // The EventSystem can switch dialogue and driving modes after Update.
        // Resolve the camera and HUD together before the same frame is rendered.
        void LateUpdate()
        {
            if(!port)return;
            float dt=Time.unscaledDeltaTime;
            Edges(dt);
            if(turning){port.TickPort(dt);return;}
            if(closing||pausing){
                RefreshResult(dt);
                if(pausing){if(Keys.Down(KeyCode.Escape)){pausing=false;DrawExplore();}}
                else port.TickPort(dt);
                return;
            }
            if(port.InTransit||port.Serving){
                controls.gameObject.SetActive(false);
                if(callBox)callBox.gameObject.SetActive(!port.InTransit);
                port.TickPort(dt);TickJob(dt);
                if(port.Serving)RefreshCall();
                else if(port&&!port.InTransit&&!closing)DrawExplore();
                return;
            }
            if(port.Strolling){
                port.Move=Vector2.up;port.Look=Vector2.zero;port.Sprint=false;
                port.TickPort(dt);return;
            }
            if(arriving){arriving=false;Talk();}
            if(mapOpen){
                if(Keys.Down(KeyCode.Escape)||Keys.Down(KeyCode.M))CloseMap();
                return;
            }
            if(Keys.Down(KeyCode.Escape)){
                if(port.Talking>=0)Finish();else if(job>=0)Pause();else ShowMissions();
                return;
            }
            if(port.Talking<0){
                if(Keys.Down(KeyCode.V))Switch();
                if(Keys.Down(KeyCode.M)&&port.Inside<0){OpenMap();return;}
                if(Keys.Down(KeyCode.F))Ride();
                else if(Keys.Down(KeyCode.E)){
                    if(InFrame>=0||port.Nearest>=0||port.AtExit)Act();else Ride();
                    if(turning)return;
                }
            }
            if(port.Talking<0){
                var key=new Vector2(Axis(KeyCode.D,KeyCode.A),Axis(KeyCode.W,KeyCode.S));
                if(port.Driving){keySteer=key.x;steer.Follow();pedal.Follow();GoByArrows(key.y,dt);}
                else port.Move=Vector2.ClampMagnitude(stick*1.6f+key,1);
                port.Sprint=stick.magnitude>.88f||Keys.Held(KeyCode.LeftShift);
                port.Look+=new Vector2(Axis(KeyCode.RightArrow,KeyCode.LeftArrow),Axis(KeyCode.UpArrow,KeyCode.DownArrow))*Time.unscaledDeltaTime*95;
            }
            port.TickPort(dt);
            if(port.Talking>=0)UpdateVoice();else TickJob(dt);
            RefreshExplore();
        }
    }
}
