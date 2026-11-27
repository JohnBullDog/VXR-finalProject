using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace VXR.EditorTools
{
    /// <summary>Renders preview PNGs of the hallway scene and reports material/teleport stats (Logs/vxr_preview_*.png).</summary>
    public static class HallwayPreview
    {
        [MenuItem("VXR/Render Preview Images")]
        public static void Capture()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Hallway.unity");
            var shots = new (string name, Vector3 pos, Vector3 euler)[]
            {
                ("entrance", new Vector3(-0.9f, 0.65f, 1.6f), new Vector3(5, 0, 0)),
                ("midhall",  new Vector3(-0.6f, 0.65f, 15f),  new Vector3(5, 0, 0)),
                ("backroom", new Vector3(-0.2f, 0.65f, 20.5f), new Vector3(10, 0, 0)),
            };
            var camGo = new GameObject("PreviewCam");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 90; cam.nearClipPlane = 0.03f; cam.farClipPlane = 100;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            var rt = new RenderTexture(1280, 720, 24);
            cam.targetTexture = rt;
            Directory.CreateDirectory("Logs");
            foreach (var s in shots)
            {
                camGo.transform.SetPositionAndRotation(s.pos, Quaternion.Euler(s.euler));
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                tex.Apply();
                File.WriteAllBytes($"Logs/vxr_preview_{s.name}.png", tex.EncodeToPNG());
                RenderTexture.active = null;
            }
            Object.DestroyImmediate(camGo);

            var hall = GameObject.Find("Hallway");
            var rends = hall.GetComponentsInChildren<Renderer>(true);
            var mats = rends.SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct().ToList();
            int noTex = mats.Count(m => m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") == null);
            var tpType = System.AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.TeleportationArea", false))
                .FirstOrDefault(t => t != null);
            var floors = tpType == null ? new string[0] :
                hall.GetComponentsInChildren(tpType, true).Select(c => c.name + " " + ((Component)c).GetComponent<Renderer>().bounds.size.ToString("F1")).ToArray();
            File.WriteAllText("Logs/vxr_preview_report.txt",
                $"materials={mats.Count} without_base_texture={noTex}\n" +
                $"shaders={string.Join(",", mats.Select(m => m.shader.name).Distinct())}\n" +
                $"no_texture_materials={string.Join(", ", mats.Where(m => m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") == null).Select(m => m.name))}\n" +
                $"teleport_floors={string.Join(" | ", floors)}\n");
        }

        public static void CaptureBatch()
        {
            try { Capture(); EditorApplication.Exit(0); }
            catch (System.Exception ex) { Debug.LogError(ex); EditorApplication.Exit(1); }
        }
    }
}
