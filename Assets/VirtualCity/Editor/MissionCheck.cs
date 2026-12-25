using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace VirtualCity
{
    /// <summary>Finds what would stop a mission from working, before anybody has to play it. Runs in the Inspector and before every build.</summary>
    public static class MissionCheck
    {
        public readonly struct Note
        {
            public readonly bool error; public readonly int step; public readonly string text;
            public Note(bool error, int step, string text) { this.error = error; this.step = step; this.text = text; }
            public override string ToString() => (step < 0 ? "" : "Step " + (step + 1) + ": ") + text;
        }
        // Streets run every 28 metres, from -70 to 70, both ways.
        internal const float Edge = 74, Lane = 4.6f;
        internal static float Street(float v) => Mathf.Clamp(Mathf.Round((v + 14) / 28) * 28 - 14, -70, 70);
        /// <summary>How far a place is from the middle of the nearest street.</summary>
        internal static float FromStreet(Vector2 p) => Mathf.Min(Mathf.Abs(p.x - Street(p.x)), Mathf.Abs(p.y - Street(p.y)));
        internal static bool InCar(StepKind k) => k is StepKind.DriveTo or StepKind.Race or StepKind.Deliver or StepKind.PickUp or StepKind.DriveGuest;
        internal static bool HasPoints(StepKind k) => InCar(k) || k is StepKind.Collect or StepKind.Photo;
        internal static bool OnePoint(StepKind k) => k is StepKind.PickUp or StepKind.DriveGuest;
        /// <summary>A click on the map lands where the step can be done: for cars on the road, else on the map.</summary>
        internal static Vector2 Fit(StepKind kind, Vector2 p)
        {
            p.x = Mathf.Clamp(p.x, -Edge, Edge); p.y = Mathf.Clamp(p.y, -Edge, Edge);
            if (InCar(kind) && FromStreet(p) > Lane)
            {
                float dx = p.x - Street(p.x), dy = p.y - Street(p.y);
                if (Mathf.Abs(dx) < Mathf.Abs(dy)) p.x -= dx - Mathf.Sign(dx) * 2.6f; else p.y -= dy - Mathf.Sign(dy) * 2.6f;
            }
            return new Vector2(Mathf.Round(p.x * 10) / 10, Mathf.Round(p.y * 10) / 10);
        }

        public static List<Note> Of(Mission m)
        {
            var notes = new List<Note>(); int at = -1;
            void Bad(string s) => notes.Add(new Note(true, at, s));
            void Hint(string s) => notes.Add(new Note(false, at, s));
            if (string.IsNullOrWhiteSpace(m.title)) Bad("The mission needs a title.");
            if (string.IsNullOrWhiteSpace(m.brief)) Hint("The brief is empty. It is what the player reads before starting.");
            if (!m.poster) Hint("No poster: the loading screen stays dark.");
            if (m.Index < 0) Hint("Not in the City Book yet, so players cannot reach it.");
            if (m.steps.Length == 0) Bad("The mission has no steps.");
            int town = Mathf.Max(0, m.Town); bool car = false;
            for (at = 0; at < m.steps.Length; at++)
            {
                var s = m.steps[at];
                if (string.IsNullOrWhiteSpace(s.goal)) Hint("The goal is empty: the player is not told what to do.");
                if (HasPoints(s.kind))
                {
                    if (s.points.Length == 0) Bad("No place on the map yet.");
                    if (OnePoint(s.kind) && s.points.Length > 1) Hint("Only the first place counts here.");
                    foreach (var p in s.points)
                    {
                        if (Mathf.Abs(p.x) > Edge || Mathf.Abs(p.y) > Edge) Bad($"The place {p.x:0.#}, {p.y:0.#} is outside the town.");
                        else if (InCar(s.kind) && FromStreet(p) > Lane + .1f) Bad($"The place {p.x:0.#}, {p.y:0.#} is not on a street.");
                        else if (!InCar(s.kind) && FromStreet(p) > 10.5f) Hint($"The place {p.x:0.#}, {p.y:0.#} is far from any street. Walk there once to see that no wall is in the way.");
                    }
                }
                switch (s.kind)
                {
                    case StepKind.Meet:
                        if (s.talk.Length == 0) Bad("A talk needs at least one line.");
                        if (s.talk.Any(l => l.who == Speaker.Passenger)) Bad("There is no passenger in a building. Pick the host.");
                        break;
                    case StepKind.TakeCar: car = true; break;
                    case StepKind.Follow:
                        if (s.time <= 0) Bad("Set the seconds to stay behind the car.");
                        if (!car) Bad("Jack needs a car first. Put a step \"Take a car\" before this one.");
                        break;
                    case StepKind.PickUp:
                        if (!car) Bad("Jack needs a car first. Put a step \"Take a car\" before this one.");
                        if (at + 1 >= m.steps.Length || m.steps[at + 1].kind != StepKind.DriveGuest) Bad("The next step has to be \"Taxi: drive the guest\".");
                        else if (m.steps[at + 1].guest != s.guest) Bad("The next step drives somebody else.");
                        break;
                    case StepKind.DriveGuest:
                        if (at == 0 || m.steps[at - 1].kind != StepKind.PickUp) Bad("The step before has to be \"Taxi: pick up a guest\".");
                        break;
                    case StepKind.Race: case StepKind.DriveTo: case StepKind.Deliver:
                        if (!car) Hint("There is no \"Take a car\" before this step, so the player may walk all the way.");
                        break;
                }
                if (s.kind is StepKind.PickUp or StepKind.DriveGuest)
                {
                    if (s.guest == TownWorld.JackVoice) Bad("Jack cannot be his own guest.");
                    for (int i = 0; i < TownLedger.Count; i++) if (TownLedger.Host(i, town) == s.guest) Hint(TownLedger.Names[s.guest] + " also stands in " + TownLedger.Place(i, town) + ".");
                    if (string.IsNullOrWhiteSpace(s.guestName)) Bad("The guest needs a name for the card.");
                    if (s.talk.Any(l => l.who is Speaker.Host or Speaker.Narrator)) Bad("In the car only Jack and the passenger speak.");
                }
                foreach (var l in s.talk)
                {
                    if (l.Empty) Bad("One line of the talk is empty.");
                    if (l.voice && l.voice.loadType != AudioClipLoadType.DecompressOnLoad) Hint($"\"{l.voice.name}\": set Load Type to Decompress On Load, or the mouth will not move.");
                }
            }
            return notes;
        }
        public static List<string> OfBook(CityBook book)
        {
            var bad = new List<string>();
            if (book.towns.Length == 0) bad.Add("There is no town.");
            if (book.towns.Length > CityBook.MostTowns) bad.Add($"There are maps for {CityBook.MostTowns} towns. The others are left out.");
            var seen = new HashSet<Mission>();
            foreach (var t in book.towns)
            {
                if (t.places.Length != TownLedger.Count) { bad.Add($"{t.name} needs exactly {TownLedger.Count} places."); continue; }
                if (t.places.Select(p => p.host).Distinct().Count() < t.places.Length) bad.Add($"{t.name}: one person is the host of two places.");
                if (t.missions.Length == 0) bad.Add($"{t.name} has no missions.");
                foreach (var m in t.missions)
                {
                    if (!m) bad.Add($"{t.name}: there is an empty line in the mission list.");
                    else if (!seen.Add(m)) bad.Add($"\"{m.title}\" is in the book twice. Only the first one counts.");
                }
            }
            return bad;
        }
        [MenuItem("Virtual City/Check all missions", priority = 20)]
        public static void All()
        {
            int errors = 0, hints = 0; CityBook.Refresh();
            foreach (var s in OfBook(CityBook.Book)) { errors++; Debug.LogError("City Book: " + s, CityBook.Book); }
            foreach (var m in CityBook.All)
                foreach (var n in Of(m)) { if (n.error) { errors++; Debug.LogError(m.title + ": " + n, m); } else { hints++; Debug.LogWarning(m.title + ": " + n, m); } }
            Debug.Log($"Virtual City: {CityBook.All.Length} missions checked, {errors} errors, {hints} hints.");
        }
        sealed class BeforeBuild : IPreprocessBuildWithReport
        {
            public int callbackOrder => 0;
            public void OnPreprocessBuild(BuildReport report)
            {
                if (!CityBook.Book) return;
                CityBook.Refresh();
                var bad = OfBook(CityBook.Book); bad.AddRange(from m in CityBook.All from n in Of(m) where n.error select m.title + ": " + n);
                if (bad.Count > 0) throw new BuildFailedException("Virtual City: " + string.Join("\n", bad));
                AssetDatabase.SaveAssets();
            }
        }
    }
}
