using TMPro;
using UnityEngine;
namespace VirtualCity
{
    // The art of the campaign's story screen: GAME_CANVAS and TextDialogue_main.
    public sealed class StoryLook : ScriptableObject
    {
        public Sprite header,statPanel,healthBar,health,reputation,power;
        public Sprite narration,line,speech,tail,nameplate,choice;
        public Sprite nextBack,nextFill,nextFace;
        public Sprite voiceTab,voiceOn,voiceOff;
        public TMP_FontAsset medium,bold,next;
    }
}
