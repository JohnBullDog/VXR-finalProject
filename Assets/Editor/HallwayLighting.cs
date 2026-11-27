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
        const float AreaIntensityPerWatt = 1f / 8f;   // Blender area-light watts -> Unity area intensity

        // The light over the bench is a narrow baked spot aimed at the player's half of the table,
        // so the character's side stays dark.
        const string TableLightMarker = "LM_Area.001";
        static readonly Vector3 TableLightTarget = new Vector3(-0.05f, -0.2f, 22.55f);   // near half of the table top
        const float TableSpotAngle = 48f, TableSpotInner = 22f, TableSpotIntensity = 2.2f;

        // The character across the table gets no baked/bounced light: only the flicker and the passing light show it.
        static readonly string[] UnlitByBakeNames = { "Character_Placeholder" };

        // Passing car light
        const float PassingIntensity = 55f;   // the window cookie blocks about half the light
        // Black world, as in Blender: the hall end opposite the table must stay fully dark
        // so the player can't see where the hall ends. Only the scene's lights add light.
        static readonly Color AmbientFill = Color.black;
        const float ProbeSpacing = 1.6f;
        const float FlickerPeakIntensity = 5f;
        static readonly Vector3 FlickerAim = new Vector3(0f, -1f, 0.6f);   // down, and away from the player (+Z)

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
            Note(HallwayAtmosphere.ApplyToActiveScene());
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
                if (UnlitByBakeNames.Contains(go.name))
                {
                    // still blocks light in the bake (casts shadows), but receives none of it
                    GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic);
                    r.receiveGI = ReceiveGI.LightProbes;
                    r.lightProbeUsage = LightProbeUsage.Off;
                    r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    Note($"{go.name}: no baked light (only flicker / passing light reveal it)");
                    continue;
                }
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
                    // aimed down and away from the player, onto the wall/door behind the character,
                    // so a flash outlines them from behind instead of lighting their front
                    rtGo.transform.SetPositionAndRotation(m.position, Quaternion.LookRotation(FlickerAim.normalized, Vector3.forward));
                    var rl = rtGo.AddComponent<Light>();
                    rl.type = LightType.Spot;
                    rl.lightmapBakeType = LightmapBakeType.Realtime;
                    rl.color = col;
                    rl.spotAngle = 85f;
                    rl.innerSpotAngle = 45f;
                    rl.range = 6f;
                    rl.intensity = FlickerPeakIntensity;
                    rl.shadows = LightShadows.None;
                    var curve = AssetDatabase.LoadAssetAtPath<TextAsset>(Env + "flicker_" + e.name.Substring(3) + ".json");
                    var fl = rtGo.AddComponent<VXR.FlickerLight>();
                    fl.curveJson = curve;
                    fl.peakIntensity = FlickerPeakIntensity;
                    continue;
                }

                if (e.name == TableLightMarker)
                {
                    var spotGo = new GameObject(baseName + "_TableSpot");
                    spotGo.transform.SetParent(lightsRoot, false);
                    var aimDir = (TableLightTarget - m.position).normalized;
                    spotGo.transform.SetPositionAndRotation(m.position, Quaternion.LookRotation(aimDir, Vector3.forward));
                    var sl = spotGo.AddComponent<Light>();
                    sl.type = LightType.Spot;
                    sl.lightmapBakeType = LightmapBakeType.Baked;
                    sl.color = col;
                    sl.spotAngle = TableSpotAngle;
                    sl.innerSpotAngle = TableSpotInner;
                    sl.range = 6f;
                    sl.intensity = TableSpotIntensity;
                    sl.shadows = LightShadows.Soft;
                    sl.shadowRadius = 0.15f;
                    sl.bounceIntensity = 0.6f;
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

            BuildPassingLight(lf.lights.FirstOrDefault(l => l.animated));
            AddCarShadowCasters(hallway);
            Note("lights: " + string.Join(", ", lightsRoot.GetComponentsInChildren<Light>().Select(l => $"{l.name}({l.type},{l.lightmapBakeType},{l.intensity:F1})")));
        }

        /// <summary>Script-driven car headlight that sweeps the whole hallway, pauses, and repeats.</summary>
        static void BuildPassingLight(LightEntry pl)
        {
            var fx = GameObject.Find("FX")?.transform ?? new GameObject("FX").transform;
            foreach (var old in fx.Cast<Transform>().Where(t => t.name == "FX_PassingLight").ToList())
                UnityEngine.Object.DestroyImmediate(old.gameObject);

            var root = new GameObject("FX_PassingLight");
            root.transform.SetParent(fx, false);
            var spotGo = new GameObject("PassingSpot");
            spotGo.transform.SetParent(root.transform, false);
            var spot = spotGo.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.lightmapBakeType = LightmapBakeType.Realtime;
            spot.color = pl?.color != null && pl.color.Length >= 3 ? new Color(pl.color[0], pl.color[1], pl.color[2]) : new Color(1f, 0.88f, 0.7f);
            spot.spotAngle = 60f;          // the window frame shapes the light, the cone just needs to cover it
            spot.innerSpotAngle = 50f;
            spot.range = 16f;
            spot.intensity = PassingIntensity;
            // Real moving window-bar shadows, cheaply: a small window-frame mesh rides in front of the light and is the
            // ONLY thing that casts this light's shadow (custom shadow rendering layer). Nothing else in the scene
            // casts realtime shadows, so the shadow map holds one tiny mesh.
            spot.shadows = LightShadows.Hard;
            spot.shadowResolution = LightShadowResolution.Medium;   // 512 px tier
            spot.shadowNearPlane = 0.1f;
            spot.shadowBias = 0.02f;
            spot.shadowNormalBias = 0f;
            var lightData = spot.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
            if (lightData == null) lightData = spot.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
            lightData.renderingLayers = RenderingLayerMask.defaultRenderingLayerMask;     // lights everything as before
            lightData.customShadowLayers = true;
            lightData.shadowRenderingLayers = (uint)(1 << WindowFrameLayer);           // ...but only the frame casts
            BuildWindowFrame(spotGo.transform);

            var loop = root.AddComponent<VXR.PassingLightLoop>();
            loop.spot = spot;
            // just outside the left (window) wall, angled into the building, the whole length of the hall
            loop.start = new Vector3(-6f, 0.6f, 38f);
            loop.end = new Vector3(-6f, 0.6f, -4f);
            loop.beamDirection = new Vector3(0.82f, -0.08f, -0.56f);
            loop.speed = 6f;
            loop.pauseSeconds = 2.5f;
            loop.castShadows = true;
            loop.peakIntensity = PassingIntensity;
            loop.Place(0f);
            Note($"passing light: script loop {loop.TravelSeconds:F1}s pass + {loop.pauseSeconds:F1}s pause, no shadows");
        }

        // ------------------------------------------------------------------ realtime casters for the car light

        // Objects that block the passing car light in realtime (besides the window frame):
        // the characters, the table, and whatever sits on the table.
        static readonly string[] CarShadowCharacters = { "Character_Placeholder", "FX_Silhouette_Pedestrian" };
        const string TableName = "Table";

        static void AddCarShadowCasters(GameObject hallway)
        {
            uint casterBit = 1u << WindowFrameLayer;
            var picked = new List<Renderer>();

            var all = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            picked.AddRange(all.Where(r => CarShadowCharacters.Contains(r.name) ||
                                           (r.transform.parent != null && CarShadowCharacters.Contains(r.transform.parent.name))));

            var table = all.FirstOrDefault(r => r.name == TableName);
            if (table != null)
            {
                picked.Add(table);
                var tb = table.bounds;
                float top = tb.max.y;
                foreach (var r in all)
                {
                    if (r == table || r.name.StartsWith("Leafs") || r.name.StartsWith("Branch") || r.name.StartsWith("Cobweb")) continue;
                    var b = r.bounds;
                    bool onTop = b.min.y > top - 0.06f && b.min.y < top + 0.12f &&
                                 b.center.x > tb.min.x - 0.05f && b.center.x < tb.max.x + 0.05f &&
                                 b.center.z > tb.min.z - 0.05f && b.center.z < tb.max.z + 0.05f &&
                                 b.size.y < 0.8f;
                    if (onTop) picked.Add(r);
                }
            }
            else Note("table renderer '" + TableName + "' not found");

            foreach (var r in picked.Distinct())
            {
                r.renderingLayerMask |= casterBit;          // keeps its normal lighting layer, adds the car-shadow layer
                if (r.shadowCastingMode == ShadowCastingMode.Off) r.shadowCastingMode = ShadowCastingMode.On;
            }
            Note($"car-light shadow casters ({picked.Distinct().Count()}): {string.Join(", ", picked.Distinct().Select(r => r.name))}");
        }

        // ------------------------------------------------------------------ window frame occluder

        const int WindowFrameLayer = 5;               // rendering layer used only by the frame
        const float FrameDistance = 0.35f;            // metres in front of the light
        const float HoleWidth = 0.21f, HoleHeight = 0.19f;   // window opening (sets the size of the lit patch)
        const int FrameColumns = 3, FrameRows = 3;
        const float BarWidth = 0.009f;                // mullion / transom thickness
        const float PlateSize = 0.9f;                 // solid surround, bigger than the cone at FrameDistance
        const string FrameMeshPath = "Assets/Environment/FX/WindowFrameOccluder.asset";
        const string FrameMatPath = "Assets/Environment/FX/WindowFrameOccluder.mat";

        static void BuildWindowFrame(Transform spot)
        {
            var go = new GameObject("WindowFrameShadow");
            go.transform.SetParent(spot, false);
            go.transform.localPosition = new Vector3(0, 0, FrameDistance);
            go.transform.localRotation = Quaternion.identity;
            go.AddComponent<MeshFilter>().sharedMesh = WindowFrameMesh();
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = WindowFrameMaterial();
            r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;   // invisible, only casts
            r.receiveShadows = false;
            r.renderingLayerMask = 1u << WindowFrameLayer;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            GameObjectUtility.SetStaticEditorFlags(go, 0);           // moves with the car; never baked
        }

        static Mesh WindowFrameMesh()
        {
            var rects = new List<Rect>();
            float hx = HoleWidth / 2, hy = HoleHeight / 2, px = PlateSize / 2;
            // solid plate around the window opening
            rects.Add(Rect.MinMaxRect(-px, hy, px, px));      // top
            rects.Add(Rect.MinMaxRect(-px, -px, px, -hy));    // bottom
            rects.Add(Rect.MinMaxRect(-px, -hy, -hx, hy));    // left
            rects.Add(Rect.MinMaxRect(hx, -hy, px, hy));      // right
            // mullions and transoms
            for (int c = 1; c < FrameColumns; c++)
            {
                float x = -hx + HoleWidth * c / FrameColumns;
                rects.Add(Rect.MinMaxRect(x - BarWidth / 2, -hy, x + BarWidth / 2, hy));
            }
            for (int rr = 1; rr < FrameRows; rr++)
            {
                float y = -hy + HoleHeight * rr / FrameRows;
                rects.Add(Rect.MinMaxRect(-hx, y - BarWidth / 2, hx, y + BarWidth / 2));
            }

            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(FrameMeshPath);
            bool isNew = mesh == null;
            if (isNew) mesh = new Mesh { name = "WindowFrameOccluder" };
            mesh.Clear();
            var v = new List<Vector3>(); var t = new List<int>(); var n = new List<Vector3>();
            foreach (var q in rects)
            {
                int i = v.Count;
                v.Add(new Vector3(q.xMin, q.yMin, 0)); v.Add(new Vector3(q.xMax, q.yMin, 0));
                v.Add(new Vector3(q.xMax, q.yMax, 0)); v.Add(new Vector3(q.xMin, q.yMax, 0));
                for (int k = 0; k < 4; k++) n.Add(Vector3.back);
                t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            if (isNew) AssetDatabase.CreateAsset(mesh, FrameMeshPath);
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        static Material WindowFrameMaterial()
        {
            // Must be a shader WITH a ShadowCaster pass (URP Unlit has none, so it would never cast)
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(FrameMatPath);
            if (m == null) { m = new Material(lit); AssetDatabase.CreateAsset(m, FrameMatPath); }
            m.shader = lit;
            m.SetFloat("_Cull", 0f);    // cast from both sides
            EditorUtility.SetDirty(m);
            return m;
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
            Set("m_SupportsLightCookies", p => p.boolValue = false);
            // Only the passing car light casts realtime shadows, and only from its window-frame mesh
            // (custom shadow layers need rendering layers on).
            Set("m_AdditionalLightShadowsSupported", p => p.boolValue = true);
            Set("m_AdditionalLightsShadowmapResolution", p => p.intValue = 512);
            Set("m_AdditionalLightsShadowResolutionTierLow", p => p.intValue = 256);
            Set("m_AdditionalLightsShadowResolutionTierMedium", p => p.intValue = 512);
            Set("m_SupportsLightLayers", p => p.boolValue = true);
            // the template's 2.5 m shadow distance hides every shadow further away than that;
            // only the tiny frame mesh casts, so a long distance costs almost nothing
            Set("m_ShadowDistance", p => p.floatValue = 15f);
            Set("m_AdditionalLightsPerObjectLimit", p => p.intValue = 4);
            // the flicker spot and the passing car spot are "additional" lights.
            // LightRenderingMode: 0 = disabled, 1 = PER PIXEL, 2 = per vertex (no shadows/cookies, blotchy)
            Set("m_AdditionalLightsRenderingMode", p => p.intValue = (int)UnityEngine.Rendering.Universal.LightRenderingMode.PerPixel);
            Set("m_SoftShadowsSupported", p => p.boolValue = false);
            Set("m_RequireDepthTexture", p => p.boolValue = false);
            Set("m_RequireOpaqueTexture", p => p.boolValue = false);
            s.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(rp);
            AssetDatabase.SaveAssets();
            Note($"URP asset '{rp.name}' (quality level {level}): HDR off, MSAA 4x, one 512px realtime shadow (car light window frame only), rendering layers on, 4 lights/object, no depth/opaque textures");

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
