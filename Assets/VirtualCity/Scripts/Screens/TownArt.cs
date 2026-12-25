using UnityEngine;

namespace VirtualCity
{
    public sealed class TownArt : ScriptableObject
    {
        public Texture2D[] portraits;
        public Texture2D coin, alternateJack;
        public Texture2D Portrait(int c)
        {
            if(TownLedger.Names[c]=="Jack" && alternateJack &&
                City.Host.SecondJack)
                return alternateJack;
            return portraits[c];
        }
        public Font type;
        // The game's own panels, buttons and signs, for the mission screens.
        public Sprite back,tile,panel,well,goldBar,orangeBar,green,yellow,lockSign,tick,star,starOff,glow,plate,pill;
    }
}
