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

        // ---- Thick fog outside only: layered mist sheets between the windows and the buildings across the road.
        // Buildings read as silhouettes against the moonlit mist; details are lost. The truck's headlight glows in it.
        const string FogMatPath = "Assets/Environment/FX/OutsideFog.mat";
        const string FogNoisePath = "Assets/Environment/FX/fog_noise.png";
        static readonly Color MistColor = new Color(0.16f, 0.18f, 0.22f);
        // (x position, opacity): near the window (lighter, so the truck still reads), behind the truck lane, at the buildings
        static readonly (float x, float alpha)[] FogLayers = { (-6.7f, 0.42f), (-9.0f, 0.62f), (-10.95f, 0.72f) };
        const float FogHeadlightGlow = 0.08f;
        const float FogZMin = -10f, FogZMax = 42f, FogYMin = -1.15f, FogHeight = 18f;

        static string AddOutsideFog()
        {
            var old = GameObject.Find("Outside Fog");
            if (old) Object.DestroyImmediate(old);
            var root = new GameObject("Outside Fog").transform;

            var noise = FogNoise();
            var shader = Shader.Find("VXR/FogSheet");
            if (shader == null) return "fog: VXR/FogSheet shader not found";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(FogMatPath);
            if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, FogMatPath); }
            mat.shader = shader;
            mat.SetTexture("_NoiseTex", noise);
            mat.SetVector("_SheetSize", new Vector4(FogZMax - FogZMin, FogHeight, 0, 0));
            mat.SetColor("_Color", new Color(MistColor.r, MistColor.g, MistColor.b, 0.45f));
            mat.SetFloat("_LightScale", FogHeadlightGlow);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();

            int i = 0;
            foreach (var (x, alpha) in FogLayers)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                q.name = $"Fog Layer {++i}";
                Object.DestroyImmediate(q.GetComponent<MeshCollider>());
                q.transform.SetParent(root, false);
                // quad faces -Z; turned 90 degrees it spans Z (along the road) and Y (height), UV.x = along the road
                q.transform.SetPositionAndRotation(new Vector3(x, FogYMin + FogHeight / 2f, (FogZMin + FogZMax) / 2f), Quaternion.Euler(0f, 90f, 0f));
                q.transform.localScale = new Vector3(FogZMax - FogZMin, FogHeight, 1f);
                var r = q.GetComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                var mpb = new MaterialPropertyBlock();
                mpb.SetColor("_Color", new Color(MistColor.r, MistColor.g, MistColor.b, alpha));
                // offset the noise per layer so they don't line up
                mpb.SetVector("_ScrollSpeed", new Vector4(0.25f + 0.12f * i, 0.04f * (i % 2 == 0 ? 1 : -1), 0, 0));
                r.SetPropertyBlock(mpb);
                GameObjectUtility.SetStaticEditorFlags(q, 0);
            }
            return $"outside fog: {FogLayers.Length} mist layers at x {string.Join(", ", FogLayers.Select(l => l.x.ToString("F1")))}";
        }

        /// <summary>Tileable 3-octave noise (256x256) for the fog sheets.</summary>
        static Texture2D FogNoise()
        {
            if (!System.IO.File.Exists(FogNoisePath))
            {
                const int S = 256;
                var t = new Texture2D(S, S, TextureFormat.RGBA32, false);
                float Tile(float x, float y, float f, float ox, float oy)
                {
                    // seamless: blend four offset samples of Perlin noise over one period
                    float w = S, h = S;
                    float a = Mathf.PerlinNoise(ox + x * f, oy + y * f);
                    float b = Mathf.PerlinNoise(ox + (x - w) * f, oy + y * f);
                    float c = Mathf.PerlinNoise(ox + x * f, oy + (y - h) * f);
                    float d = Mathf.PerlinNoise(ox + (x - w) * f, oy + (y - h) * f);
                    return (a * (w - x) * (h - y) + b * x * (h - y) + c * (w - x) * y + d * x * y) / (w * h);
                }
                for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float v = Tile(x, y, 4f / S, 3.1f, 7.7f) * 0.55f + Tile(x, y, 8f / S, 11.3f, 2.9f) * 0.3f + Tile(x, y, 16f / S, 5.5f, 13.1f) * 0.15f;
                    v = Mathf.Clamp01((v - 0.25f) / 0.5f);
                    t.SetPixel(x, y, new Color(v, v, v, 1f));
                }
                System.IO.File.WriteAllBytes(FogNoisePath, t.EncodeToPNG());
                Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(FogNoisePath);
                var ti = (TextureImporter)AssetImporter.GetAtPath(FogNoisePath);
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.sRGBTexture = false;
                ti.mipmapEnabled = true;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(FogNoisePath);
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
            string fog = AddOutsideFog();
            string sky = NightSky.Apply(NightSky.HallwayStreetMoonDirection()) + "\n" + fog;
            string cams = SetVRCameraClip() + "\n" + sky;

            var all = street.GetComponentsInChildren<Renderer>().Select(r => r.bounds).ToArray();
            var b = all[0]; foreach (var x in all) b.Encapsulate(x);
            return $"street placed: {n} renderers, {tris} tris, bounds min {b.min} max {b.max}\n" +
                   $"hidden on the hallway side: {hidden} renderers, {hiddenTris} tris\n{cams}\n" +
                   (intruders.Count > 0 ? "pieces reaching inside the window wall: " + string.Join(", ", intruders) : "nothing crosses the window wall");
        }
    }
}
