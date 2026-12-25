using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static VirtualCity.TownLedger;

namespace VirtualCity
{
    // Conversations use the campaign's story screen: the street in the top half,
    // the lines and Next in the bottom half. Positions are those of GAME_CANVAS
    // (1080 x 1920) at two thirds, so they match a story day on the same phone.
    public sealed partial class TownView
    {
        const string StoryBlack="121212",Pure="ffffff",Cream="fffbea",Print="272727";
        const float Rim=8,Foot=225; // the stats cover the seam; room under the lines for Next
        StoryLook story;
        RectTransform stage,lines,next;
        ScrollRect pages;
        Image fill,voiceIcon;
        float column,window,scrolled,ready;
        int shown,drawn;

        // Middle of the whole screen, measured from the top of the safe area.
        float Seam=>h/2+(safe.center.y-Screen.height*.5f)/canvas.scaleFactor;

        Image Art(Transform p,Sprite sprite,float cx,float cy,float w,float ht,float border=0)
        {
            var img=RectAt(p,sprite?sprite.name:"Art",cx-w/2,cy-ht/2,w,ht).gameObject.AddComponent<Image>();
            img.sprite=sprite;img.raycastTarget=false;
            if(border>0){img.type=Image.Type.Sliced;img.pixelsPerUnitMultiplier=border;}
            return img;
        }
        TextMeshProUGUI Script(Transform p,string text,float x,float y,float w,float ht,float size,TMP_FontAsset font,
            string col=Pure,TextAlignmentOptions align=TextAlignmentOptions.Center,bool fit=false)
        {
            var t=RectAt(p,"Text",x,y,w,ht).gameObject.AddComponent<TextMeshProUGUI>();
            t.font=font;t.fontSize=size;t.color=C(col);t.alignment=align;t.raycastTarget=false;
            t.margin=Vector4.zero;
            if(fit){t.enableAutoSizing=true;t.fontSizeMin=12;t.fontSizeMax=size;}
            t.text=text;return t;
        }

        void OpenStory()
        {
            // The picture fills the top half of the display, behind any notch and
            // out to both edges of a tablet. The lines keep to the safe area.
            float top=Seam,wide=Screen.width/canvas.scaleFactor,half=Screen.height*.5f/canvas.scaleFactor;
            port.ResizePort(wide/half);
            backplate.GetComponent<Image>().color=C(StoryBlack);
            stage=RectAt(backplate,"Story stage",0,0,wide,half);
            Picture(stage,port.ScreenFeed,0,0,wide,half);
            if(!story)story=Resources.Load<StoryLook>("VirtualCity/StoryLook");
            canvas.additionalShaderChannels|=AdditionalCanvasShaderChannels.TexCoord1|AdditionalCanvasShaderChannels.Normal|AdditionalCanvasShaderChannels.Tangent;
            Btn(page,script!=null?"Skip":"Leave",20,24,136,62,Finish,Card,White);

            Art(stage,story.header,wide/2,half-Rim+46.35f,wide+19,92.7f,.465f);

            // Voice switch on the right edge, above the seam.
            var tab=Art(stage,story.voiceTab,wide,half-80,143,58,1.5f);
            Tap(tab.rectTransform,"Voice",()=>{
                City.Host.VoiceOn=!City.Host.VoiceOn;
                voiceIcon.sprite=City.Host.VoiceOn?story.voiceOn:story.voiceOff;
            });
            voiceIcon=Art(stage,City.Host.VoiceOn?story.voiceOn:story.voiceOff,wide-69,half-80,67,67);

            panel=RectAt(page,"Story",0,top,720,h-top);
            window=h-top-130;
            var frame=RectAt(panel,"Lines",0,130,720,window);
            frame.gameObject.AddComponent<RectMask2D>();
            var touch=frame.gameObject.AddComponent<Image>();touch.color=Color.clear;
            var scroll=frame.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal=false;scroll.viewport=frame;scroll.scrollSensitivity=30;

            var dayLine=Script(panel,Place(port.Talking).ToUpperInvariant(),95,93,420,36,24,story.bold,Pure,TextAlignmentOptions.Left);
            float end=95+dayLine.preferredWidth+10;
            Art(panel,story.line,(end+623)/2,110,623-end,4,6).color=C("2e2c2a");
            Stats();

            // Next, with the amber ring that runs round it after a tap.
            float y=h-top-85;
            next=RectAt(panel,"Next area",360-163,y-65,326,130);
            Art(next,story.nextBack,163,65,327,126).preserveAspect=true;
            fill=Art(next,story.nextFill,163,65,327,126);fill.preserveAspect=true;
            fill.type=Image.Type.Filled;fill.fillMethod=Image.FillMethod.Radial360;fill.fillOrigin=(int)Image.Origin360.Top;fill.fillAmount=0;
            var face=Art(next,story.nextFace,163,65,302,130);face.preserveAspect=true;
            Tap(face.rectTransform,"Next",PressNext);
            Script(face.transform,"Next",0,-8.5f,302,130,48,story.next);
            lines=null;scroll.content=null;pages=scroll;scrolled=0;drawn=0;
        }

        void Stats()
        {
            const float mid=-Rim+53.7f;
            int hp=Mathf.Clamp(City.Host.Health,0,100);
            var bar=Art(panel,story.healthBar,124.3f,mid-.5f,119.5f,37.1f);
            bar.type=Image.Type.Filled;bar.fillMethod=Image.FillMethod.Horizontal;bar.fillAmount=1;
            var under=Art(panel,story.statPanel,124.3f,mid,118,36.7f,2.25f);under.transform.SetSiblingIndex(bar.transform.GetSiblingIndex());
            bar.fillAmount=hp/100f;
            One("Health",hp+"/100",story.health,65,49,50,136.8f,126,23);
            Art(panel,story.statPanel,371.4f,mid,120,36.7f,2.25f);
            One("Reputation",Short(City.Host.Reputation),story.reputation,315,50.7f,46.9f,380,372.5f,20.6f);
            Art(panel,story.statPanel,615.3f,mid,124,36.7f,2.25f);
            One("Power",Short(City.Host.Power),story.power,561.2f,50.7f,46,625.8f,618,22.3f);
            void One(string title,string value,Sprite icon,float ix,float iw,float ih,float vx,float tx,float ty){
                Script(panel,value,vx-47,mid-15,94,30,21.3f,story.bold);
                Script(panel,title,tx-60,ty-Rim-15,120,30,20,story.bold);
                Art(panel,icon,ix,mid,iw,ih).preserveAspect=true;
            }
        }
        static string Short(int v)=>v>=1000?$"{v/1000f:F1}K":v.ToString();

        // One conversation is at most seven blocks, so it is laid out again at
        // every step; only blocks the player has not seen yet pop up.
        void DrawConversation()
        {
            if(script!=null){DrawScript();return;}
            int site=port.Talking,id=Host(site);
            var e=CityBook.Book.towns[Town].places[site].explore;
            port.Speaker=line==0?-1:line==3?TownWorld.JackVoice:id;
            port.Framing=line==0?TownWorld.Shot.Wide:line==3?TownWorld.Shot.Jack:TownWorld.Shot.Host;
            PlayClip(e.Voice(line==0?0:line==1?1:line==3?2+choice*2:3+choice*2));
            float was=OpenColumn();
            Narrate(e.scene);
            if(line!=0)Say(id,e.opening);
            if(line>=2)Say(TownWorld.JackVoice,choice==0?e.askA:e.askB);
            if(line==2){
                Say(id,choice==0?e.answerA:e.answerB);
                if(choice==0)Narrate("Map updated:  <color=yellow>"+Place(e.leadsTo)+"</color>");
            }
            if(line==1){
                // A second tap meant for Next must not land on a choice.
                ready=Time.unscaledTime+.65f;
                Choose(e.askA,"Follow lead",0);
                Choose(e.askB,"Ask more",1);
            }
            CloseColumn(was,line==1);
        }
        // A mission's lines: narration, whoever lives here, Jack.
        void DrawScript()
        {
            int id=Host(port.Talking);
            var now=script[beat].who;
            port.Speaker=now==Speaker.Narrator?-1:now==Speaker.Jack?TownWorld.JackVoice:id;
            port.Framing=now==Speaker.Narrator?TownWorld.Shot.Wide:now==Speaker.Jack?TownWorld.Shot.Jack:TownWorld.Shot.Host;
            PlayClip(script[beat].voice);
            float was=OpenColumn();
            for(int i=0;i<=beat;i++){
                var said=script[i];
                if(said.who==Speaker.Narrator)Narrate(said.text);else Say(said.who==Speaker.Jack?TownWorld.JackVoice:id,said.text);
            }
            CloseColumn(was,false);
        }
        void CloseColumn(float was,bool choosing)
        {
            next.gameObject.SetActive(!choosing);
            if(drawn>shown && !choosing)City.Host.PlayPopup();
            shown=drawn;
            // Newest line above Next, or the last choice above the edge.
            float height=column+(choosing?22:Foot-62);
            lines.sizeDelta=new Vector2(720,height);
            pages.content=lines;
            float goal=Mathf.Max(0,height-window);
            lines.anchoredPosition=new Vector2(360,Mathf.Min(was,goal));
            lines.DOAnchorPosY(goal,.3f).SetUpdate(true).SetLink(lines.gameObject);
        }
        float OpenColumn()
        {
            float was=lines?lines.anchoredPosition.y:scrolled;
            Clear(lines);
            lines=RectAt(pages.transform,"Column",0,0,720,10);
            lines.pivot=new Vector2(.5f,1);
            column=12;drawn=0;return was;
        }
        void Pop(RectTransform r)
        {
            if(drawn++<shown)return;
            r.localScale=Vector3.zero;
            r.DOScale(1,.3f).SetEase(Ease.OutBounce).SetDelay(.15f).SetUpdate(true).SetLink(r.gameObject);
        }
        void Narrate(string text)
        {
            float height=Measure(text,488,27.4f);
            var box=Art(lines,story.narration,360,column+(height+28)/2,533,height+28,1.75f);box.name="Narration";
            Script(box.transform,text,22,14,488,height+2,27.4f,story.medium,Pure,TextAlignmentOptions.TopLeft);
            column+=height+28+62;
            Pop(box.rectTransform);
        }
        void Say(int who,string text)
        {
            bool jack=who==TownWorld.JackVoice;
            float height=Measure(text,378,27.4f)+37;
            // The bubble stands on the shoulder line, the name plate hangs under it.
            float top=column+Mathf.Max(0,112-height),low=top+height;
            var block=RectAt(lines,Called(who),0,column,720,low+13-column);
            top-=column;low-=column;
            float face=jack?587.5f:139.5f;
            var tail=Art(block,story.tail,jack?526:200.5f,top+(jack?17:21),27,27);
            tail.color=C(Cream);tail.rectTransform.localRotation=Quaternion.Euler(0,0,jack?-90:90);
            var bubble=Art(block,story.speech,jack?306:416.5f,top+height/2,421,height,3.6f);bubble.color=C(Cream);
            Script(bubble.transform,text,22,18,378,height-35,27.4f,story.medium,Print,TextAlignmentOptions.TopLeft);
            var portrait=art.Portrait(who);
            float tall=108,wide=tall*portrait.width/portrait.height;
            var head=Picture(block,portrait,face-wide/2,low-15-tall,wide,tall);
            if(jack)head.rectTransform.localScale=new Vector3(-1,1,1);
            Art(block,story.nameplate,face,low-1,105.5f,29);
            Script(block,jack?"You":Called(who),face-50,low-14,100,25,18,story.medium,Pure,TextAlignmentOptions.Center,true);
            column+=low+13+67;
            Pop(block);
        }
        void Choose(string text,string name,int pick)
        {
            var bar=Art(lines,story.choice,360,column-26+37.5f,533,75,1.5f);
            Tap(bar.rectTransform,name,()=>{
                if(Time.unscaledTime<ready)return;
                City.Host.PlayButton();
                choice=pick;line=3;pin=pick==0?CityBook.Book.towns[Town].places[port.Talking].explore.leadsTo:-1;
                DrawConversation();
            });
            Script(bar.transform,text,16,0,500,73,32,story.medium,Pure,TextAlignmentOptions.Left,true);
            column+=89;
            Pop(bar.rectTransform);
        }
        float Measure(string text,float width,float size)
        {
            var probe=Script(lines,text,0,0,width,10,size,story.medium);
            float height=probe.GetPreferredValues(text,width,0).y;
            Clear(probe.transform);return height;
        }
        void PressNext()
        {
            if(Tween.IsRunning(fill))return;
            City.Host.PlayButton();
            int from=line;
            fill.DOFillAmount(1,.5f).SetUpdate(true).SetLink(fill.gameObject).OnComplete(()=>{
                fill.fillAmount=0;
                next.DOPunchScale(Vector3.one*.1f,.5f).SetUpdate(true).SetLink(next.gameObject);
                // Jack's line moves on by itself when his voice ends.
                if(port.Talking<0 || line!=from)return;
                if(script!=null){
                    if(beat>=script.Length-1)Finish();
                    else{beat++;DrawConversation();}
                    return;
                }
                if(line==2){Finish();return;}
                line=line==0?1:2;DrawConversation();
            });
        }
    }
}
