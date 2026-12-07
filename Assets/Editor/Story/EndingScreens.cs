using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VXR.Story;

namespace VXR.EditorTools.Story
{
    /// <summary>
    /// The Theseus endings' end screens (label, title, closing passage). VXR > Story > Set Ending Screens writes them into
    /// the Theseus Story asset and saves a picture of each screen to Logs/vxr_endscreen_*.png.
    /// Batch: -executeMethod VXR.EditorTools.Story.EndingScreens.Batch
    /// </summary>
    public static class EndingScreens
    {
        public static readonly (string label, string title, string text) Silenced = (
            "ENDING 1 / 3", "SILENCED",
            "The truth was right in front of you...\nif only you could try again.");

        public static readonly (string label, string title, string text) Rampage = (
            "ENDING 2 / 3", "RAMPAGE",
            "The building was littered with dead agents in its wake...\n\nHow long do you think you can hide from them?\nFrom HIM?");

        public static readonly (string label, string title, string text) Theseus = (
            "ENDING 3 / 3", "THESEUS",
            "There was a thread in that tunnel that led you to a wood outside town.\n\n" +
            "As you ran down the tunnel, you heard what sounded like a struggle between the machine and something " +
            "bigger, and less mechanical.\n\nThey fell silent together, the doctor's work finally complete.");

        const string StoryPath = "Assets/Story/Theseus/Theseus Story.asset";

        [MenuItem("VXR/Story/Set Ending Screens", false, 28)]
        public static void Menu() => Debug.Log("[Endings] " + Apply());

        public static void Batch()
        {
            Debug.Log("[Endings] " + Apply());
            EditorSceneManager.OpenScene("Assets/Scenes/Hallway.unity");
            Photograph();
        }

        static string Apply()
        {
            var story = AssetDatabase.LoadAssetAtPath<TrackStory>(StoryPath);
            if (story == null) return "no Theseus Story at " + StoryPath;
            Undo.RecordObject(story, "Ending screens");
            var log = "";
            foreach (var track in story.tracks)
            {
                var e = track.ending;
                if (e == null) continue;
                (string label, string title, string text)? s =
                    e.agentSilences ? Silenced : e.robotBreaksOut ? Rampage : e.robotClearsWay ? Theseus : ((string, string, string)?)null;
                if (s == null) continue;
                (e.screenLabel, e.screenTitle, e.screenText) = s.Value;
                log += $"\n  {track.name}: {e.name} -> {e.screenLabel} {e.screenTitle}";
            }
            EditorUtility.SetDirty(story);
            AssetDatabase.SaveAssets();
            return "ending screens set:" + log;
        }

        /// <summary>Lays out the scene's end menu for each ending and photographs it (edit mode, nothing saved).</summary>
        static void Photograph()
        {
            var director = Object.FindFirstObjectByType<StoryDirector>(FindObjectsInactive.Include);
            var menu = director != null && director.endMenu != null ? director.endMenu
                     : Object.FindFirstObjectByType<StoryEndMenu>(FindObjectsInactive.Include);
            bool temp = menu == null;   // the Hallway makes its menu at runtime: a temporary one for the photos
            if (temp) menu = StoryEndMenu.CreateDefault();
            var camGo = new GameObject("Endscreen Cam");
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            cam.cullingMask = 1 << StoryEndMenu.MenuLayer; cam.fieldOfView = 75f; cam.nearClipPlane = 0.05f;
            camGo.transform.position = new Vector3(0, 500, 0);
            camGo.tag = "MainCamera";
            foreach (var (name, s, over) in new[] { ("silenced", Silenced, true), ("rampage", Rampage, true), ("theseus", Theseus, false) })
            {
                menu.Show(over, () => { }, over ? () => { } : (System.Action)null, s.label, s.title, s.text);
                var mt = menu.transform;   // seen from where the player's eyes would be
                camGo.transform.SetPositionAndRotation(mt.position - mt.forward * menu.distance + Vector3.up * -menu.heightOffset * 0f,
                                                       Quaternion.LookRotation(mt.forward, Vector3.up));
                Canvas.ForceUpdateCanvases();
                foreach (var t in menu.GetComponentsInChildren<TMPro.TMP_Text>(true)) t.ForceMeshUpdate();
                var rt = new RenderTexture(1440, 1440, 24);
                cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt;
                var img = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                img.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); img.Apply();
                File.WriteAllBytes($"Logs/vxr_endscreen_{name}.png", img.EncodeToPNG());
                RenderTexture.active = null; cam.targetTexture = null;
                Object.DestroyImmediate(rt); Object.DestroyImmediate(img);
                menu.Hide();
            }
            Object.DestroyImmediate(camGo);
            if (temp) Object.DestroyImmediate(menu.gameObject);
            Debug.Log("[Endings] photographed -> Logs/vxr_endscreen_*.png");
        }
    }
}
