using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

namespace VXR.EditorTools
{
    /// <summary>
    /// VXR > Cell > Build Cell Scene: builds Assets/Scenes/Cell.unity, the first scene. The player wakes in a prison cell
    /// (the downloaded model, exported by BlenderSource/export_cell.py) facing a wall-mounted TV that plays the AAD
    /// orientation (Tools/MakeCellOrientation.py): movement (the player must choose teleport or smooth), the interview
    /// seat, the flashlight, the records. Continue loads the hallway, where the player starts at the entrance as before.
    /// Also puts Cell first in the build settings. Run again to rebuild the scene from scratch.
    /// Batch: Unity.exe -batchmode -quit -projectPath . -executeMethod VXR.EditorTools.CellSetup.Batch
    /// </summary>
    public static partial class CellSetup
    {
        public const string ScenePath = "Assets/Scenes/Cell.unity";
        const string Dir = "Assets/Environment/Cell";
        const string ModelPath = Dir + "/Cell.fbx";
        const string MatDir = Dir + "/Materials";
        const string VideoDir = "Assets/Story/Cell/Video";

        // layout (Unity metres, from Assets/Environment/Cell/cell_export.json): the room runs x -2.49 (door) .. 4.72
        // (desk end), z -1.815 (bed / sink / toilet wall) .. 1.025, floor y 0.049, ceiling 3.52
        const float FloorY = 0.049f, WallZ = 1.025f;
        static readonly Vector3 TvCenter = new Vector3(1.2f, 1.78f, 0f);      // z is set from the wall; big and low, for poor eyesight
        const float TvTilt = 6f;                                               // looks down at the player a little
        static readonly Vector3 PlayerStart = new Vector3(1.2f, FloorY, -0.55f);
        static readonly Vector3 LampBulb = new Vector3(1.063f, 2.10f, -0.255f); // the hanging lamp (Cell_27_LampShade)
        static readonly Vector3 DeskLamp = new Vector3(3.03f, 1.0f, 0.6f);

        [MenuItem("VXR/Cell/Build Cell Scene", false, 5)]
        public static void Menu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string msg = Build();
            EditorUtility.DisplayDialog("Cell", msg, "OK");
        }

        public static void Batch()
        {
            int code = 0;
            try { Debug.Log("[Cell] " + Build()); }
            catch (System.Exception e) { Debug.LogError("[Cell] failed: " + e); code = 1; }
            EditorApplication.Exit(code);
        }

        public static string Build()
        {
            var log = new System.Text.StringBuilder();
            var mats = Materials();
            ConfigureModel(mats);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (model == null) return $"{ModelPath} not found: run BlenderSource/export_cell.py first.";

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ---- the room
            var room = (GameObject)PrefabUtility.InstantiatePrefab(model);
            room.name = "Cell";
            foreach (var mf in room.GetComponentsInChildren<MeshFilter>(true))
            {
                var go = mf.gameObject;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
                if (mf.sharedMesh != null && mf.sharedMesh.bounds.size.sqrMagnitude > 0.0004f)
                    go.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                var r = go.GetComponent<MeshRenderer>();
                if (r != null) { r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; }
            }
            var rb = room.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
            log.AppendLine($"room bounds {rb.min:F2} .. {rb.max:F2}");

            // teleport floor: a thin box just above the tiles (the room mesh includes the walls, which mustn't be targets)
            var floor = new GameObject("Teleport Floor");
            floor.transform.position = new Vector3(1.115f, FloorY - 0.05f + 0.002f, -0.395f);
            var fb = floor.AddComponent<BoxCollider>(); fb.size = new Vector3(7.1f, 0.1f, 2.74f);
            var tpType = System.AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.TeleportationArea", false)).FirstOrDefault(t => t != null);
            if (tpType != null) TeleportFix.SetLayer(floor.AddComponent(tpType));

            // ---- light: realtime only (no bake needed); a dim, institutional room
            string lsPath = Dir + "/Cell.lighting";
            var ls = AssetDatabase.LoadAssetAtPath<LightingSettings>(lsPath);
            if (ls == null) { ls = new LightingSettings { name = "Cell" }; AssetDatabase.CreateAsset(ls, lsPath); }
            ls.bakedGI = false; ls.realtimeGI = false; ls.autoGenerate = false;
            Lightmapping.lightingSettings = ls;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.13f, 0.135f, 0.14f);
            RenderSettings.skybox = null;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.fog = false;
            var lamp = MakeLight("Ceiling Lamp", LightType.Spot, LampBulb + Vector3.down * 0.06f, new Color(1f, 0.86f, 0.66f), 7f, 7f);
            lamp.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            lamp.spotAngle = 120f; lamp.innerSpotAngle = 60f;
            lamp.shadows = LightShadows.Soft; lamp.shadowStrength = 0.8f;
            // the lamp's own shade, bulb and cord mustn't shadow the room
            foreach (var r in room.GetComponentsInChildren<MeshRenderer>())
                if (r.bounds.SqrDistance(LampBulb) < 0.3f * 0.3f || (r.bounds.size.y > 1.5f && r.bounds.size.x < 0.1f && r.bounds.size.z < 0.1f))
                    r.shadowCastingMode = ShadowCastingMode.Off;
            // fill: the room isn't lit only from one bulb (bounce off the pale walls)
            var fill = MakeLight("Fill", LightType.Point, new Vector3(1.1f, 2.6f, -0.4f), new Color(0.85f, 0.88f, 0.9f), 0.9f, 6f);
            MakeLight("Desk Lamp", LightType.Point, DeskLamp, new Color(1f, 0.8f, 0.55f), 0.7f, 1.8f);
            log.AppendLine("lights: ceiling lamp, desk lamp, TV glow");

            // ---- the TV
            var tv = BuildTv(log);
            log.AppendLine(AddEpilogue(tv));

            // ---- player
            var rig = PlaceRig();
            log.AppendLine(rig != null ? $"XR rig at {rig.transform.position}" : "XR rig prefab not found!");
            log.AppendLine(HallwayStreet.SetVRCameraClip());

            // fade (for Continue) + pause menu (movement / vignette options also live here)
            var director = new GameObject("Cell Director");
            var fader = director.AddComponent<VXR.Story.ScreenFader>();
            fader.fadeShader = Shader.Find("VXR/ScreenFade");
            tv.fader = fader;
            var menu = SettingsMenu.CreateDefault();
            var tvAudio = tv.screen.audioOut;
            var sv = tvAudio.gameObject.AddComponent<SoundVolume>(); sv.kind = SoundKind.Voices; sv.volume = tvAudio.volume;
            var hum = tvAudio.gameObject.AddComponent<AudioSource>();   // a low CRT whine under the voice
            hum.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Scene/Light_Hum_Loop.wav");
            if (hum.clip != null) { hum.loop = true; hum.playOnAwake = true; hum.spatialBlend = 1f; hum.volume = 0.05f; hum.maxDistance = 4f; hum.gameObject.AddComponent<SoundVolume>(); }

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            SetBuildScenes();
            log.AppendLine($"saved {ScenePath}; build scenes: {string.Join(", ", EditorBuildSettings.scenes.Select(s => Path.GetFileNameWithoutExtension(s.path)))}");
            log.AppendLine($"TV clips: {tv.clips.Length} ({string.Join(", ", tv.clips.Select(c => c.name))}), choice after {tv.clips[tv.choiceAfterClip].name}");
            return log.ToString();
        }

        /// <summary>
        /// Renders Logs/vxr_cell_*.png from the player's eyes (the TV shows a card, the choice panel is up).
        /// Unity.exe -batchmode -projectPath . -executeMethod VXR.EditorTools.CellSetup.PreviewBatch (needs graphics)
        /// </summary>
        public static void PreviewBatch()
        {
            int code = 0;
            try
            {
                EditorSceneManager.OpenScene(ScenePath);
                var tv = Object.FindFirstObjectByType<OrientationTV>();
                var card = Path.Combine(System.Environment.GetEnvironmentVariable("TEMP") ?? "", "cell_screens", "ORIENT_2_Movement.png");
                if (tv != null && File.Exists(card))
                {
                    var tex = new Texture2D(2, 2); tex.LoadImage(File.ReadAllBytes(card));
                    tv.screen.screen.sharedMaterial = new Material(tv.screen.screen.sharedMaterial) { mainTexture = tex };
                    tv.choicePanel.SetActive(true);
                }
                Shot("tv", new Vector3(1.2f, 1.62f, -0.55f), new Vector3(0, 1.75f, 1f));
                Shot("room_desk", new Vector3(0.2f, 1.62f, -0.4f), new Vector3(1f, -0.15f, 0.1f));
                Shot("room_door", new Vector3(3.6f, 1.62f, -0.2f), new Vector3(-1f, -0.1f, 0f));
            }
            catch (System.Exception e) { Debug.LogError("[Cell] preview failed: " + e); code = 1; }
            EditorApplication.Exit(code);
        }

        static void Shot(string name, Vector3 pos, Vector3 fwd)
        {
            var go = new GameObject("Preview Camera");
            var cam = go.AddComponent<Camera>();
            cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(fwd.normalized == Vector3.zero ? Vector3.forward : fwd, Vector3.up));
            if (name == "tv") cam.transform.LookAt(new Vector3(TvCenter.x, TvCenter.y - 0.35f, 0.9f));
            cam.fieldOfView = 80f; cam.nearClipPlane = 0.05f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            var rt = new RenderTexture(1280, 800, 24);
            cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt;
            var img = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            img.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); img.Apply();
            File.WriteAllBytes($"Logs/vxr_cell_{name}.png", img.EncodeToPNG());
            RenderTexture.active = null; cam.targetTexture = null;
            Object.DestroyImmediate(go);
        }

        // ------------------------------------------------------------------ TV

        static OrientationTV BuildTv(System.Text.StringBuilder log)
        {
            var clips = AssetDatabase.FindAssets("t:VideoClip", new[] { VideoDir })
                .Select(AssetDatabase.GUIDToAssetPath).Where(p => Path.GetFileName(p).StartsWith("ORIENT_"))
                .OrderBy(p => p, System.StringComparer.Ordinal).Select(AssetDatabase.LoadAssetAtPath<VideoClip>).ToArray();

            var plastic = Mat("TV_Plastic", new Color(0.09f, 0.09f, 0.085f), 0f, 0.35f);
            var metal = Mat("TV_Bracket", new Color(0.25f, 0.26f, 0.27f), 0.8f, 0.35f);

            const float bodyW = 1.32f, bodyH = 1.02f, bodyD = 0.12f, gap = 0.06f;   // a large wall monitor: screen 1.2 x 0.9 m
            var root = new GameObject("Orientation TV");
            var pivot = new Vector3(TvCenter.x, TvCenter.y, WallZ - gap - bodyD * 0.5f);
            root.transform.SetPositionAndRotation(pivot, Quaternion.LookRotation(Vector3.back) * Quaternion.Euler(TvTilt, 0f, 0f));

            Box(root.transform, "Body", Vector3.zero, new Vector3(bodyW, bodyH, bodyD), plastic);
            Box(root.transform, "Back", new Vector3(0, 0, -bodyD * 0.5f - 0.07f), new Vector3(bodyW * 0.7f, bodyH * 0.7f, 0.14f), plastic);
            Box(root.transform, "Bezel Top", new Vector3(0, bodyH * 0.5f - 0.03f, bodyD * 0.5f + 0.005f), new Vector3(bodyW, 0.05f, 0.01f), plastic);
            // wall bracket: a plate on the wall and an arm up to the TV
            var plate = Box(null, "Bracket Plate", Vector3.zero, new Vector3(0.5f, 0.4f, 0.02f), metal);
            plate.transform.SetPositionAndRotation(new Vector3(TvCenter.x, TvCenter.y - 0.05f, WallZ - 0.01f), Quaternion.identity);
            plate.transform.SetParent(root.transform, true);
            var arm = Box(null, "Bracket Arm", Vector3.zero, new Vector3(0.05f, 0.05f, gap + bodyD * 0.4f), metal);
            arm.transform.SetPositionAndRotation(new Vector3(TvCenter.x, TvCenter.y - 0.1f, WallZ - (gap + bodyD * 0.4f) * 0.5f), Quaternion.identity);
            arm.transform.SetParent(root.transform, true);

            // the screen (4:3, inside the bezel)
            var rt = new RenderTexture(640, 480, 0, RenderTextureFormat.ARGB32) { name = "CellTV", useMipMap = false, filterMode = FilterMode.Bilinear, anisoLevel = 4 };
            string rtPath = Dir + "/CellTV.renderTexture";
            AssetDatabase.DeleteAsset(rtPath); AssetDatabase.CreateAsset(rt, rtPath);
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            var smat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/TV_Screen.mat");
            if (smat == null) { smat = new Material(unlit); AssetDatabase.CreateAsset(smat, MatDir + "/TV_Screen.mat"); }
            smat.shader = unlit; smat.SetTexture("_BaseMap", rt); smat.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(smat);

            var scr = GameObject.CreatePrimitive(PrimitiveType.Quad);
            scr.name = "Screen";
            Object.DestroyImmediate(scr.GetComponent<Collider>());
            scr.transform.SetParent(root.transform, false);
            scr.transform.localPosition = new Vector3(0, 0.01f, bodyD * 0.5f + 0.002f);
            scr.transform.localRotation = Quaternion.Euler(0, 180f, 0);   // a quad faces -Z; the TV's front is +Z
            scr.transform.localScale = new Vector3(1.2f, 0.9f, 1f);
            var sr = scr.GetComponent<MeshRenderer>();
            sr.sharedMaterial = smat; sr.shadowCastingMode = ShadowCastingMode.Off; sr.receiveShadows = false;

            var audio = scr.AddComponent<AudioSource>();
            audio.playOnAwake = false; audio.spatialBlend = 1f; audio.rolloffMode = AudioRolloffMode.Logarithmic;
            audio.minDistance = 0.8f; audio.maxDistance = 10f; audio.volume = 0.9f;
            var vp = scr.AddComponent<VideoPlayer>();
            vp.playOnAwake = false; vp.renderMode = VideoRenderMode.RenderTexture; vp.targetTexture = rt;
            vp.aspectRatio = VideoAspectRatio.FitInside; vp.audioOutputMode = VideoAudioOutputMode.AudioSource;
            vp.controlledAudioTrackCount = 1; vp.EnableAudioTrack(0, true); vp.SetTargetAudioSource(0, audio);
            vp.isLooping = false; vp.waitForFirstFrame = true; vp.skipOnDrop = true;
            var screen = scr.AddComponent<VideoScreen>();
            screen.screen = sr; screen.audioOut = audio; screen.loop = false; screen.manualControl = false;
            screen.clips = clips;

            // a faint glow from the screen onto the room
            var glow = MakeLight("TV Glow", LightType.Point, Vector3.zero, new Color(0.45f, 1f, 0.55f), 0.35f, 3f);
            glow.transform.SetParent(root.transform, false);
            glow.transform.localPosition = new Vector3(0, -0.3f, bodyD * 0.5f + 0.7f);

            var tv = root.AddComponent<OrientationTV>();
            tv.screen = screen;
            tv.clips = clips;
            tv.choiceAfterClip = System.Array.FindIndex(clips, c => c.name.StartsWith("ORIENT_2_"));
            if (tv.choiceAfterClip < 0) { tv.choiceAfterClip = 1; log.AppendLine("ORIENT_2_Movement clip not found: choice after clip 2"); }

            // the panel under the screen (movement choice, Continue / Replay)
            var panelPos = new GameObject("Panel Mount").transform;
            panelPos.SetParent(root.transform, false);
            panelPos.localPosition = new Vector3(0, -bodyH * 0.5f - 0.26f, bodyD * 0.5f);
            OrientationTV.CreatePanels(tv, panelPos, 1.0f);
            // a canvas is read from its -Z side and the player is on the TV's +Z side: turn it round
            tv.canvas.transform.localRotation = Quaternion.Euler(0, 180f, 0);
            return tv;
        }

        // ------------------------------------------------------------------ helpers

        static GameObject Box(Transform parent, string name, Vector3 localPos, Vector3 size, Material m)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = m;
            return go;
        }

        static Light MakeLight(string name, LightType type, Vector3 pos, Color c, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = type; l.color = c; l.intensity = intensity; l.range = range;
            l.lightmapBakeType = LightmapBakeType.Realtime;
            l.shadows = LightShadows.None;
            return l;
        }

        static GameObject PlaceRig()
        {
            string[] names = { "Complete XR Origin Set Up Variant", "XR Interaction Setup", "XR Origin (XR Rig)" };
            foreach (var n in names)
            {
                var path = AssetDatabase.FindAssets($"\"{n}\" t:Prefab").Select(AssetDatabase.GUIDToAssetPath)
                    .FirstOrDefault(p => Path.GetFileNameWithoutExtension(p) == n);
                if (path == null) continue;
                var rig = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                rig.transform.SetPositionAndRotation(PlayerStart, Quaternion.LookRotation(Vector3.forward));   // facing the TV
                return rig;
            }
            return null;
        }

        static void SetBuildScenes()
        {
            var list = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        // ------------------------------------------------------------------ materials

        // the model's material names (export_cell.py) -> look. Texture: null = plain colour.
        struct Look { public Color c; public float metal, smooth; public string tex; public float tile; public Color emit; }
        static readonly (string name, Look look)[] Looks =
        {
            ("Wall",       new Look { c = Color.white, smooth = 0.12f, tex = Dir + "/Textures/Cell_Wall_Color.png", tile = 0.5f }),
            ("FloorTile",  new Look { c = Color.white, smooth = 0.3f,  tex = Dir + "/Textures/Cell_FloorTile_Color.png", tile = 1f / 1.2f }),
            ("Wood",       new Look { c = new Color(0.8f, 0.78f, 0.75f), smooth = 0.3f, tex = "Assets/Environment/Hallway/Hallway.fbm/Wood066_2K_Color.jpg", tile = 1f }),
            ("WhiteSteel", new Look { c = new Color(0.72f, 0.72f, 0.7f), metal = 0.6f, smooth = 0.45f }),
            ("Steel",      new Look { c = new Color(0.33f, 0.34f, 0.35f), metal = 0.8f, smooth = 0.4f }),
            ("Paper",      new Look { c = new Color(0.78f, 0.77f, 0.72f), smooth = 0.08f }),
            ("Ceramic",    new Look { c = new Color(0.85f, 0.85f, 0.83f), smooth = 0.75f }),
            ("Grime",      new Look { c = new Color(0.2f, 0.18f, 0.15f), smooth = 0.1f }),
            ("LampShade",  new Look { c = new Color(1f, 0.95f, 0.85f), smooth = 0.5f, emit = new Color(1f, 0.85f, 0.6f) * 2f }),
            ("Cotton",     new Look { c = new Color(0.66f, 0.66f, 0.62f), smooth = 0.05f }),
            ("Liquid",     new Look { c = new Color(0.3f, 0.16f, 0.06f), smooth = 0.9f }),
            ("Glass",      new Look { c = new Color(0.62f, 0.68f, 0.68f), smooth = 0.92f }),
            ("Fixture",    new Look { c = new Color(0.42f, 0.42f, 0.4f), metal = 0.3f, smooth = 0.35f }),
        };

        static System.Collections.Generic.Dictionary<string, Material> Materials()
        {
            var d = new System.Collections.Generic.Dictionary<string, Material>();
            foreach (var (name, k) in Looks)
            {
                var m = Mat("M_Cell_" + name, k.c, k.metal, k.smooth);
                if (k.tex != null)
                {
                    var t = AssetDatabase.LoadAssetAtPath<Texture2D>(k.tex);
                    if (t == null) Debug.LogWarning("[Cell] texture missing: " + k.tex);
                    m.SetTexture("_BaseMap", t);
                    m.SetTextureScale("_BaseMap", new Vector2(k.tile, k.tile));
                    var imp = AssetImporter.GetAtPath(k.tex) as TextureImporter;
                    if (imp != null && imp.wrapMode != TextureWrapMode.Repeat) { imp.wrapMode = TextureWrapMode.Repeat; imp.SaveAndReimport(); }
                }
                if (k.emit.maxColorComponent > 0f)
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", k.emit);
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                }
                EditorUtility.SetDirty(m);
                d["M_Cell_" + name] = m;
            }
            AssetDatabase.SaveAssets();
            return d;
        }

        static Material Mat(string name, Color c, float metallic, float smoothness)
        {
            if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder(Dir, "Materials");
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Smoothness", smoothness);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        static void ConfigureModel(System.Collections.Generic.Dictionary<string, Material> mats)
        {
            var imp = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (imp == null) return;
            imp.globalScale = 1f;
            imp.useFileScale = true;
            imp.importCameras = false;
            imp.importLights = false;
            imp.animationType = ModelImporterAnimationType.None;
            imp.importAnimation = false;
            imp.isReadable = false;
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            imp.materialLocation = ModelImporterMaterialLocation.InPrefab;
            foreach (var kv in mats) imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
            imp.SaveAndReimport();
        }
    }
}
