using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static VirtualCity.TownLedger;

namespace VirtualCity
{
    // The round radar in the corner, the city map behind it and the way to go on both.
    public sealed partial class TownView
    {
        // Same two numbers as Tools/Township/city_map.py.
        const float MapSpan=224;
        static readonly Vector2 MapCentre=new(6,-14);
        const float RadarSize=154;
        internal enum Icon {Music,Fruit,Ticket,Wrench,Glass,Press,Arrow,Car,Box,Flag,Star,Lock,Tick,Clock,Person,Ring}
        static readonly string[] SiteColors={"ff5f8f","3fb871","ffb02e","5b8def","27b6c9","f0764a"};
        const string Route="ffd23f", Target="ff4f9a";
        static Texture2D chartArt,iconArt;
        static Sprite disc;
        RectTransform radar,chart,chartRoute,compass,youDot,beacon,sheetMap;
        readonly List<(RectTransform pin,Vector2 at)> radarPins=new();
        readonly List<RectTransform> legs=new(),wideLegs=new();
        readonly List<Vector2> way=new();
        float mapZoom=2.45f;
        Vector2 routedFrom,routedTo=new(9999,0);
        bool mapOpen;
        // Where the yellow line leads: the mission's next stop, else the place picked by hand.
        Vector3? Goal=>job>=0?Stop:pin>=0?TownWorld.Doors[pin]:null;

        static Texture2D CityChart()=>Resources.Load<Texture2D>(Town==0?"VirtualCity/CityMap":"VirtualCity/CityMap"+Town);
        static Sprite Disc()
        {
            if(disc)return disc;
            const int n=256;
            var tex=new Texture2D(n,n,TextureFormat.RGBA32,true){wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};
            var pixels=new Color32[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
                pixels[x+y*n]=new Color(1,1,1,Mathf.Clamp01(n/2f-.5f-new Vector2(x-n/2f+.5f,y-n/2f+.5f).magnitude));
            tex.SetPixels32(pixels);tex.Apply(true,true);
            return disc=Sprite.Create(tex,new Rect(0,0,n,n),Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
        }
        static RectTransform Circle(Transform p,float x,float y,float size,string color)
        {
            var r=Box(p,x,y,size,size,color);r.GetComponent<Image>().sprite=Disc();return r;
        }
        static RawImage Glyph(Transform p,Icon icon,float x,float y,float size,string color=White)
        {
            if(!iconArt)iconArt=Resources.Load<Texture2D>("VirtualCity/CityIcons");
            var img=Picture(p,iconArt,x,y,size,size);
            int k=(int)icon;img.uvRect=new Rect(k%8/8f,k<8?.5f:0,1/8f,.5f);img.color=C(color);
            return img;
        }
        // A round badge with a white rim.
        static RectTransform Badge(Transform p,Icon icon,float x,float y,float size,string color)
        {
            var hold=RectAt(p,"Badge",x,y,size,size);
            Circle(hold,-1,2,size+2,"0a123270");Circle(hold,0,0,size,White);Circle(hold,size*.07f,size*.07f,size*.86f,color);
            Glyph(hold,icon,size*.23f,size*.22f,size*.54f);
            return hold;
        }
        static RectTransform Middle(RectTransform r){r.anchorMin=r.anchorMax=r.pivot=Vector2.one*.5f;return r;}
        static Vector2 Flat(Vector3 p)=>new(p.x,p.z);

        void DrawRadar()
        {
            chartArt=CityChart();
            radarPins.Clear();legs.Clear();routedTo=new Vector2(9999,0);
            radar=RectAt(controls,"Radar",20,122,RadarSize,RadarSize);
            Circle(radar,-2,1,RadarSize+4,"0a12325c");
            var rim=Circle(radar,0,0,RadarSize,"fffaf0");
            Tap(rim,"Map",OpenMap);
            Circle(radar,3,3,RadarSize-6,"22324f");
            var lens=Circle(radar,6,6,RadarSize-12,"3fb0c6");
            lens.gameObject.AddComponent<Mask>().showMaskGraphic=true;
            chart=Middle(RectAt(lens,"City",0,0,10,10));
            var art=Picture(chart,chartArt,0,0,10,10);
            var full=art.rectTransform;full.anchorMin=Vector2.zero;full.anchorMax=Vector2.one;full.offsetMin=full.offsetMax=Vector2.zero;
            chartRoute=Middle(RectAt(chart,"Route",0,0,0,0));
            for(int i=0;i<Count;i++){
                var badge=Middle(Badge(chart,(Icon)Trade(i),0,0,25,SiteColors[Trade(i)]));
                radarPins.Add((badge,Flat(TownWorld.Doors[i]+Vector3.forward*6.5f)));
            }
            mapCar=Middle(Badge(chart,Icon.Car,0,0,23,"3b4a66"));
            // Glass edge, compass and the player on top of the turning picture.
            var you=youDot=Middle(RectAt(lens,"You",0,0,28,28));you.anchoredPosition=Vector2.zero;
            Glyph(you,Icon.Arrow,-2,-2,32,"22324f");Glyph(you,Icon.Arrow,2,3,24,"ffffff");
            compass=Middle(RectAt(radar,"Compass",0,0,10,10));compass.anchoredPosition=Vector2.zero;
            var north=Circle(compass,0,0,24,"e2506a");Middle(north).anchoredPosition=new Vector2(0,RadarSize/2-4);
            Label(north,"N",0,0,24,23,17,White);
            beacon=Middle(Badge(radar,Icon.Star,0,0,29,Target));
        }
        void Lay(List<RectTransform> pool,RectTransform parent,float zoom,float width,Vector2 centre)
        {
            int n=0;
            for(int i=1;i<way.Count;i++){
                var a=(way[i-1]-centre)*zoom;var b=(way[i]-centre)*zoom;var d=b-a;
                if(d.sqrMagnitude<.01f)continue;
                for(int skin=0;skin<2;skin++){
                    if(n>=pool.Count){var r=Middle(Box(parent,0,0,1,1,White,3));pool.Add(r);}
                    var leg=pool[n++];leg.gameObject.SetActive(true);
                    leg.GetComponent<Image>().color=C(skin==0?"7a3d12":Route);
                    float w=skin==0?width+4:width;
                    leg.sizeDelta=new Vector2(d.magnitude+w,w);leg.anchoredPosition=(a+b)/2;
                    leg.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg);
                }
            }
            // Outlines first, so corners join cleanly.
            for(int i=0;i<n;i+=2)pool[i].SetAsFirstSibling();
            for(int i=n;i<pool.Count;i++)pool[i].gameObject.SetActive(false);
        }
        void RefreshRadar()
        {
            var p=Flat(port.Where);
            float dt=Time.unscaledDeltaTime;
            mapZoom=Mathf.Lerp(mapZoom,port.Driving?1.65f:2.45f,1-Mathf.Exp(-dt*3));
            var turn=Quaternion.Euler(0,0,port.Yaw);
            chart.sizeDelta=Vector2.one*MapSpan*mapZoom;
            chart.localRotation=turn;
            chart.anchoredPosition=turn*((MapCentre-p)*mapZoom);
            var upright=Quaternion.Euler(0,0,-port.Yaw);
            foreach(var (pin,at) in radarPins){pin.anchoredPosition=(at-MapCentre)*mapZoom;pin.localRotation=upright;}
            bool parked=port.HasParked && !port.Driving;
            mapCar.gameObject.SetActive(parked);
            if(parked){mapCar.anchoredPosition=(Flat(port.Parked)-MapCentre)*mapZoom;mapCar.localRotation=upright;}
            youDot.localRotation=Quaternion.Euler(0,0,port.Yaw-port.Facing);
            compass.localRotation=turn;compass.GetChild(0).localRotation=upright;
            FindWay();
            Lay(legs,chartRoute,mapZoom,5.5f,MapCentre);
            var goal=Goal;
            beacon.gameObject.SetActive(goal.HasValue);
            if(goal.HasValue){
                Vector2 v=turn*((Flat(goal.Value)-p)*mapZoom);
                float edge=RadarSize/2-7;
                bool far=v.magnitude>edge;
                beacon.anchoredPosition=far?v.normalized*edge:v;
                beacon.localScale=Vector3.one*(1+.07f*Mathf.Sin(Time.unscaledTime*5));
            }
        }
        // The streets are a 28 m grid. Join it by the nearest road, turn once, leave it at the goal.
        static float Street(float v)=>Mathf.Clamp(Mathf.Round((v+70)/28),0,5)*28-70;
        void FindWay()
        {
            var goal=Goal;
            if(!goal.HasValue){way.Clear();routedTo=new Vector2(9999,0);return;}
            var a=Flat(port.Where);var b=Flat(goal.Value);
            if((a-routedFrom).sqrMagnitude<1 && (b-routedTo).sqrMagnitude<1)return;
            routedFrom=a;routedTo=b;
            way.Clear();way.Add(a);
            if((a-b).magnitude>9){
                (Vector2 at,bool alongX) Join(Vector2 p){
                    float x=Street(p.x),z=Street(p.y);
                    return Mathf.Abs(p.x-x)<Mathf.Abs(p.y-z)?(new Vector2(x,p.y),false):(new Vector2(p.x,z),true);
                }
                var (s,sx)=Join(a);var (e,ex)=Join(b);
                way.Add(s);
                bool same=sx==ex && Mathf.Abs(sx?s.y-e.y:s.x-e.x)<1;
                if(!same){
                    if(sx!=ex)way.Add(sx?new Vector2(e.x,s.y):new Vector2(s.x,e.y));
                    else{
                        // Two parallel streets: cross over at the junction that costs least. At the wheel
                        // a turn-round in the street costs more than the next junction ahead.
                        float best=float.MaxValue,cross=0,yaw=port.Facing*Mathf.Deg2Rad;
                        float nose=sx?Mathf.Sin(yaw):Mathf.Cos(yaw),aside=sx?Mathf.Cos(yaw)*Mathf.Sign(e.y-s.y):Mathf.Sin(yaw)*Mathf.Sign(e.x-s.x);
                        for(int k=0;k<6;k++){
                            float c=k*28-70;
                            float cost=sx?Mathf.Abs(s.x-c)+Mathf.Abs(e.x-c):Mathf.Abs(s.y-c)+Mathf.Abs(e.y-c);
                            float first=c-(sx?s.x:s.y);
                            if(port.Driving && (Mathf.Abs(first)>3?nose*Mathf.Sign(first):aside)<-.3f)cost+=16;
                            if(cost<best){best=cost;cross=c;}
                        }
                        way.Add(sx?new Vector2(cross,s.y):new Vector2(s.x,cross));
                        way.Add(sx?new Vector2(cross,e.y):new Vector2(e.x,cross));
                    }
                }
                way.Add(e);
            }
            way.Add(b);
        }
        internal float WayLength()
        {
            float sum=0;
            for(int i=1;i<way.Count;i++)sum+=(way[i]-way[i-1]).magnitude;
            return sum;
        }

        void OpenMap(){ResetInput();mapOpen=true;DrawExplore();}
        void CloseMap(){mapOpen=false;DrawExplore();}
        // Full city map: tap a place to be led there. The street waits meanwhile.
        void DrawMap()
        {
            Bleed(true);var full=Full;
            var back=Box(page,full.x,full.y,full.width,full.height,"14233d");back.GetComponent<Image>().raycastTarget=true;
            Label(page,CityBook.Towns[Town].name.ToUpperInvariant(),30,22,470,62,50,White,TextAnchor.MiddleLeft);
            Btn(page,"Close",548,24,146,64,CloseMap,Card,White);
            float side=684,top=112;
            Box(page,14,top-4,692,side+8,"fffaf0",26);
            var frame=Box(page,18,top,side,side,"3fb0c6",22);
            frame.gameObject.AddComponent<Mask>().showMaskGraphic=true;
            float zoom=side/MapSpan;
            sheetMap=RectAt(frame,"City",0,0,side,side);
            Picture(sheetMap,chartArt=CityChart(),0,0,side,side);
            var routeRoot=Middle(RectAt(sheetMap,"Route",0,0,0,0));routeRoot.anchoredPosition=Vector2.zero;
            wideLegs.Clear();routedTo=new Vector2(9999,0);FindWay();Lay(wideLegs,routeRoot,zoom,8,MapCentre);
            Vector2 At(Vector2 p)=>new(side/2+(p.x-MapCentre.x)*zoom,side/2-(p.y-MapCentre.y)*zoom);
            void Name(string text,Vector2 p,float w,string color,int size=20){
                var c=At(p);Label(sheetMap,text,c.x-w/2+1,c.y-13,w,30,size,"24405c");Label(sheetMap,text,c.x-w/2,c.y-15,w,30,size,color);
            }
            Name(Town==0?"OCEAN BEACH":"MOON BEACH",new Vector2(-50,-103),190,White);Name(Town==0?"MERCER PIER":"NEON PIER",new Vector2(44,-113),170,White);Name("LIGHTHOUSE",new Vector2(-72,94),150,White,18);
            for(int i=0;i<Count;i++){
                int id=i;var c=At(Flat(TownWorld.Doors[i]+Vector3.forward*6.5f));
                var hit=Box(sheetMap,c.x-42,c.y-42,84,84,"00000000");Tap(hit,"Go to "+Place(i),()=>Pick(id));
                if(pin==i){var glow=Circle(hit,10,10,64,Target);glow.GetComponent<Image>().color=new Color(1,.31f,.6f,.55f);}
                Badge(hit,(Icon)Trade(i),18,18,48,SiteColors[Trade(i)]);
            }
            if(port.HasParked && !port.Driving){var c=At(Flat(port.Parked));Badge(sheetMap,Icon.Car,c.x-17,c.y-17,34,"3b4a66");}
            var me=At(Flat(port.Where));
            var you=Middle(RectAt(sheetMap,"You",0,0,44,44));you.anchorMin=you.anchorMax=new Vector2(0,1);you.anchoredPosition=new Vector2(me.x,-me.y);
            Circle(you,-4,-4,52,"ffffff90");Glyph(you,Icon.Arrow,0,-1,44,"22324f");Glyph(you,Icon.Arrow,6,7,32,"ff4f6d");
            you.localRotation=Quaternion.Euler(0,0,-port.Facing);
            // Six places in two columns, colour and sign as on the map.
            float y=top+side+26,row=Mathf.Clamp((h-y-28)/3,62,112);
            for(int i=0;i<Count;i++){
                int id=i;var cell=Box(page,18+i%2*346,y+i/2*row,338,row-10,pin==i?"3a4f78":Card,16);
                Tap(cell,Place(i),()=>Pick(id));
                float mid=(row-10)/2;
                Badge(cell,(Icon)Trade(i),12,mid-24,48,SiteColors[Trade(i)]);
                Label(cell,Place(i),74,mid-27,252,30,26,White,TextAnchor.MiddleLeft);
                Label(cell,Called(Host(i))+"   •   "+Mathf.RoundToInt((TownWorld.Doors[i]-port.Where).magnitude)+" m",74,mid+3,252,25,20,pin==i?Gold:Muted,TextAnchor.MiddleLeft);
            }
        }
        void Pick(int place){pin=pin==place?-1:place;routedTo=new Vector2(9999,0);DrawExplore();}
    }
}
