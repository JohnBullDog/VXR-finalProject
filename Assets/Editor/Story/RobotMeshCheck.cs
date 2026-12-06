using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VXR.Story;

namespace VXR.EditorTools
{
    /// <summary>
    /// Plays the Hallway and photographs the desk robot with the swapped mesh (VXR > Story > Swap Robot Mesh): seated,
    /// standing up, then the rampage run. Logs how far the new mesh's head is from the rig's head each time (should be a
    /// few cm) and whether the old mesh stayed hidden. Writes Logs/vxr_robotmesh_*.png.
    /// Unity.exe -projectPath . -executeMethod VXR.EditorTools.RobotMeshCheck.Batch (GUI: play mode + rendering)
    /// </summary>
    [InitializeOnLoad]
    public static class RobotMeshCheck
    {
        const string PendingKey = "vxr.robotmeshcheck.pending", ActiveKey = "vxr.robotmeshcheck.active", ExitKey = "vxr.robotmeshcheck.exit";
        static double _readyAt;
        static int _frame;
        static float _t0;
        static int _step;

        static RobotMeshCheck()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(PendingKey, false)) Arm();
        }

        [MenuItem("VXR/Story/Check Swapped Robot Mesh", false, 31)]
        public static void Menu() { SessionState.SetBool(PendingKey, true); Arm(); }

        public static void Batch() { SessionState.SetBool(PendingKey, true); SessionState.SetBool(ExitKey, true); Arm(); }

        static void Arm()
        {
            _readyAt = EditorApplication.timeSinceStartup + 5.0;
            EditorApplication.update -= Later; EditorApplication.update += Later;
        }

        static void Later()
        {
            if (EditorApplication.timeSinceStartup < _readyAt || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorApplication.update -= Later;
            if (!SessionState.GetBool(PendingKey, false)) return;
            SessionState.EraseBool(PendingKey);
            SessionState.SetBool(ActiveKey, true);
            EditorSceneManager.OpenScene("Assets/Scenes/Hallway.unity");
            // the editor may still restore its last scene after this: play mode starts in the Hallway regardless
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/Hallway.unity");
            EditorApplication.EnterPlaymode();
        }

        static void OnPlayMode(PlayModeStateChange s)
        {
            if (!SessionState.GetBool(ActiveKey, false)) return;
            if (s == PlayModeStateChange.EnteredPlayMode) { _frame = 0; _step = 0; _t0 = 0f; EditorApplication.update += Tick; }
            if (s == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.EraseBool(ActiveKey);
                EditorSceneManager.playModeStartScene = null;
                Debug.Log("[RobotMeshCheck] finished");
                if (SessionState.GetBool(ExitKey, false)) { SessionState.EraseBool(ExitKey); EditorApplication.Exit(0); }
            }
        }

        static int _last = -1;
        static void Tick()
        {
            try
            {
                if (!EditorApplication.isPlaying || Time.frameCount == _last) return;
                _last = Time.frameCount; _frame++;
                if (_frame < 10) return;
                var director = Object.FindFirstObjectByType<StoryDirector>(FindObjectsInactive.Include);
                if (director == null || director.robot == null) { if (_frame > 300) throw new System.Exception("no Story Director / robot"); return; }
                var robot = director.robot;
                if (_t0 <= 0f)
                {
                    director.StopAllCoroutines();
                    _t0 = Time.time;
                    var rm = robot.GetComponentInChildren<RetargetedMesh>(true);
                    Debug.Log($"[RobotMeshCheck] swapped mesh present {rm != null}, enabled {(rm != null && rm.enabled)}");
                }
                float t = Time.time - _t0;
                if (_step == 0 && t > 2f) { Report("seated", robot); _step++; robot.Trigger("Stand"); }
                else if (_step == 1 && t > 6f) { Report("standing", robot); _step++; director.StartCoroutine(director.rampage.Rampage(director)); _t0 = Time.time - 6f; }
                else if (_step == 2 && t > 9.5f) { Report("rampage_run", robot); _step++; }
                else if (_step == 3 && t > 12.5f) { Report("rampage_late", robot); _step++; EditorApplication.update -= Tick; EditorApplication.ExitPlaymode(); }
            }
            catch (System.Exception e) { Debug.LogError("[RobotMeshCheck] " + e); EditorApplication.update -= Tick; EditorApplication.ExitPlaymode(); }
        }

        static void Report(string name, StoryRobot robot)
        {
            var rm = robot.GetComponentInChildren<RetargetedMesh>(true);
            var rigHead = robot.animator.GetBoneTransform(HumanBodyBones.Head);
            Transform newHead = null;
            if (rm != null)
                foreach (var tr in rm.GetComponentsInChildren<Transform>()) if (tr.name.EndsWith("Head")) { newHead = tr; break; }
            bool oldShown = false;
            if (rm != null) foreach (var r in rm.hidden) if (r != null && r.enabled) oldShown = true;
            float d = rigHead != null && newHead != null ? Vector3.Distance(rigHead.position, newHead.position) : -1f;
            Debug.Log($"[RobotMeshCheck] {name}: rig head {rigHead?.position:F2}, new mesh head {newHead?.position:F2} (off by {d:F3} m), old mesh shown {oldShown}");

            var focus = rigHead != null ? rigHead.position + Vector3.down * 0.5f : robot.transform.position + Vector3.up;
            var fwd = robot.transform.forward;
            var camPos = focus + fwd * 2.4f + robot.transform.right * 0.9f + Vector3.up * 0.3f;
            var go = new GameObject("Check Camera");
            var c = go.AddComponent<Camera>();
            c.fieldOfView = 55f; c.nearClipPlane = 0.05f;
            c.transform.SetPositionAndRotation(camPos, Quaternion.LookRotation(focus - camPos, Vector3.up));
            var light = new GameObject("Check Light").AddComponent<Light>();
            light.type = LightType.Directional; light.intensity = 1.1f; light.transform.rotation = Quaternion.LookRotation(focus - camPos + Vector3.down);
            var rt = new RenderTexture(960, 720, 24);
            c.targetTexture = rt; c.Render();
            RenderTexture.active = rt;
            var img = new Texture2D(960, 720, TextureFormat.RGB24, false);
            img.ReadPixels(new Rect(0, 0, 960, 720), 0, 0); img.Apply();
            File.WriteAllBytes($"Logs/vxr_robotmesh_{name}.png", img.EncodeToPNG());
            RenderTexture.active = null; c.targetTexture = null;
            Object.DestroyImmediate(go); Object.DestroyImmediate(light.gameObject); Object.DestroyImmediate(rt);
        }
    }
}
