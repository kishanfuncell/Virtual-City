using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static VirtualCity.TownLedger;

namespace VirtualCity
{
    // The loading screen and the job itself: what to do next, the clock,
    // the phone call on the way and the pay at the end. What there is to do comes from the Mission assets.
    public sealed partial class TownView
    {
        bool loading;
        int job=-1,step,checkpoint,got;
        bool closing;                           // the result card is up
        bool[] taken;
        float left,settle,wary,lost,harm,callUntil,shownPay;
        bool spotted,served;                    // served: the customer is getting in or out
        Line[] script;
        int beat;
        RectTransform card,callBox,meter,loadBar;
        Text goalText,timeText,countText,payText;
        int falls;
        Mission Job=>job<0?null:CityBook.All[job];
        Step Current=>job<0?null:Job.steps[step];
        static Texture2D Poster(int i)=>CityBook.All[i].poster;
        // Car body this job needs from here on, -1 for any.
        int Needs{get{
            for(int i=step-1;i>=0;i--){var s=Job.steps[i];if(s.kind==StepKind.TakeCar)return (int)s.car;if(s.kind==StepKind.Meet)return -1;}
            return -1;
        }}
        bool WrongCar=>Current.kind!=StepKind.Meet && Current.kind!=StepKind.Photo && (port.Astray || Needs>=0 && port.CarKind!=Needs);
        Vector3? Stop{get{
            if(closing)return null;
            var s=Current;
            if(s.kind==StepKind.TakeCar)return port.Owned((int)s.car)??port.Quarry;
            if(WrongCar)return port.FareSpot??port.Owned(Needs)??port.Quarry;
            switch(s.kind){
                case StepKind.Meet:return TownWorld.Doors[s.place];
                case StepKind.Follow:return port.Quarry;
                case StepKind.Collect:case StepKind.Photo:
                    float best=float.MaxValue;Vector3? near=null;
                    for(int i=0;i<s.points.Length;i++)if(!taken[i]){
                        var p=new Vector3(s.points[i].x,0,s.points[i].y);float d=(p-port.Where).sqrMagnitude;
                        if(d<best){best=d;near=p;}
                    }
                    return near;
                default:return got<s.points.Length?new Vector3(s.points[got].x,0,s.points[got].y):null;
            }
        }}

        // ---- back to the map

        void ShowMissions()
        {
            if(job>=0)chosen=job;
            job=-1;closing=false;script=null;chat=null;
            if(port){StopVoice();port.ShutdownPort();port=null;}
            Clear(stage);Clear(veil);turning=pausing=mapOpen=false;
            DrawMissions();
        }
        static Text Shadowed(Text t){var s=t.gameObject.AddComponent<Shadow>();s.effectColor=new Color(0,0,0,.6f);s.effectDistance=new Vector2(0,-2);return t;}
        // Fills a box with a picture, cropping what does not fit.
        static RawImage Cover(Transform p,Texture tex,float w,float ht,float focus=.5f)
        {
            var img=Picture(p,tex,0,0,w,ht);
            float want=w/ht,have=(float)tex.width/tex.height;
            img.uvRect=have>want?new Rect((1-want/have)*.5f,0,want/have,1):new Rect(0,(1-have/want)*focus,1,have/want);
            return img;
        }
        static Texture2D fade;
        static Texture2D Fade()
        {
            if(fade)return fade;
            fade=new Texture2D(1,64,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            for(int i=0;i<64;i++)fade.SetPixel(0,i,new Color(1,1,1,Mathf.SmoothStep(1,0,i/63f)));
            fade.Apply(false,true);return fade;
        }

        // From the left edge, so that a bar can grow.
        static RectTransform Grow(RectTransform r)
        {
            r.anchoredPosition-=new Vector2(r.sizeDelta.x/2,0);r.pivot=new Vector2(0,.5f);return r;
        }

        // ---- loading

        void StartJob(int i){if(!loading)StartCoroutine(Load(i));}
        void DrawLoading(int i)
        {
            Clear(page);Clear(stage);
            page=RectAt(root,"Loading",0,0,720,h);
            backplate.GetComponent<Image>().color=C("140d08");
            float wide=Screen.width/canvas.scaleFactor,tall=Screen.height/canvas.scaleFactor;
            // Behind the notch as well: the picture hangs on the backplate.
            stage=RectAt(backplate,"Mission picture",0,0,wide,tall);
            var m=CityBook.All[i];var poster=Poster(i);
            if(poster){
                var hold=RectAt(stage,"Frame",0,0,wide,tall);
                Cover(hold,poster,wide,tall);
                hold.DOScale(1.07f,6).SetEase(Ease.OutSine).SetUpdate(true).SetLink(hold.gameObject);
            }
            Picture(stage,Fade(),0,tall-820,wide,820).color=C("140d08");
            Picture(stage,Fade(),0,tall-470,wide,470).color=C("140d08");
            float y=h-404;
            var frame=Skin(page,art.tile,34,y-4,122,128);
            var glass=Box(frame,6,6,110,116,White);glass.gameObject.AddComponent<Mask>().showMaskGraphic=false;
            Picture(glass,art.Portrait(m.Host),0,1,110,110*1.151f);
            var tab=Skin(page,art.orangeBar,172,y-4,196,40,.7f);
            Words(tab,"MISSION "+(i-CityBook.Towns[CityBook.TownOf(i)].first+1),0,-2,196,40,25,White,TextAnchor.MiddleCenter,1);
            Golden(page,m.title.ToUpperInvariant(),172,y+34,514,62,54);
            Words(page,m.HostName+"   •   "+m.Place,173,y+94,500,32,24,Amber);
            Wrap(Words(page,m.brief,36,y+138,648,72,28,Milk,TextAnchor.UpperLeft));
            var pay=Skin(page,art.pill,520,y-6,164,50);
            Picture(pay,art.coin,-8,-4,56,56);Words(pay,"+"+(CityBook.Done(i)?CityBook.Book.replayReward:m.reward),44,-1,106,50,31,White,TextAnchor.MiddleCenter);
            Skin(page,art.well,36,y+236,648,24,.5f);
            loadBar=Grow(Skin(page,art.goldBar,40,y+240,16,16,.4f));
            Words(page,Tips[i%Tips.Length],36,y+276,648,60,22,"cdb78e",TextAnchor.MiddleCenter);
        }
        static readonly string[] Tips={
            "Walk up to any car in the street and tap Take car.",
            "Tap the round map to see the whole city.",
            "Push the stick all the way to run.",
            "Steer with one thumb: slide it from LEFT to RIGHT.",
            "Follow the yellow line on the map to the next stop.",
            "Hold DOWN to brake. Keep holding it to drive backwards."
        };
        IEnumerator Load(int i)
        {
            loading=true;job=-1;chat=null;chosen=i;Town=CityBook.TownOf(i);
            StopVoice();
            if(port){port.ShutdownPort();port=null;}
            DrawLoading(i);
            float began=Time.unscaledTime,shown=0;
            yield return null;yield return null;
            var city=new GameObject(CityBook.Towns[Town].name).AddComponent<TownWorld>();
            var steps=city.SetupSteps(Full.width/Full.height);
            bool more=true;
            while(more||shown<.999f){
                float goal=1;
                if(more){
                    try{more=steps.MoveNext();goal=more?steps.Current:1;}
                    catch{city.ShutdownPort();loading=false;ShowMissions();throw;}
                }
                // Long enough to read the brief.
                shown=Mathf.Min(goal,Mathf.MoveTowards(shown,1,Mathf.Max(Time.unscaledDeltaTime,.016f)/2.6f));
                if(more)shown=Mathf.Max(shown,goal*.5f);
                if(loadBar)loadBar.sizeDelta=new Vector2(Mathf.Max(16,640*shown),16);
                yield return null;
            }
            while(Time.unscaledTime-began<2.6f)yield return null;
            port=city;loading=false;mapOpen=false;pin=-1;
            Clear(stage);stage=null;
            job=i;step=checkpoint=falls=0;closing=false;
            port.PlaceAt(Door(0),-6.6f);
            City.Started(Job);
            Begin();
            DrawExplore();
            Unveil();
        }

        // ---- doors and fades

        RectTransform veil;
        void Unveil()
        {
            var v=Veil(1);
            v.DOFade(0,.45f).SetUpdate(true).SetLink(v.gameObject).OnComplete(()=>{Clear(veil);veil=null;});
        }
        Image Veil(float alpha)
        {
            Clear(veil);
            veil=Box((RectTransform)transform,0,0,0,0,"05070d");
            veil.name="Fade";veil.anchorMin=Vector2.zero;veil.anchorMax=Vector2.one;veil.offsetMin=veil.offsetMax=Vector2.zero;
            var img=veil.GetComponent<Image>();img.raycastTarget=true;img.color=new Color(.02f,.027f,.05f,alpha);
            return img;
        }
        bool turning,arriving;
        void Through(Action atBlack)
        {
            if(turning)return;
            turning=true;ResetInput();
            Veil(0).DOFade(1,.28f).SetUpdate(true).SetLink(veil.gameObject).OnComplete(()=>{
                turning=false;
                if(port)atBlack();
                Unveil();
            });
        }
        void GoIn(int site)
        {
            if(turning||port.Inside>=0||port.Driving)return;
            Through(()=>{port.EnterRoom(site);arriving=true;DrawExplore();});
        }
        void GoOut(Action then=null)
        {
            Through(()=>{port.LeaveRoom();then?.Invoke();DrawExplore();});
        }

        // ---- one step after the other

        void Begin()
        {
            var s=Current;
            got=0;taken=new bool[s.points.Length];left=s.time;settle=wary=lost=harm=0;spotted=served=false;chat=null;
            port.Unmark();port.Seek(-1,false);
            port.Seek(s.kind==StepKind.TakeCar?(int)s.car:s.kind==StepKind.Follow?Followed:-1,s.kind==StepKind.Follow);
            if(s.kind==StepKind.Meet)port.MarkDoor(s.place);
            else if(s.kind!=StepKind.Follow&&s.points.Length>0){
                port.Mark(s.points,s.kind==StepKind.Collect,s.kind==StepKind.Photo);
                if(s.kind!=StepKind.Collect&&s.kind!=StepKind.Photo)port.OnlyMark(0);
            }
            if(s.kind==StepKind.PickUp)port.Expect(s.guest,s.points[0]);
            if(!s.call.Empty)Call(s.call);
            if(s.kind==StepKind.DriveGuest)Chat(s.talk);
        }
        int Followed=>Current.car>=0?(int)Current.car:TownWorld.VanCar;
        void Advance()
        {
            step++;
            if(step>=Job.steps.Length){step--;Win();return;}
            Begin();
        }
        void Win()
        {
            port.Unmark();port.Seek(-1,false);
            earned=Mathf.Max(1,3-falls);
            if(!CityBook.Done(job))fresh=job;
            int sum=CityBook.Pay(Job,earned);
            City.Ended(Job,true,earned,sum);
            Result(true,"",sum);
        }
        void Lose(string why)
        {
            falls++;ResetInput();port.Unmark();port.Seek(-1,false);
            City.Ended(Job,false,0,0);
            Result(false,why,0);
        }
        // The building a step belongs to: where the talk is, else where the mission comes from.
        int Door(int of)=>Job.steps[of].kind==StepKind.Meet?Job.steps[of].place:Job.host;
        void Retry()
        {
            closing=false;step=checkpoint;chat=null;callUntil=0;if(speech)speech.Stop();
            // A taxi driver keeps his taxi and tries the same customer again.
            if(port.Driving&&step>0&&(Current.kind==StepKind.PickUp||Job.steps[step-1].kind==StepKind.DriveGuest)){
                Through(()=>{port.NoFares();port.Tow();Begin();DrawExplore();});
                return;
            }
            int from=step;while(from>0&&Job.steps[from-1].kind!=StepKind.Meet)from--;
            int at=Door(Mathf.Max(0,from-1));
            Through(()=>{port.NoFares();port.PlaceAt(at,step>0?0:-6.6f);Begin();DrawExplore();});
        }
        void TickJob(float dt)
        {
            if(job<0||closing||pausing||turning)return;
            var s=Current;var at=port.Where;
            if(port.Inside>=0)return;
            if(s.time>0 && s.kind!=StepKind.Follow && !port.Serving && !served){
                left-=dt;
                if(left<=0){Lose(s.Failed(s.kind==StepKind.DriveGuest?"Too late. Your passenger will take the bus.":"You ran out of time."));return;}
            }
            float Gap(Vector2 p)=>new Vector2(p.x-at.x,p.y-at.z).magnitude;
            bool wrong=WrongCar;
            if(s.kind!=StepKind.TakeCar&&s.kind!=StepKind.Follow&&Needs>=0)port.Seek(wrong&&!port.Owned(Needs).HasValue?Needs:-1,false);
            switch(s.kind){
                case StepKind.Meet:
                    if(!port.Driving&&!port.InTransit&&Gap(new Vector2(TownWorld.Doors[s.place].x,TownWorld.Doors[s.place].z-.62f))<1.15f)GoIn(s.place);
                    break;
                case StepKind.TakeCar:
                    if(port.Driving&&!port.InTransit&&(s.car<0||port.CarKind==(int)s.car)){
                        if(step+1<Job.steps.Length&&Job.steps[step+1].kind==StepKind.PickUp)checkpoint=step+1;
                        Tick("Got it");
                    }
                    break;
                case StepKind.Collect:
                    for(int i=0;i<s.points.Length;i++)if(!taken[i]&&Gap(s.points[i])<(port.Driving?3.6f:1.7f)){
                        taken[i]=true;got++;port.Unmark(i);port.Chime(got);
                        if(got==s.points.Length)Tick(s.Done("Everything found"));
                    }
                    break;
                case StepKind.Race:
                    if(Gap(s.points[got])<6.5f)Reached();
                    break;
                case StepKind.DriveTo:case StepKind.Deliver:
                    if(s.fragile){
                        // Half of what breaks comes from one hard knock.
                        float knock=port.TakeJolt();
                        if(knock>0&&!wrong){harm+=Mathf.Clamp(knock*.075f,.08f,.6f);Remark(harm<.5f?"Careful with the load!":"It will not take much more!");}
                        if(harm>=1){Lose("The load broke. Drive like you carry eggs.");return;}
                    }
                    bool here=!wrong&&Gap(s.points[got])<5.4f&&port.Kph<4;
                    settle=here?settle+dt:0;
                    if(settle>.7f){settle=0;Reached();}
                    break;
                case StepKind.Follow:Follow(dt);break;
                case StepKind.PickUp:case StepKind.DriveGuest:
                    if(served){
                        if(port.Serving)break;
                        if(s.kind==StepKind.DriveGuest)checkpoint=step+1;
                        Tick(s.kind==StepKind.PickUp?s.guestName+" is in":"Fare paid");
                        break;
                    }
                    settle=!wrong&&!port.InTransit&&Gap(s.points[0])<5.4f&&port.Kph<3?settle+dt:0;
                    if(settle<.6f)break;
                    settle=-.8f;
                    var no=s.kind==StepKind.PickUp?port.Fetch():port.SetDown(s.points[0]);
                    if(no!=null){Remark(no);break;}
                    served=port.Serving;
                    if(!served)break;
                    port.Unmark();
                    if(s.kind==StepKind.PickUp)Chat(s.talk);else if(!s.goodbye.Empty)Chat(new[]{new Line{who=Speaker.Passenger,text=s.goodbye.text,voice=s.goodbye.voice}});
                    DrawExplore();
                    break;
            }
        }
        void Reached()
        {
            got++;port.Chime(got);
            if(got>=Current.points.Length)Tick(Current.Done(Current.kind==StepKind.Deliver?"Everything delivered":Current.kind==StepKind.Race?"Through every light":"Well done"));
            else port.OnlyMark(got);
        }
        void Tick(string text){note=text;noteUntil=Time.unscaledTime+2.2f;port.Chime(9);Advance();DrawExplore();}
        void Follow(float dt)
        {
            if(port.QuarryGone){Lose("You were supposed to follow it, not take it.");return;}
            if(!port.Quarry.HasValue)return;
            float d=(port.Quarry.Value-port.Where).magnitude;
            string it=Followed==TownWorld.VanCar?"the van":"the "+TownWorld.BodyName(Followed);
            if(!spotted){
                // The clock starts once Jack is behind it. A van that comes towards him gives him the time to turn round.
                if(d<34 && port.Trailing){spotted=true;Remark("Stay behind "+it);}
                else if(d<34 && Time.unscaledTime>noteUntil)Remark(port.QuarryBehind?"Let "+it+" pass":"Turn round and follow it");
                return;
            }
            bool ahead=port.QuarryBehind,close=d<8.5f&&!ahead,far=d>52;
            if(ahead&&d<14&&Time.unscaledTime>noteUntil)Remark("Let "+it+" pass");
            wary=Mathf.Clamp01(wary+(close?dt/3.6f:-dt/5));
            lost=far?lost+dt:0;
            if(!far)left-=dt;
            if(wary>=1){Lose("The driver saw you.");return;}
            if(lost>9){Lose("You lost "+it+".");return;}
            if(left<=0)Tick(Current.Done("He never saw you"));
        }
        // A photo: a step into the ring, the shutter, a white blink.
        int InFrame{get{
            if(job<0||closing||port.Driving||port.InTransit||port.Inside>=0||Current.kind!=StepKind.Photo)return -1;
            for(int i=0;i<Current.points.Length;i++)if(!taken[i]&&(Current.points[i]-Flat(port.Where)).magnitude<2.1f)return i;
            return -1;
        }}
        void Shoot(int i)
        {
            taken[i]=true;got++;port.Unmark(i);Ring("shutter");
            var blink=Box(page,Full.x,Full.y,Full.width,Full.height,White).GetComponent<Image>();blink.name="Blink";
            blink.DOFade(0,.45f).SetEase(Ease.OutQuad).SetUpdate(true).SetLink(blink.gameObject).OnComplete(()=>Clear(blink.transform));
            if(got>=Current.points.Length)StartCoroutine(Developed(step));else Remark(got+" of "+Current.points.Length+" photos");
        }
        IEnumerator Developed(int of){yield return Hold(.5f);if(job>=0&&step==of&&!closing)Tick(Current.Done("All photos taken"));}
        void Remark(string text){note=text;noteUntil=Time.unscaledTime+2.4f;}

        // ---- on the street: the card with the goal, and the phone

        string GoalLine()
        {
            var s=Current;
            if(WrongCar&&!port.InTransit)return port.Aboard?"Get back to your passenger":
                s.kind==StepKind.DriveTo||s.kind==StepKind.Deliver||s.kind==StepKind.PickUp?"Get into a "+TownWorld.BodyName(Needs):s.goal;
            return s.goal;
        }
        void DrawJob()
        {
            card=callBox=meter=null;goalText=timeText=countText=null;
            if(job<0||closing||port.Inside>=0)return;
            float x=RadarSize+34,w=(port.Driving?592:700)-x;
            card=Box(controls,x,122,w,132,"10182be6",20);card.name="Mission";card.GetComponent<Image>().raycastTarget=false;
            Box(card,0,18,6,96,SiteColors[Trade(Job.host)],3);
            Label(card,Job.title.ToUpperInvariant(),20,8,w-34,28,21,Gold,TextAnchor.MiddleLeft);
            goalText=Label(card,"",20,36,w-34,58,25,White,TextAnchor.UpperLeft);
            goalText.horizontalOverflow=HorizontalWrapMode.Wrap;goalText.verticalOverflow=VerticalWrapMode.Overflow;goalText.lineSpacing=.88f;
            countText=Label(card,"",20,97,w-150,28,22,Mint,TextAnchor.MiddleLeft);
            if(Current.time>0){
                var pill=Box(card,w-132,93,120,34,"0a1230",17);pill.GetComponent<Image>().raycastTarget=false;
                Glyph(pill,Icon.Clock,6,4,26,Gold);timeText=Label(pill,"",34,0,80,33,24,White);
            }
            if(Current.kind==StepKind.Follow||Current.fragile){
                var bar=Box(controls,x,262,w,16,"0a1230d0",8);bar.GetComponent<Image>().raycastTarget=false;
                meter=Grow(Box(bar,3,3,10,10,"ff5f6d",5));meter.GetComponent<Image>().raycastTarget=false;
            }
        }
        void RefreshJob()
        {
            if(!card)return;
            var s=Current;
            goalText.text=GoalLine();
            var stop=Stop;
            int metres=stop.HasValue?Mathf.RoundToInt((stop.Value-port.Where).magnitude):0;
            string far=stop.HasValue?metres+" m":"";
            countText.text=s.kind==StepKind.Collect||s.kind==StepKind.Race||s.kind==StepKind.Deliver||s.kind==StepKind.Photo?got+" / "+s.points.Length+"     "+far:
                s.kind==StepKind.PickUp||s.kind==StepKind.DriveGuest?"Fare "+Fares(step)+" / "+Fares(Job.steps.Length-1)+"     "+far:
                s.kind==StepKind.Follow&&spotted?wary>.35f?"Too close!":lost>0?"Losing him! "+Mathf.CeilToInt(9-lost):far:far;
            countText.color=C(s.kind==StepKind.Follow&&(wary>.35f||lost>0)?"ff7d8a":Mint);
            if(timeText){
                int t=Mathf.Max(0,Mathf.CeilToInt(left));
                timeText.text=t/60+":"+(t%60).ToString("00");
                timeText.color=C(t<=15&&s.kind!=StepKind.Follow?"ff7d8a":White);
            }
            if(meter)meter.sizeDelta=new Vector2(Mathf.Max(10,(((RectTransform)meter.parent).sizeDelta.x-6)*(s.fragile?Mathf.Min(1,harm):wary)),10);
            RefreshCall();
        }
        // Customers so far, the present one included.
        int Fares(int upTo){int n=0;for(int i=0;i<=upTo;i++)if(Job.steps[i].kind==StepKind.PickUp)n++;return n;}
        string callText,callName;
        int callWho,chatAt;
        Line[] chat;
        // Lines in the car, one after the other, in the same box as the phone.
        void Chat(Line[] lines){chat=lines;chatAt=-1;NextLine();}
        void NextLine()
        {
            if(chat==null||++chatAt>=chat.Length){chat=null;return;}
            var said=chat[chatAt];
            bool jack=said.who==Speaker.Jack;
            callWho=jack?TownWorld.JackVoice:Current.guest;callName=jack?"You":Current.guestName+"  •  passenger";
            callText=said.text;
            PlayClip(said.voice);
            callUntil=Time.unscaledTime+Mathf.Max(2.2f,said.voice?said.voice.length+.45f:callText.Length*.055f);
        }
        void RefreshCall()
        {
            // The mouth of whoever sits in the taxi.
            port.Speaker=callBox&&chat!=null&&speech&&speech.isPlaying?callWho:-1;
            if(speech)port.Articulate(speech);
            if(Time.unscaledTime<=callUntil)return;
            bool more=chat!=null;
            if(more)NextLine();
            if(callBox)Clear(callBox);
            callBox=null;
            if(more&&chat!=null)DrawCall();
        }
        void Call(Spoken said)
        {
            callText=said.text;callWho=Job.Host;callName=Job.HostName+"  •  phone";
            PlayClip(said.voice);
            callUntil=Time.unscaledTime+Mathf.Max(4.5f,said.voice?said.voice.length+1.2f:callText.Length*.06f);
        }
        // Whoever gave the job, on the phone while Jack is on his way.
        void DrawCall()
        {
            if(job<0||closing||port.Inside>=0||Time.unscaledTime>callUntil)return;
            // On the page, not with the buttons: it stays while a passenger gets in.
            // Then it stands at the foot of the picture, clear of faces.
            callBox=Box(page,port.Serving?74:20,port.Serving?h-196:292,port.Driving?572:680,98,"fffbeaf2",22);callBox.name="Call";callBox.GetComponent<Image>().raycastTarget=false;
            Face(callBox,callWho,10,9,80);
            Label(callBox,callName,104,8,400,26,20,"a0552c",TextAnchor.MiddleLeft);
            var t=Label(callBox,callText,104,32,port.Driving?456:562,60,24,"272727",TextAnchor.UpperLeft);
            t.horizontalOverflow=HorizontalWrapMode.Wrap;t.verticalOverflow=VerticalWrapMode.Overflow;t.lineSpacing=.9f;
            if(chat==null&&callUntil-Time.unscaledTime>3){
                callBox.localScale=new Vector3(1,.2f,1);
                callBox.DOScaleY(1,.28f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(callBox.gameObject);
            }
        }

        // ---- done, failed, paused

        RectTransform result;
        bool pausing,won;
        string why;int pay,earned;
        void Result(bool win,string reason,int sum)
        {
            closing=true;won=win;why=reason;pay=sum;ResetInput();
            StopVoice();
            port.Chime(win?20:21);
            if(port.Talking<0)DrawExplore();
        }
        void Pause(){pausing=true;ResetInput();DrawExplore();}
        void DrawResult()
        {
            result=null;payText=null;
            if(!closing&&!pausing)return;
            var dim=Box(page,Full.x,Full.y,Full.width,Full.height,"0a0705c0");dim.name="Dim";dim.GetComponent<Image>().raycastTarget=true;
            bool win=closing&&won;
            float tall=win?640:pausing?500:486,y=(h-tall)/2,at=tall-240;
            result=RectAt(page,"Result",46,y,628,tall);
            if(win){var ray=Skin(result,art.glow,-36,-250,700,700);ray.DORotate(new Vector3(0,0,-360),16,RotateMode.FastBeyond360).SetLoops(-1).SetEase(Ease.Linear).SetUpdate(true).SetLink(ray.gameObject);}
            Skin(result,art.panel,0,0,628,tall,1.3f).GetComponent<Image>().raycastTarget=true;
            var ribbon=Skin(result,win?art.goldBar:art.orangeBar,64,-34,500,84,1);
            Words(ribbon,pausing?"PAUSED":win?"MISSION COMPLETE":"MISSION FAILED",0,-3,500,84,45,White,TextAnchor.MiddleCenter,2);
            Golden(result,Job.title,20,66,588,60,46,TextAnchor.MiddleCenter);
            if(pausing){
                Wrap(Words(result,"If you leave now, this mission starts again from the beginning.",60,134,508,80,27,Milk,TextAnchor.UpperCenter));
                Press(result,art.green,"KEEP PLAYING",50,at,528,96,()=>{pausing=false;DrawExplore();},42,"Keep playing");
                Press(result,art.yellow,"LEAVE MISSION",50,at+108,528,90,()=>{pausing=false;ShowMissions();},38,"Leave mission");
            }else if(win){
                // Three for a clean run, one less for every second start, never none.
                for(int k=0;k<3;k++){
                    float size=k==1?124:102;
                    Skin(result,art.starOff,314-size/2+(k-1)*124,k==1?134:158,size,size);
                    if(k<earned)Spring(Skin(result,art.star,314-size/2+(k-1)*124,k==1?134:158,size,size),.25f+k*.18f,.4f);
                }
                var purse=Skin(result,art.well,184,284,260,84);
                Picture(purse,art.coin,14,10,64,64);
                payText=Words(purse,"+0",82,0,164,82,50,White,TextAnchor.MiddleCenter);shownPay=0;
                Press(result,art.green,"CONTINUE",50,at,528,96,()=>{closing=false;ShowMissions();},44,"Continue");
                Press(result,art.yellow,"PLAY AGAIN",50,at+108,258,88,()=>{closing=false;StartJob(job);},33,"Play again");
                Press(result,art.yellow,"STAY HERE",320,at+108,258,88,()=>{closing=false;job=-1;pin=-1;DrawExplore();},33,"Stay in town");
            }else{
                Wrap(Words(result,why,60,134,508,80,30,Milk,TextAnchor.UpperCenter));
                Press(result,art.green,"TRY AGAIN",50,at,528,96,Retry,44,"Try again");
                Press(result,art.yellow,"MISSION MAP",50,at+108,528,90,()=>{closing=false;ShowMissions();},38,"Mission list");
            }
            result.localScale=Vector3.one*.8f;result.DOScale(1,.3f).SetEase(Ease.OutBack).SetUpdate(true).SetLink(result.gameObject);
        }
        void RefreshResult(float dt)
        {
            if(!payText)return;
            shownPay=Mathf.MoveTowards(shownPay,pay,dt*pay/1.1f);
            payText.text="+"+Mathf.RoundToInt(shownPay);
        }
    }
}
