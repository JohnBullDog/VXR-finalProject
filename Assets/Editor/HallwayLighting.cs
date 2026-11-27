using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace VXR.EditorTools
{
    /// <summary>
    /// Quest-friendly lighting for the hallway: everything static is baked into lightmaps,
    /// only the flickering light and the moving car light stay realtime (no shadows).
    /// Menu: VXR > Set Up Baked Lighting, VXR > Bake Lighting.
    /// Batch: -executeMethod VXR.EditorTools.HallwayLighting.SetupAndBakeBatch
    /// </summary>
    public static class HallwayLighting
    {
        const string ScenePath = "Assets/Scenes/Hallway.unity";
        const string Env = "Assets/Environment/Hallway/";
        const string LightingAssetPath = "Assets/Scenes/Hallway_Lighting.lighting";

        // Lightmap tuning
        const float TexelsPerUnit = 10f;
        const int MaxLightmapSize = 2048;
        const float AreaIntensityPerWatt = 1f / 5f;   // Blender area-light watts -> Unity area intensity
        // Black world, as in Blender: the hall end opposite the table must stay fully dark
        // so the player can't see where the hall ends. Only the scene's lights add light.
        static readonly Color AmbientFill = Color.black;
        const float ProbeSpacing = 1.6f;
        const float FlickerPeakIntensity = 4f;

        // Small/thin things get lit by light probes instead of taking lightmap space
        static readonly string[] ProbeLitPrefixes = { "Leafs", "Branch", "Cobweb", "NurbsPath", "Server_4002422" };
        const float ProbeLitMaxSize = 0.35f;

        [Serializable] class LightEntry { public string name, type; public float[] color; public float power_w; public float[] size; public bool flicker, animated; }
        [Serializable] class LightFile { public float fps; public LightEntry[] lights; }

        static readonly List<string> Log = new List<string>();
        static void Note(string s) { Log.Add(s); Debug.Log("[VXR Lighting] " + s); }

        // ------------------------------------------------------------------ menus / batch

        [MenuItem("VXR/Set Up Baked Lighting")]
        public static void SetupMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath);
            ApplyToActiveScene();
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            EditorUtility.DisplayDialog("VXR", "Baked lighting is set up.\n\nRun VXR > Bake Lighting (or Window > Rendering > Lighting > Generate Lighting) to bake.", "OK");
        }

        [MenuItem("VXR/Bake Lighting")]
        public static void BakeMenu()
        {
            EditorSceneManager.OpenScene(ScenePath);
            Lightmapping.BakeAsync();
        }

        public static void SetupAndBakeBatch()
        {
            int code = 0;
            try
            {
                EnsureLightmapUVs();
                EditorSceneManager.OpenScene(ScenePath);
                ApplyToActiveScene();
                EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
                var t = DateTime.Now;
                bool ok = Lightmapping.Bake();
                EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
                Note($"bake {(ok ? "succeeded" : "FAILED")} in {(DateTime.Now - t).TotalMinutes:F1} min, lightmaps: {LightmapSettings.lightmaps.Length}");
                if (!ok) code = 1;
            }
            catch (Exception ex) { Note("ERROR " + ex); code = 1; }
            Directory.CreateDirectory("Logs");
            File.WriteAllLines("Logs/vxr_lighting_report.txt", Log);
            EditorApplication.Exit(code);
        }

        // ------------------------------------------------------------------ main

        /// <summary>Reimports Hallway.fbx with generated lightmap UVs if it was imported before that setting existed.</summary>
        public static void EnsureLightmapUVs()
        {
            var mi = AssetImporter.GetAtPath(Env + "Hallway.fbx") as ModelImporter;
            if (mi == null || mi.generateSecondaryUV) return;
            var t = DateTime.Now;
            mi.generateSecondaryUV = true;
            mi.SaveAndReimport();
            Note($"reimported Hallway.fbx with lightmap UVs in {(DateTime.Now - t).TotalSeconds:F0}s");
        }

        public static void ApplyToActiveScene()
        {
            var hallway = GameObject.Find("Hallway");
            if (hallway == null) throw new Exception("Hallway object not in scene; run VXR > Set Up Hallway Scene first");

            SetStaticFlags(hallway);
            SetupLights(hallway);
            var floors = FloorBounds(hallway);
            SetupLightProbes(floors);
            SetupReflectionProbes(floors);
            SetupLightingSettings();
            SetupQuestRendering();
            AddPerformanceComponent();
        }

        static void SetStaticFlags(GameObject hallway)
        {
            int baked = 0, probe = 0;
            foreach (var r in hallway.GetComponentsInChildren<MeshRenderer>(true))
            {
                var go = r.gameObject;
                var size = r.bounds.size;
                bool probeLit = ProbeLitPrefixes.Any(p => go.name.StartsWith(p)) ||
                                Mathf.Max(size.x, size.y, size.z) < ProbeLitMaxSize;
                var flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic;
                if (!probeLit) flags |= StaticEditorFlags.ContributeGI;
                GameObjectUtility.SetStaticEditorFlags(go, flags);
                r.receiveGI = probeLit ? ReceiveGI.LightProbes : ReceiveGI.Lightmaps;
                r.lightProbeUsage = probeLit ? LightProbeUsage.BlendProbes : LightProbeUsage.Off;
                r.shadowCastingMode = probeLit && go.name.StartsWith("Leafs") ? ShadowCastingMode.Off : ShadowCastingMode.On;
                r.scaleInLightmap = 1f;
                if (probeLit) probe++; else baked++;
            }
            Note($"lightmapped renderers: {baked}, probe-lit renderers: {probe}");
        }

        static void SetupLights(GameObject hallway)
        {
            var markers = hallway.GetComponentsInChildren<Transform>(true)
                                 .GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            var lf = JsonUtility.FromJson<LightFile>(File.ReadAllText(Env + "hallway_lights.json"));
            var lightsRoot = GameObject.Find("Lights")?.transform ?? new GameObject("Lights").transform;

            // clear previous light objects (re-runnable)
            foreach (Transform c in lightsRoot.Cast<Transform>().ToList()) UnityEngine.Object.DestroyImmediate(c.gameObject);

            foreach (var e in lf.lights.Where(l => !l.animated))
            {
                if (!markers.TryGetValue(e.name, out var m)) { Note("missing marker " + e.name); continue; }
                markers.TryGetValue(e.name + "_Aim", out var aim);
                Vector3 dir = aim != null ? (aim.position - m.position).normalized : Vector3.down;
                Quaternion rot = Quaternion.LookRotation(dir, Mathf.Abs(Vector3.Dot(dir, Vector3.up)) > 0.9f ? Vector3.forward : Vector3.up);
                Color col = e.color != null && e.color.Length >= 3 ? new Color(e.color[0], e.color[1], e.color[2]) : Color.white;
                Vector2 size = e.size != null && e.size.Length >= 2 ? new Vector2(e.size[0], e.size[1]) : Vector2.one;
                string baseName = e.name.Replace("LM_", "Light_");

                if (e.flicker)
                {
                    // The flickering light sits behind the character across the table: between flashes the
                    // character must be hidden, and each flash reveals their silhouette. So no baked base light
                    // at all, only a realtime downward spot driven by the Blender flicker curve.
                    var rtGo = new GameObject(baseName + "_Flicker");
                    rtGo.transform.SetParent(lightsRoot, false);
                    rtGo.transform.SetPositionAndRotation(m.position + dir * 0.05f, Quaternion.LookRotation(dir, Mathf.Abs(Vector3.Dot(dir, Vector3.up)) > 0.9f ? Vector3.forward : Vector3.up));
                    var rl = rtGo.AddComponent<Light>();
                    rl.type = LightType.Spot;
                    rl.lightmapBakeType = LightmapBakeType.Realtime;
                    rl.color = col;
                    rl.spotAngle = 130f;           // close to an area light's downward spread
                    rl.innerSpotAngle = 60f;
                    rl.range = 6f;
                    rl.intensity = FlickerPeakIntensity;
                    rl.shadows = LightShadows.None;
                    var curve = AssetDatabase.LoadAssetAtPath<TextAsset>(Env + "flicker_" + e.name.Substring(3) + ".json");
                    var fl = rtGo.AddComponent<VXR.FlickerLight>();
                    fl.curveJson = curve;
                    fl.peakIntensity = FlickerPeakIntensity;
                    continue;
                }

                // Baked area light (soft shadows + bounce)
                var bakedGo = new GameObject(baseName + "_Baked");
                bakedGo.transform.SetParent(lightsRoot, false);
                bakedGo.transform.SetPositionAndRotation(m.position, rot);
                var bl = bakedGo.AddComponent<Light>();
                bl.type = LightType.Rectangle;
                bl.lightmapBakeType = LightmapBakeType.Baked;
                bl.areaSize = size;
                bl.color = col;
                bl.intensity = e.power_w * AreaIntensityPerWatt;
                bl.shadows = LightShadows.Soft;
                bl.bounceIntensity = 1f;
            }

            // Passing car light: realtime, no shadows, not baked
            foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                                               .Where(l => l.name == "PassingSpot"))
            {
                l.lightmapBakeType = LightmapBakeType.Realtime;
                l.shadows = LightShadows.None;
                l.range = 14f;
            }
            Note("lights: " + string.Join(", ", lightsRoot.GetComponentsInChildren<Light>().Select(l => $"{l.name}({l.type},{l.lightmapBakeType},{l.intensity:F1})")));
        }

        static List<Bounds> FloorBounds(GameObject hallway)
        {
            var tp = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.TeleportationArea", false))
                .FirstOrDefault(t => t != null);
            var list = tp == null ? new List<Bounds>() :
                hallway.GetComponentsInChildren(tp, true).Select(c => ((Component)c).GetComponent<Renderer>().bounds).ToList();
            Note($"floor areas for probes: {list.Count}");
            return list;
        }

        static void SetupLightProbes(List<Bounds> floors)
        {
            var old = GameObject.Find("Light Probes");
            if (old) UnityEngine.Object.DestroyImmediate(old);
            if (floors.Count == 0) return;
            Physics.SyncTransforms();
            var pts = new List<Vector3>();
            float[] heights = { 0.4f, 1.5f, 2.9f };   // above floor: knee, head, near ceiling
            foreach (var b in floors)
            {
                float floor = b.max.y;
                for (float x = b.min.x + 0.4f; x <= b.max.x - 0.4f; x += ProbeSpacing)
                for (float z = b.min.z + 0.4f; z <= b.max.z - 0.4f; z += ProbeSpacing)
                foreach (var h in heights)
                {
                    var p = new Vector3(x, floor + h, z);
                    if (!Physics.CheckSphere(p, 0.15f)) pts.Add(p);
                }
            }
            var go = new GameObject("Light Probes");
            var group = go.AddComponent<LightProbeGroup>();
            group.probePositions = pts.ToArray();
            Note($"light probes: {pts.Count}");
        }

        static void SetupReflectionProbes(List<Bounds> floors)
        {
            var old = GameObject.Find("Reflection Probes");
            if (old) UnityEngine.Object.DestroyImmediate(old);
            var root = new GameObject("Reflection Probes").transform;
            int i = 0;
            foreach (var b in floors)
            {
                var go = new GameObject($"Reflection Probe {++i}");
                go.transform.SetParent(root, false);
                go.transform.position = new Vector3(b.center.x, b.max.y + 1.6f, b.center.z);
                var rp = go.AddComponent<ReflectionProbe>();
                rp.mode = ReflectionProbeMode.Baked;
                rp.resolution = 128;
                rp.hdr = false;
                rp.boxProjection = true;
                rp.size = new Vector3(b.size.x, 3.7f, b.size.z);
                rp.center = new Vector3(0, 0.25f, 0);
            }
            Note($"reflection probes: {i}");
        }

        static void SetupLightingSettings()
        {
            var ls = AssetDatabase.LoadAssetAtPath<LightingSettings>(LightingAssetPath);
            if (ls == null) { ls = new LightingSettings { name = "Hallway_Lighting" }; AssetDatabase.CreateAsset(ls, LightingAssetPath); }
            ls.bakedGI = true;
            ls.realtimeGI = false;
            ls.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
            ls.lightmapResolution = TexelsPerUnit;
            ls.lightmapMaxSize = MaxLightmapSize;
            ls.lightmapPadding = 4;
            ls.directionalityMode = LightmapsMode.NonDirectional;
            ls.lightmapCompression = LightmapCompression.NormalQuality;
            ls.mixedBakeMode = MixedLightingMode.Subtractive;
            ls.ao = true;
            ls.aoMaxDistance = 0.8f;
            ls.directSampleCount = 32;
            ls.indirectSampleCount = 256;
            ls.environmentSampleCount = 128;
            ls.maxBounces = 3;
            ls.filteringMode = LightingSettings.FilterMode.Auto;
            ls.denoiserTypeDirect = LightingSettings.DenoiserType.OpenImage;
            ls.denoiserTypeIndirect = LightingSettings.DenoiserType.OpenImage;
            ls.denoiserTypeAO = LightingSettings.DenoiserType.OpenImage;
            EditorUtility.SetDirty(ls);
            Lightmapping.lightingSettings = ls;

            // ambient now only fills shadows; the bake provides the real light
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = AmbientFill;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            Note("lighting settings: baked GI only, Progressive GPU, 10 texels/unit, 2048 max, non-directional, AO on");
        }

        static void SetupQuestRendering()
        {
            // URP asset used by Android's default quality level
            var qs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset").FirstOrDefault();
            int level = QualitySettings.GetQualityLevel();
            if (qs != null)
            {
                var so = new SerializedObject(qs);
                var arr = so.FindProperty("m_PerPlatformDefaultQuality");
                for (int i = 0; arr != null && i < arr.arraySize; i++)
                {
                    var el = arr.GetArrayElementAtIndex(i);
                    if (el.FindPropertyRelative("first")?.stringValue == "Android")
                        level = el.FindPropertyRelative("second").intValue;
                }
            }
            var rp = QualitySettings.GetRenderPipelineAssetAt(level) ?? GraphicsSettings.defaultRenderPipeline;
            if (rp == null) { Note("no URP asset found for Android"); return; }

            var s = new SerializedObject(rp);
            void Set(string prop, Action<SerializedProperty> a) { var p = s.FindProperty(prop); if (p != null) a(p); else Note("URP property missing: " + prop); }
            Set("m_SupportsHDR", p => p.boolValue = false);
            Set("m_MSAA", p => p.intValue = 4);
            Set("m_RenderScale", p => p.floatValue = 1f);
            Set("m_MainLightShadowsSupported", p => p.boolValue = false);
            Set("m_AdditionalLightShadowsSupported", p => p.boolValue = false);
            Set("m_AdditionalLightsPerObjectLimit", p => p.intValue = 4);
            // the flicker spot and the passing car spot are "additional" lights; 2 = per pixel (0 = disabled)
            Set("m_AdditionalLightsRenderingMode", p => p.intValue = 2);
            Set("m_SoftShadowsSupported", p => p.boolValue = false);
            Set("m_RequireDepthTexture", p => p.boolValue = false);
            Set("m_RequireOpaqueTexture", p => p.boolValue = false);
            s.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(rp);
            AssetDatabase.SaveAssets();
            Note($"URP asset '{rp.name}' (quality level {level}): HDR off, MSAA 4x, realtime shadows off, 4 lights/object, no depth/opaque textures");

            // OpenXR foveated rendering
            try
            {
                var settings = UnityEngine.XR.OpenXR.OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
                foreach (var f in settings.GetFeatures().Where(f => f.GetType().Name == "FoveatedRenderingFeature"))
                    f.enabled = true;
                EditorUtility.SetDirty(settings);
                Note("OpenXR foveated rendering feature enabled");
            }
            catch (Exception ex) { Note("foveation feature: " + ex.Message); }
        }

        static void AddPerformanceComponent()
        {
            var go = GameObject.Find("Quest Performance") ?? new GameObject("Quest Performance");
            if (go.GetComponent<VXR.QuestPerformance>() == null) go.AddComponent<VXR.QuestPerformance>();
        }
    }
}
