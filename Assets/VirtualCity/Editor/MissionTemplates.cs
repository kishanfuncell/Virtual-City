using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace VirtualCity
{
    /// <summary>A playable mission of every type, to be changed into the one that is wanted.</summary>
    public static class MissionTemplates
    {
        static Vector2 P(float x, float y) => new(x, y);
        static Line Say(Speaker who, string text) => new() { who = who, text = text };
        static Step Talk(string goal, params Line[] talk) => new() { kind = StepKind.Meet, goal = goal, talk = talk };
        static Step Start => Talk("Go inside and find out what is wrong", Say(Speaker.Narrator, "Somebody is waiting for Jack."), Say(Speaker.Host, "Tell the player what happened, and what you need."), Say(Speaker.Jack, "I'll take care of it."));
        static Step End => Talk("Go back and tell the news", Say(Speaker.Narrator, "Jack is back."), Say(Speaker.Host, "Say thank you, and how it all ends."));
        static Step Car(CarBody body = CarBody.Any) => new() { kind = StepKind.TakeCar, car = body, goal = body == CarBody.Any ? "Take a car from the street" : "Find a " + TownWorld.BodyName((int)body) + " and take it" };

        public static readonly (string name, Func<Step[]> steps)[] All = {
            ("Talk only", () => new[] { Start, End }),
            ("Collect things", () => new[] { Start, new Step { kind = StepKind.Collect, time = 170, goal = "Collect the boxes", points = new[] { P(36.2f, -21.8f), P(5, -34.2f), P(-19.8f, -22), P(48.4f, 21.8f) } }, End }),
            ("Race through lights", () => new[] { Start, Car(), new Step { kind = StepKind.Race, time = 130, goal = "Drive through every light in time", points = new[] { P(42, -14), P(70, -42), P(42, -70), P(0, -70), P(-42, -42), P(-14, 0) } }, End }),
            ("Bring a car", () => new[] { Start, Car(CarBody.MercerGT), new Step { kind = StepKind.DriveTo, time = 130, goal = "Bring the car to the garage", points = new[] { P(0, 11.4f) } }, End }),
            ("Deliver to addresses", () => new[] { Start, Car(CarBody.Van), new Step { kind = StepKind.Deliver, time = 210, goal = "Stop at each address", points = new[] { P(16.5f, -60), P(67.4f, -28), P(30, 67.4f) } }, End }),
            ("Deliver without a bump", () => new[] { Start, Car(CarBody.Van), new Step { kind = StepKind.Deliver, fragile = true, time = 230, goal = "Deliver the glass without a crash", points = new[] { P(-28, -67.4f), P(67.4f, -28) } }, End }),
            ("Follow a car", () => new[] { Start, Car(), new Step { kind = StepKind.Follow, car = CarBody.Van, time = 60, goal = "Follow the van, not too close" }, End }),
            ("Taxi", () => new[] { Start, Car(CarBody.Taxi),
                new Step { kind = StepKind.PickUp, guest = 20, guestName = "Doctor", goal = "Pick up the Doctor at the diner", points = new[] { P(1, -67.1f) }, talk = new[] { Say(Speaker.Passenger, "To the club, please. Quick!") } },
                new Step { kind = StepKind.DriveGuest, guest = 20, guestName = "Doctor", time = 80, goal = "Drive the Doctor to the club", points = new[] { P(.6f, -11.1f) }, talk = new[] { Say(Speaker.Jack, "Long day?"), Say(Speaker.Passenger, "The longest.") }, goodbye = new Spoken { text = "Keep the change." } }, End }),
            ("Photos on foot", () => new[] { Start, new Step { kind = StepKind.Photo, time = 240, goal = "Walk into each ring and take a photo", points = new[] { P(.4f, -64), P(33, -32.2f), P(47.8f, 28.8f) } }, End }),
        };
        /// <summary>Makes the asset beside the other missions and puts it at the end of the town's list.</summary>
        public static Mission Create(int template, CityBook book, int town)
        {
            var m = ScriptableObject.CreateInstance<Mission>();
            m.title = All[template].name; m.brief = "What is it about? One or two sentences."; m.steps = All[template].steps();
            foreach (var s in m.steps) s.place = m.host;
            string first = book.towns.SelectMany(t => t.missions).Where(x => x).Select(AssetDatabase.GetAssetPath).FirstOrDefault();
            string folder = first != null ? Path.GetDirectoryName(first).Replace('\\', '/') : "Assets";
            AssetDatabase.CreateAsset(m, AssetDatabase.GenerateUniqueAssetPath(folder + "/" + m.title + ".asset"));
            Undo.RecordObject(book, "New mission");
            ArrayUtility.Add(ref book.towns[town].missions, m);
            EditorUtility.SetDirty(book); EditorUtility.SetDirty(m); AssetDatabase.SaveAssets(); CityBook.Refresh();
            return m;
        }
    }
}
