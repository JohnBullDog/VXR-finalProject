using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace VXR.EditorTools
{
    /// <summary>
    /// Builds the VR hallway scene from the Blender export and configures the project for Meta Quest.
    /// Menu: VXR > Set Up Hallway Scene / VXR > Configure For Quest.
    /// Batch: -executeMethod VXR.EditorTools.HallwaySetup.RunAllBatch
    /// </summary>
    public static class HallwaySetup
    {
        const string Env = "Assets/Environment/Hallway/";
        const string ScenePath = "Assets/Scenes/Hallway.unity";
        const string AnimDir = "Assets/Environment/Hallway/Animation/";
        const string ReportPath = "Logs/vxr_setup_report.json";

        public const string PackageId = "com.vxr.finalproject";

        [Serializable] class LightEntry
        {
            public string name, type;
            public float[] color;
            public float power_w, spot_angle_deg, spot_blend;
            public bool flicker, animated;
        }
        [Serializable] class LightFile { public float fps; public LightEntry[] lights; }

        static readonly List<string> Log = new List<string>();
        static void Note(string s) { Log.Add(s); Debug.Log("[VXR] " + s); }

        // ------------------------------------------------------------------ entry points

        [MenuItem("VXR/Set Up Hallway Scene")]
        public static void SetupScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.24f, 0.24f, 0.26f);

            // Environment
            var hallwayAsset = AssetDatabase.LoadAssetAtPath<GameObject>(Env + "Hallway.fbx");
            if (hallwayAsset == null) throw new Exception("Hallway.fbx not imported");
            var hallway = (GameObject)PrefabUtility.InstantiatePrefab(hallwayAsset);
            hallway.name = "Hallway";
            var markers = hallway.GetComponentsInChildren<Transform>(true)
                                 .GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());

            Transform start = Find(markers, "PLAYER_START");
            float floorY = start != null ? start.position.y : -1f;
            SetupCollidersAndTeleport(hallway, floorY);
            FixProceduralMaterials(hallway);

            // Lights
            var lightsRoot = new GameObject("Lights").transform;
            var lf = JsonUtility.FromJson<LightFile>(File.ReadAllText(Env + "hallway_lights.json"));
            foreach (var e in lf.lights.Where(l => !l.animated))
            {
                var m = Find(markers, e.name);
                if (m == null) { Note("missing light marker " + e.name); continue; }
                var go = new GameObject(e.name.Replace("LM_", "Light_"));
                go.transform.SetParent(lightsRoot, false);
                go.transform.position = m.position;
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;               // Blender area lights -> realtime point lights
                l.color = ToColor(e.color);
                l.intensity = Mathf.Clamp(e.power_w / 6f, 1.5f, 10f);
                l.range = 12f;
                l.shadows = LightShadows.None;          // Quest budget
                if (e.flicker)
                {
                    var curve = AssetDatabase.LoadAssetAtPath<TextAsset>(Env + "flicker_" + e.name.Substring(3) + ".json");
                    var fl = go.AddComponent<VXR.FlickerLight>();
                    fl.curveJson = curve;
                    fl.peakIntensity = l.intensity * 1.1f;
                    Note($"flicker light {go.name} curve={(curve != null)}");
                }
            }

            // Animated FX
            var fxRoot = new GameObject("FX").transform;
            var passing = InstantiateLooping("FX_PassingLight", fxRoot);
            var pl = lf.lights.FirstOrDefault(l => l.animated);
            if (passing != null && pl != null)
            {
                var rig = passing.GetComponentsInChildren<Transform>(true);
                var root = rig.FirstOrDefault(t => t.name == "FX_PassingLight_Root");
                var aim = rig.FirstOrDefault(t => t.name == "FX_PassingLight_Root_Aim");
                if (root != null)
                {
                    var spotGo = new GameObject("PassingSpot");
                    spotGo.transform.SetParent(root, false);
                    var spot = spotGo.AddComponent<Light>();
                    spot.type = LightType.Spot;
                    spot.color = ToColor(pl.color);
                    spot.spotAngle = pl.spot_angle_deg > 0 ? pl.spot_angle_deg : 70f;
                    spot.innerSpotAngle = spot.spotAngle * (1f - Mathf.Clamp01(pl.spot_blend));
                    spot.intensity = 30f;
                    spot.range = 20f;
                    spot.shadows = LightShadows.None;
                    spotGo.AddComponent<VXR.AimAt>().target = aim;
                }
                else Note("FX_PassingLight_Root not found in FX_PassingLight.fbx");
            }
            InstantiateLooping("FX_Silhouette", fxRoot);

            // Player
            PlaceXRRig(start);

            // Baked lighting setup (replaces the temporary realtime point lights above; bake separately)
            HallwayLighting.ApplyToActiveScene();

            Directory.CreateDirectory("Assets/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            Note("scene saved " + ScenePath);
        }

        [MenuItem("VXR/Configure For Quest")]
        public static void ConfigureForQuest()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;

            var android = NamedBuildTarget.Android;
            PlayerSettings.companyName = "VXR";
            PlayerSettings.productName = "VXR finalProject";
            PlayerSettings.SetApplicationIdentifier(android, PackageId);
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel32;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan });
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            Note("player settings: IL2CPP, ARM64, API 32+, Vulkan, Linear, ASTC, id " + PackageId);

            ConfigureXR();
            AssetDatabase.SaveAssets();
        }

        public static void RunAllBatch()
        {
            int code = 0;
            try
            {
                ConfigureForQuest();
                SetupScene();
            }
            catch (Exception ex)
            {
                Note("ERROR " + ex);
                code = 1;
            }
            WriteReport();
            EditorApplication.Exit(code);
        }

        // ------------------------------------------------------------------ helpers

        static Transform Find(Dictionary<string, Transform> d, string name) =>
            d.TryGetValue(name, out var t) ? t : null;

        static Color ToColor(float[] c) =>
            c != null && c.Length >= 3 ? new Color(c[0], c[1], c[2]) : Color.white;

        static readonly string[] NoColliderPrefixes = { "Leafs", "Branch", "Cobweb", "NurbsPath", "LM_", "PLAYER_START" };

        static void SetupCollidersAndTeleport(GameObject hallway, float floorY)
        {
            var teleportType = FindType("UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.TeleportationArea")
                               ?? FindType("UnityEngine.XR.Interaction.Toolkit.TeleportationArea");
            int colliders = 0, floors = 0;
            foreach (var mf in hallway.GetComponentsInChildren<MeshFilter>(true))
            {
                var go = mf.gameObject;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
                if (mf.sharedMesh == null || NoColliderPrefixes.Any(p => go.name.StartsWith(p))) continue;
                var mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                colliders++;

                var r = go.GetComponent<Renderer>();
                if (r == null) continue;
                var b = r.bounds;
                bool isFloor = b.size.y < 0.35f && b.max.y < floorY + 0.25f && b.max.y > floorY - 0.3f
                               && b.size.x * b.size.z > 4f;
                if (isFloor && teleportType != null)
                {
                    go.AddComponent(teleportType);
                    floors++;
                }
            }
            Note($"mesh colliders: {colliders}, teleport floor pieces: {floors}, teleport type found: {teleportType != null}");
        }

        // Blender materials driven by procedural nodes (vines) arrive white; give them Quest-friendly URP materials.
        static readonly (string match, string asset, Color color, float smooth)[] MaterialFixes =
        {
            ("Archmodels61_012_leaf", "Vine_Leaf", new Color(0.11f, 0.19f, 0.05f), 0.25f),
            ("green",                 "Vine_Leaf", new Color(0.11f, 0.19f, 0.05f), 0.25f),
            ("Branch",                "Vine_Branch", new Color(0.09f, 0.06f, 0.04f), 0.1f),
        };

        static void FixProceduralMaterials(GameObject root)
        {
            const string dir = Env + "Materials/";
            Directory.CreateDirectory(dir);
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var cache = new Dictionary<string, Material>();
            int swapped = 0;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    var fix = MaterialFixes.FirstOrDefault(f => mats[i].name.StartsWith(f.match));
                    if (fix.asset == null) continue;
                    if (!cache.TryGetValue(fix.asset, out var m))
                    {
                        string path = dir + fix.asset + ".mat";
                        m = AssetDatabase.LoadAssetAtPath<Material>(path);
                        if (m == null) { m = new Material(lit); AssetDatabase.CreateAsset(m, path); }
                        m.SetColor("_BaseColor", fix.color);
                        m.SetFloat("_Smoothness", fix.smooth);
                        m.SetFloat("_Cull", 0f);               // leaves are single-sided cards
                        m.doubleSidedGI = true;
                        m.enableInstancing = true;
                        EditorUtility.SetDirty(m);
                        cache[fix.asset] = m;
                    }
                    mats[i] = m; changed = true;
                }
                if (changed) { r.sharedMaterials = mats; swapped++; }
            }
            AssetDatabase.SaveAssets();
            Note($"procedural materials replaced on {swapped} renderers");
            FixTexturedAndSpecialMaterials(root, dir);
        }

        // Textures that Blender routed through extra nodes (so FBX lost them), plus glass and lamp glow.
        static readonly Dictionary<string, string> BaseMapFixes = new Dictionary<string, string>
        {
            { "Bench_mat", Env + "TexturesExtra/Bench_color.png" },
            { "Table_mat", Env + "TexturesExtra/Table_color.png" },
            { "Stool_mat", Env + "TexturesExtra/Stool_color.png" },
            { "Phone_Part_Mat", Env + "TexturesExtra/Phone_Part_Material_BaseColor.png" },
            { "Phone_Shnyr_Mat", Env + "TexturesExtra/Phone_Shnyr_Material_BaseColor.png" },
            { "Phone_Telephon_Mat", Env + "TexturesExtra/Phone_Telephon_Material_BaseColor.png" },
            { "wood", Env + "Hallway.fbm/Wood066_2K_Color.jpg" },
        };

        static void FixTexturedAndSpecialMaterials(GameObject root, string dir)
        {
            var made = new Dictionary<Material, Material>();
            int swapped = 0;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var src = mats[i];
                    if (src == null) continue;
                    if (!made.TryGetValue(src, out var fixedMat))
                    {
                        fixedMat = MakeFixedMaterial(src, dir);
                        made[src] = fixedMat;
                    }
                    if (fixedMat != null) { mats[i] = fixedMat; changed = true; }
                }
                if (changed) { r.sharedMaterials = mats; swapped++; }
            }
            AssetDatabase.SaveAssets();
            Note($"texture/glass/emissive material fixes on {swapped} renderers ({made.Values.Count(v => v != null)} materials)");
        }

        static Material MakeFixedMaterial(Material src, string dir)
        {
            string n = src.name;
            bool glass = n.StartsWith("Glass");
            bool emit = n.StartsWith("Lamp_01_Emit") || n == "light_" || n == "light indicator";
            BaseMapFixes.TryGetValue(n, out var texPath);
            if (!glass && !emit && texPath == null) return null;

            string path = dir + "Fixed_" + string.Concat(n.Split(Path.GetInvalidFileNameChars())) + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(src); AssetDatabase.CreateAsset(m, path); }
            else m.CopyPropertiesFromMaterial(src);

            if (texPath != null)
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
                if (tex != null) { m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", Color.white); }
                else Note("missing texture " + texPath);
            }
            if (glass)
            {
                m.SetFloat("_Surface", 1f);          // transparent
                m.SetFloat("_Blend", 0f);            // alpha
                m.SetColor("_BaseColor", new Color(0.75f, 0.82f, 0.85f, 0.25f));
                m.SetFloat("_Smoothness", 0.9f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)RenderQueue.Transparent;
            }
            if (emit)
            {
                var c = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") : Color.white;
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", c * 2f);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static Type FindType(string fullName) =>
            AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType(fullName, false))
                .FirstOrDefault(t => t != null);

        static GameObject InstantiateLooping(string fxName, Transform parent)
        {
            string fbx = Env + fxName + ".fbx";
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            if (asset == null) { Note("missing " + fbx); return null; }
            var clip = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>()
                                    .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            go.name = fxName;
            if (clip == null) { Note("no clip in " + fbx); return go; }

            Directory.CreateDirectory(AnimDir);
            string ctrlPath = AnimDir + fxName + ".controller";
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath);
            if (ctrl == null) ctrl = AnimatorController.CreateAnimatorControllerAtPathWithClip(ctrlPath, clip);
            var animator = go.GetComponent<Animator>();
            if (animator == null) animator = go.AddComponent<Animator>();
            animator.runtimeAnimatorController = ctrl;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            Note($"{fxName}: clip {clip.name} {clip.length:F2}s loop={clip.isLooping}");
            return go;
        }

        static void PlaceXRRig(Transform start)
        {
            // VR template's full setup (rig + input action manager + interaction manager + event system + locomotion)
            string[] names = { "Complete XR Origin Set Up Variant", "XR Interaction Setup", "XR Origin (XR Rig)" };
            GameObject prefab = null;
            foreach (var n in names)
            {
                var guid = AssetDatabase.FindAssets($"\"{n}\" t:Prefab")
                    .Select(AssetDatabase.GUIDToAssetPath)
                    .FirstOrDefault(p => Path.GetFileNameWithoutExtension(p) == n);
                if (guid != null) { prefab = AssetDatabase.LoadAssetAtPath<GameObject>(guid); break; }
            }
            if (prefab == null) { Note("XR rig prefab not found"); return; }
            var rig = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            if (start != null)
            {
                rig.transform.position = start.position;
                var aim = start.Find("PLAYER_START_Aim");
                if (aim != null)
                {
                    var dir = aim.position - start.position; dir.y = 0;
                    if (dir.sqrMagnitude > 1e-4f) rig.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                }
            }
            Note($"XR rig '{prefab.name}' at {rig.transform.position} yaw {rig.transform.eulerAngles.y:F0}");
        }

        static void ConfigureXR()
        {
            // XR Plug-in Management: OpenXR loader on Android
            try
            {
                var gsType = FindType("UnityEditor.XR.Management.XRGeneralSettingsPerBuildTarget");
                var metaStore = FindType("UnityEditor.XR.Management.Metadata.XRPackageMetadataStore");
                if (gsType != null && metaStore != null &&
                    EditorBuildSettings.TryGetConfigObject("com.unity.xr.management.loader_settings", out UnityEngine.Object cfg) && cfg != null)
                {
                    var forTarget = gsType.GetMethod("SettingsForBuildTarget").Invoke(cfg, new object[] { BuildTargetGroup.Android });
                    if (forTarget == null)
                    {
                        gsType.GetMethod("CreateDefaultSettingsForBuildTarget")?.Invoke(cfg, new object[] { BuildTargetGroup.Android });
                        forTarget = gsType.GetMethod("SettingsForBuildTarget").Invoke(cfg, new object[] { BuildTargetGroup.Android });
                    }
                    var manager = forTarget?.GetType().GetProperty("Manager")?.GetValue(forTarget);
                    var assign = metaStore.GetMethod("AssignLoader");
                    bool ok = manager != null && (bool)assign.Invoke(null, new object[] { manager, "UnityEngine.XR.OpenXR.OpenXRLoader", BuildTargetGroup.Android });
                    Note("OpenXR loader for Android assigned: " + ok);
                    var initOnStart = forTarget?.GetType().GetProperty("InitManagerOnStart");
                    initOnStart?.SetValue(forTarget, true);
                }
                else Note("XR management settings asset not found (open Project Settings > XR Plug-in Management once)");
            }
            catch (Exception ex) { Note("XR loader setup failed: " + ex.Message); }

            // OpenXR features: Meta Quest support + Touch controller profiles; multiview rendering
            try
            {
                var settings = UnityEngine.XR.OpenXR.OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
                if (settings == null) { Note("OpenXR Android settings not found"); return; }
                settings.renderMode = UnityEngine.XR.OpenXR.OpenXRSettings.RenderMode.SinglePassInstanced;
                var want = new HashSet<string> { "MetaQuestFeature", "OculusTouchControllerProfile", "MetaQuestTouchPlusControllerProfile", "MetaQuestTouchProControllerProfile" };
                // Android XR (Samsung/Google) vendor support must not ship alongside Meta Quest support.
                var unwanted = new HashSet<string> { "AndroidXRSupportFeature", "OculusQuestFeature" };
                var features = new List<string>();
                foreach (var f in settings.GetFeatures())
                {
                    string tn = f.GetType().Name;
                    if (want.Contains(tn)) f.enabled = true;
                    if (unwanted.Contains(tn)) f.enabled = false;
                    features.Add($"{tn}={f.enabled}");
                }
                EditorUtility.SetDirty(settings);
                Note("OpenXR Android features: " + string.Join(", ", features));
            }
            catch (Exception ex) { Note("OpenXR feature setup failed: " + ex.Message); }
        }

        static void WriteReport()
        {
            Directory.CreateDirectory("Logs");
            File.WriteAllText(ReportPath, "[\n  " + string.Join(",\n  ", Log.Select(s => "\"" + s.Replace("\\", "/").Replace("\"", "'") + "\"")) + "\n]");
        }
    }
}
