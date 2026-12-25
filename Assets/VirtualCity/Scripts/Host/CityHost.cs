using System;
using UnityEngine;

namespace VirtualCity
{
    /// <summary>
    /// Everything the city asks of the game around it: money, sound switches, saving, and the
    /// numbers above a conversation. The version here keeps it all in PlayerPrefs, so the city runs
    /// on its own. In another game: derive from it, override what that game has, and hand it over
    /// once at start-up with <c>City.Host = new MyHost();</c>. See Demo/ExampleHost.cs.
    /// </summary>
    public class CityHost
    {
        // ---- money
        public virtual int Coins => PlayerPrefs.GetInt("VirtualCity.Coins", 0);
        /// <summary>A mission was paid. <paramref name="reason"/> is the mission's save name.</summary>
        public virtual void AddCoins(int amount, string reason)
        {
            PlayerPrefs.SetInt("VirtualCity.Coins", Mathf.Max(0, Coins + amount));
            PlayerPrefs.Save();
        }

        // ---- sound
        public virtual bool EffectsOn => true;
        /// <summary>The switch beside a conversation turns this.</summary>
        public virtual bool VoiceOn
        {
            get => PlayerPrefs.GetInt("VirtualCity.VoiceOn", 1) == 1;
            set { PlayerPrefs.SetInt("VirtualCity.VoiceOn", value ? 1 : 0); PlayerPrefs.Save(); }
        }
        public virtual void PlayButton() => City.Sound("click");
        public virtual void PlayPopup() => City.Sound("popup");

        // ---- saving: one whole number per name
        public virtual int Load(string key, int otherwise) => PlayerPrefs.GetInt(key, otherwise);
        public virtual void Save(string key, int value) { PlayerPrefs.SetInt(key, value); PlayerPrefs.Save(); }

        // ---- the three numbers above a conversation
        public virtual int Health => 100;
        public virtual int Reputation => City.StarsWon;
        public virtual int Power => City.MissionsWon;

        // ---- who plays: true for the second Jack
        public virtual bool SecondJack => false;
    }

    /// <summary>The door to the city. This is all another game has to call.</summary>
    public static class City
    {
        static CityHost host;
        public static CityHost Host { get => host ??= new CityHost(); set => host = value; }

        public static event Action<Mission> MissionStarted;
        /// <summary>Mission, won or lost, stars of this run (0 when lost), coins paid.</summary>
        public static event Action<Mission, bool, int, int> MissionEnded;
        public static event Action Closed;

        public static bool IsOpen => TownView.Instance;
        /// <summary>Opens the mission map.</summary>
        public static void Open() => TownView.OpenMissions();
        /// <summary>Goes straight into one mission, whether or not it is unlocked.</summary>
        public static void Open(Mission mission) => TownView.OpenMission(mission);
        public static void Close() { if (TownView.Instance) TownView.Instance.Close(); }

        public static int MissionsWon { get { int n = 0; foreach (var m in CityBook.All) if (m.Done) n++; return n; } }
        public static int StarsWon { get { int n = 0; foreach (var m in CityBook.All) n += m.StarsWon; return n; } }
        /// <summary>Forgets all won missions and the coins of the built-in wallet.</summary>
        public static void ForgetProgress()
        {
            foreach (var m in CityBook.All) m.Forget();
            PlayerPrefs.DeleteKey("VirtualCity.Coins");
            PlayerPrefs.Save();
        }

        internal static void Started(Mission m) => MissionStarted?.Invoke(m);
        internal static void Ended(Mission m, bool won, int stars, int coins) => MissionEnded?.Invoke(m, won, stars, coins);
        internal static void Left() => Closed?.Invoke();

        static AudioSource speaker;
        internal static void Sound(string clip)
        {
            if (!Host.EffectsOn) return;
            if (!speaker)
            {
                speaker = new GameObject("Virtual City sounds").AddComponent<AudioSource>();
                speaker.playOnAwake = false;
                UnityEngine.Object.DontDestroyOnLoad(speaker.gameObject);
            }
            speaker.PlayOneShot(Resources.Load<AudioClip>("VirtualCity/Street/" + clip), .7f);
        }
        // Statics survive when the editor enters Play Mode without a domain reload.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Fresh() { host = null; MissionStarted = null; MissionEnded = null; Closed = null; TownLedger.Town = 0; }
    }
}
