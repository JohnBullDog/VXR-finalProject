using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace VXR.EditorTools
{
    /// <summary>
    /// Places the BackStreet street scene (Assets/Environment/Street/Street.fbx) outside the hallway's window wall.
    /// The grass edge meets the window side; the buildings stand across the street.
    /// The street is not lightmapped: at night it's only revealed by the passing car light (and fades into the fog).
    /// Menu: VXR > Place Street Outside. Batch: -executeMethod VXR.EditorTools.HallwayStreet.PlaceBatch
    /// </summary>
    public static class HallwayStreet
    {
        const string ScenePath = "Assets/Scenes/Hallway.unity";
        const string StreetFbx = "Assets/Environment/Street/Street.fbx";

        // Blender (x,y,z) imports as Unity (x,z,y); the street is turned 180 degrees so its "far" side (+X in Blender)
        // points away from the hall (-X in Unity), then offset so the grass edge sits just outside the window wall.
        static readonly Vector3 Offset = new Vector3(-29.3f, -0.05f, -1.5f);
        const float YawDegrees = 180f;
        const float WallOutsideX = -4.65f;   // outer face of the window wall

        [MenuItem("VXR/Place Street Outside")]
        public static void Menu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath);
            Debug.Log(PlaceInActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        }

        public static void PlaceBatch()
        {
            string report;
            try
            {
                EditorSceneManager.OpenScene(ScenePath);
                report = PlaceInActiveScene();
                EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            }
            catch (System.Exception ex) { report = "ERROR " + ex; }
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/vxr_street_report.txt", report);
            EditorApplication.Exit(report.StartsWith("ERROR") ? 1 : 0);
        }

        // Faint moonlight that lights only the street (rendering layer "Light Layer 4")
        const int MoonLayer = 4;
        static readonly Color MoonColor = new Color(0.55f, 0.63f, 0.82f);
        const float MoonIntensity = 0.35f;
        // from high up behind the hallway, falling on the building faces that look toward the windows
        static readonly Vector3 MoonEuler = new Vector3(32f, -76f, 0f);

        static void AddMoonlight()
        {
            var old = GameObject.Find("Moonlight (street only)");
            if (old) Object.DestroyImmediate(old);
            var go = new GameObject("Moonlight (street only)");
            go.transform.rotation = Quaternion.Euler(MoonEuler);
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.lightmapBakeType = LightmapBakeType.Realtime;
            l.color = MoonColor;
            l.intensity = MoonIntensity;
            l.shadows = LightShadows.None;
            var data = go.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
            if (data == null) data = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
            data.renderingLayers = 1u << MoonLayer;     // lights only street renderers
            data.customShadowLayers = false;
        }

        public static string PlaceInActiveScene()
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(StreetFbx);
            if (asset == null) return "ERROR Street.fbx not imported";
            var old = GameObject.Find("Street");
            if (old) Object.DestroyImmediate(old);

            var street = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            street.name = "Street";
            street.transform.SetPositionAndRotation(Offset, Quaternion.Euler(0, YawDegrees, 0));

            int n = 0, tris = 0;
            var intruders = new System.Collections.Generic.List<string>();
            foreach (var r in street.GetComponentsInChildren<MeshRenderer>(true))
            {
                n++;
                var mf = r.GetComponent<MeshFilter>();
                if (mf && mf.sharedMesh) tris += (int)(mf.sharedMesh.triangles.Length / 3);
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.BatchingStatic);   // no GI: not baked
                r.receiveGI = ReceiveGI.LightProbes;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                if (r.bounds.max.x > WallOutsideX) intruders.Add($"{r.name} (max x {r.bounds.max.x:F2})");
            }
            // street renderers: default layer (car light still reaches them) + the moonlight-only layer
            foreach (var r in street.GetComponentsInChildren<MeshRenderer>(true))
                r.renderingLayerMask = 1u | (1u << MoonLayer);
            AddMoonlight();

            var all = street.GetComponentsInChildren<Renderer>().Select(r => r.bounds).ToArray();
            var b = all[0]; foreach (var x in all) b.Encapsulate(x);
            return $"street placed: {n} renderers, {tris} tris, bounds min {b.min} max {b.max}\n" +
                   (intruders.Count > 0 ? "pieces reaching inside the window wall: " + string.Join(", ", intruders) : "nothing crosses the window wall");
        }
    }
}
