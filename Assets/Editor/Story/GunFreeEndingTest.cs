using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VXR.Story;

namespace VXR.EditorTools
{
    /// <summary>
    /// Plays the gun-free Silenced ending (GameSettings.AvoidGuns) in the editor and photographs it: the agent's walk-up
    /// in the hallway (checks his pistol is hidden), the fade to the cell, the cell with the meal and the execution order,
    /// and the ending screen. Writes Logs/vxr_gunfree_*.png and logs [GunFreeTest] lines. Restores the option afterwards.
    /// Run in the editor GUI (play mode, rendering): Unity.exe -projectPath . -executeMethod VXR.EditorTools.GunFreeEndingTest.Batch
    /// </summary>
    [InitializeOnLoad]
    public static class GunFreeEndingTest
    {
        const string PendingKey = "vxr.gunfreetest.pending", ActiveKey = "vxr.gunfreetest.active", OldKey = "vxr.gunfreetest.old";
        static int _wait, _frame, _shots;
        static float _cellAt = -1f;
        static bool _menuShot, _walkShot, _started;

        static GunFreeEndingTest()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(PendingKey, false)) { _wait = 0; EditorApplication.update += Later; }
        }

        [MenuItem("VXR/Story/Test Gun-Free Silenced Ending", false, 28)]
        public static void Menu() { SessionState.SetBool(PendingKey, true); _wait = 250; EditorApplication.update += Later; }

        public static void Batch() { SessionState.SetBool(PendingKey, true); SessionState.SetBool("vxr.gunfreetest.exit", true); _wait = 0; EditorApplication.update -= Later; EditorApplication.update += Later; }

        static void Later()
        {
            if (++_wait < 300 || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorApplication.update -= Later;
            if (!SessionState.GetBool(PendingKey, false)) return;
            SessionState.EraseBool(PendingKey);
            SessionState.SetBool(OldKey, GameSettings.AvoidGuns);
            GameSettings.AvoidGuns = true;
            SessionState.SetBool(ActiveKey, true);
            EditorSceneManager.OpenScene("Assets/Scenes/Hallway.unity");
            EditorApplication.EnterPlaymode();
        }

        static void OnPlayMode(PlayModeStateChange s)
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            if (s == PlayModeStateChange.EnteredPlayMode)
            {
                _frame = 0; _shots = 0; _cellAt = -1f; _menuShot = _walkShot = _started = false;
                EditorApplication.update += Tick;
            }
            if (s == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.EraseBool(ActiveKey);
                GameSettings.AvoidGuns = SessionState.GetBool(OldKey, false);
                Debug.Log($"[GunFreeTest] finished; option restored to {GameSettings.AvoidGuns}");
                if (SessionState.GetBool("vxr.gunfreetest.exit", false)) EditorApplication.Exit(0);
            }
        }

        static void Tick()
        {
            try { Step(); }
            catch (System.Exception e) { Debug.LogError("[GunFreeTest] " + e); Stop(); }
        }

        static int _lastFrame = -1;
        static void Step()
        {
            if (!EditorApplication.isPlaying || Time.frameCount == _lastFrame) return;
            _lastFrame = Time.frameCount;
            _frame++;
            var scene = SceneManager.GetActiveScene().name;

            if (scene == "Hallway" && _frame == 10 && !_started)
            {
                _started = true;
                var director = Object.FindFirstObjectByType<StoryDirector>(FindObjectsInactive.Include);
                director.StopAllCoroutines();
                var track = director.trackStory.tracks.FirstOrDefault(t => t.ending != null && t.ending.agentSilences);
                if (track == null) throw new System.Exception("no track ending with Agent Silences");
                director.agent.firstBlinkAt = 0.5f;
                var seat = Object.FindFirstObjectByType<Seat>(FindObjectsInactive.Include);
                if (seat != null && seat.eyePoint != null)   // the player is seated in the ending
                {
                    director.agent.aimTarget = seat.eyePoint;
                    var cam = Camera.main.transform;
                    var origin = cam.root;
                    origin.position += seat.eyePoint.position - cam.position;
                }
                var run = typeof(StoryDirector).GetMethod("RunTrackEnding", BindingFlags.NonPublic | BindingFlags.Instance);
                director.StartCoroutine((System.Collections.IEnumerator)run.Invoke(director, new object[] { track }));
                Debug.Log($"[GunFreeTest] started ending '{track.ending.name}' with AvoidGuns={GameSettings.AvoidGuns}");
            }
            if (scene == "Hallway" && _started && !_walkShot)
            {
                var agent = Object.FindFirstObjectByType<StoryAgent>(FindObjectsInactive.Include);
                if (agent != null && agent.gameObject.activeInHierarchy && agent.stopAt != null &&
                    Vector3.Distance(agent.transform.position, agent.stopAt.position) < 0.15f)
                {
                    _walkShot = true;
                    Debug.Log($"[GunFreeTest] agent on his mark; pistol shown: {(agent.gun != null && agent.gun.gameObject.activeInHierarchy)}");
                    Shot("hallway_walkup", agent.transform.position + Vector3.up * 1.5f);
                }
            }
            if (scene == "Cell")
            {
                if (_cellAt < 0f)
                {
                    _cellAt = Time.time;
                    var tv = Object.FindFirstObjectByType<OrientationTV>();
                    Debug.Log($"[GunFreeTest] cell loaded; meal {(tv.lastMeal != null ? tv.lastMeal.activeSelf.ToString() : "missing")}");
                }
                float t = Time.time - _cellAt;
                if (_shots == 0 && t > 4.5f) { _shots++; LogCell(); Shot("cell_tv", null); }
                if (_shots == 1 && t > 6f) { _shots++; Shot("cell_meal", new Vector3(3.3f, 0.7f, 0.3f)); }
                var menu = Object.FindFirstObjectByType<StoryEndMenu>(FindObjectsInactive.Include);
                if (!_menuShot && menu != null && menu.IsShowing)
                {
                    _menuShot = true;
                    Debug.Log($"[GunFreeTest] end menu at {t:F1}s: '{menu.labelText?.text}' / '{menu.titleText?.text}'");
                    Shot("cell_endscreen", null);
                    Stop();
                }
                if (t > 40f) { Debug.LogError("[GunFreeTest] no end menu after 40 s"); Stop(); }
            }
            if (Time.realtimeSinceStartup > 600f) { Debug.LogError("[GunFreeTest] timed out in " + scene); Stop(); }
        }

        static void LogCell()
        {
            var tv = Object.FindFirstObjectByType<OrientationTV>();
            var vp = tv.screen.GetComponent<UnityEngine.Video.VideoPlayer>();
            var cam = Camera.main.transform;
            Debug.Log($"[GunFreeTest] cell: meal shown {tv.lastMeal.activeSelf}, TV clip {(vp.clip != null ? vp.clip.name : "none")}, " +
                      $"camera at {cam.position:F2} facing {cam.forward:F2}, briefing panels hidden {!tv.choicePanel.activeSelf && !tv.endPanel.activeSelf && !tv.gunPanel.activeSelf}");
        }

        static void Shot(string name, Vector3? lookAt)
        {
            var main = Camera.main;
            var go = new GameObject("Test Camera");
            var c = go.AddComponent<Camera>();
            c.CopyFrom(main);
            c.stereoTargetEye = StereoTargetEyeMask.None;
            c.fieldOfView = 80f;
            if (lookAt.HasValue) c.transform.rotation = Quaternion.LookRotation(lookAt.Value - c.transform.position, Vector3.up);
            var rt = new RenderTexture(1280, 800, 24);
            c.targetTexture = rt; c.Render();
            RenderTexture.active = rt;
            var img = new Texture2D(1280, 800, TextureFormat.RGB24, false);
            img.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0); img.Apply();
            File.WriteAllBytes($"Logs/vxr_gunfree_{name}.png", img.EncodeToPNG());
            RenderTexture.active = null; c.targetTexture = null;
            Object.DestroyImmediate(go); Object.DestroyImmediate(rt);
        }

        static void Stop()
        {
            EditorApplication.update -= Tick;
            EditorApplication.ExitPlaymode();
        }
    }
}
