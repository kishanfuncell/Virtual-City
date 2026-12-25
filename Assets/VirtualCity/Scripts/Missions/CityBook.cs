using System;
using System.Collections.Generic;
using UnityEngine;

namespace VirtualCity
{
    public enum CityTrade { Club, Market, Theatre, Garage, Bar, Press }

    /// <summary>One of the six buildings of a town that can be entered.</summary>
    [Serializable]
    public sealed class CityPlace
    {
        public string name = "";
        [Tooltip("Who stands inside.")] [CityPerson] public int host;
        [Tooltip("What people call the host in this town. Empty: the usual name.")] public string hostName = "";
        [Tooltip("Room, shop front, colour and icon.")] public CityTrade trade;
        public Encounter explore = new();
    }
    /// <summary>What a host has to say when Jack just walks around: one opening, two answers to pick from.</summary>
    [Serializable]
    public sealed class Encounter
    {
        [TextArea(1, 3)] public string scene = "", opening = "", askA = "", answerA = "", askB = "", answerB = "";
        [Tooltip("The first answer marks this building on the map.")] [CityPlace] public int leadsTo;
        [Tooltip("Six recordings in the order above. Leave empty for none.")] public AudioClip[] voices = Array.Empty<AudioClip>();
        internal AudioClip Voice(int take) => voices != null && take < voices.Length ? voices[take] : null;
    }
    [Serializable]
    public sealed class CityTown
    {
        public string name = "";
        [Tooltip("In the order they open.")] public Mission[] missions = Array.Empty<Mission>();
        [Tooltip("Always six, in the order of the doors in the street.")] public CityPlace[] places = Array.Empty<CityPlace>();
    }

    /// <summary>
    /// The contents of the city: its towns, who lives where, and the missions in the order they open.
    /// There is one, at Resources/VirtualCity/CityBook. A town opens when the one before it is finished.
    /// </summary>
    public sealed class CityBook : ScriptableObject
    {
        [Tooltip("Coins for playing a mission a second time.")] [Min(0)] public int replayReward = 5;
        public CityTown[] towns = Array.Empty<CityTown>();

        /// <summary>There is a map and a street plan for this many towns.</summary>
        public const int MostTowns = 2;
        static CityBook book;
        static Mission[] all;
        static (string name, int first, int count)[] spans;
        public static CityBook Book => book ? book : book = Resources.Load<CityBook>("VirtualCity/CityBook");
        public static Mission[] All { get { if (all == null) Read(); return all; } }
        internal static (string name, int first, int count)[] Towns { get { if (spans == null) Read(); return spans; } }
        /// <summary>Call this after changing the lists from code.</summary>
        public static void Refresh() { all = null; spans = null; }
        static void Read()
        {
            var list = new List<Mission>(); var rows = new List<(string, int, int)>();
            for (int t = 0; t < Book.towns.Length && t < MostTowns; t++)
            {
                int first = list.Count;
                foreach (var m in Book.towns[t].missions) if (m && !list.Contains(m)) list.Add(m);
                rows.Add((Book.towns[t].name, first, list.Count - first));
            }
            all = list.ToArray(); spans = rows.ToArray();
        }
        // A mission that is in no list, as while somebody is still working on it: at the end, until the next Refresh.
        internal static void Borrow(Mission m)
        {
            if (all == null) Read();
            Array.Resize(ref all, all.Length + 1); all[all.Length - 1] = m;
            var last = spans[spans.Length - 1]; spans[spans.Length - 1] = (last.name, last.first, last.count + 1);
        }
        internal static int TownOf(int i) { int t = Towns.Length - 1; while (t > 0 && i < Towns[t].first) t--; return t; }
        internal static bool Done(int i) => All[i].Done;
        internal static int Total(int town) { int n = 0; for (int k = 0; k < Towns[town].count; k++) if (Done(Towns[town].first + k)) n++; return n; }
        // Pays once in full, a little after that.
        internal static int Pay(Mission m, int stars)
        {
            int sum = m.Done ? Book.replayReward : m.reward;
            m.Rate(stars);
            if (sum > 0) City.Host.AddCoins(sum, m.name);
            return sum;
        }
#if UNITY_EDITOR
        void OnValidate() => Refresh();
#endif
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Fresh() { book = null; Refresh(); }
    }
}
