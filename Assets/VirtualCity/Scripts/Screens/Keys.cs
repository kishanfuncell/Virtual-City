using UnityEngine;
using UnityEngine.EventSystems;

namespace VirtualCity
{
    // The keyboard for trying things out in the editor, and the back button of Android. Everything in
    // the game itself is done by touch. A game that has only the new Input System has no keys here.
    static class Keys
    {
#if ENABLE_LEGACY_INPUT_MANAGER
        internal static bool Down(KeyCode k)=>Input.GetKeyDown(k);
        internal static bool Held(KeyCode k)=>Input.GetKey(k);
#else
        internal static bool Down(KeyCode k)=>false;
        internal static bool Held(KeyCode k)=>false;
#endif
        // Touches need an Event System. The scene around the city usually has one.
        internal static void Ready()
        {
            if(EventSystem.current||Object.FindAnyObjectByType<EventSystem>())return;
#if ENABLE_LEGACY_INPUT_MANAGER
            new GameObject("Event System",typeof(EventSystem),typeof(StandaloneInputModule));
#else
            Debug.LogError("Virtual City: this scene needs an Event System with the input module of your game.");
#endif
        }
    }
}
