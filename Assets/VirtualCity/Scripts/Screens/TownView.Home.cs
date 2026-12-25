using UnityEngine;
using UnityEngine.UI;

namespace VirtualCity
{
    public sealed partial class TownView
    {
        public const string MissionTile = "VirtualCityButton";
        // A button for the home screen of the game around it: 124 x 132, straight to the mission map.
        public static RectTransform MountMissions(Transform home)
        {
            var a=Resources.Load<TownArt>("VirtualCity/TownArt");
            if(!a)return null;
            var r=RectAt(home,"Missions",0,0,124,132);
            r.anchorMin=r.anchorMax=new Vector2(1,1);
            var hold=Skin(r,a.tile,0,0,124,132,.9f);hold.GetComponent<Image>().raycastTarget=true;
            var top=Box(hold,7,7,110,84,White);
            top.gameObject.AddComponent<Mask>().showMaskGraphic=false;
            var map=Picture(top,Resources.Load<Texture2D>("VirtualCity/MissionMap0"),0,0,110,84);map.uvRect=new Rect(.30f,.42f,.42f,.42f*84/110*720/1181f);
            Skin(top,a.star,33,18,46,46);
            var label=RectAt(hold,"Missions label",4,91,116,34).gameObject.AddComponent<Text>();
            label.font=a.type;label.fontSize=25;label.alignment=TextAnchor.MiddleCenter;label.text="Missions";
            label.color=C(White);label.raycastTarget=false;
            r.gameObject.AddComponent<Image>().color=Color.clear;
            Tap(r,MissionTile,OpenMissions);
            return r;
        }
    }
}
