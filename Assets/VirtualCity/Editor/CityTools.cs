using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace VirtualCity
{
    [CustomPropertyDrawer(typeof(CityPersonAttribute))]
    sealed class PersonDrawer : PropertyDrawer
    {
        static readonly GUIContent[] names = TownLedger.Names.Select((n, i) => new GUIContent(n + "  (" + i + ")")).ToArray();
        static readonly int[] ids = Enumerable.Range(0, TownLedger.Names.Length).ToArray();
        public override void OnGUI(Rect r, SerializedProperty p, GUIContent label) => EditorGUI.IntPopup(r, p, names, ids, label);
    }
    [CustomPropertyDrawer(typeof(CityPlaceAttribute))]
    sealed class PlaceDrawer : PropertyDrawer
    {
        static readonly int[] ids = Enumerable.Range(0, TownLedger.Count).ToArray();
        public override void OnGUI(Rect r, SerializedProperty p, GUIContent label)
        {
            int town = 0;
            if (p.serializedObject.targetObject is Mission m) town = Mathf.Max(0, m.Town);
            else if (p.propertyPath.StartsWith("towns.Array.data[")) town = p.propertyPath["towns.Array.data[".Length] - '0';
            if (!CityBook.Book || town >= CityBook.Book.towns.Length || CityBook.Book.towns[town].places.Length != ids.Length) { EditorGUI.PropertyField(r, p, label); return; }
            var names = ids.Select(i => new GUIContent(TownLedger.Place(i, town) + "  (" + TownLedger.Called(TownLedger.Host(i, town), town) + ")")).ToArray();
            EditorGUI.IntPopup(r, p, names, ids, label);
        }
    }

    // The menu, and trying one mission out without playing all those before it.
    [InitializeOnLoad]
    static class CityTools
    {
        const string Wanted = "VirtualCity.Try";
        static CityTools() => EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode) return;
            string path = SessionState.GetString(Wanted, ""); SessionState.EraseString(Wanted);
            if (path == "") return;
            var m = AssetDatabase.LoadAssetAtPath<Mission>(path);
            if (m) City.Open(m); else City.Open();
        };
        internal static void Try(Mission m)
        {
            if (Application.isPlaying) { City.Open(m); return; }
            SessionState.SetString(Wanted, AssetDatabase.GetAssetPath(m)); EditorApplication.EnterPlaymode();
        }
        [MenuItem("Virtual City/City Book", priority = 0)]
        static void Book() { Selection.activeObject = CityBook.Book; EditorGUIUtility.PingObject(CityBook.Book); }
        [MenuItem("Virtual City/Open the demo scene", priority = 1)]
        static void Demo()
        {
            var scene = AssetDatabase.FindAssets("VirtualCity t:Scene").Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault();
            if (scene != null && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(scene);
        }
        [MenuItem("Virtual City/Progress/Forget everything", priority = 40)]
        static void Forget() { City.ForgetProgress(); Again(); }
        [MenuItem("Virtual City/Progress/Win every mission", priority = 41)]
        static void WinAll() { foreach (var m in CityBook.All) m.Rate(3); Again(); }
        [MenuItem("Virtual City/Progress/Win the first town", priority = 42)]
        static void WinTown() { City.ForgetProgress(); var t = CityBook.Towns[0]; for (int i = 0; i < t.count; i++) CityBook.All[i].Rate(3); Again(); }
        static void Again() { if (Application.isPlaying && City.IsOpen) { City.Close(); City.Open(); } }
    }
}
