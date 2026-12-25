using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static VirtualCity.TownLedger;

namespace VirtualCity
{
    // The mission screen: every town as a map, its missions along one way through the streets.
    // The first town lies at the foot, the next one north of it across the water. The pictures and
    // the numbers come from Tools/Township/mission_sheet.py, panels and buttons are the game's own.
    public sealed partial class TownView
    {
        const float Shelf=322,Head=150;
        const string WonLand="45cf57",NowLand="ffb21f",Milk="efe3cc",Amber="f0a24a",Bark="1a130c";
        int chosen=-1,fresh=-1;                 // fresh: won a moment ago, the map has yet to hear of it
        float chartZoom;
        int looking;                            // the town whose name stands above
        RectTransform atlas,brief,goArrow,goSign,tally,chartPin;readonly Vector3[] corners=new Vector3[4];
        ScrollRect atlasScroll;
        readonly List<RectTransform> sheets=new();
        readonly List<RectTransform> stops=new();
        readonly List<District> lands=new();
        readonly List<Ribbon[]> trails=new();
        readonly List<Beads[]> dotted=new();
        Ribbon halo;
        Coroutine news;
        // What the map shows as won, which is one behind while the news is still to come.
        bool Known(int i)=>CityBook.Done(i)&&i!=fresh;
        int Ahead{get{for(int i=0;i<CityBook.All.Length;i++)if(!Known(i))return i;return -1;}}
        bool Reachable(int i)=>Known(i)||i==Ahead;
        bool TownOpen(int t)=>t==0||Ahead<0||Ahead>=CityBook.Towns[t].first;

        // ---- the game's own look

        // Border: how wide the frame of the picture gets, 1 as in the game's 1440 wide screens.
        static RectTransform Skin(Transform p,Sprite s,float x,float y,float w,float ht,float border=1)
        {
            var r=RectAt(p,s?s.name:"Skin",x,y,w,ht);var img=r.gameObject.AddComponent<Image>();
            img.sprite=s;img.raycastTarget=false;
            if(s&&s.border.sqrMagnitude>0){img.type=Image.Type.Sliced;img.pixelsPerUnitMultiplier=200/(s.pixelsPerUnit*border);}
            return r;
        }
        Text Words(Transform p,string text,float x,float y,float w,float ht,int size,string col=White,TextAnchor align=TextAnchor.MiddleLeft,float edge=0)
        {
            var t=Label(p,text,x,y,w,ht,size,col,align);
            if(edge>0){var o=t.gameObject.AddComponent<Outline>();o.effectColor=C(Bark);o.effectDistance=new Vector2(edge,-edge);}
            return t;
        }
        Text Golden(Transform p,string text,float x,float y,float w,float ht,int size,TextAnchor align=TextAnchor.MiddleLeft,float edge=2)
        {
            var t=Label(p,text,x,y,w,ht,size,White,align);t.gameObject.AddComponent<Gilt>();
            if(edge>0){var o=t.gameObject.AddComponent<Outline>();o.effectColor=C(Bark);o.effectDistance=new Vector2(edge,-edge);}
            return t;
        }
        static Text Wrap(Text t){t.horizontalOverflow=HorizontalWrapMode.Wrap;t.verticalOverflow=VerticalWrapMode.Overflow;return t;}
        RectTransform Press(Transform p,Sprite s,string title,float x,float y,float w,float ht,Action action,int size=40,string name=null)
        {
            var r=Skin(p,s,x,y,w,ht);Tap(r,name??title,action);
            Words(r,title,14,-2,w-28,ht,size,White,TextAnchor.MiddleCenter,1.5f);return r;
        }
        static void Spring(Transform t,float delay=0,float time=.34f)
        {
            t.localScale=Vector3.zero;t.DOScale(1,time).SetEase(Ease.OutBack).SetDelay(delay).SetUpdate(true).SetLink(t.gameObject);
        }
        static T Shape<T>(Transform sheet,string name,float[] path,string color,float alpha=1) where T:OnChart
        {
            var r=RectAt(sheet,name,0,0,ChartWide,ChartTall);var g=r.gameObject.AddComponent<T>();
            g.path=path;g.raycastTarget=false;var c=C(color);c.a=alpha;g.color=c;return g;
        }
        static Color Lit(string hex){var c=C(hex)*GroundFull;c.a=1;return c;}

        // ---- where a mission lies on the picture

        // The picture has a plot for each mission it was drawn for. Any more get a round one, at a
        // place left free for them or where the mission itself says (Mission.spotOnMap).
        static readonly Vector2[][] Free={
            new Vector2[]{new(612,470),new(463,455),new(190,330),new(330,170),new(470,130)},
            new Vector2[]{new(262,292),new(436,306),new(578,420),new(566,150),new(250,130)}};
        static readonly int[] Fan={0,1,2,0,2,3,0,3,4,0,4,5,0,5,6,0,6,7};
        static Vector2 Spot(int t,int k)
        {
            var own=Charts[t].nodes;var m=CityBook.All[CityBook.Towns[t].first+k];
            if(k*2+1<own.Length)return new Vector2(own[k*2],own[k*2+1]);
            if(m.spotOnMap!=Vector2.zero)return m.spotOnMap;
            int n=k-own.Length/2;return Free[t][n%Free[t].Length]+new Vector2(46,38)*(n/Free[t].Length);
        }
        static float[] Plot(int t,int k)
        {
            if(k<Charts[t].land.Length)return Charts[t].land[k];
            var c=Spot(t,k);var p=new float[16];
            for(int i=0;i<8;i++){float a=(i+.5f)*Mathf.PI/4;p[i*2]=c.x+Mathf.Cos(a)*66;p[i*2+1]=c.y+Mathf.Sin(a)*56;}
            return p;
        }
        static float[] Way(int t,int k)
        {
            if(k<Charts[t].ways.Length)return Charts[t].ways[k];
            Vector2 a=Spot(t,k),b=Spot(t,k+1),bend=(a+b)/2+new Vector2(a.y-b.y,b.x-a.x)*.14f;var p=new float[34];
            for(int i=0;i<=16;i++){float q=i/16f;var v=Vector2.Lerp(Vector2.Lerp(a,bend,q),Vector2.Lerp(bend,b,q),q);p[i*2]=v.x;p[i*2+1]=v.y;}
            return p;
        }

        // ---- the page

        void DrawMissions()
        {
            if(news!=null){StopCoroutine(news);news=null;}
            Clear(page);sheets.Clear();stops.Clear();lands.Clear();trails.Clear();dotted.Clear();halo=null;chartPin=null;
            int all=CityBook.All.Length,ahead=Ahead,towns=CityBook.Towns.Length;
            if(chosen<0||chosen>=all||!Reachable(chosen))chosen=ahead>=0?ahead:all-1;
            if(fresh>=0)chosen=fresh;
            backplate.GetComponent<Image>().color=C(Charts[0].south);
            page=RectAt(root,"Missions",0,0,720,h);
            Bleed(true);var full=Full;chartZoom=full.width/ChartWide;
            var frame=RectAt(page,"Map",full.x,full.y,full.width,full.height);
            var touch=frame.gameObject.AddComponent<Image>();touch.color=Color.clear;
            atlasScroll=frame.gameObject.AddComponent<ScrollRect>();
            atlasScroll.horizontal=false;atlasScroll.viewport=frame;atlasScroll.scrollSensitivity=30;atlasScroll.decelerationRate=.12f;
            float land=ChartTall*chartZoom,foot=Shelf+full.yMax-h-46;
            atlas=RectAt(frame,"Towns",0,0,full.width,Head+towns*land+foot);atlasScroll.content=atlas;
            Box(atlas,0,-900,full.width,900+Head+2,Charts[towns-1].north);
            Box(atlas,0,Head+towns*land-2,full.width,foot+900,Charts[0].south);
            for(int t=0;t<towns;t++){
                var sheet=RectAt(atlas,CityBook.Towns[t].name,0,0,ChartWide,ChartTall);sheets.Add(sheet);
                sheet.localScale=Vector3.one*chartZoom;
                sheet.anchoredPosition=new Vector2(full.width/2,-(Head+(towns-1-t)*land+land/2));
                DrawTown(sheet,t,ahead);
            }
            DrawFrame(full,ahead);
            DrawBrief();
            Centre(chosen,false);
            if(fresh>=0)news=StartCoroutine(Announce(fresh));
        }
        void DrawTown(RectTransform sheet,int t,int ahead)
        {
            var town=CityBook.Towns[t];var chart=Charts[t];bool open=TownOpen(t);
            Picture(sheet,Resources.Load<Texture2D>("VirtualCity/MissionMap"+t),0,0,ChartWide,ChartTall);
            var ground=Resources.Load<Texture2D>("VirtualCity/MissionGround"+t);
            for(int k=0;k<town.count;k++){
                int i=town.first+k;var g=Shape<District>(sheet,"District "+(k+1),Plot(t,k),White);
                g.art=ground;g.cut=k<chart.cut.Length?chart.cut[k]:Fan;g.color=Known(i)?Lit(WonLand):Lit(NowLand);
                g.gameObject.SetActive(Known(i)||i==ahead);lands.Add(g);
            }
            if(ahead>=town.first&&ahead<town.first+town.count)Shine(sheet,ahead);
            // Ways that are still closed first, so that the gold one runs over them.
            for(int k=0;k+1<town.count;k++){
                var under=Shape<Beads>(sheet,"Dots",Way(t,k),"3a2512");under.art=Disc().texture;under.size=9.4f;
                var over=Shape<Beads>(sheet,"Dots",Way(t,k),"ffe7b0");over.art=Disc().texture;over.size=5.8f;
                dotted.Add(new[]{under,over});
            }
            for(int k=0;k+1<town.count;k++){
                var glow=Shape<Ribbon>(sheet,"Glow",Way(t,k),"ffbe3c",.62f);glow.width=8;glow.feather=11;
                var rim=Shape<Ribbon>(sheet,"Rim",Way(t,k),"4a2c0a");rim.width=12.5f;
                var gold=Shape<Ribbon>(sheet,"Gold",Way(t,k),"ffb52e");gold.width=8.5f;
                var core=Shape<Ribbon>(sheet,"Core",Way(t,k),"fff2c4");core.width=2.8f;
                trails.Add(new[]{glow,rim,gold,core});Trail(town.first+k,Known(town.first+k)&&Reachable(town.first+k+1)?1:0);
            }
            if(t+1<CityBook.Towns.Length)dotted.Add(null);
            if(t+1<CityBook.Towns.Length)trails.Add(null);
            // From the back to the front, so that a name never lies on the sign in front of it.
            var order=new List<int>();for(int k=0;k<town.count;k++)order.Add(k);
            order.Sort((a,b)=>Spot(t,a).y.CompareTo(Spot(t,b).y));
            var row=new RectTransform[town.count];
            foreach(int k in order)row[k]=DrawStop(sheet,town.first+k,Spot(t,k).x,Spot(t,k).y);
            stops.AddRange(row);
            if(t>0)Bank(sheet);
            if(!open)Overcast(sheet,t);
        }
        void Trail(int i,float shown)
        {
            if(i<0||i>=trails.Count||trails[i]==null)return;
            foreach(var r in trails[i]){r.gameObject.SetActive(shown>0);r.Shown=shown;}
            foreach(var d in dotted[i])d.gameObject.SetActive(shown<1);
        }
        void Shine(RectTransform sheet,int i)
        {
            int t=CityBook.TownOf(i);var path=Plot(t,i-CityBook.Towns[t].first);
            var soft=Shape<Ribbon>(sheet,"Shine",path,"ffeaa6",.8f);soft.closed=true;soft.width=3;soft.feather=10;
            halo=Shape<Ribbon>(soft.transform,"Edge",path,"fff6d2");halo.closed=true;halo.width=3.2f;
            soft.DOFade(.25f,.9f).SetLoops(-1,LoopType.Yoyo).SetEase(Ease.InOutSine).SetUpdate(true).SetLink(soft.gameObject);
            soft.transform.SetSiblingIndex(1+LandsOf(t));
        }
        static int LandsOf(int t)=>CityBook.Towns[t].count;
        RectTransform DrawStop(RectTransform sheet,int i,float x,float y)
        {
            var hold=RectAt(sheet,"Mission "+(i+1),x-60,y-50,120,116);
            var hit=RectAt(hold,"Touch",4,-4,112,118);hit.gameObject.AddComponent<Image>().color=Color.clear;
            Tap(hit,CityBook.All[i].title,()=>Choose(i));
            var sign=RectAt(hold,"Sign",22,12,76,76);
            if(Known(i)){
                Skin(sign,art.tile,8,8,60,60,.8f);Skin(sign,art.tick,18,18,40,40);
                Stars(sign,CityBook.All[i].StarsWon,5,-13,22);
            }else if(i==Ahead){
                var glow=Skin(sign,art.glow,-58,-58,192,192);
                glow.DOScale(1.18f,.8f).SetLoops(-1,LoopType.Yoyo).SetEase(Ease.InOutSine).SetUpdate(true).SetLink(glow.gameObject);
                Skin(sign,art.plate,-2,-2,80,84);
                Words(sign,(i-CityBook.Towns[CityBook.TownOf(i)].first+1).ToString(),0,-3,76,70,42,White,TextAnchor.MiddleCenter,2);
            }else{
                Skin(sign,art.tile,8,8,60,60,.8f);Skin(sign,art.lockSign,21,20,34,34);
            }
            var name=Words(hold,CityBook.All[i].title,-40,80,200,30,20,Reachable(i)?"fff3d6":"cdb78e",TextAnchor.MiddleCenter);
            float w=Mathf.Min(196,name.preferredWidth+26);
            var chip=Skin(hold,art.well,60-w/2,81,w,30,.8f);chip.SetSiblingIndex(name.transform.GetSiblingIndex());
            return hold;
        }
        void Stars(Transform p,int won,float x,float y,float size)
        {
            for(int k=0;k<3;k++)Skin(p,k<won?art.star:art.starOff,x+k*size,y-(k==1?size*.16f:0),size,size);
        }
        // Clouds over a town nobody has been let into yet.
        // Clouds over the water between two towns, where one picture ends and the next begins.
        void Bank(RectTransform sheet)
        {
            var tex=Resources.Load<Texture2D>("VirtualCity/MissionClouds");
            (float x,float y,float w,int k)[] row={(-150,-96,330,1),(420,-104,350,0),(90,-86,300,2),(250,-58,280,1),(-60,-46,300,0),(520,-48,290,2)};
            foreach(var (x,y,w,k) in row)Drift(Picture(sheet,tex,x,ChartTall+y,w,w*.566f),k,(x+w)*.02f+10);
        }
        static void Drift(RawImage img,int kind,float sway)
        {
            img.uvRect=new Rect(kind/3f,0,1/3f,1);
            img.rectTransform.DOAnchorPosX(sway,3.4f+sway*.06f).SetRelative().SetLoops(-1,LoopType.Yoyo).SetEase(Ease.InOutSine).SetUpdate(true).SetLink(img.gameObject);
        }
        void Overcast(RectTransform sheet,int t)
        {
            var sky=RectAt(sheet,"Clouds",0,0,ChartWide,ChartTall);
            var veil=Box(sky,0,0,ChartWide,ChartTall,"0e1a2e66");veil.name="Shade";
            var tex=Resources.Load<Texture2D>("VirtualCity/MissionClouds");var rnd=new System.Random(7);
            for(int r=0;r<9;r++)for(int c=0;c<3;c++){
                float w=330+(float)rnd.NextDouble()*120,x=-120+c*285+(r%2)*110+(float)rnd.NextDouble()*50-60,y=-40+r*132+(float)rnd.NextDouble()*46;
                var img=Picture(sky,tex,x,y,w,w*.566f);img.name=x+w/2<360?"West":"East";
                Drift(img,rnd.Next(3),14+(float)rnd.NextDouble()*14);
            }
            var before=CityBook.Towns[t-1];
            var card=Skin(sky,art.panel,130,ChartTall/2-150,460,276,1.1f);card.name="Notice";
            Skin(card,art.tile,186,-42,88,88);Skin(card,art.lockSign,206,-24,48,48);
            Golden(card,CityBook.Towns[t].name.ToUpperInvariant(),20,52,420,66,58,TextAnchor.MiddleCenter);
            Wrap(Words(card,"Complete every mission in "+before.name+" to open this town.",40,120,380,70,26,Milk,TextAnchor.UpperCenter));
            Gauge(card,60,212,272,CityBook.Total(t-1),before.count);
            Words(card,CityBook.Total(t-1)+" / "+before.count,346,204,90,34,27,"ffe2a0");
        }
        void Gauge(Transform p,float x,float y,float w,int done,int all)
        {
            Skin(p,art.well,x,y,w,20,.5f);
            if(done>0)Skin(p,art.goldBar,x+3,y+3,Mathf.Max(14,(w-6)*done/all),14,.4f);
        }

        // ---- the bars above and below

        void DrawFrame(Rect full,int ahead)
        {
            Picture(page,Down(),full.x,full.y,full.width,206-full.y).color=C("100b07f4");
            var back=Skin(page,art.back,16,16,56,68);back.localScale=new Vector3(-1,1,1);Tap(back,"Back",Close);
            Tally(CityBook.TownOf(chosen));
            var money=Skin(page,art.pill,526,24,180,54);
            Picture(page,art.coin,504,20,62,62);
            Words(money,City.Host.Coins.ToString("N0"),44,-1,124,54,34,White,TextAnchor.MiddleRight);
            if(ahead>=0){
                var sign=Skin(page,art.orangeBar,164,106,340,76,.9f);Tap(sign,"Go to",()=>Choose(ahead));
                var box=RectAt(sign,"Arrow box",12,10,56,56);Skin(box,art.back,5,-1,46,57);goArrow=box;goSign=sign;sign.gameObject.SetActive(false);
                Words(sign,"GO TO",84,6,230,26,20,"ffe2b8");Words(sign,CityBook.All[ahead].Place,84,29,246,42,34,White,TextAnchor.MiddleLeft,1);
            }else goArrow=goSign=null;
            var walk=Skin(page,art.tile,608,104,98,84,.9f);Tap(walk,"Explore",Stroll);
            Golden(walk,"EXPLORE",4,10,90,34,25,TextAnchor.MiddleCenter,0);Words(walk,"the city",4,42,90,28,21,"d8c8a8",TextAnchor.MiddleCenter);
        }
        // The town's name and how many of its missions are won.
        void Tally(int t)
        {
            looking=t;Clear(tally);tally=RectAt(page,"Tally",88,12,400,84);
            var town=CityBook.Towns[t];int won=CityBook.Total(t)-(fresh>=town.first&&fresh<town.first+town.count?1:0);
            Golden(tally,town.name.ToUpperInvariant(),0,0,390,54,46).name="Town";
            Gauge(tally,0,54,210,won,town.count);
            Words(tally,won+" / "+town.count,222,48,90,32,24,"ffe2a0");
        }
        static Texture2D down;
        // Dark at the top, clear at the bottom.
        static Texture2D Down()
        {
            if(down)return down;
            down=new Texture2D(1,64,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            for(int i=0;i<64;i++)down.SetPixel(0,i,new Color(1,1,1,Mathf.SmoothStep(0,1,i/63f*1.25f)));
            down.Apply(false,true);return down;
        }
        // The mission under the pin: who, what, how hard, how much, and one button.
        void DrawBrief()
        {
            Clear(brief);
            var full=Full;int i=chosen;var m=CityBook.All[i];bool won=Known(i),open=Reachable(i);
            brief=RectAt(page,"Brief",full.x,h-Shelf,full.width,Shelf+full.yMax-h);
            float x0=-full.x,wide=full.width;
            var panel=Skin(brief,art.panel,-6,0,wide+12,Shelf+full.yMax-h+60,1.3f);panel.GetComponent<Image>().raycastTarget=true;
            var tab=Skin(brief,art.orangeBar,x0+240,-22,240,46,.8f);
            Words(tab,"MISSION "+(i-CityBook.Towns[CityBook.TownOf(i)].first+1),0,-2,240,46,29,White,TextAnchor.MiddleCenter,1);
            var frame=Skin(brief,art.tile,x0+24,38,150,158);
            var glass=Box(frame,6,6,138,146,White);glass.gameObject.AddComponent<Mask>().showMaskGraphic=false;
            Picture(glass,art.Portrait(m.Host),0,2,138,138*1.151f).color=open?Color.white:new Color(.16f,.13f,.11f);
            Golden(brief,m.title,x0+194,34,376,54,45,TextAnchor.MiddleLeft,0);
            Words(brief,m.HostName+"   •   "+m.Place+"   •   "+(m.difficulty<2?"Easy":m.difficulty<3?"Medium":"Hard"),x0+195,84,500,30,23,Amber);
            // The stars Jack has won here. Empty places say that there are some to win.
            int got=won?CityBook.All[i].StarsWon:0;
            for(int k=0;k<3;k++)Skin(brief,art.star,x0+580+k*38,40,36,36).GetComponent<Image>().color=k<got?Color.white:C("4a3b28");
            Wrap(Words(brief,open?m.brief:"Finish “"+CityBook.All[i-1].title+"” first, then this one opens.",x0+195,118,500,76,26,Milk,TextAnchor.UpperLeft));
            var purse=Skin(brief,art.well,x0+24,212,180,84);Picture(purse,art.coin,12,12,60,60);
            Words(purse,"+"+(won?CityBook.Book.replayReward:m.reward),80,0,94,82,44);
            if(!open){
                var shut=Skin(brief,art.tile,x0+216,212,480,84);Tap(shut,"Locked",()=>Choose(Ahead));
                Skin(shut,art.lockSign,136,22,38,38);Words(shut,"LOCKED",186,-1,200,84,40,"cdb78e");
            }else{
                var go=Press(brief,won?art.yellow:art.green,won?"PLAY AGAIN":"START",x0+216,210,480,88,()=>StartJob(i),46,won?"Again":"Start");
                if(!won)go.DOScale(1.022f,.7f).SetLoops(-1,LoopType.Yoyo).SetEase(Ease.InOutSine).SetUpdate(true).SetLink(go.gameObject);
            }
            Pin(i);
        }
        // Whoever gives the mission, above its place.
        void Pin(int i)
        {
            Clear(chartPin);chartPin=null;
            if(i>=stops.Count||!TownOpen(CityBook.TownOf(i)))return;
            var sheet=stops[i].parent;var at=stops[i].anchoredPosition;bool open=Reachable(i);
            float lift=Known(i)?26:0;
            chartPin=RectAt(sheet,"Pin",at.x-62,-at.y-178-lift,124,142);chartPin.SetAsLastSibling();
            var tip=RectAt(chartPin,"Tip",51,112,22,22);tip.localRotation=Quaternion.Euler(0,0,45);tip.gameObject.AddComponent<Image>().color=C("c98c3c");
            Skin(chartPin,art.tile,0,0,124,124);
            var glass=Box(chartPin,6,6,112,112,White);glass.gameObject.AddComponent<Mask>().showMaskGraphic=false;
            Picture(glass,art.Portrait(CityBook.All[i].Host),0,2,112,112*1.151f).color=open?Color.white:new Color(.16f,.13f,.11f);
            foreach(var g in chartPin.GetComponentsInChildren<Graphic>())g.raycastTarget=false;
            Spring(chartPin);
            chartPin.DOAnchorPosY(5,.8f).SetRelative().SetLoops(-1,LoopType.Yoyo).SetEase(Ease.InOutSine).SetUpdate(true).SetLink(chartPin.gameObject);
        }
        void Choose(int i)
        {
            if(news!=null||i<0)return;
            bool other=CityBook.TownOf(i)!=CityBook.TownOf(chosen);
            chosen=i;
            if(other){DrawMissions();return;}
            DrawBrief();Centre(i,true);
        }
        void Stroll(){Town=TownOpen(looking)?looking:0;EnterPort();}
        // Scrolls until the mission stands in the middle of what the bars leave free.
        float Rest(int i)
        {
            int t=CityBook.TownOf(i);float y=Head+(CityBook.Towns.Length-1-t+Spot(t,i-CityBook.Towns[t].first).y/ChartTall)*ChartTall*chartZoom;
            float view=Full.height,most=Mathf.Max(0,atlas.sizeDelta.y-view);
            return Mathf.Clamp(y-(view-Shelf)*.60f,0,most);
        }
        void Centre(int i,bool slide)
        {
            atlasScroll.StopMovement();atlas.DOKill();
            float x=Full.width/2,to=Rest(i)-atlas.sizeDelta.y/2;
            if(slide)atlas.DOAnchorPosY(to,.5f).SetEase(Ease.InOutSine).SetUpdate(true).SetLink(atlas.gameObject);
            else atlas.anchoredPosition=new Vector2(x,to);
        }
        void Turn()
        {
            if(!atlas||!brief||stops.Count==0)return;
            // The name above follows the town in the middle of the page.
            if(news==null){
                brief.GetWorldCorners(corners);float middle=corners[1].y;page.GetWorldCorners(corners);middle=(middle+corners[1].y)/2;
                for(int t=0;t<sheets.Count;t++){
                    if(t==looking||!TownOpen(t))continue;
                    sheets[t].GetWorldCorners(corners);
                    if(middle>corners[0].y&&middle<corners[1].y){Tally(t);break;}
                }
            }
            int ahead=Ahead;if(!goArrow||ahead<0)return;
            // The sign is only needed while its mission is out of sight.
            goSign.GetWorldCorners(corners);float top=corners[0].y;brief.GetWorldCorners(corners);
            float y=stops[ahead].position.y;bool lost=news==null&&(y>top||y<corners[1].y);
            if(goSign.gameObject.activeSelf!=lost){goSign.gameObject.SetActive(lost);if(lost)Spring(goSign);}
            Vector2 d=stops[ahead].position-goArrow.position;
            if(d.sqrMagnitude>1)goArrow.localRotation=Quaternion.Euler(0,0,Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg);
        }

        // ---- news: a mission was won

        AudioSource bell;
        void Ring(string clip)
        {
            if(!bell){bell=gameObject.AddComponent<AudioSource>();bell.playOnAwake=false;bell.spatialBlend=0;}
            bell.mute=!City.Host.EffectsOn;bell.PlayOneShot(Resources.Load<AudioClip>("VirtualCity/Street/"+clip),.6f);
        }
        static WaitForSecondsRealtime Hold(float s)=>new(s);
        void Redraw(int i)
        {
            var old=stops[i];var sheet=(RectTransform)old.parent;int at=old.GetSiblingIndex();
            int t=CityBook.TownOf(i),k=i-CityBook.Towns[t].first;Clear(old);
            stops[i]=DrawStop(sheet,i,Spot(t,k).x,Spot(t,k).y);stops[i].SetSiblingIndex(at);
            Spring(stops[i].Find("Sign"));
        }
        IEnumerator Announce(int i)
        {
            var guard=RectAt(page,"Guard",Full.x,Full.y,Full.width,Full.height);guard.gameObject.AddComponent<Image>().color=Color.clear;
            // A touch skips the rest.
            Tap(guard,"Skip",()=>{fresh=-1;chosen=-1;DrawMissions();});
            int next=-1;for(int k=0;k<CityBook.All.Length&&next<0;k++)if(!CityBook.Done(k))next=k;
            int t=CityBook.TownOf(i);
            yield return Hold(.65f);
            // The district turns green and gets its stars.
            if(halo)Clear(halo.transform.parent);halo=null;
            lands[i].DOColor(Color.white,.16f).SetUpdate(true).SetLink(lands[i].gameObject);
            Ring("ready");
            yield return Hold(.2f);
            fresh=-1;lands[i].DOColor(Lit(WonLand),.5f).SetUpdate(true).SetLink(lands[i].gameObject);
            DrawBrief();Clear(chartPin);chartPin=null;Redraw(i);Tally(t);
            yield return Hold(.7f);
            if(next<0){Banner("EVERY MISSION COMPLETE",CityBook.Towns[t].name+" is yours",art.goldBar);yield return Hold(2.4f);news=null;chosen=i;DrawMissions();yield break;}
            int home=CityBook.TownOf(next);
            if(home==t){
                if(i+1==next&&trails[i]!=null){
                    Ring("note2");
                    for(float q=0;q<1;q+=Time.unscaledDeltaTime/.8f){Trail(i,Mathf.SmoothStep(.001f,1,q));yield return null;}
                    Trail(i,1);
                }
            }else{
                Banner(CityBook.Towns[t].name.ToUpperInvariant()+" COMPLETE","A new town is open",art.goldBar);Ring("win");
                yield return Hold(1.9f);
                var shut=sheets[home].Find("Clouds/Notice");if(shut)shut.DOScale(0,.3f).SetEase(Ease.InBack).SetUpdate(true).SetLink(shut.gameObject);
                atlas.DOKill();atlas.DOAnchorPosY(Rest(next)-atlas.sizeDelta.y/2,1.3f).SetEase(Ease.InOutSine).SetUpdate(true).SetLink(atlas.gameObject);
                yield return Hold(1.1f);
                // The clouds part.
                var sky=sheets[home].Find("Clouds");
                if(sky){
                    var card=sky.Find("Notice");
                    foreach(Transform c in sky){
                        if(c==card)continue;var g=c.GetComponent<Graphic>();
                        g.DOFade(0,1.25f).SetUpdate(true).SetLink(c.gameObject);
                        if(c.name=="Shade")continue;
                        c.DOKill();((RectTransform)c).DOAnchorPosX(c.name=="West"?-420:420,1.35f).SetRelative().SetEase(Ease.InSine).SetUpdate(true).SetLink(c.gameObject);
                    }
                    yield return Hold(1.4f);Clear(sky);
                }
                Tally(home);Banner("WELCOME TO "+CityBook.Towns[home].name.ToUpperInvariant(),CityBook.Towns[home].count+" new missions",art.orangeBar);
                yield return Hold(1.2f);
            }
            lands[next].gameObject.SetActive(true);var gold=Lit(NowLand);
            lands[next].color=new Color(gold.r,gold.g,gold.b,0);lands[next].DOFade(1,.4f).SetUpdate(true).SetLink(lands[next].gameObject);
            Shine(sheets[home],next);Redraw(next);Ring("note4");
            Centre(next,true);
            yield return Hold(.55f);
            news=null;chosen=next;DrawMissions();
        }
        void Banner(string title,string line,Sprite ribbon)
        {
            var b=RectAt(page,"Banner",40,h*.36f,640,150);
            Skin(b,art.panel,0,0,640,150,1.1f);Skin(b,ribbon,150,-14,340,28,.6f);
            Golden(b,title,20,22,600,66,52,TextAnchor.MiddleCenter);Words(b,line,20,86,600,40,29,Milk,TextAnchor.MiddleCenter);
            Spring(b);b.DOScale(0,.24f).SetEase(Ease.InBack).SetDelay(1.7f).SetUpdate(true).SetLink(b.gameObject).OnComplete(()=>Clear(b));
        }
    }
}
