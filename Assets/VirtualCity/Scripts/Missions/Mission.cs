using System;
using UnityEngine;

namespace VirtualCity
{
    /// <summary>What Jack has to do in one step. The names are what the Inspector shows. Append only: the number is saved.</summary>
    public enum StepKind
    {
        [InspectorName("Talk to somebody")] Meet,
        [InspectorName("Take a car")] TakeCar,
        [InspectorName("Drive to a place")] DriveTo,
        [InspectorName("Collect things")] Collect,
        [InspectorName("Race through lights")] Race,
        [InspectorName("Deliver to addresses")] Deliver,
        [InspectorName("Follow a car")] Follow,
        [InspectorName("Taxi: pick up a guest")] PickUp,
        [InspectorName("Taxi: drive the guest")] DriveGuest,
        [InspectorName("Take photos on foot")] Photo
    }
    /// <summary>The cars of the city, in the order of TownWorld.Fleetlist.</summary>
    public enum CarBody
    {
        Any = -1, Sedan, Taxi, Hatchback, [InspectorName("Muscle car")] Muscle, Cabriolet,
        [InspectorName("Off-roader")] OffRoader, Pickup, [InspectorName("Delivery van")] Van, [InspectorName("Mercer GT")] MercerGT
    }
    public enum Speaker { Narrator, Jack, [InspectorName("Host of the building")] Host, Passenger }

    /// <summary>A sentence and the recording that goes with it. Without a recording it is shown long enough to read.</summary>
    [Serializable]
    public class Spoken
    {
        [TextArea(1, 3)] public string text = "";
        public AudioClip voice;
        public bool Empty => string.IsNullOrWhiteSpace(text);
    }
    [Serializable]
    public sealed class Line : Spoken { public Speaker who; }

    [Serializable]
    public sealed class Step
    {
        public StepKind kind;
        [Tooltip("What the card at the top of the screen says.")] public string goal = "";
        [Tooltip("The building to go into. Its host is who talks.")] [CityPlace] public int place;
        [Tooltip("Which car it has to be.")] public CarBody car = CarBody.Any;
        [Tooltip("Places in the street, in metres from the middle of the city. Set them on the map.")] public Vector2[] points = Array.Empty<Vector2>();
        [Tooltip("Seconds until it is lost. 0: no limit. For Follow: how long to stay behind the car.")] [Min(0)] public float time;
        [Tooltip("The load breaks when the car hits something.")] public bool fragile;
        [Tooltip("Who gets into the taxi.")] [CityPerson] public int guest;
        [Tooltip("What the card calls the guest.")] public string guestName = "";
        [Tooltip("The conversation, one line after the other.")] public Line[] talk = Array.Empty<Line>();
        [Tooltip("What the giver of the mission says on the phone when this step begins.")] public Spoken call = new();
        [Tooltip("What the guest says on getting out.")] public Spoken goodbye = new();
        [Tooltip("Short note when the step is done. Empty: a fitting one is used.")] public string doneNote = "";
        [Tooltip("Why it was lost when the time runs out. Empty: a fitting one is used.")] public string failNote = "";
        public bool Needs(StepKind a, StepKind b) => kind == a || kind == b;
        internal string Done(string otherwise) => string.IsNullOrWhiteSpace(doneNote) ? otherwise : doneNote;
        internal string Failed(string otherwise) => string.IsNullOrWhiteSpace(failNote) ? otherwise : failNote;
    }

    /// <summary>
    /// One mission, edited in the Inspector. Create one with Assets / Create / Virtual City / Mission or
    /// from a template in the City Book, and put it into the list of a town there.
    /// </summary>
    [CreateAssetMenu(menuName = "Virtual City/Mission", fileName = "New mission")]
    public sealed class Mission : ScriptableObject
    {
        [Tooltip("Shown on the map and above the goal.")] public string title = "New mission";
        [Tooltip("One or two sentences for the mission card.")] [TextArea(2, 3)] public string brief = "";
        [Tooltip("The building the mission starts from. Its host gives it, and makes the phone calls.")] [CityPlace] public int host;
        [Tooltip("Coins for winning it the first time.")] [Min(0)] public int reward = 20;
        [Tooltip("1 easy, 2 medium, 3 hard. Only shown, it changes nothing in the game.")] [Range(1, 3)] public int difficulty = 1;
        [Tooltip("Picture of the loading screen, upright.")] public Texture2D poster;
        [Tooltip("Only for missions beyond the plots drawn on the map picture: where the sign stands, from the top left corner of a 720 x 1181 picture. 0, 0: chosen for you.")]
        public Vector2 spotOnMap;
        public Step[] steps = Array.Empty<Step>();

        // Progress is saved under this name. It is the asset's GUID, so a mission can be renamed or moved in the list.
        [SerializeField, HideInInspector] string saveName = "";
        public string SaveName => "VirtualCity.Mission." + (saveName == "" ? name : saveName);
        /// <summary>Best result, 1 to 3. 0: not won yet.</summary>
        public int StarsWon => Mathf.Clamp(City.Host.Load(SaveName, 0), 0, 3);
        public bool Done => StarsWon > 0;
        internal void Rate(int stars) { if (stars > StarsWon) City.Host.Save(SaveName, stars); }
        internal void Forget() => City.Host.Save(SaveName, 0);

        internal int Index => Array.IndexOf(CityBook.All, this);
        // Its town: -1 when it is not in the book, as when it is only tried out.
        internal int Town => Index < 0 ? -1 : CityBook.TownOf(Index);
        internal int Host => TownLedger.Host(host, Mathf.Max(0, Town));
        internal string HostName => TownLedger.Called(Host, Mathf.Max(0, Town));
        internal string Place => TownLedger.Place(host, Mathf.Max(0, Town));
#if UNITY_EDITOR
        void OnValidate()
        {
            CityBook.Refresh();
            if (!UnityEditor.AssetDatabase.TryGetGUIDAndLocalFileIdentifier(this, out string guid, out long _) || guid == saveName) return;
            saveName = guid; UnityEditor.EditorUtility.SetDirty(this);
        }
#endif
    }

    /// <summary>Shows a number as the name of one of the six buildings.</summary>
    public sealed class CityPlaceAttribute : PropertyAttribute { }
    /// <summary>Shows a number as the name of one of the city's people.</summary>
    public sealed class CityPersonAttribute : PropertyAttribute { }
}
