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

        // Blender (x,y,z) imports as Unity (x,z,y). Turned -90 degrees, the street's main road (50 m along Blender X)
        // runs the length of the hall (Unity Z), with its near edge ~1.5 m outside the window wall and the apartment
        // block (Plane.003) facing the windows across the road.  World = (-by, bz, bx) + Offset.
        static readonly Vector3 Offset = new Vector3(-11.4f, -1.3f, 15f);
        const float YawDegrees = -90f;
        const float WallOutsideX = -4.65f;   // outer face of the window wall
        // Everything whose centre lands on the hallway side of the road (the grass lot and the buildings behind it)
        // would sit inside / behind the hallway: hidden.
        const float HallSideCullX = -5.6f;

        // The road's near lane, for the passing car (world space). Road surface is at y -1.1; the truck's
        // headlights are ~0.8 m above it.
        public const float RoadLaneX = -7.6f, HeadlightY = -0.3f, HeadlightAboveGround = 0.8f;
        // The street's parked kei truck is reused as the moving car (the parked copy stays hidden).
        // Found by its material ("car"): object names change on export.
        public const string MovingCarMaterial = "car";
        public static bool IsCarSource(Renderer r) =>
            r != null && r.sharedMaterials.Any(m => m != null && (m.name == MovingCarMaterial || m.name.StartsWith(MovingCarMaterial + " ")));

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

        // The template's VR camera uses near 0.01 / far 1000: far too little depth precision for the buildings
        // 30-50 m away (coplanar posters/signs flicker through walls). 0.05 / 150 gives ~40x more precision.
        public const float VRNearClip = 0.05f, VRFarClip = 150f;

        public static string SetVRCameraClip()
        {
            var cams = Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                             .Where(c => c.GetComponentsInParent<Transform>(true).Any(t => t.name.Contains("XR Origin"))).ToList();
            foreach (var c in cams)
            {
                c.nearClipPlane = VRNearClip;
                c.farClipPlane = VRFarClip;
                EditorUtility.SetDirty(c);
            }
            return $"VR camera clip set to {VRNearClip}/{VRFarClip} on: {string.Join(", ", cams.Select(c => c.name))}";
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

            int n = 0, tris = 0, hidden = 0, hiddenTris = 0;
            var intruders = new System.Collections.Generic.List<string>();
            foreach (var r in street.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mfh = r.GetComponent<MeshFilter>();
                if (r.bounds.center.x > HallSideCullX)
                {
                    hidden++;
                    if (mfh && mfh.sharedMesh) hiddenTris += mfh.sharedMesh.triangles.Length / 3;
                    r.gameObject.SetActive(false);
                    continue;
                }
                if (IsCarSource(r)) { r.gameObject.SetActive(false); continue; }   // becomes the moving truck
                r.gameObject.SetActive(true);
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
            string sky = NightSky.Apply(NightSky.HallwayStreetMoonDirection());
            string cams = SetVRCameraClip() + "\n" + sky;

            var all = street.GetComponentsInChildren<Renderer>().Select(r => r.bounds).ToArray();
            var b = all[0]; foreach (var x in all) b.Encapsulate(x);
            return $"street placed: {n} renderers, {tris} tris, bounds min {b.min} max {b.max}\n" +
                   $"hidden on the hallway side: {hidden} renderers, {hiddenTris} tris\n{cams}\n" +
                   (intruders.Count > 0 ? "pieces reaching inside the window wall: " + string.Join(", ", intruders) : "nothing crosses the window wall");
        }
    }
}
