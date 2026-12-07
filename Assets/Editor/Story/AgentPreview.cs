using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VXR.Story;

namespace VXR.EditorTools.Story
{
    /// <summary>
    /// VXR > Story > Agent Preview Shots: plays the Hallway and stands the AAD agent at his stop mark in the Hallway with the pistol raised
    /// on the seated player and saves photos to Logs/vxr_agent_*.png: from the player's eyes, from the side, a
    /// close-up of the hand, and the muzzle flash (the aim is IK, so it needs Play mode).
    /// Batch (editor window, no -batchmode): -executeMethod VXR.EditorTools.Story.AgentPreview.Batch
    /// </summary>
    [InitializeOnLoad]
    public static class AgentPreview
    {
        const string Key = "vxr.agentpreview", ExitKey = "vxr.agentpreview.exit", PendingKey = "vxr.agentpreview.pending";
        static int _frame;
        static StoryAgent _agent;
        static Transform _eye;

        static AgentPreview()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
            if (SessionState.GetBool(PendingKey, false)) WaitThenStart();   // survived a domain reload
        }

        [MenuItem("VXR/Story/Agent Preview Shots", false, 26)]
        public static void Menu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene("Assets/Scenes/Hallway.unity");
            SessionState.SetBool(Key, true);
            EditorApplication.EnterPlaymode();
        }

        /// <summary>Needs the editor window (Play mode): Unity.exe -projectPath . -executeMethod ...AgentPreview.Batch (no -batchmode).</summary>
        public static void Batch()
        {
            SessionState.SetBool(ExitKey, true);
            SessionState.SetBool(PendingKey, true);   // started from the static constructor once the editor has settled
            WaitThenStart();
        }

        static int _wait;
        static void WaitThenStart() { _wait = 0; EditorApplication.update -= Later; EditorApplication.update += Later; }
        static void Later()
        {
            if (++_wait < 300 || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorApplication.update -= Later;
            if (!SessionState.GetBool(PendingKey, false)) return;
            SessionState.EraseBool(PendingKey);
            Menu();
        }

        static void OnPlayMode(PlayModeStateChange s)
        {
            if (s == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key, false))
            {
                SessionState.EraseBool(Key);
                _frame = 0;
                EditorApplication.update += Tick;
            }
            if (s == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(ExitKey, false))
            {
                SessionState.EraseBool(ExitKey);
                EditorApplication.Exit(0);
            }
        }

        static void Tick()
        {
            try { Step(); }
            catch (System.Exception e)
            {
                Debug.LogError("[AgentPreview] " + e);
                EditorApplication.update -= Tick;
                EditorApplication.ExitPlaymode();
            }
        }

        static void Step()
        {
            _frame++;
            if (_frame == 10)
            {
                _agent = Object.FindFirstObjectByType<StoryAgent>(FindObjectsInactive.Include);
                var seat = Object.FindFirstObjectByType<Seat>(FindObjectsInactive.Include);
                var director = Object.FindFirstObjectByType<StoryDirector>(FindObjectsInactive.Include);
                if (director != null) director.StopAllCoroutines();
                _eye = new GameObject("Preview Eye").transform;
                _eye.position = seat.eyePoint.position;
                _agent.aimTarget = _eye;
                var p = _agent.stopAt.position;
                var d = _eye.position - p; d.y = 0;
                _agent.transform.SetPositionAndRotation(p, Quaternion.LookRotation(d.normalized, Vector3.up));
                _agent.gameObject.SetActive(true);
                var l = new GameObject("Preview Light").AddComponent<Light>();
                l.type = LightType.Point; l.range = 6f; l.intensity = 3f;
                l.transform.position = Vector3.Lerp(_eye.position, p + Vector3.up * 1.6f, 0.5f) + Vector3.up * 0.6f;
            }
            if (_frame == 40)
            {
                var hand = Hand();
                Shot("ready_eye", _eye.position, hand - _eye.position, 60f);
                Shot("ready_side", hand + _agent.transform.right * 1.6f + Vector3.up * 0.1f, -_agent.transform.right, 50f);
                var hc = hand + _agent.transform.right * 0.3f + Vector3.up * 0.1f;
                Shot("ready_hand", hc, hand - hc, 40f);
            }
            if (_frame > 40 && _frame < 100) _agent.PreviewAim(1f);
            if (_frame == 100)
            {
                var hand = Hand();
                var fwd = _agent.transform.forward; var right = _agent.transform.right;
                Shot("eye", _eye.position, hand - _eye.position, 60f);
                Shot("side", hand + right * 1.6f + Vector3.up * 0.1f, -right, 50f);
                var hc = hand + right * 0.3f + Vector3.up * 0.1f + fwd * 0.05f;
                Shot("hand", hc, hand - hc, 40f);
                _agent.Flash(true);
                Shot("flash", _eye.position, hand - _eye.position, 60f);
                Shot("flash_side", hand + right * 1.6f + Vector3.up * 0.1f, -right, 50f);
                Debug.Log("[AgentPreview] done -> Logs/vxr_agent_*.png");
                EditorApplication.update -= Tick;
                EditorApplication.ExitPlaymode();
            }
        }

        static Vector3 Hand() => _agent.animator.GetBoneTransform(HumanBodyBones.RightHand).position;

        static void Shot(string name, Vector3 pos, Vector3 fwd, float fov)
        {
            var go = new GameObject("Preview Cam");
            var cam = go.AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(fwd.normalized, Vector3.up));
            cam.fieldOfView = fov; cam.nearClipPlane = 0.02f; cam.farClipPlane = 60f;
            var rt = new RenderTexture(960, 720, 24);
            cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt;
            var img = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            img.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); img.Apply();
            File.WriteAllBytes($"Logs/vxr_agent_{name}.png", img.EncodeToPNG());
            RenderTexture.active = null; cam.targetTexture = null;
            Object.DestroyImmediate(rt); Object.DestroyImmediate(img); Object.DestroyImmediate(go);
        }
    }
}
