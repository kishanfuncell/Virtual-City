using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace VirtualCity
{
    /// <summary>
    /// The Inspector of a mission: its steps in order, only the fields each type of step uses, and a
    /// map of the town to put the places on.
    /// </summary>
    [CustomEditor(typeof(Mission))]
    sealed class MissionEditor : Editor
    {
        const float Span = 224;                         // metres across the picture of the town
        static readonly Vector2 Middle = new(6, -14);   // what lies in the middle of it
        static readonly Color Ink = new(1, .83f, .25f), Pale = new(1, 1, 1, .55f);
        int open, held = -1;
        List<MissionCheck.Note> notes = new();
        readonly Dictionary<string, ReorderableList> talks = new();
        Mission M => (Mission)target;
        SerializedProperty Steps => serializedObject.FindProperty("steps");

        void OnEnable() { talks.Clear(); notes = MissionCheck.Of(M); }
        public override void OnInspectorGUI()
        {
            if (!CityBook.Book) { EditorGUILayout.HelpBox("Resources/VirtualCity/CityBook is missing.", MessageType.Error); return; }
            serializedObject.Update();
            open = Mathf.Clamp(open, 0, Mathf.Max(0, Steps.arraySize - 1));
            using (new EditorGUILayout.HorizontalScope())
            {
                GUI.backgroundColor = new Color(.45f, .9f, .5f);
                if (GUILayout.Button("▶  Play this mission", GUILayout.Height(28))) { serializedObject.ApplyModifiedProperties(); AssetDatabase.SaveAssets(); CityTools.Try(M); GUIUtility.ExitGUI(); }
                GUI.backgroundColor = Color.white;
                if (GUILayout.Button("City Book", GUILayout.Height(28), GUILayout.Width(90))) Selection.activeObject = CityBook.Book;
            }
            foreach (var n in notes) EditorGUILayout.HelpBox(n.ToString(), n.error ? MessageType.Error : MessageType.Info);
            EditorGUILayout.Space();
            foreach (var f in new[] { "title", "brief", "host", "reward", "difficulty", "poster" }) EditorGUILayout.PropertyField(serializedObject.FindProperty(f));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("spotOnMap"));
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("Steps", EditorStyles.boldLabel);
            for (int i = 0; i < Steps.arraySize; i++) if (!Head(i)) break; else if (i == open) Body(Steps.GetArrayElementAtIndex(i));
            if (GUILayout.Button("Add step", GUILayout.Height(24))) AddMenu();
            EditorGUILayout.Space(10);
            if (Steps.arraySize > 0) Map();
            if (serializedObject.ApplyModifiedProperties() || GUI.changed) { CityBook.Refresh(); notes = MissionCheck.Of(M); }
        }

        // ---- the list

        static string Kind(int k) => ObjectNames.NicifyVariableName(((StepKind)k).ToString());
        static readonly string[] kinds = System.Enum.GetNames(typeof(StepKind)).Select(n =>
            ((InspectorNameAttribute)typeof(StepKind).GetField(n).GetCustomAttributes(typeof(InspectorNameAttribute), false)[0]).displayName).ToArray();
        bool Head(int i)
        {
            var s = Steps.GetArrayElementAtIndex(i); var kind = s.FindPropertyRelative("kind"); bool wrong = notes.Any(n => n.step == i && n.error);
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUI.contentColor = wrong ? new Color(1, .5f, .45f) : Color.white;
                string goal = s.FindPropertyRelative("goal").stringValue;
                if (GUILayout.Button((i == open ? "▼ " : "▶ ") + (i + 1) + "   " + kinds[kind.enumValueIndex] + (goal == "" ? "" : "   •   " + goal), EditorStyles.label, GUILayout.MinWidth(60))) { open = i; GUI.FocusControl(null); }
                GUI.contentColor = Color.white;
                using (new EditorGUI.DisabledScope(i == 0)) if (GUILayout.Button("↑", EditorStyles.toolbarButton, GUILayout.Width(24))) { Steps.MoveArrayElement(i, i - 1); open = i - 1; talks.Clear(); return false; }
                using (new EditorGUI.DisabledScope(i == Steps.arraySize - 1)) if (GUILayout.Button("↓", EditorStyles.toolbarButton, GUILayout.Width(24))) { Steps.MoveArrayElement(i, i + 1); open = i + 1; talks.Clear(); return false; }
                if (GUILayout.Button("Copy", EditorStyles.toolbarButton, GUILayout.Width(42))) { Steps.InsertArrayElementAtIndex(i); open = i + 1; talks.Clear(); return false; }
                if (GUILayout.Button("✕", EditorStyles.toolbarButton, GUILayout.Width(24))) { Steps.DeleteArrayElementAtIndex(i); open = Mathf.Max(0, i - 1); talks.Clear(); return false; }
            }
            return true;
        }
        void AddMenu()
        {
            var menu = new GenericMenu();
            for (int k = 0; k < kinds.Length; k++)
            {
                int kind = k;
                menu.AddItem(new GUIContent(kinds[k]), false, () =>
                {
                    Undo.RecordObject(M, "Add step");
                    ArrayUtility.Add(ref M.steps, new Step { kind = (StepKind)kind, place = M.host, time = (StepKind)kind == StepKind.Follow ? 60 : 0 });
                    EditorUtility.SetDirty(M); open = M.steps.Length - 1; notes = MissionCheck.Of(M); Repaint();
                });
            }
            menu.ShowAsContext();
        }

        // ---- one step: only what its type uses

        void Body(SerializedProperty s)
        {
            var kind = (StepKind)s.FindPropertyRelative("kind").enumValueIndex;
            void Show(string field, string label = null, bool children = true) => EditorGUILayout.PropertyField(s.FindPropertyRelative(field), label == null ? null : new GUIContent(label), children);
            using var box = new EditorGUILayout.VerticalScope(EditorStyles.helpBox);
            EditorGUI.indentLevel++;
            Show("kind", "Type"); EditorGUILayout.LabelField(" ", Help(kind), EditorStyles.wordWrappedMiniLabel); Show("goal");
            if (kind == StepKind.Meet) Show("place", "Building");
            if (kind == StepKind.TakeCar) Show("car");
            if (kind == StepKind.Follow) Show("car", "Car to follow");
            if (MissionCheck.OnePoint(kind)) { Show("guest"); Show("guestName", "Name on the card"); }
            if (kind == StepKind.Follow) Show("time", "Seconds to stay behind");
            else if (kind != StepKind.TakeCar) Show("time", "Time limit (0 = none)");
            if (kind is StepKind.DriveTo or StepKind.Deliver) Show("fragile", "Load can break");
            if (kind is StepKind.Meet or StepKind.PickUp or StepKind.DriveGuest) Talk(s.FindPropertyRelative("talk"), kind);
            Voice(s.FindPropertyRelative("call"), "Phone call at the start");
            if (kind == StepKind.DriveGuest) Voice(s.FindPropertyRelative("goodbye"), "Goodbye of the guest");
            if (kind is not (StepKind.Meet or StepKind.TakeCar or StepKind.PickUp or StepKind.DriveGuest)) Show("doneNote", "Note when done");
            if (kind is not (StepKind.TakeCar or StepKind.Follow) && s.FindPropertyRelative("time").floatValue > 0) Show("failNote", "Why it was lost");
            EditorGUI.indentLevel--;
        }
        static string Help(StepKind k) => k switch
        {
            StepKind.Meet => "Jack goes into the building and talks. The talk opens the conversation screen.",
            StepKind.TakeCar => "Jack stops a car in the street and takes it. Any car, or one certain kind.",
            StepKind.DriveTo => "Drive there and stop inside the ring. Several places are done one after the other.",
            StepKind.Collect => "Things lie in the street. They can be picked up in any order, on foot or by car.",
            StepKind.Race => "Drive through one light after the other, without stopping.",
            StepKind.Deliver => "Stop at each address, one after the other.",
            StepKind.Follow => "Stay behind the car: not too close, not too far.",
            StepKind.PickUp => "A guest waits at the kerb. Stop beside them. The next step has to drive this guest.",
            StepKind.DriveGuest => "Bring the guest there and stop. They talk on the way.",
            _ => "Walk into each ring and press Photo. Any order."
        };
        static void Voice(SerializedProperty p, string label)
        {
            EditorGUILayout.LabelField(label);
            EditorGUI.indentLevel++;
            var text = p.FindPropertyRelative("text"); text.stringValue = EditorGUILayout.TextField("Text", text.stringValue);
            EditorGUILayout.PropertyField(p.FindPropertyRelative("voice"));
            EditorGUI.indentLevel--;
        }
        void Talk(SerializedProperty talk, StepKind kind)
        {
            if (!talks.TryGetValue(talk.propertyPath, out var list))
            {
                list = new ReorderableList(serializedObject, talk.Copy(), true, true, true, true) { elementHeight = 62 };
                list.drawHeaderCallback = r => EditorGUI.LabelField(r, "Talk");
                list.drawElementCallback = (r, i, active, focused) =>
                {
                    int level = EditorGUI.indentLevel; EditorGUI.indentLevel = 0;
                    var l = list.serializedProperty.GetArrayElementAtIndex(i); float w = 150;
                    EditorGUI.PropertyField(new Rect(r.x, r.y + 3, w, 18), l.FindPropertyRelative("who"), GUIContent.none);
                    EditorGUI.PropertyField(new Rect(r.x, r.y + 25, w, 18), l.FindPropertyRelative("voice"), GUIContent.none);
                    var t = l.FindPropertyRelative("text"); t.stringValue = EditorGUI.TextArea(new Rect(r.x + w + 6, r.y + 3, r.width - w - 6, 54), t.stringValue, EditorStyles.textArea);
                    EditorGUI.indentLevel = level;
                };
                list.onAddCallback = l =>
                {
                    int i = l.serializedProperty.arraySize; l.serializedProperty.InsertArrayElementAtIndex(i); var e = l.serializedProperty.GetArrayElementAtIndex(i);
                    e.FindPropertyRelative("text").stringValue = ""; e.FindPropertyRelative("voice").objectReferenceValue = null;
                    e.FindPropertyRelative("who").enumValueIndex = (int)(kind == StepKind.Meet ? Speaker.Host : Speaker.Passenger);
                };
                talks[talk.propertyPath] = list;
            }
            list.DoLayoutList();
        }

        // ---- the map

        static Vector2 OnMap(Rect r, Vector2 p) => new(r.x + ((p.x - Middle.x) / Span + .5f) * r.width, r.yMax - ((p.y - Middle.y) / Span + .5f) * r.height);
        static Vector2 OnGround(Rect r, Vector2 m) => new(((m.x - r.x) / r.width - .5f) * Span + Middle.x, ((r.yMax - m.y) / r.height - .5f) * Span + Middle.y);
        void Map()
        {
            var s = Steps.GetArrayElementAtIndex(open); var kind = (StepKind)s.FindPropertyRelative("kind").enumValueIndex; var points = s.FindPropertyRelative("points");
            bool can = MissionCheck.HasPoints(kind);
            EditorGUILayout.LabelField("Map  •  step " + (open + 1), EditorStyles.boldLabel);
            EditorGUILayout.LabelField(can ? "Double-click: new place.   Drag: move it.   Right-click: remove it." : "This type of step needs no place on the map.", EditorStyles.miniLabel);
            int town = Mathf.Max(0, M.Town);
            float size = Mathf.Min(EditorGUIUtility.currentViewWidth - 40, 620);
            var r = GUILayoutUtility.GetRect(size, size, GUILayout.ExpandWidth(false));
            var art = Resources.Load<Texture2D>("VirtualCity/CityMap" + (town == 0 ? "" : town.ToString()));
            if (art) GUI.DrawTexture(r, art);
            for (int i = 0; i < TownLedger.Count; i++)
            {
                var d = TownWorld.Doors[i]; bool here = kind == StepKind.Meet && s.FindPropertyRelative("place").intValue == i;
                Dot(OnMap(r, new Vector2(d.x, d.z)), here ? Ink : Pale, TownLedger.Place(i, town), here ? 9 : 5, Mathf.RoundToInt(d.x / 28) % 2 == 0);
            }
            for (int k = 0; k < Steps.arraySize; k++)
            {
                if (k == open) continue;
                var other = Steps.GetArrayElementAtIndex(k); if (!MissionCheck.HasPoints((StepKind)other.FindPropertyRelative("kind").enumValueIndex)) continue;
                var list = other.FindPropertyRelative("points"); for (int i = 0; i < list.arraySize; i++) Dot(OnMap(r, list.GetArrayElementAtIndex(i).vector2Value), Pale, "", 4);
            }
            if (!can) return;
            var e = Event.current;
            if (kind is StepKind.Race or StepKind.Deliver or StepKind.DriveTo)
            {
                Handles.color = Ink;
                for (int i = 1; i < points.arraySize; i++) Handles.DrawDottedLine(OnMap(r, points.GetArrayElementAtIndex(i - 1).vector2Value), OnMap(r, points.GetArrayElementAtIndex(i).vector2Value), 4);
            }
            int near = -1; float best = 14;
            for (int i = 0; i < points.arraySize; i++)
            {
                var at = OnMap(r, points.GetArrayElementAtIndex(i).vector2Value); Dot(at, Ink, (i + 1).ToString(), 9);
                float d = (e.mousePosition - at).magnitude; if (d < best) { best = d; near = i; }
            }
            var where = MissionCheck.Fit(kind, OnGround(r, e.mousePosition));
            if (e.type == EventType.MouseUp) held = -1;
            if (held >= 0 && held < points.arraySize && e.type == EventType.MouseDrag) { points.GetArrayElementAtIndex(held).vector2Value = where; GUI.changed = true; e.Use(); }
            if (e.type != EventType.MouseDown || !r.Contains(e.mousePosition)) return;
            if (e.button == 1 && near >= 0) { points.DeleteArrayElementAtIndex(near); GUI.changed = true; }
            else if (e.button == 0 && near >= 0) held = near;
            else if (e.button == 0 && e.clickCount == 2)
            {
                int i = points.arraySize; if (MissionCheck.OnePoint(kind) && i > 0) i = 0; else points.InsertArrayElementAtIndex(i);
                points.GetArrayElementAtIndex(i).vector2Value = where; GUI.changed = true;
            }
            e.Use();
        }
        static GUIStyle small;
        // Every second name of a row stands above its dot, so that neighbours do not run into each other.
        static void Dot(Vector2 at, Color c, string text, float size, bool above = false)
        {
            Handles.color = new Color(0, 0, 0, .8f); Handles.DrawSolidDisc(at, Vector3.forward, size + 2); Handles.color = c; Handles.DrawSolidDisc(at, Vector3.forward, size);
            if (text == "") return;
            small ??= new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 11 };
            bool number = text.Length < 3; var box = number ? new Rect(at.x - 12, at.y - 9, 24, 18) : new Rect(at.x - 60, above ? at.y - size - 19 : at.y + size, 120, 18);
            small.normal.textColor = Color.black; if (!number) { GUI.Label(new Rect(box.x + 1, box.y + 1, box.width, box.height), text, small); small.normal.textColor = Color.white; }
            GUI.Label(box, text, small);
        }
    }
}
