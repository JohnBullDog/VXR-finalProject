using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VXR.Story;

namespace VXR.EditorTools
{
    /// <summary>
    /// VXR > Settings > Add Settings Menu: puts the pause / settings menu in the open scene and puts every AudioSource
    /// under one of its volume sliders (a Sound Volume component: voices for the robot, the agent and the computer,
    /// sound effects for the rest). Safe to run again: it keeps existing Sound Volume settings.
    /// </summary>
    public static class SettingsSetup
    {
        [MenuItem("VXR/Settings/Add Settings Menu", false, 40)]
        public static void Menu()
        {
            Debug.Log("[Settings] " + Run());
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }

        public static void Batch()
        {
            int code = 0;
            try
            {
                foreach (var path in new[] { "Assets/Scenes/Hallway.unity", "Assets/Scenes/Cell.unity" })
                {
                    if (!System.IO.File.Exists(path)) continue;
                    var scene = EditorSceneManager.OpenScene(path);
                    Debug.Log($"[Settings] {path}: " + Run());
                    EditorSceneManager.SaveScene(scene);
                }
                AssetDatabase.SaveAssets();
                Debug.Log("[Settings] BATCH OK, scene saved");
            }
            catch (System.Exception e) { Debug.LogException(e); code = 1; }
            EditorApplication.Exit(code);
        }

        public static string Run()
        {
            var menu = Object.FindFirstObjectByType<SettingsMenu>(FindObjectsInactive.Include);
            bool made = menu == null;
            if (!made && !SettingsMenu.HasCurrentLook(menu))
            {   // an older menu (before the worn look): build it fresh
                Undo.DestroyObjectImmediate(menu.gameObject);
                menu = null; made = true;
            }
            if (made)
            {
                menu = SettingsMenu.CreateDefault();
                Undo.RegisterCreatedObjectUndo(menu.gameObject, "Add Settings Menu");
            }

            // sources whose volume a script drives itself (they multiply by the Effects slider in code)
            var scripted = new HashSet<AudioSource>();
            foreach (var h in Object.FindObjectsByType<LightHum>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                scripted.Add(h.GetComponent<AudioSource>());
            foreach (var p in Object.FindObjectsByType<PassingLightLoop>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (p.engine != null) scripted.Add(p.engine);

            var voices = new HashSet<AudioSource>();
            foreach (var r in Object.FindObjectsByType<StoryRobot>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (r.voice != null) voices.Add(r.voice);
            foreach (var a in Object.FindObjectsByType<StoryAgent>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (a.voice != null) voices.Add(a.voice);
            foreach (var v in Object.FindObjectsByType<VideoScreen>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (v.audioOut != null) voices.Add(v.audioOut);

            int fx = 0, vo = 0;
            foreach (var src in Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (scripted.Contains(src)) continue;
                var sv = src.GetComponent<SoundVolume>();
                if (sv == null)
                {
                    sv = Undo.AddComponent<SoundVolume>(src.gameObject);
                    sv.volume = src.volume;
                    sv.kind = voices.Contains(src) ? SoundKind.Voices : SoundKind.Effects;
                }
                if (sv.kind == SoundKind.Voices) vo++; else fx++;
                EditorUtility.SetDirty(sv);
            }
            EditorUtility.SetDirty(menu);
            return (made ? "Settings Menu added" : "Settings Menu already there") +
                   $"; {vo} voice and {fx} other sources on sliders, {scripted.Count} script-driven (Effects).";
        }
    }
}
