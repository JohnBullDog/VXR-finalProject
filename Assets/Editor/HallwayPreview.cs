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
            // advance dust / fog wisps so they're mid-fall in the stills
            var psInfo = new System.Text.StringBuilder();
            foreach (var ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
            {
                ps.Simulate(20f, true, true);
                var pr = ps.GetComponent<ParticleSystemRenderer>();
                psInfo.Append($"{ps.name}: count={ps.particleCount} pos={ps.transform.position} mat={(pr.sharedMaterial ? pr.sharedMaterial.shader.name : "none")}\n");
            }
            File.WriteAllText("Logs/vxr_preview_particles.txt", psInfo.ToString());

            var camGo = new GameObject("PreviewCam");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 90; cam.nearClipPlane = 0.03f; cam.farClipPlane = 100;
            cam.clearFlags = RenderSettings.skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            var rt = new RenderTexture(1280, 720, 24);
            cam.targetTexture = rt;
            Directory.CreateDirectory("Logs");
            void Shoot(string name, Vector3 pos, Vector3 euler)
            {
                camGo.transform.SetPositionAndRotation(pos, Quaternion.Euler(euler));
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                tex.Apply();
                File.WriteAllBytes($"Logs/vxr_preview_{name}.png", tex.EncodeToPNG());
                RenderTexture.active = null;
            }
            foreach (var s in shots) Shoot(s.name, s.pos, s.euler);

            // Seated at the bench looking across the table, flicker light off and at peak
            var flicker = Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                                .FirstOrDefault(l => l.name.EndsWith("_Flicker"));
            var benchPos = new Vector3(0f, 0.27f, 22.32f);
            var benchRot = new Vector3(9f, 0f, 0f);
            cam.fieldOfView = 80;
            var passing = Object.FindFirstObjectByType<VXR.PassingLightLoop>();
            if (passing != null && passing.spot != null) passing.spot.enabled = false;
            float peak = flicker != null ? flicker.intensity : 0f;
            if (flicker != null)
            {
                flicker.intensity = 0f; Shoot("bench_off", benchPos, benchRot);
                flicker.intensity = peak; Shoot("bench_on", benchPos, benchRot);
                flicker.intensity = 0f;
            }
            else Shoot("bench_on", benchPos, benchRot);

            // Passing car light at points along its pass (flicker off)
            if (passing != null && passing.spot != null)
            {
                passing.spot.enabled = true;
                foreach (var pct in new[] { 15, 25 })
                {
                    passing.Place(pct / 100f);
                    Shoot($"pass_bench_{pct}", benchPos, benchRot);
                }
                // Window-frame shadow: same shots with the frame on and off
                var frame = passing.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(r => r.name == "WindowFrameShadow");
                void FramePair(string name, Vector3 pos, Vector3 rot)
                {
                    Shoot(name + "_frame", pos, rot);
                    if (frame != null) { frame.enabled = false; Shoot(name + "_noframe", pos, rot); frame.enabled = true; }
                }
                cam.fieldOfView = 100;
                passing.Place(0.44f);
                FramePair("wall", new Vector3(-1.5f, 0.6f, 14f), new Vector3(10, 90, 0));
                {   // close-range: light 3.5 m from the right wall, aimed straight at it
                    var lt = passing.spot.transform;
                    var keepPos = passing.transform.position; var keepRot = lt.rotation;
                    passing.transform.position = new Vector3(-1.3f, 0.8f, 14f);
                    lt.rotation = Quaternion.LookRotation(Vector3.right);
                    passing.spot.intensity = passing.peakIntensity * 0.3f;
                    FramePair("close", new Vector3(-2.2f, 0.9f, 14f), new Vector3(0, 90, 0));
                    passing.transform.position = keepPos; lt.rotation = keepRot;
                }
                cam.fieldOfView = 80;
                passing.Place(0.25f);
                FramePair("bench", benchPos, benchRot);
                // in the hall, as the car passes the first window: light should only come in through the openings
                cam.fieldOfView = 100;
                foreach (var pct in new[] { 56, 62, 68 })
                {
                    passing.Place(pct / 100f);
                    Shoot($"pass_window_{pct}", new Vector3(-0.6f, 0.9f, 5.5f), new Vector3(18, 25, 0));
                }
                // looking out through the first window at the street
                var winPos = new Vector3(-3.0f, 0.7f, 8.6f); var winRot = new Vector3(2, -90, 0);
                passing.spot.enabled = false;
                Shoot("street_window_dark", winPos, winRot);
                Shoot("window_glass_close", new Vector3(-3.9f, 0.9f, 8.4f), new Vector3(0, -90, 0));
                {   // rain on the glass, very close, with the headlight just outside (glints) and without
                    var keepP = passing.transform.position; var keepR = passing.spot.transform.rotation; float keepI = passing.spot.intensity;
                    passing.transform.position = new Vector3(-6.4f, 0.6f, 9.6f);
                    passing.spot.transform.rotation = Quaternion.LookRotation(new Vector3(0.9f, 0.05f, -0.4f));
                    passing.spot.intensity = passing.peakIntensity * 0.5f; passing.spot.enabled = true;
                    Shoot("rain_glass_lit", new Vector3(-4.0f, 0.9f, 8.6f), new Vector3(2, -100, 0));
                    passing.spot.enabled = false;
                    Shoot("rain_glass_dark", new Vector3(-4.0f, 0.9f, 8.6f), new Vector3(2, -100, 0));
                    passing.transform.position = keepP; passing.spot.transform.rotation = keepR; passing.spot.intensity = keepI;
                }
                {   // debug: fog off + grey ambient, only to check where the street sits
                    bool fog = RenderSettings.fog; var amb = RenderSettings.ambientLight;
                    RenderSettings.fog = false; RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.6f);
                    Shoot("street_window_debuglit", winPos, winRot);
                    RenderSettings.fog = fog; RenderSettings.ambientLight = amb;
                }
                {   // outside, above the grass, looking across at the buildings (like a Scene-view check of the walls)
                    bool fog = RenderSettings.fog; var amb = RenderSettings.ambientLight; float fov = cam.fieldOfView;
                    RenderSettings.fog = false; RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.6f);
                    cam.fieldOfView = 70;
                    var from = new Vector3(-12f, 10f, -6f);
                    Shoot("street_side_debuglit", from, Quaternion.LookRotation(new Vector3(-38f, 6f, 14f) - from).eulerAngles);
                    var from2 = new Vector3(-60f, 12f, 30f);   // from behind the buildings
                    Shoot("street_back_debuglit", from2, Quaternion.LookRotation(new Vector3(-36f, 6f, 10f) - from2).eulerAngles);
                    RenderSettings.fog = fog; RenderSettings.ambientLight = amb; cam.fieldOfView = fov;
                }
                {   // zoomed on the buildings across the street: old camera range vs the new VR clip range
                    float fov = cam.fieldOfView, nearC = cam.nearClipPlane, farC = cam.farClipPlane;
                    cam.fieldOfView = 28;
                    var zoomRot = new Vector3(-6, -90, 0);
                    cam.nearClipPlane = 0.01f; cam.farClipPlane = 1000f;
                    Shoot("street_zoom_oldclip", winPos, zoomRot);
                    cam.nearClipPlane = VXR.EditorTools.HallwayStreet.VRNearClip; cam.farClipPlane = VXR.EditorTools.HallwayStreet.VRFarClip;
                    Shoot("street_zoom_newclip", winPos, zoomRot);
                    cam.fieldOfView = fov; cam.nearClipPlane = nearC; cam.farClipPlane = farC;
                }
                passing.spot.enabled = true;
                // the truck driving past the first window (z ~ 10)
                passing.Place(0.65f);
                Shoot("truck_window", winPos, new Vector3(4, -100, 0));
                {
                    bool fog = RenderSettings.fog; var amb = RenderSettings.ambientLight;
                    RenderSettings.fog = false; RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.6f);
                    Shoot("truck_window_debuglit", winPos, new Vector3(4, -100, 0));
                    var outside = new Vector3(-10.4f, 0.4f, 4.0f);   // far lane of the road, looking back at the truck
                    Shoot("truck_outside_debuglit", outside, Quaternion.LookRotation(passing.transform.position + new Vector3(0, -0.3f, 1.8f) - outside).eulerAngles);
                    RenderSettings.fog = fog; RenderSettings.ambientLight = amb;
                }
                // from the road, looking up over the hallway roof toward the moon
                var road = new Vector3(-10.4f, 0.0f, 16f);
                Shoot("sky_from_road", road, Quaternion.LookRotation(VXR.EditorTools.NightSky.HallwayStreetMoonDirection() + new Vector3(0, -0.15f, 0)).eulerAngles);
                foreach (var pct in new[] { 55, 63 })
                {
                    passing.Place(pct / 100f);
                    Shoot($"street_window_car_{pct}", winPos, winRot);
                }
                cam.fieldOfView = 80;
                // looking down at the table as the car light sweeps past (realtime shadows of desk items / character)
                foreach (var pct in new[] { 18, 22, 26, 30 })
                {
                    passing.Place(pct / 100f);
                    Shoot($"pass_table_{pct}", new Vector3(0.6f, 1.4f, 21.3f), new Vector3(38, -12, 0));
                }
                cam.fieldOfView = 90;
                foreach (var pct in new[] { 45, 65 })
                {
                    passing.Place(pct / 100f);
                    Shoot($"pass_hall_{pct}", new Vector3(-0.9f, 0.65f, 1.6f), new Vector3(5, 0, 0));
                }
            }
            if (flicker != null) flicker.intensity = peak;

            // Computer screen: off, and showing a still frame from a clip (VideoPlayer doesn't run in edit mode)
            var vs = Object.FindFirstObjectByType<VXR.VideoScreen>();
            if (vs != null && vs.screen != null)
            {
                var sr = vs.screen;
                var keep = sr.sharedMaterial;
                var compPos = sr.transform.position - sr.transform.forward * 0.55f + Vector3.up * 0.12f;
                var compRot = Quaternion.LookRotation(sr.transform.position - compPos).eulerAngles;
                cam.fieldOfView = 60;
                var off = new Material(keep); off.SetColor("_BaseColor", vs.offColor); sr.sharedMaterial = off;
                Shoot("computer_off", compPos, compRot);
                if (File.Exists("Logs/screen_test_frame.png"))
                {
                    var frame = new Texture2D(2, 2); frame.LoadImage(File.ReadAllBytes("Logs/screen_test_frame.png"));
                    var on = new Material(keep); on.SetTexture("_BaseMap", frame); on.SetColor("_BaseColor", Color.white);
                    sr.sharedMaterial = on;
                    Shoot("computer_on", compPos, compRot);
                    cam.fieldOfView = 80;
                    Shoot("bench_screen_on", benchPos, benchRot);
                }
                sr.sharedMaterial = keep;
                cam.fieldOfView = 90;
            }            Object.DestroyImmediate(camGo);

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
