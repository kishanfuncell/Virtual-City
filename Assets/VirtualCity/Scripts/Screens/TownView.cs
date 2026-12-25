using System;
using UnityEngine;
using UnityEngine.UI;

namespace VirtualCity
{
    // The canvas Port Mercer is drawn on, and the parts its pages share.
    public sealed partial class TownView : MonoBehaviour
    {
        public static TownView Instance { get; private set; }
        TownArt art;
        Canvas canvas;
        RectTransform root, page;
        Rect safe;
        float h;
        static Sprite rounded;
        RectTransform backplate;
        const string Navy="10182b", Card="202d47", Muted="aabbd4", White="fff8ea", Gold="ffbf54", Mint="62edbd", Ink="131a2a", Edge="394a66";

        public static void OpenMissions()
        {
            if(Instance)return;
            var a=Resources.Load<TownArt>("VirtualCity/TownArt");
            if(!a||!CityBook.Book)throw new InvalidOperationException("Resources/VirtualCity is not complete: TownArt or CityBook is missing.");
            CityBook.Refresh();
            if(CityBook.All.Length==0)throw new InvalidOperationException("The City Book has no missions.");
            Keys.Ready();
            var go=new GameObject("Township",typeof(RectTransform),typeof(Canvas),typeof(GraphicRaycaster));
            var v=go.AddComponent<TownView>();
            Instance=v;
            v.art=a;
            v.canvas=go.GetComponent<Canvas>();
            v.canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            v.canvas.sortingOrder=28000;
            v.Layout();
        }
        // Straight into one mission. One that is in no list is played in the last town.
        public static void OpenMission(Mission m)
        {
            if(!m)return;
            if(!Instance)OpenMissions();
            if(m.Index<0)CityBook.Borrow(m);
            Instance.fresh=-1;Instance.StartJob(m.Index);
        }
        public void Close()
        {
            gameObject.SetActive(false);Instance=null;
            Destroy(gameObject);City.Left();
        }
        void OnDestroy(){if(port)port.ShutdownPort();if(Instance==this)Instance=null;}
        void Update()
        {
            if(Screen.safeArea!=safe) Layout();
            if(port||loading)return;
            Turn();
            if(Keys.Down(KeyCode.Escape))Close();
        }
        static Color C(string hex)
        {
            ColorUtility.TryParseHtmlString("#"+hex,out var color);
            return color;
        }
        static Sprite Round()
        {
            if(rounded)return rounded;
            var tex=new Texture2D(64,64,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color32[4096];
            for(int y=0;y<64;y++)for(int x=0;x<64;x++)
            {
                float r=new Vector2(x-31.5f,y-31.5f).magnitude;
                pixels[x+y*64]=new Color(1,1,1,Mathf.Clamp01(32-r));
            }
            tex.SetPixels32(pixels);tex.Apply(false,true);
            rounded=Sprite.Create(tex,new Rect(0,0,64,64),Vector2.one*.5f,100,0,SpriteMeshType.FullRect,new Vector4(31,31,31,31));
            return rounded;
        }
        // Coordinates in a 720-unit portrait canvas, origin at the top left.
        static RectTransform RectAt(Transform p,string name,float x,float y,float w,float height)
        {
            var r=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(p,false);r.anchorMin=r.anchorMax=new Vector2(0,1);
            r.sizeDelta=new Vector2(w,height);r.anchoredPosition=new Vector2(x+w/2,-y-height/2);
            return r;
        }
        static RectTransform Box(Transform p,float x,float y,float w,float height,string color,float radius=0)
        {
            var r=RectAt(p,"Panel",x,y,w,height);
            var img=r.gameObject.AddComponent<Image>();img.color=C(color);img.raycastTarget=false;
            if(radius>0){img.sprite=Round();img.type=Image.Type.Sliced;img.pixelsPerUnitMultiplier=31/radius;}
            return r;
        }
        Text Label(Transform p,string text,float x,float y,float w,float ht,int size,string col=White,TextAnchor align=TextAnchor.MiddleCenter)
        {
            var t=RectAt(p,"Label",x,y,w,ht).gameObject.AddComponent<Text>();
            t.font=art.type;t.text=text;t.fontSize=size;t.color=C(col);t.alignment=align;
            t.raycastTarget=false;t.resizeTextForBestFit=true;t.resizeTextMinSize=14;t.resizeTextMaxSize=size;
            return t;
        }
        static RawImage Picture(Transform p,Texture tex,float x,float y,float w,float ht)
        {
            var img=RectAt(p,"Art",x,y,w,ht).gameObject.AddComponent<RawImage>();
            img.texture=tex;img.raycastTarget=false;return img;
        }
        static void Tap(RectTransform r,string name,Action action)
        {
            r.name=name;var img=r.GetComponent<Graphic>();img.raycastTarget=true;
            var btn=r.gameObject.AddComponent<Button>();btn.targetGraphic=img;
            btn.navigation=new Navigation{mode=Navigation.Mode.None};
            btn.onClick.AddListener(()=>action());
        }
        RectTransform Btn(Transform p,string title,float x,float y,float w,float ht,Action action,string color=Gold,string fg=Ink)
        {
            Box(p,x,y+5,w,ht,"080f20",16);
            var r=Box(p,x,y,w,ht,color,16);
            Tap(r,title,action);
            Label(r,title,7,-1,w-14,ht,30,fg);return r;
        }
        void Face(Transform p,int c,float x,float y,float diameter)
        {
            int place=0;while(place<TownLedger.Count&&TownLedger.Host(place)!=c)place++;
            var ring=Box(p,x,y,diameter,diameter,place<TownLedger.Count?SiteColors[TownLedger.Trade(place)]:Gold,diameter/2);
            float size=diameter-6;
            var disk=Box(ring,3,3,size,size,Card,size/2);
            disk.gameObject.AddComponent<Mask>().showMaskGraphic=true;
            Picture(disk,art.Portrait(c),-size*.08f,0,size*1.16f,size*1.335f);
        }
        // The whole screen, notch and side margins included, measured from the corner of the safe area.
        Rect Full{get{
            float s=canvas.scaleFactor;
            return new Rect(360-safe.center.x/s,h/2-(Screen.height-safe.center.y)/s,Screen.width/s,Screen.height/s);
        }}
        void Bleed(bool on)=>root.GetComponent<RectMask2D>().enabled=!on;
        void Layout()
        {
            safe=Screen.safeArea;
            if(root)Clear(root);
            var parent=(RectTransform)transform;
            Clear(backplate);
            var bg=backplate=Box(parent,0,0,0,0,"0d1426");
            bg.anchorMin=Vector2.zero;bg.anchorMax=Vector2.one;bg.offsetMin=bg.offsetMax=Vector2.zero;
            bg.GetComponent<Image>().raycastTarget=true;
            float scale=Mathf.Max(.1f,Mathf.Min(safe.width/720f,safe.height/1170f));
            canvas.scaleFactor=scale;h=Mathf.Min(1700,safe.height/scale);
            root=RectAt(parent,"Safe area",safe.center.x/scale-360,(Screen.height-safe.center.y)/scale-h/2,720,h);
            root.gameObject.AddComponent<RectMask2D>();

            if(veil)veil.SetAsLastSibling();
            if(port)DrawExplore();else if(!loading)DrawMissions();
        }
        static void Clear(Transform t){if(t){t.gameObject.SetActive(false);Destroy(t.gameObject);}}
    }
}
