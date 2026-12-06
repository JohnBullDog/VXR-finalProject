using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace VXR.EditorTools
{
    /// <summary>
    /// Surveys a room of the Hallway around a point (default: the back storage room, at the termination order): its
    /// extent (raycasts to the walls), every renderer inside, and lit pictures from its corners (Logs/vxr_room_*.png,
    /// report Logs/vxr_room.txt). For dressing rooms. Batch: ... -executeMethod VXR.EditorTools.BackRoomSurvey.Batch
    /// Env VXR_ROOM_AT="x,y,z" surveys somewhere else.
    /// </summary>
    public static class BackRoomSurvey
    {
        public static void Batch()
        {
            int code = 0;
            try { EditorSceneManager.OpenScene("Assets/Scenes/Hallway.unity"); Debug.Log(Run()); }
            catch (System.Exception e) { Debug.LogError(e); code = 1; }
            EditorApplication.Exit(code);
        }

        public static string Run()
        {
            Physics.SyncTransforms();
            var sb = new StringBuilder();
            Vector3 at;
            var env = System.Environment.GetEnvironmentVariable("VXR_ROOM_AT");
            if (!string.IsNullOrEmpty(env)) { var p = env.Split(',').Select(float.Parse).ToArray(); at = new Vector3(p[0], p[1], p[2]); }
            else
            {
                var c5 = Object.FindObjectsByType<RecordData>(FindObjectsInactive.Include, FindObjectsSortMode.None).First(r => r.name.Contains("C5"));
                at = c5.transform.position;
            }
            // floor and ceiling under/over the point, then walls at chest height
            float floor = Physics.Raycast(at + Vector3.up * 0.2f, Vector3.down, out var fh, 5f) ? fh.point.y : at.y - 1f;
            // step off the computer: find floor by casting from above the point at an offset if we hit the computer
            var chest = new Vector3(at.x, floor + 1.2f, at.z);
            float ceil = Physics.Raycast(chest, Vector3.up, out var ch, 6f) ? ch.point.y : floor + 3f;
            Vector3[] dirs = { Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
            var ext = dirs.Select(d => Physics.Raycast(chest, d, out var h, 30f) ? (h.distance, h.collider.name) : (30f, "none")).ToArray();
            sb.AppendLine($"point {at:F2}, floor y {floor:F2} ({fh.collider?.name}), ceiling y {ceil:F2} ({ch.collider?.name})");
            for (int i = 0; i < 4; i++) sb.AppendLine($"  {dirs[i]}: wall at {ext[i].Item1:F2} m ({ext[i].Item2})");
            var min = new Vector3(at.x - ext[1].Item1, floor - 0.05f, at.z - ext[3].Item1);
            var max = new Vector3(at.x + ext[0].Item1, ceil + 0.05f, at.z + ext[2].Item1);
            var room = new Bounds((min + max) / 2, max - min);
            sb.AppendLine($"room bounds {min:F2} .. {max:F2} (size {room.size:F2})");
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.enabled && room.Intersects(r.bounds)).OrderBy(r => r.bounds.center.z))
                sb.AppendLine($"  {Path(r.transform)}  centre {r.bounds.center:F2} size {r.bounds.size:F2}");

            // pictures: from each corner, eye height, looking at the far corner; a light so the dark room shows
            var lightGo = new GameObject("Survey Light"); var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point; l.range = 12f; l.intensity = 3f; lightGo.transform.position = room.center + Vector3.up * 0.8f;
            var amb = RenderSettings.ambientLight; RenderSettings.ambientLight = new Color(0.4f, 0.4f, 0.42f);
            float eye = floor + 1.6f; int n = 0;
            foreach (var c in new[] { new Vector3(min.x + 0.3f, eye, min.z + 0.3f), new Vector3(max.x - 0.3f, eye, max.z - 0.3f),
                                      new Vector3(min.x + 0.3f, eye, max.z - 0.3f), new Vector3(max.x - 0.3f, eye, min.z + 0.3f) })
            {
                var look = new Vector3(room.center.x * 2 - c.x, floor + 0.7f, room.center.z * 2 - c.z);
                Shot($"vxr_room_{n++}", c, look);
            }
            RenderSettings.ambientLight = amb; Object.DestroyImmediate(lightGo);
            File.WriteAllText("Logs/vxr_room.txt", sb.ToString());
            return sb.ToString();
        }

        internal static void Shot(string name, Vector3 pos, Vector3 look)
        {
            var go = new GameObject("Survey Camera"); var cam = go.AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(look - pos, Vector3.up));
            cam.fieldOfView = 90f; cam.nearClipPlane = 0.05f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            var rt = new RenderTexture(1280, 800, 24); cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt; var img = new Texture2D(1280, 800, TextureFormat.RGB24, false);
            img.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0); img.Apply();
            File.WriteAllBytes($"Logs/{name}.png", img.EncodeToPNG());
            RenderTexture.active = null; cam.targetTexture = null; Object.DestroyImmediate(go);
        }

        static string Path(Transform t) { var s = t.name; for (var p = t.parent; p != null; p = p.parent) s = p.name + "/" + s; return s; }
    }
}
