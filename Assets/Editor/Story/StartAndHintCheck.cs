using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VXR.Story;

namespace VXR.EditorTools
{
    /// <summary>
    /// Plays the Hallway and checks: the computer stays quiet while the player is at the entrance and starts the intro
    /// once they're at the table; the fireflies don't come by themselves (hint already on), come when the hint is
    /// switched on while the story waits for a record, and leave when it's switched off. Logs [StartHintCheck] lines.
    /// Unity.exe -projectPath . -executeMethod VXR.EditorTools.StartAndHintCheck.Batch (GUI: play mode)
    /// </summary>
    [InitializeOnLoad]
    public static class StartAndHintCheck
    {
        const string PendingKey = "vxr.starthint.pending", ActiveKey = "vxr.starthint.active", ExitKey = "vxr.starthint.exit", OldKey = "vxr.starthint.old";
        static double _readyAt;
        static int _frame, _step, _last = -1;
        static float _t;

        static StartAndHintCheck()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(PendingKey, false)) Arm();
        }

        [MenuItem("VXR/Story/Check Table Start And Firefly Hint", false, 32)]
        public static void Menu() { SessionState.SetBool(PendingKey, true); Arm(); }
        public static void Batch() { SessionState.SetBool(PendingKey, true); SessionState.SetBool(ExitKey, true); Arm(); }

        static void Arm() { _readyAt = EditorApplication.timeSinceStartup + 5.0; EditorApplication.update -= Later; EditorApplication.update += Later; }

        static void Later()
        {
            if (EditorApplication.timeSinceStartup < _readyAt || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorApplication.update -= Later;
            if (!SessionState.GetBool(PendingKey, false)) return;
            SessionState.EraseBool(PendingKey);
            SessionState.SetBool(ActiveKey, true);
            SessionState.SetBool(OldKey, GameSettings.FireflyHints);
            GameSettings.FireflyHints = true;   // already on at the start: must not bring them by itself
            EditorSceneManager.OpenScene("Assets/Scenes/Hallway.unity");
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/Hallway.unity");
            EditorApplication.EnterPlaymode();
        }

        static void OnPlayMode(PlayModeStateChange s)
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            if (s == PlayModeStateChange.EnteredPlayMode) { _frame = 0; _step = 0; EditorApplication.update += Tick; }
            if (s == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.EraseBool(ActiveKey);
                EditorSceneManager.playModeStartScene = null;
                GameSettings.FireflyHints = SessionState.GetBool(OldKey, false);
                Debug.Log("[StartHintCheck] finished");
                if (SessionState.GetBool(ExitKey, false)) { SessionState.EraseBool(ExitKey); EditorApplication.Exit(0); }
            }
        }

        static void Tick()
        {
            try
            {
                if (!EditorApplication.isPlaying || Time.frameCount == _last) return;
                _last = Time.frameCount; _frame++;
                if (_frame < 10) return;
                var d = Object.FindFirstObjectByType<StoryDirector>(FindObjectsInactive.Include);
                if (d == null) { if (_frame > 300) throw new System.Exception("no Story Director"); return; }
                var cam = Camera.main;
                var head = cam.transform;
                var rig = head.root;
                var area = d.startArea != null ? d.startArea : d.computer.transform;
                float far = Flat(head.position - area.position);
                switch (_step)
                {
                    case 0: _t = Time.time; _step++; Log($"player starts {far:F1} m from the computer"); break;
                    case 1:
                        if (Time.time - _t < 8f) { if (d.computer.IsPlaying) { Log("FAIL: computer started while the player is at the entrance"); _step = 99; } break; }
                        Log($"after 8 s at the entrance: computer playing {d.computer.IsPlaying} (want False)");
                        // walk up to the table
                        var to = area.position - area.forward * 1.2f; to.y = rig.position.y;
                        rig.position += new Vector3(to.x - head.position.x, 0f, to.z - head.position.z);
                        Log($"moved the player to {Flat(head.position - area.position):F1} m from the computer");
                        _t = Time.time; _step++; break;
                    case 2:
                        if (d.computer.IsPlaying) { Log($"intro started {Time.time - _t:F1} s after reaching the table"); _t = Time.time; _step++; }
                        else if (Time.time - _t > 8f) { Log("FAIL: intro didn't start at the table"); _step = 99; }
                        break;
                    case 3:   // hint already on: nothing comes by itself while waiting
                        if (Time.time - _t < 6f) break;
                        Log($"hint on from the start, 6 s into the wait: fireflies showing {AnyShowing(d)} (want False)");
                        GameSettings.FireflyHints = false; _t = Time.time; _step++; break;
                    case 4:
                        if (Time.time - _t < 0.5f) break;
                        GameSettings.FireflyHints = true; _t = Time.time; _step++; break;
                    case 5:
                        if (Time.time - _t < 1.5f) break;
                        Log($"switched on while waiting: fireflies showing {AnyShowing(d)} (want True)");
                        GameSettings.FireflyHints = false; _t = Time.time; _step++; break;
                    case 6:
                        if (Time.time - _t < 1.5f) break;
                        Log($"switched off: fireflies showing {AnyShowing(d)} (want False)");
                        _step = 99; break;
                    case 99:
                        EditorApplication.update -= Tick; EditorApplication.ExitPlaymode(); _step = 100; break;
                }
            }
            catch (System.Exception e) { Debug.LogError("[StartHintCheck] " + e); EditorApplication.update -= Tick; EditorApplication.ExitPlaymode(); }
        }

        static bool AnyShowing(StoryDirector d)
        {
            foreach (var f in d.fireflies) if (f != null && f.IsShowing) return true;
            return false;
        }

        static float Flat(Vector3 v) { v.y = 0; return v.magnitude; }
        static void Log(string m) => Debug.Log("[StartHintCheck] " + m);
    }
}
