using UnityEngine;

namespace VirtualCity
{
    // One of the city's people. The files Role00 to Role39 go by the order of TownLedger.Names, and
    // each is only loaded when its person is needed.
    public sealed class TownActor : ScriptableObject
    {
        [Tooltip("A figure with the city's skeleton: no scripts, no colliders, materials with VirtualCity/StoryLight.")] public GameObject actor;
        [Tooltip("Jack only: used when CityHost.SecondJack is true.")] public GameObject second;
        public AnimationClip idle, walk;
        public static string Key(int index) => "VirtualCity/Cast/Role"+index.ToString("D2");
    }
}
