using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using VXR.Story;
using VXR.EditorTools.Story;

namespace VXR.EditorTools
{
    /// <summary>
    /// Renders the pause menu (as SettingsMenu.CreateDefault builds it) to Logs/vxr_pause_preview.png, plus a copy with
    /// the Movement switch pointed at (Logs/vxr_pause_preview_hover.png), in a scratch scene. Changes no scene.
    /// </summary>
    public static class PausePreview
    {
        [MenuItem("VXR/Settings/Preview Pause Menu")]
        public static void Menu() { Debug.Log("[PausePreview] " + Render()); }

        public static void Batch()
        {
            int code = 0;
            try { Debug.Log("[PausePreview] " + Render()); }
            catch (System.Exception e) { Debug.LogException(e); code = 1; }
            EditorApplication.Exit(code);
        }

        static string Render()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return "cancelled";
            var before = EditorSceneManager.GetActiveScene().path;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var menu = SettingsMenu.CreateDefault();
            menu.canvas.gameObject.SetActive(true);
            menu.effectsSlider.value = 0.8f; menu.voicesSlider.value = 1f; menu.musicSlider.value = 0.55f;

            var cam = new GameObject("Preview Camera").AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = 0.6f;
            cam.transform.position = new Vector3(0, 0, -2);
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            cam.cullingMask = 1 << 5;
            menu.canvas.worldCamera = cam;

            Directory.CreateDirectory("Logs");
            Shot(cam, menu, "Logs/vxr_pause_preview.png");
            var img = menu.movementButton.targetGraphic;
            img.canvasRenderer.SetColor(menu.movementButton.colors.highlightedColor);
            Shot(cam, menu, "Logs/vxr_pause_preview_hover.png");

            Object.DestroyImmediate(cam.gameObject);
            menu.canvas.gameObject.SetActive(false);
            EndScreens();

            if (!Application.isBatchMode && !string.IsNullOrEmpty(before)) EditorSceneManager.OpenScene(before);
            return "wrote Logs/vxr_pause_preview(_hover).png and Logs/vxr_end_preview_*.png";
        }

        // the game over menu, and two ending cards, seen from the player's eyes
        static void EndScreens()
        {
            var menu = StoryEndMenu.CreateDefault();
            var camGo = new GameObject("End Cam") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            cam.cullingMask = 1 << StoryEndMenu.MenuLayer; cam.fieldOfView = 60f; cam.nearClipPlane = 0.05f;
            var shots = new (string name, bool over, (string label, string title, string text)? card)[]
            {
                ("gameover", true, null), ("silenced", true, EndingScreens.Silenced), ("theseus", false, EndingScreens.Theseus),
            };
            foreach (var (name, over, card) in shots)
            {
                camGo.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                if (card is { } c) menu.Show(over, () => { }, over ? () => { } : (System.Action)null, c.label, c.title, c.text);
                else menu.Show(true, () => { }, () => { });
                var mt = menu.transform;
                camGo.transform.SetPositionAndRotation(mt.position - mt.forward * menu.distance, Quaternion.LookRotation(mt.forward, Vector3.up));
                Canvas.ForceUpdateCanvases();
                foreach (var t in menu.GetComponentsInChildren<TMP_Text>(true)) t.ForceMeshUpdate(true, true);
                const int w = 1400, h = 1100;
                cam.aspect = w / (float)h;
                var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
                RenderTexture.active = null; cam.targetTexture = null;
                File.WriteAllBytes($"Logs/vxr_end_preview_{name}.png", tex.EncodeToPNG());
                Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt);
                menu.Hide();
            }
            Object.DestroyImmediate(camGo);
            Object.DestroyImmediate(menu.gameObject);
        }

        static void Shot(Camera cam, SettingsMenu menu, string path)
        {
            Canvas.ForceUpdateCanvases();
            foreach (var t in menu.canvas.GetComponentsInChildren<TMP_Text>(true)) t.ForceMeshUpdate(true, true);
            const int w = 960, h = 1320;
            cam.aspect = w / (float)h;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            RenderTexture.active = null; cam.targetTexture = null;
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt);
        }
    }
}
