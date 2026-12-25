using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace VirtualCity
{
    /// <summary>The Inspector of the City Book: the missions of each town in the order they open, and who lives where.</summary>
    [CustomEditor(typeof(CityBook))]
    sealed class CityBookEditor : Editor
    {
        readonly Dictionary<int, ReorderableList> lists = new();
        readonly HashSet<string> unfolded = new();
        CityBook Book => (CityBook)target;
        void OnEnable() => lists.Clear();
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            foreach (var s in MissionCheck.OfBook(Book)) EditorGUILayout.HelpBox(s, MessageType.Error);
            EditorGUILayout.HelpBox("Drag missions to change the order they open in. Double-click one to edit it. A town opens when every mission of the town before it is won.", MessageType.None);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("replayReward"));
            var towns = serializedObject.FindProperty("towns");
            for (int t = 0; t < towns.arraySize; t++)
            {
                var town = towns.GetArrayElementAtIndex(t);
                EditorGUILayout.Space(12);
                EditorGUILayout.PropertyField(town.FindPropertyRelative("name"), new GUIContent("Town " + (t + 1)));
                Missions(t, town.FindPropertyRelative("missions")).DoLayoutList();
                if (Fold("places" + t, "Places and hosts")) Places(town.FindPropertyRelative("places"));
            }
            if (serializedObject.ApplyModifiedProperties()) CityBook.Refresh();
        }
        bool Fold(string key, string label)
        {
            bool was = unfolded.Contains(key), now = EditorGUILayout.Foldout(was, label, true);
            if (now != was) { if (now) unfolded.Add(key); else unfolded.Remove(key); }
            return now;
        }
        ReorderableList Missions(int t, SerializedProperty p)
        {
            if (lists.TryGetValue(t, out var list)) return list;
            list = new ReorderableList(serializedObject, p.Copy(), true, true, true, true) { elementHeight = 22 };
            list.drawHeaderCallback = r => EditorGUI.LabelField(r, "Missions");
            list.drawElementCallback = (r, i, active, focused) =>
            {
                var e = list.serializedProperty.GetArrayElementAtIndex(i); var m = e.objectReferenceValue as Mission;
                bool wrong = m && MissionCheck.Of(m).Any(n => n.error);
                EditorGUI.LabelField(new Rect(r.x, r.y + 2, 22, 18), (i + 1).ToString());
                EditorGUI.PropertyField(new Rect(r.x + 22, r.y + 2, r.width - 166, 18), e, GUIContent.none);
                if (!m) return;
                GUI.contentColor = wrong ? new Color(1, .5f, .45f) : Color.white;
                EditorGUI.LabelField(new Rect(r.xMax - 140, r.y + 2, 50, 18), wrong ? "errors" : "+" + m.reward);
                GUI.contentColor = Color.white;
                if (GUI.Button(new Rect(r.xMax - 90, r.y + 1, 42, 19), "Edit")) Selection.activeObject = m;
                if (GUI.Button(new Rect(r.xMax - 46, r.y + 1, 46, 19), "Play")) { CityTools.Try(m); GUIUtility.ExitGUI(); }
            };
            list.onAddDropdownCallback = (r, l) =>
            {
                var menu = new GenericMenu();
                for (int k = 0; k < MissionTemplates.All.Length; k++)
                {
                    int kind = k; menu.AddItem(new GUIContent("New: " + MissionTemplates.All[k].name), false, () => { Selection.activeObject = MissionTemplates.Create(kind, Book, t); });
                }
                menu.AddSeparator("");
                menu.AddItem(new GUIContent("Empty line, for a mission that exists"), false, () => { serializedObject.Update(); int i = l.serializedProperty.arraySize; l.serializedProperty.InsertArrayElementAtIndex(i); l.serializedProperty.GetArrayElementAtIndex(i).objectReferenceValue = null; serializedObject.ApplyModifiedProperties(); });
                menu.DropDown(r);
            };
            return lists[t] = list;
        }
        void Places(SerializedProperty places)
        {
            EditorGUI.indentLevel++;
            for (int i = 0; i < places.arraySize; i++)
            {
                var p = places.GetArrayElementAtIndex(i);
                EditorGUILayout.Space(4);
                EditorGUILayout.PropertyField(p.FindPropertyRelative("name"), new GUIContent("Place " + (i + 1)));
                EditorGUI.indentLevel++;
                EditorGUILayout.PropertyField(p.FindPropertyRelative("host")); EditorGUILayout.PropertyField(p.FindPropertyRelative("hostName"));
                EditorGUILayout.PropertyField(p.FindPropertyRelative("trade")); EditorGUILayout.PropertyField(p.FindPropertyRelative("explore"), new GUIContent("Talk while exploring"), true);
                EditorGUI.indentLevel--;
            }
            EditorGUI.indentLevel--;
            EditorGUILayout.HelpBox("The letters on the buildings belong to the 3D model of the street. A new name shows on the map, the cards and in the talks, not on the wall.", MessageType.None);
        }
    }
}
