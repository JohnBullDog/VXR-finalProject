using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using VXR.Story;

namespace VXR.EditorTools
{
    /// <summary>
    /// VXR > Story > Set Up Skeleton Stalker: imports the skeleton robot (Characters/Skeleton/SkeletonRobot.fbx) as a
    /// Humanoid (its own 20-bone rig mapped by hand, arms raised to a T-pose for the avatar) so Mixamo clips play on it,
    /// sets up its jumpscare animation (Animations/Skeleton_Jumpscare.fbx), materials and animator, and puts a
    /// <see cref="SkeletonStalker"/> in the open scene with its sounds, the player's vision cones
    /// (<see cref="EyeVisibilityCones"/> on the Main Camera) and the floor points it may appear at.
    /// Safe to run again (rebuilds the stalker, keeps its tuning).
    /// </summary>
    public static class StalkerSetup
    {
        const string Dir = "Assets/Characters/Skeleton";
        const string ModelPath = Dir + "/SkeletonRobot.fbx";
        const string AnimPath = Dir + "/Animations/Skeleton_Jumpscare.fbx";
        const string ControllerPath = Dir + "/SkeletonRobot.controller";
        const string MatDir = Dir + "/Materials";
        const string TexDir = Dir + "/Textures";

        // the skeleton's bones -> Unity humanoid bones
        static readonly (string human, string bone)[] Map =
        {
            ("Hips", "spine"), ("Spine", "spine1"), ("Chest", "spine2"), ("UpperChest", "chest"), ("Neck", "neck"), ("Head", "head"),
            ("LeftUpperArm", "upper_arm.L"), ("LeftLowerArm", "forearm.L"), ("LeftHand", "hand.L"),
            ("RightUpperArm", "upper_arm.R"), ("RightLowerArm", "forearm.R"), ("RightHand", "hand.R"),
            ("LeftUpperLeg", "thigh.L"), ("LeftLowerLeg", "shin.L"), ("LeftFoot", "foot.L"), ("LeftToes", "toe.L"),
            ("RightUpperLeg", "thigh.R"), ("RightLowerLeg", "shin.R"), ("RightFoot", "foot.R"), ("RightToes", "toe.R"),
        };

        // material name in the FBX -> (colour, metallic, smoothness, emission)
        static readonly Dictionary<string, (Color color, float metal, float smooth, Color emission)> Mats = new()
        {
            ["Skull"] = (new Color(0.56f, 0.53f, 0.47f), 0.15f, 0.3f, Color.black),
            ["Skeleton"] = (new Color(0.5f, 0.47f, 0.42f), 0.15f, 0.28f, Color.black),
            ["Mechanism_1"] = (new Color(0.17f, 0.17f, 0.19f), 0.85f, 0.45f, Color.black),
            ["Mechanism_2"] = (new Color(0.24f, 0.19f, 0.15f), 0.7f, 0.35f, Color.black),
            ["White emission"] = (new Color(0.75f, 0.73f, 0.7f), 0f, 0.6f, Color.black),   // no glow: it only shows by the light around it
        };

        [MenuItem("VXR/Story/Set Up Skeleton Stalker", false, 34)]
        public static void Menu()
        {
            Debug.Log("[Stalker] " + Run());
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }

        public static void Batch()
        {
            int code = 0;
            try
            {
                var scene = EditorSceneManager.OpenScene("Assets/Scenes/Hallway.unity");
                Debug.Log("[Stalker] " + Run());
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                Debug.Log("[Stalker] BATCH OK");
            }
            catch (System.Exception e) { Debug.LogException(e); code = 1; }
            EditorApplication.Exit(code);
        }

        public static string Run()
        {
            var notes = new List<string>();
            var mats = MakeMaterials(notes);
            var avatar = ImportModel(mats, notes);
            ImportAnimation(notes);
            var controller = MakeController();
            BuildScene(avatar, controller, notes);
            return string.Join("; ", notes);
        }

        // ------------------------------------------------------------------ assets

        static Dictionary<string, Material> MakeMaterials(List<string> notes)
        {
            Directory.CreateDirectory(MatDir);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            var result = new Dictionary<string, Material>();
            int textured = 0;
            foreach (var (name, m) in Mats)
            {
                string path = $"{MatDir}/{name.Replace(' ', '_')}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
                mat.shader = shader;
                mat.SetColor("_BaseColor", m.color);
                mat.SetFloat("_Metallic", m.metal);
                mat.SetFloat("_Smoothness", m.smooth);
                // the textures, if they're ever added (Textures/<material>_BaseColor.png and so on)
                var baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{name}_BaseColor.png");
                if (baseTex != null) { mat.SetTexture("_BaseMap", baseTex); mat.SetColor("_BaseColor", Color.white); textured++; }
                var normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{name}_Normal_OpenGL.png");
                if (normal != null)
                {
                    var ti = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(normal));
                    if (ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); }
                    mat.SetTexture("_BumpMap", normal); mat.EnableKeyword("_NORMALMAP");
                }
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
                EditorUtility.SetDirty(mat);
                result[name] = mat;
            }
            notes.Add(textured > 0 ? $"{textured} materials textured" : "materials untextured (no Textures folder)");
            return result;
        }

        static Avatar ImportModel(Dictionary<string, Material> mats, List<string> notes)
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
            if (imp == null) throw new System.Exception("Missing " + ModelPath);
            bool changed = false;
            foreach (var (name, mat) in mats)
            {
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), name);
                if (!imp.GetExternalObjectMap().TryGetValue(id, out var cur) || cur != mat) { imp.AddRemap(id, mat); changed = true; }
            }
            if (imp.importCameras || imp.importLights) { imp.importCameras = false; imp.importLights = false; changed = true; }

            bool needsHuman = imp.animationType != ModelImporterAnimationType.Human ||
                              imp.humanDescription.human == null || imp.humanDescription.human.Length < Map.Length;
            if (needsHuman)
            {
                // pass 1: a plain import to read the bind pose
                imp.animationType = ModelImporterAnimationType.Generic;
                imp.SaveAndReimport();
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
                var inst = Object.Instantiate(prefab);
                inst.name = prefab.name;
                try
                {
                    var all = inst.GetComponentsInChildren<Transform>(true);
                    Transform Bone(string n) => all.FirstOrDefault(t => t.name == n) ?? throw new System.Exception("No bone " + n);
                    // the avatar wants a T-pose: raise the arms (they hang at about 45 degrees) out level to the sides
                    Vector3 across = Vector3.ProjectOnPlane(Bone("upper_arm.L").position - Bone("upper_arm.R").position, Vector3.up).normalized;
                    foreach (var (side, dir) in new[] { ("L", across), ("R", -across) })
                    {
                        Level(Bone("upper_arm." + side), Bone("forearm." + side).position, dir);
                        Level(Bone("forearm." + side), Bone("hand." + side).position, dir);
                    }
                    var hd = new HumanDescription
                    {
                        human = Map.Select(m => new HumanBone { humanName = m.human, boneName = m.bone, limit = new HumanLimit { useDefaultValues = true } }).ToArray(),
                        skeleton = all.Select(t => new SkeletonBone { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale }).ToArray(),
                        upperArmTwist = 0.5f, lowerArmTwist = 0.5f, upperLegTwist = 0.5f, lowerLegTwist = 0.5f,
                        armStretch = 0.05f, legStretch = 0.05f, feetSpacing = 0f, hasTranslationDoF = false,
                    };
                    imp.humanDescription = hd;
                }
                finally { Object.DestroyImmediate(inst); }
                imp.animationType = ModelImporterAnimationType.Human;
                imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                changed = true;
            }
            if (changed) imp.SaveAndReimport();

            var avatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().FirstOrDefault();
            notes.Add(avatar != null ? $"avatar human={avatar.isHuman} valid={avatar.isValid}" : "NO AVATAR");
            return avatar;
        }

        /// <summary>Turns <paramref name="bone"/> so the point <paramref name="child"/> lies along <paramref name="want"/>.</summary>
        static void Level(Transform bone, Vector3 child, Vector3 want)
        {
            Vector3 d = child - bone.position;
            bone.rotation = Quaternion.FromToRotation(d.normalized, want) * bone.rotation;
        }

        static void ImportAnimation(List<string> notes)
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(AnimPath);
            if (imp == null) { notes.Add("no jumpscare animation at " + AnimPath); return; }
            imp.animationType = ModelImporterAnimationType.Human;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.importCameras = false; imp.importLights = false;
            imp.importAnimation = true;
            var src = imp.defaultClipAnimations.FirstOrDefault();
            if (src == null) { imp.SaveAndReimport(); src = imp.defaultClipAnimations.FirstOrDefault(); }
            if (src == null) { notes.Add("jumpscare FBX has no animation"); return; }
            ModelImporterClipAnimation Clip(string name, float first, float last, bool loop)
            {
                return new ModelImporterClipAnimation
                {
                    name = name, takeName = src.takeName, firstFrame = first, lastFrame = last, loopTime = loop,
                    lockRootRotation = true, lockRootHeightY = true, lockRootPositionXZ = true,
                    keepOriginalOrientation = true, keepOriginalPositionY = true, keepOriginalPositionXZ = true,
                };
            }
            imp.clipAnimations = new[]
            {
                Clip("Jumpscare", src.firstFrame, src.lastFrame, false),
                Clip("Stand", src.firstFrame, src.firstFrame + 1, true),   // its first frame, held: standing, waiting
            };
            imp.SaveAndReimport();
            var clips = AssetDatabase.LoadAllAssetsAtPath(AnimPath).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__")).ToArray();
            notes.Add("clips: " + string.Join(", ", clips.Select(c => $"{c.name} {c.length:F1}s")));
        }

        static AnimatorController MakeController()
        {
            var clips = AssetDatabase.LoadAllAssetsAtPath(AnimPath).OfType<AnimationClip>().ToDictionary(c => c.name);
            AssetDatabase.DeleteAsset(ControllerPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            var sm = ctrl.layers[0].stateMachine;
            var stand = sm.AddState("Stand");
            stand.motion = clips.TryGetValue("Stand", out var s) ? s : null;
            var scare = sm.AddState("Jumpscare");
            scare.motion = clips.TryGetValue("Jumpscare", out var j) ? j : null;
            sm.defaultState = stand;
            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        // ------------------------------------------------------------------ scene

        static void BuildScene(Avatar avatar, AnimatorController controller, List<string> notes)
        {
            var stalker = Object.FindFirstObjectByType<SkeletonStalker>(FindObjectsInactive.Include);
            GameObject root;
            if (stalker == null)
            {
                root = new GameObject("Skeleton Stalker");
                Undo.RegisterCreatedObjectUndo(root, "Skeleton Stalker");
                stalker = root.AddComponent<SkeletonStalker>();
            }
            else root = stalker.gameObject;
            foreach (Transform c in root.transform.Cast<Transform>().ToArray()) Undo.DestroyObjectImmediate(c.gameObject);

            // the model
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
            model.name = "Skeleton Robot";
            var animator = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.avatar = avatar;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.lightProbeUsage = LightProbeUsage.BlendProbes;
            }
            var b = new Bounds(model.transform.position, Vector3.zero);
            foreach (var r in model.GetComponentsInChildren<Renderer>(true)) b.Encapsulate(r.bounds);
            notes.Add($"model {b.size.y:F2} m tall");

            // sounds and the jumpscare light
            var body = model.AddComponent<AudioSource>();
            body.playOnAwake = false; body.spatialBlend = 1f; body.minDistance = 1.5f; body.maxDistance = 20f;
            body.rolloffMode = AudioRolloffMode.Linear;
            var hbGo = new GameObject("Heartbeat");
            hbGo.transform.SetParent(root.transform, false);
            var hb = hbGo.AddComponent<AudioSource>();
            hb.playOnAwake = false; hb.spatialBlend = 0f; hb.volume = 0.9f;
            var lightGo = new GameObject("Scare Light");
            lightGo.transform.SetParent(root.transform, false);
            var scareLight = lightGo.AddComponent<Light>();
            scareLight.type = LightType.Point; scareLight.color = new Color(0.75f, 0.85f, 1f);
            scareLight.intensity = 2f; scareLight.range = 2.2f; scareLight.shadows = LightShadows.None;
            scareLight.lightmapBakeType = LightmapBakeType.Realtime; scareLight.enabled = false;

            stalker.model = model.transform;
            stalker.animator = animator;
            stalker.heartbeat = hb;
            stalker.body = body;
            stalker.scareLight = scareLight;
            stalker.heartbeatClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Scene/Stalker_Heartbeat.wav");
            stalker.vanishClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Scene/Stalker_Vanish.wav");
            stalker.scareClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Scene/Robot_Jumpscare.wav");
            stalker.flashlight = Object.FindFirstObjectByType<Flashlight>(FindObjectsInactive.Include);
            stalker.director = Object.FindFirstObjectByType<StoryDirector>(FindObjectsInactive.Include);
            stalker.seeThrough = Object.FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(c => { var n = c.name.ToLowerInvariant(); return n.Contains("glass") || n.Contains("window"); }).ToArray();

            // the player's vision cones
            var cam = Camera.main;
            if (cam != null && cam.GetComponent<EyeVisibilityCones>() == null) Undo.AddComponent<EyeVisibilityCones>(cam.gameObject);
            notes.Add(cam != null ? "vision cones on " + cam.name : "NO MAIN CAMERA for the vision cones");

            stalker.spawnPoints = SpawnPoints(root.transform);
            stalker.rooms = Rooms(stalker.spawnPoints);
            stalker.startDelay = new Vector2(60f, 180f);
            stalker.resetDelay = new Vector2(60f, 180f);
            stalker.afterScareDelay = new Vector2(60f, 180f);
            notes.Add($"{stalker.rooms.Length} rooms: " + string.Join(", ", stalker.rooms.Select(r => $"z {r.min.z:F1}-{r.max.z:F1}")));
            notes.Add($"{stalker.spawnPoints.Length} spawn points, {stalker.seeThrough.Length} see-through colliders");
            EditorUtility.SetDirty(stalker);

            // put its sound sources under the volume sliders
            SettingsSetup.Run();
        }

        /// <summary>
        /// The rooms: the bays between the lines of pillars across the building (it only appears in the player's bay, so it
        /// can't stand somewhere the flashlight can't reach in time).
        /// </summary>
        static Bounds[] Rooms(Vector3[] points)
        {
            if (points.Length == 0) return new Bounds[0];
            var lines = Object.FindObjectsByType<Collider>(FindObjectsSortMode.None)
                .Where(c => c.name.Contains("Pillar") && c.bounds.size.y > 2f)
                .Select(c => c.bounds.center.z).OrderBy(z => z).ToList();
            var cuts = new List<float>();
            foreach (var z in lines) if (cuts.Count == 0 || z - cuts[cuts.Count - 1] > 1f) cuts.Add(z);
            float minX = points.Min(p => p.x) - 0.5f, maxX = points.Max(p => p.x) + 0.5f;
            float minZ = points.Min(p => p.z) - 0.5f, maxZ = points.Max(p => p.z) + 0.5f;
            var edges = new List<float> { minZ };
            edges.AddRange(cuts.Where(z => z > minZ + 1f && z < maxZ - 1f));
            edges.Add(maxZ);
            var rooms = new List<Bounds>();
            for (int i = 0; i + 1 < edges.Count; i++)
            {
                var b = new Bounds();
                b.SetMinMax(new Vector3(minX, -10f, edges[i]), new Vector3(maxX, 10f, edges[i + 1]));
                if (points.Any(p => b.Contains(p))) rooms.Add(b);
            }
            return rooms.ToArray();
        }

        /// <summary>Open floor inside the building, with room for its body, away from the robot and the agent.</summary>
        static Vector3[] SpawnPoints(Transform ignore)
        {
            var probes = LightmapSettings.lightProbes;
            Bounds area;
            if (probes != null && probes.count > 0)
            {
                var pos = probes.positions;
                area = new Bounds(pos[0], Vector3.zero);
                foreach (var p in pos) area.Encapsulate(p);
            }
            else area = new Bounds(new Vector3(-1f, 0f, 15f), new Vector3(7f, 4f, 32f));

            var avoid = new List<Vector3>();
            foreach (var r in Object.FindObjectsByType<StoryRobot>(FindObjectsInactive.Include, FindObjectsSortMode.None)) avoid.Add(r.transform.position);
            foreach (var a in Object.FindObjectsByType<StoryAgent>(FindObjectsInactive.Include, FindObjectsSortMode.None)) avoid.Add(a.transform.position);

            var hits = new List<Vector3>();
            for (float x = area.min.x; x <= area.max.x; x += 0.5f)
            for (float z = area.min.z; z <= area.max.z; z += 0.5f)
            {
                if (!Physics.Raycast(new Vector3(x, area.max.y + 0.3f, z), Vector3.down, out var h, 6f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (h.normal.y < 0.9f) continue;
                hits.Add(h.point);
            }
            if (hits.Count == 0) return new Vector3[0];
            // the floor is the most common height (tables, boxes and shelves are higher)
            float floorY = hits.GroupBy(p => Mathf.Round(p.y * 10f) / 10f).OrderByDescending(g => g.Count()).First().Key;
            var result = new List<Vector3>();
            foreach (var p in hits)
            {
                if (Mathf.Abs(p.y - floorY) > 0.12f) continue;
                if (Physics.CheckCapsule(p + Vector3.up * 0.4f, p + Vector3.up * 1.7f, 0.3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (avoid.Any(a => Vector3.Distance(new Vector3(a.x, 0, a.z), new Vector3(p.x, 0, p.z)) < 1.5f)) continue;
                result.Add(p);
            }
            return result.ToArray();
        }
    }
}
