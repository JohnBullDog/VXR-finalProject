using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace VXR.EditorTools
{
    /// <summary>
    /// VXR > Story > Check Record Locations: for every record in the open scene, what it lies on, what's near it, and
    /// a picture of it from a step away (Logs/vxr_record_&lt;name&gt;.png), so the "where it is" in the prompts can be
    /// checked against what the player actually sees. Report: Logs/vxr_record_locations.txt.
    /// Batch (needs graphics): Unity.exe -batchmode -projectPath . -executeMethod VXR.EditorTools.RecordLocationCheck.Batch
    /// </summary>
    public static class RecordLocationCheck
    {
        [MenuItem("VXR/Story/Check Record Locations", false, 90)]
        public static void Menu() { Debug.Log(Run()); EditorUtility.RevealInFinder("Logs/vxr_record_locations.txt"); }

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
            var records = Object.FindObjectsByType<RecordData>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                                .OrderBy(r => r.name).ToList();
            foreach (var rec in records)
            {
                var p = rec.transform.position;
                var own = rec.GetComponentsInChildren<Collider>(true);
                string under = "nothing";
                var hits = Physics.RaycastAll(p + Vector3.up * 0.3f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore)
                                  .Where(h => !own.Contains(h.collider)).OrderBy(h => h.distance).ToList();
                var down = Physics.RaycastAll(p + Vector3.up * 0.3f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore).Where(h => !own.Contains(h.collider)).ToList();
                float floorY = down.Count > 0 ? down.Min(h => h.point.y) : p.y;
                if (hits.Count > 0)
                {
                    var sup = hits[0].collider.bounds;
                    under = $"{Path(hits[0].collider.transform)} (size {sup.size.x:F2} x {sup.size.y:F2} x {sup.size.z:F2} m, " +
                            $"its top {hits[0].point.y - floorY:F2} m above the floor)";
                }
                var chairs = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)
                    .Where(r => r.name.ToLower().Contains("chair") && r.bounds.SqrDistance(p) < 3f * 3f)
                    .Select(r => $"{r.name} ({Mathf.Sqrt(r.bounds.SqrDistance(p)):F1} m)");
                var near = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)
                    .Where(r => r.enabled && !r.transform.IsChildOf(rec.transform) && r.bounds.SqrDistance(p) < 1.2f * 1.2f)
                    .OrderBy(r => r.bounds.SqrDistance(p)).Take(8).Select(r => $"{r.name} ({Mathf.Sqrt(r.bounds.SqrDistance(p)):F2} m)");
                sb.AppendLine($"{rec.name}\n  at {p:F2}\n  description: {rec.description}\n  on: {under}\n  near: {string.Join(", ", near)}\n  chairs within 3 m: {string.Join(", ", chairs)}");

                // a picture from 1.6 m away, eye height, from the open side
                Vector3 best = Vector3.forward; float bestD = -1;
                for (int a = 0; a < 16; a++)
                {
                    var dir = Quaternion.Euler(0, a * 22.5f, 0) * Vector3.forward;
                    var eye = p + dir * 1.6f; eye.y = Mathf.Max(p.y + 0.5f, floorY + 1.65f);
                    float d = Physics.Linecast(eye, p + Vector3.up * 0.05f, out var h, ~0, QueryTriggerInteraction.Ignore) && !own.Contains(h.collider) ? h.distance : 99f;
                    if (d > bestD) { bestD = d; best = dir; }
                }
                var camPos = p + best * 1.6f; camPos.y = Mathf.Max(p.y + 0.5f, floorY + 1.65f);
                string file = string.Concat(rec.name.Where(char.IsLetterOrDigit));
                file = file.Substring(0, Mathf.Min(24, file.Length));
                Shot($"Logs/vxr_record_{file}.png", camPos, p);
                var wide = p + best * 3.5f; wide.y = floorY + 1.7f;   // where the player would stand and look for it
                Shot($"Logs/vxr_record_{file}_wide.png", wide, p);
            }
            File.WriteAllText("Logs/vxr_record_locations.txt", sb.ToString());
            return sb.ToString();
        }

        static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;

        static void Shot(string file, Vector3 pos, Vector3 target)
        {
            var go = new GameObject("Record Check Camera");
            var cam = go.AddComponent<Camera>();
            cam.transform.position = pos; cam.transform.LookAt(target);
            cam.fieldOfView = 70f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 60f;
            var light = go.AddComponent<Light>(); light.type = LightType.Spot; light.range = 6f; light.spotAngle = 70f; light.intensity = 3f;
            var rt = new RenderTexture(960, 600, 24);
            cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt;
            var img = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            img.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); img.Apply();
            File.WriteAllBytes(file, img.EncodeToPNG());
            RenderTexture.active = null; cam.targetTexture = null;
            Object.DestroyImmediate(go);
        }
    }
}
