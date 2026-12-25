using UnityEngine;
using UnityEngine.UI;

namespace VirtualCity.Demo
{
    /// <summary>A stand-in for the home screen of your game: one button that opens the city.</summary>
    public sealed class DemoHome : MonoBehaviour
    {
        [SerializeField] Text coins, progress;
        [SerializeField] GameObject screen;
        readonly ExampleHost.Wallet wallet = new();

        void Awake()
        {
            Application.targetFrameRate = 60;
            City.Host = new ExampleHost(wallet);
            City.Closed += Show;
            City.MissionStarted += Started;
            City.MissionEnded += Ended;
        }
        void OnDestroy() { City.Closed -= Show; City.MissionStarted -= Started; City.MissionEnded -= Ended; }
        void Start() { if (!City.IsOpen) Show(); }
        void Show()
        {
            screen.SetActive(true);
            coins.text = City.Host.Coins.ToString("N0");
            progress.text = City.MissionsWon + " of " + CityBook.All.Length + " missions  •  " + City.StarsWon + " stars";
        }
        /// <summary>The Play button calls this.</summary>
        public void OpenCity()
        {
            City.Open();
            screen.SetActive(false);    // the city covers the screen, so nothing behind it has to be drawn
        }
        // Good places for analytics, daily tasks and achievements.
        static void Started(Mission m) => Debug.Log("Started: " + m.title);
        static void Ended(Mission m, bool won, int stars, int paid) => Debug.Log((won ? "Won: " : "Lost: ") + m.title + ", " + stars + " stars, " + paid + " coins");
    }
}
