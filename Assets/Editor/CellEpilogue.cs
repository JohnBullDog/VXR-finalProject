using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Video;

namespace VXR.EditorTools
{
    /// <summary>
    /// VXR > Cell > Add Gun-Free Epilogue: adds the gun-free Silenced ending (GameSettings.AvoidGuns) to the open Cell
    /// scene without rebuilding it: a last meal on the desk (hidden until the epilogue), where the player stands, the
    /// execution order clip (Tools/MakeExecutionOrder.py) for the TV, and the content question on the TV panel.
    /// Build Cell Scene does the same. Run again to replace them.
    /// Batch: Unity.exe -batchmode -quit -projectPath . -executeMethod VXR.EditorTools.CellSetup.EpilogueBatch
    /// Preview (needs graphics): ... -executeMethod VXR.EditorTools.CellSetup.EpiloguePreviewBatch  (Logs/vxr_epilogue_*.png)
    /// </summary>
    public static partial class CellSetup
    {
        const string CourtOrderClip = "Assets/Story/Cell/Epilogue/EXECUTION_CourtOrder.mp4";
        // the desk (Cell_08_Wood) top is at y 0.675, x 2.655..4.054, z 0.093..1.006; the tray goes in the clear spot
        // between the desk lamp and the mug, at the front edge
        static readonly Vector3 TrayCenter = new Vector3(3.30f, 0.676f, 0.30f);
        static readonly Vector3 EpilogueStand = new Vector3(1.95f, FloorY, -0.45f);
        static readonly Vector3 EpilogueLookAt = new Vector3(2.3f, 1.0f, 0.65f);   // between the TV and the meal

        [MenuItem("VXR/Cell/Add Gun-Free Epilogue", false, 6)]
        public static void EpilogueMenu()
        {
            var s = EditorSceneManager.OpenScene(ScenePath);
            var tv = Object.FindFirstObjectByType<OrientationTV>();
            string msg = tv != null ? AddEpilogue(tv) : "No Orientation TV in the Cell scene: run Build Cell Scene.";
            if (tv != null) EditorSceneManager.SaveScene(s);
            EditorUtility.DisplayDialog("Cell", msg, "OK");
        }

        public static void EpilogueBatch()
        {
            int code = 0;
            try
            {
                var s = EditorSceneManager.OpenScene(ScenePath);
                var tv = Object.FindFirstObjectByType<OrientationTV>();
                if (tv == null) throw new System.Exception("no Orientation TV in " + ScenePath);
                Debug.Log("[Cell] " + AddEpilogue(tv));
                EditorSceneManager.SaveScene(s);
            }
            catch (System.Exception e) { Debug.LogError("[Cell] epilogue failed: " + e); code = 1; }
            EditorApplication.Exit(code);
        }

        public static string AddEpilogue(OrientationTV tv)
        {
            var log = new System.Text.StringBuilder();
            foreach (var n in new[] { "Last Meal", "Epilogue Start" })
                for (var old = GameObject.Find(n); old != null; old = GameObject.Find(n)) Object.DestroyImmediate(old);
            if (tv.lastMeal != null) Object.DestroyImmediate(tv.lastMeal);

            tv.lastMeal = BuildMeal();
            tv.lastMeal.SetActive(false);

            var start = new GameObject("Epilogue Start").transform;
            var look = EpilogueLookAt - EpilogueStand; look.y = 0;
            start.SetPositionAndRotation(EpilogueStand, Quaternion.LookRotation(look.normalized, Vector3.up));
            tv.epilogueStart = start;

            tv.courtOrderClip = AssetDatabase.LoadAssetAtPath<VideoClip>(CourtOrderClip);
            log.AppendLine(tv.courtOrderClip != null ? "court order clip set" : $"{CourtOrderClip} not found: run Tools/MakeExecutionOrder.py");

            if (tv.gunPanel != null) Object.DestroyImmediate(tv.gunPanel);
            OrientationTV.CreateGunPanel(tv);
            log.Append("last meal on the desk, epilogue start, content question on the TV panel");
            EditorUtility.SetDirty(tv);
            return log.ToString();
        }

        // ------------------------------------------------------------------ the last meal (primitives)

        static GameObject BuildMeal()
        {
            var root = new GameObject("Last Meal");
            root.transform.SetPositionAndRotation(TrayCenter, Quaternion.Euler(0, -8f, 0));
            var t = root.transform;
            var tray = Mat("Meal_Tray", new Color(0.36f, 0.4f, 0.42f), 0.1f, 0.35f);
            var plate = Mat("Meal_Plate", new Color(0.92f, 0.92f, 0.9f), 0f, 0.7f);
            var bun = Mat("Meal_Bun", new Color(0.74f, 0.47f, 0.2f), 0f, 0.35f);
            var patty = Mat("Meal_Patty", new Color(0.24f, 0.13f, 0.07f), 0f, 0.25f);
            var cheese = Mat("Meal_Cheese", new Color(0.98f, 0.72f, 0.14f), 0f, 0.5f);
            var lettuce = Mat("Meal_Lettuce", new Color(0.36f, 0.62f, 0.2f), 0f, 0.45f);
            var fry = Mat("Meal_Fry", new Color(0.98f, 0.8f, 0.36f), 0f, 0.35f);
            var red = Mat("Meal_RedPaper", new Color(0.72f, 0.1f, 0.08f), 0f, 0.3f);
            var white = Mat("Meal_WhitePaper", new Color(0.88f, 0.87f, 0.84f), 0f, 0.2f);
            var cake = Mat("Meal_Cake", new Color(0.32f, 0.17f, 0.09f), 0f, 0.4f);
            var steel = Mat("Meal_Steel", new Color(0.7f, 0.71f, 0.72f), 0.9f, 0.6f);

            Box(t, "Tray", new Vector3(0, 0.006f, 0), new Vector3(0.44f, 0.012f, 0.31f), tray);
            Box(t, "Tray Rim L", new Vector3(-0.215f, 0.016f, 0), new Vector3(0.01f, 0.012f, 0.31f), tray);
            Box(t, "Tray Rim R", new Vector3(0.215f, 0.016f, 0), new Vector3(0.01f, 0.012f, 0.31f), tray);
            Box(t, "Tray Rim F", new Vector3(0, 0.016f, -0.15f), new Vector3(0.44f, 0.012f, 0.01f), tray);
            Box(t, "Tray Rim B", new Vector3(0, 0.016f, 0.15f), new Vector3(0.44f, 0.012f, 0.01f), tray);

            // burger on a plate
            var p = new Vector3(-0.08f, 0.012f, -0.01f);
            Cyl(t, "Plate", p + new Vector3(0, 0.006f, 0), 0.23f, 0.012f, plate);
            Cyl(t, "Bun Bottom", p + new Vector3(0, 0.025f, 0), 0.11f, 0.026f, bun);
            Cyl(t, "Patty", p + new Vector3(0, 0.046f, 0), 0.118f, 0.018f, patty);
            var ch = Box(t, "Cheese", p + new Vector3(0, 0.057f, 0), new Vector3(0.105f, 0.004f, 0.105f), cheese);
            ch.transform.localRotation = Quaternion.Euler(0, 40f, 0);
            Cyl(t, "Lettuce", p + new Vector3(0, 0.062f, 0), 0.122f, 0.006f, lettuce);
            Sphere(t, "Bun Top", p + new Vector3(0, 0.07f, 0), new Vector3(0.112f, 0.06f, 0.112f), bun);

            // fries in a paper carton
            var f = new Vector3(0.12f, 0.012f, -0.075f);
            Box(t, "Fries Carton", f + new Vector3(0, 0.035f, 0), new Vector3(0.075f, 0.07f, 0.04f), red);
            var rng = new System.Random(4471);
            for (int i = 0; i < 11; i++)
            {
                float x = (float)(rng.NextDouble() - 0.5) * 0.06f, z = (float)(rng.NextDouble() - 0.5) * 0.026f;
                var fr = Box(t, "Fry", f + new Vector3(x, 0.08f + (float)rng.NextDouble() * 0.015f, z), new Vector3(0.008f, 0.07f, 0.008f), fry);
                fr.transform.localRotation = Quaternion.Euler((float)(rng.NextDouble() - 0.5) * 24f, (float)rng.NextDouble() * 90f, (float)(rng.NextDouble() - 0.5) * 24f);
            }

            // a drink: paper cup, lid, straw
            var c = new Vector3(0.13f, 0.012f, 0.07f);
            Cyl(t, "Cup", c + new Vector3(0, 0.065f, 0), 0.075f, 0.13f, white);
            Cyl(t, "Cup Band", c + new Vector3(0, 0.07f, 0), 0.0765f, 0.035f, red);
            Cyl(t, "Lid", c + new Vector3(0, 0.133f, 0), 0.079f, 0.007f, white);
            var straw = Cyl(t, "Straw", c + new Vector3(0.006f, 0.17f, 0.004f), 0.007f, 0.09f, red);
            straw.transform.localRotation = Quaternion.Euler(8f, 0, -10f);

            // a slice of cake on a napkin, with a fork
            var k = new Vector3(0.01f, 0.012f, 0.1f);
            Box(t, "Napkin", k + new Vector3(0, 0.0015f, 0), new Vector3(0.11f, 0.003f, 0.09f), white);
            var slice = Box(t, "Cake", k + new Vector3(-0.005f, 0.026f, 0), new Vector3(0.07f, 0.045f, 0.045f), cake);
            slice.transform.localRotation = Quaternion.Euler(0, 25f, 0);
            var fork = Box(t, "Fork", k + new Vector3(0.042f, 0.005f, -0.005f), new Vector3(0.012f, 0.003f, 0.11f), steel);
            fork.transform.localRotation = Quaternion.Euler(0, -12f, 0);
            return root;
        }

        static GameObject Cyl(Transform parent, string name, Vector3 localPos, float diameter, float height, Material m)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = new Vector3(diameter, height * 0.5f, diameter);   // a cylinder is 2 units tall
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            return go;
        }

        static GameObject Sphere(Transform parent, string name, Vector3 localPos, Vector3 size, Material m)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            return go;
        }

        // ------------------------------------------------------------------ preview

        /// <summary>Logs/vxr_epilogue_*.png: the view in the epilogue (meal shown, the order on the TV) and the content question.</summary>
        public static void EpiloguePreviewBatch()
        {
            int code = 0;
            try
            {
                EditorSceneManager.OpenScene(ScenePath);
                var tv = Object.FindFirstObjectByType<OrientationTV>();
                if (tv.lastMeal != null) tv.lastMeal.SetActive(true);
                if (File.Exists("Logs/vxr_execution_order.png"))
                {
                    var tex = new Texture2D(2, 2); tex.LoadImage(File.ReadAllBytes("Logs/vxr_execution_order.png"));
                    var m = new Material(tv.screen.screen.sharedMaterial); m.SetTexture("_BaseMap", tex);
                    tv.screen.screen.sharedMaterial = m;
                }
                var eye = tv.epilogueStart.position + Vector3.up * 1.6f;
                Snap("epilogue_view", eye, tv.epilogueStart.forward + Vector3.down * 0.25f);
                Snap("epilogue_tv", eye, (TvCenter + new Vector3(0, -0.1f, WallZ)) - eye);
                Snap("epilogue_meal", eye + new Vector3(0.5f, -0.1f, 0.2f), TrayCenter - (eye + new Vector3(0.5f, -0.1f, 0.2f)));
                tv.lastMeal.SetActive(false);
                tv.gunPanel.SetActive(true);
                Snap("gun_question", new Vector3(1.2f, 1.62f, -0.55f), new Vector3(0, -0.15f, 1f));
            }
            catch (System.Exception e) { Debug.LogError("[Cell] epilogue preview failed: " + e); code = 1; }
            EditorApplication.Exit(code);
        }

        static void Snap(string name, Vector3 pos, Vector3 fwd)
        {
            var go = new GameObject("Preview Camera");
            var cam = go.AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(fwd.normalized, Vector3.up));
            cam.fieldOfView = 80f; cam.nearClipPlane = 0.05f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            var rt = new RenderTexture(1280, 800, 24);
            cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt;
            var img = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            img.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); img.Apply();
            File.WriteAllBytes($"Logs/vxr_{name}.png", img.EncodeToPNG());
            RenderTexture.active = null; cam.targetTexture = null;
            Object.DestroyImmediate(go);
        }
    }
}
