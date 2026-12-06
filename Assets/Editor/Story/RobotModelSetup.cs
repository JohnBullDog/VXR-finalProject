using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using VXR.Story;

namespace VXR.EditorTools.Story
{
    /// <summary>
    /// Swaps the seated dummy (Character_Placeholder) for the rigged robot in Assets/Characters/Robot:
    /// configures the model/animation/texture imports, builds the material and Animator Controller,
    /// places the robot where the dummy sat and moves the Story Robot component (and its voice) onto it.
    /// Seated = first frame of the Mixamo "Stand Up" clip; Jumpscare = "Superhuman Choke Lift".
    /// </summary>
    public static class RobotModelSetup
    {
        const string Root = "Assets/Characters/Robot";
        const string ModelPath = Root + "/Robot.fbx";
        const string ChokePath = Root + "/Animations/Robot_ChokeLift.fbx";
        const string StandPath = Root + "/Animations/Robot_StandUp.fbx";
        const string MaterialPath = Root + "/Robot.mat";
        const string ControllerPath = Root + "/Robot.controller";
        const string PlaceholderName = "Character_Placeholder";
        const string RobotName = "Robot";

        /// <summary>After adding/removing FBX files in Characters/Robot/Animations: rebuild the Animator Controller only.</summary>
        [MenuItem("VXR/Story/Rebuild Robot Animations", false, 23)]
        public static void RebuildAnimations()
        {
            string msg = RebuildAnimationsQuiet();
            Debug.Log("[Robot] " + msg);
            if (!Application.isBatchMode) EditorUtility.DisplayDialog("Robot animations", msg + "\n\nSave the scene to keep this.", "OK");
        }

        /// <summary>Same as the menu item, without the dialog. Returns the trigger list.</summary>
        public static string RebuildAnimationsQuiet()
        {
            ConfigureImports();
            var controller = BuildController();
            var robot = Object.FindFirstObjectByType<StoryRobot>(FindObjectsInactive.Include);
            if (robot != null && robot.animator != null)
            {
                Undo.RecordObject(robot.animator, "Robot animations");
                robot.animator.runtimeAnimatorController = controller;
                EditorSceneManager.MarkSceneDirty(robot.gameObject.scene);
            }
            return "Robot animation triggers: " + string.Join(", ", controller.parameters.Select(p => p.name));
        }

        [MenuItem("VXR/Story/Replace Dummy With Robot Model", false, 22)]
        public static void Menu()
        {
            string log = Run();
            EditorUtility.DisplayDialog("Robot model", log + "\nSave the scene to keep this.", "OK");
        }

        /// <summary>Unity.exe -batchmode -quit -projectPath &lt;project&gt; -executeMethod VXR.EditorTools.Story.RobotModelSetup.Batch</summary>
        public static void Batch()
        {
            int code = 0;
            try
            {
                var scene = EditorSceneManager.OpenScene("Assets/Scenes/Hallway.unity");
                Debug.Log("[Robot] " + Run());
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                Debug.Log("[Robot] BATCH OK, scene saved");
            }
            catch (System.Exception e) { Debug.LogError("[Robot] failed: " + e); code = 1; }
            EditorApplication.Exit(code);
        }

        public static string Run()
        {
            var log = new System.Text.StringBuilder();
            ConfigureImports();
            var mat = BuildMaterial();
            var controller = BuildController();
            log.AppendLine("imports, material and Animator Controller ready");

            // ---- scene
            var placeholder = FindInScene(PlaceholderName);
            if (placeholder == null) throw new System.Exception("Character_Placeholder not found in the open scene");
            Undo.RecordObject(placeholder, "Hide dummy");
            placeholder.SetActive(true);   // needed for its bounds (a re-run finds it hidden)
            // the current Story Robot (on the dummy, or on a robot from an earlier run): keep its settings and voice
            var oldRobot = Object.FindFirstObjectByType<StoryRobot>(FindObjectsInactive.Include);
            string talkT = "Talk", idleT = "Idle", scareT = "Jumpscare"; Transform target = null; float silent = 3f; AudioSource voice = null;
            if (oldRobot != null)
            {
                talkT = oldRobot.talkTrigger; idleT = oldRobot.idleTrigger; scareT = oldRobot.jumpscareTrigger;
                target = oldRobot.jumpscareTarget; silent = oldRobot.silentRecordingSeconds; voice = oldRobot.voice;
                if (voice != null) Undo.SetTransformParent(voice.transform, placeholder.transform, "Robot voice");
                if (oldRobot.gameObject.name == RobotName && oldRobot.GetComponent<Animator>() != null)
                    Undo.DestroyObjectImmediate(oldRobot.gameObject);   // rebuild cleanly
                else
                    Undo.DestroyObjectImmediate(oldRobot);
            }

            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var robotGo = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, placeholder.scene);
            robotGo.name = RobotName;
            Undo.RegisterCreatedObjectUndo(robotGo, "Robot model");
            foreach (var r in robotGo.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = mat;
            foreach (var smr in robotGo.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.updateWhenOffscreen = false;
                smr.lightProbeUsage = LightProbeUsage.BlendProbes;
                smr.quality = SkinQuality.Bone2;  // Quest
            }

            var animator = robotGo.GetComponent<Animator>() ?? robotGo.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.avatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().First();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // place it where the dummy sits: feet on the dummy's floor, facing the same way (toward the player)
            var phBounds = placeholder.GetComponentInChildren<Renderer>().bounds;
            robotGo.transform.SetPositionAndRotation(new Vector3(phBounds.center.x, phBounds.min.y, phBounds.center.z),
                                                     Quaternion.LookRotation(Vector3.back, Vector3.up));
            var seated = AssetDatabase.LoadAllAssetsAtPath(StandPath).OfType<AnimationClip>().First(c => c.name == "Seated");
            var b = PosedBounds(robotGo, seated);
            var p = robotGo.transform.position;
            robotGo.transform.position = p + new Vector3(phBounds.center.x - b.center.x, phBounds.min.y - b.min.y, phBounds.center.z - b.center.z);
            log.AppendLine($"robot placed at {robotGo.transform.position:F2}, seated size {b.size:F2} (dummy {phBounds.size:F2})");

            // ---- move the Story Robot onto the model
            var robot = Undo.AddComponent<StoryRobot>(robotGo);
            robot.talkTrigger = talkT; robot.idleTrigger = idleT; robot.jumpscareTrigger = scareT;
            robot.jumpscareTarget = target; robot.silentRecordingSeconds = silent; robot.voice = voice;
            robot.animator = animator;
            log.AppendLine(SceneAudioSetup.SetUpRobot(robot));   // servo sounds + jumpscare scream
            log.AppendLine(MeasureGrab(robot));                  // where the jumpscare's hand closes
            var head = animator.GetBoneTransform(HumanBodyBones.Head);
            if (robot.voice != null && head != null)
            {
                Undo.SetTransformParent(robot.voice.transform, head, "Robot voice");
                robot.voice.transform.localPosition = Vector3.zero;
                robot.voice.transform.position = head.position + robotGo.transform.forward * 0.08f + Vector3.up * 0.05f;
            }

            var director = Object.FindFirstObjectByType<StoryDirector>(FindObjectsInactive.Include);
            if (director != null) { Undo.RecordObject(director, "Robot model"); director.robot = robot; EditorUtility.SetDirty(director); }
            log.AppendLine(director != null ? "Story Director now uses the robot" : "WARNING: no Story Director in the scene");

            Undo.RecordObject(placeholder, "Hide dummy");
            placeholder.SetActive(false);
            log.AppendLine("dummy hidden (Character_Placeholder is inactive; re-enable it to get it back)");

            EditorSceneManager.MarkSceneDirty(robotGo.scene);
            Selection.activeGameObject = robotGo;
            return log.ToString();
        }

        // ------------------------------------------------------------------ assets

        static void ConfigureImports()
        {
            Tex(Root + "/Textures/Robot_BaseColor.png", true, TextureImporterType.Default, 2048);
            Tex(Root + "/Textures/Robot_Normal.png", false, TextureImporterType.NormalMap, 2048);
            Tex(Root + "/Textures/Robot_MetallicSmoothness.png", false, TextureImporterType.Default, 2048);
            Tex(Root + "/Textures/Robot_Emission.png", true, TextureImporterType.Default, 1024);

            var m = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
            m.animationType = ModelImporterAnimationType.Human;
            m.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            m.importAnimation = false;
            m.materialImportMode = ModelImporterMaterialImportMode.None;
            m.importCameras = m.importLights = false;
            m.SaveAndReimport();

            Anim(ChokePath, "ChokeLift", 0, -1, false);
            Anim(StandPath, "Seated", 0, 1, true);
            foreach (var (path, clip, end) in ExtraAnimations())
            {
                bool cycle = end == AnimEnd.Loop;
                bool inPlace = cycle || clip == "Leap";   // walk/run cycles and the leap: the scripts move it forward
                if (Ranges.TryGetValue(clip, out var r)) Anim(path, clip, r.first, r.last, cycle, relative: true, inPlace: inPlace);
                else Anim(path, clip, 0, -1, cycle, inPlace: inPlace);
                if (clip == "Stand") AddHold(path, StandStill);
            }
        }

        /// <summary>Standing still: the stand-up clip's last pose, held (after walking or running, instead of
        /// replaying the whole stand-up from the chair).</summary>
        public const string StandStill = "StandStill";

        static void AddHold(string path, string holdName)
        {
            var m = (ModelImporter)AssetImporter.GetAtPath(path);
            var clips = m.clipAnimations.ToList();
            var src = clips[0];
            var hold = new ModelImporterClipAnimation
            {
                name = holdName, takeName = src.takeName,
                firstFrame = src.lastFrame - 1, lastFrame = src.lastFrame, loopTime = true, loopPose = false,
                lockRootRotation = true, keepOriginalOrientation = true,
                lockRootHeightY = true, keepOriginalPositionY = true,
                lockRootPositionXZ = true, keepOriginalPositionXZ = false,   // centred, like the walk/run cycles
            };
            clips.RemoveAll(c => c.name == holdName);
            clips.Add(hold);
            m.clipAnimations = clips.ToArray();
            m.SaveAndReimport();
        }

        static void Tex(string path, bool srgb, TextureImporterType type, int size)
        {
            var t = (TextureImporter)AssetImporter.GetAtPath(path);
            t.textureType = type;
            t.sRGBTexture = srgb;
            t.maxTextureSize = size;
            t.mipmapEnabled = true;
            t.alphaIsTransparency = false;
            t.SaveAndReimport();
        }

        /// <summary>
        /// Extra animations that use only part of their file (frames counted from the clip's own start).
        /// Run: the running strides of "Standing Jump Running To Run Forward", one left-right cycle, so it loops.
        /// </summary>
        static readonly System.Collections.Generic.Dictionary<string, (float first, float last)> Ranges =
            new System.Collections.Generic.Dictionary<string, (float first, float last)> { ["Run"] = (36f, 57f) };

        /// <summary>Humanoid clip, kept in place (root motion baked into the pose).</summary>
        static void Anim(string path, string clipName, float first, float last, bool loop, bool relative = false, bool inPlace = false)
        {
            var m = (ModelImporter)AssetImporter.GetAtPath(path);
            m.animationType = ModelImporterAnimationType.Human;
            m.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            m.importAnimation = true;
            m.materialImportMode = ModelImporterMaterialImportMode.None;
            m.importCameras = m.importLights = false;
            var src = m.defaultClipAnimations.First();
            src.name = clipName;
            float start = relative ? src.firstFrame : 0f;
            src.firstFrame = start + first;
            if (last >= 0) src.lastFrame = start + last;
            src.loopTime = loop;
            src.loopPose = loop && relative;   // a cut-out cycle: blend its ends so the loop doesn't pop
            src.lockRootRotation = true;  src.keepOriginalOrientation = true;
            src.lockRootHeightY = true;   src.keepOriginalPositionY = true;
            if (inPlace)
            {
                // a walk/run cycle: its forward travel stays out of the pose (the Animator discards it; the story
                // scripts move the robot along its path), centred on the body, so it steps on the spot. Baking it in
                // made the body drift a stride ahead and snap back every cycle, and "original" put a cycle cut from
                // the middle of a clip metres away from where the robot really is.
                src.lockRootPositionXZ = false; src.keepOriginalPositionXZ = false;
                src.loopPose = loop;
            }
            else { src.lockRootPositionXZ = true; src.keepOriginalPositionXZ = true; }
            m.clipAnimations = new[] { src };
            m.SaveAndReimport();
        }

        static Material BuildMaterial()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, MaterialPath); }
            mat.shader = Shader.Find("Universal Render Pipeline/Lit");
            Texture2D L(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/" + n);
            mat.SetTexture("_BaseMap", L("Robot_BaseColor.png"));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_MetallicGlossMap", L("Robot_MetallicSmoothness.png"));
            mat.SetFloat("_Smoothness", 1f);
            mat.SetFloat("_SmoothnessTextureChannel", 0);   // metallic alpha
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetTexture("_BumpMap", L("Robot_Normal.png"));
            mat.SetFloat("_BumpScale", 1f);
            mat.EnableKeyword("_NORMALMAP");
            mat.SetTexture("_EmissionMap", L("Robot_Emission.png"));
            mat.SetColor("_EmissionColor", Color.white * 1.5f);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            AssetDatabase.SaveAssets();
            return mat;
        }

        static AnimatorController BuildController()
        {
            AssetDatabase.DeleteAsset(ControllerPath);
            var c = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            foreach (var p in new[] { "Talk", "Idle", "Jumpscare" }) c.AddParameter(p, AnimatorControllerParameterType.Trigger);
            var layers = c.layers; layers[0].iKPass = true; c.layers = layers;   // look-at IK (the robot looks at the player)
            var sm = c.layers[0].stateMachine;
            var seatedClip = AssetDatabase.LoadAllAssetsAtPath(StandPath).OfType<AnimationClip>().First(x => x.name == "Seated");
            var chokeClip = AssetDatabase.LoadAllAssetsAtPath(ChokePath).OfType<AnimationClip>().First(x => x.name == "ChokeLift");

            var seated = sm.AddState("Seated", new Vector3(300, 0));
            seated.motion = seatedClip;
            var talk = sm.AddState("Talk", new Vector3(300, 100));   // seated while the recording plays
            talk.motion = seatedClip;
            var scare = sm.AddState("Jumpscare", new Vector3(300, 220));
            scare.motion = chokeClip;
            scare.speed = 1.15f;
            sm.defaultState = seated;

            void AnyTo(AnimatorState to, string trigger, float dur, float offset)
            {
                var t = sm.AddAnyStateTransition(to);
                t.AddCondition(AnimatorConditionMode.If, 0, trigger);
                t.hasExitTime = false; t.duration = dur; t.offset = offset; t.canTransitionToSelf = false;
            }
            AnyTo(scare, "Jumpscare", 0f, 0.1f);    // skip the wind-up: the hand is already coming out
            AnyTo(talk, "Talk", 0.2f, 0f);
            AnyTo(seated, "Idle", 0.2f, 0f);

            // every other FBX in Animations/ = a state + a trigger of the same name (for the story's animation cues).
            // One-shots go back to sitting when they finish; *_Loop clips loop and *_Hold clips keep their last pose
            // until the next trigger (the trigger name drops the suffix: Robot_Stand_Hold.fbx -> "Stand").
            int row = 0;
            foreach (var (path, clipName, end) in ExtraAnimations())
            {
                var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(x => x.name == clipName);
                if (clip == null) { Debug.LogWarning("[Robot] no clip in " + path); continue; }
                c.AddParameter(clipName, AnimatorControllerParameterType.Trigger);
                var st = sm.AddState(clipName, new Vector3(620, 40 * row++));
                st.motion = clip;
                AnyTo(st, clipName, 0.25f, 0f);
                if (clipName == "Stand")
                {
                    var still = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(x => x.name == StandStill);
                    if (still != null)
                    {
                        c.AddParameter(StandStill, AnimatorControllerParameterType.Trigger);
                        var ss = sm.AddState(StandStill, new Vector3(620, 40 * row++));
                        ss.motion = still;
                        AnyTo(ss, StandStill, 0.35f, 0f);
                    }
                }
                if (end == AnimEnd.BackToSeated)
                {
                    var back = st.AddTransition(seated);
                    back.hasExitTime = true; back.exitTime = 0.92f; back.duration = 0.3f;
                }
            }
            AssetDatabase.SaveAssets();
            return c;
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>
        /// Extra animations: every FBX in Animations/ besides Stand Up and Choke Lift. The trigger/state name is the
        /// file name without "Robot_" (Robot_ShakeHead.fbx -> ShakeHead); a name ending in _Loop loops.
        /// </summary>
        /// <summary>How an extra animation ends: back to sitting, loop until the next trigger, or hold its last pose.</summary>
        enum AnimEnd { BackToSeated, Loop, Hold }

        static System.Collections.Generic.IEnumerable<(string path, string clip, AnimEnd end)> ExtraAnimations()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Root + "/Animations" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (path == ChokePath || path == StandPath || !path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase)) continue;
                var name = System.IO.Path.GetFileNameWithoutExtension(path);
                if (name.StartsWith("Robot_")) name = name.Substring(6);
                name = new string(name.Where(ch => char.IsLetterOrDigit(ch) || ch == '_').ToArray());
                var end = AnimEnd.BackToSeated;
                if (name.EndsWith("_Loop")) { end = AnimEnd.Loop; name = name.Substring(0, name.Length - 5); }
                else if (name.EndsWith("_Hold")) { end = AnimEnd.Hold; name = name.Substring(0, name.Length - 5); }
                yield return (path, name, end);
            }
        }

        [MenuItem("VXR/Story/Measure Robot Jumpscare Grab", false, 24)]
        public static void MeasureGrabMenu()
        {
            var robot = Object.FindFirstObjectByType<StoryRobot>(FindObjectsInactive.Include);
            string msg = robot != null ? MeasureGrab(robot) : "No Story Robot in the open scene.";
            Debug.Log("[Robot] " + msg);
            if (!Application.isBatchMode) EditorUtility.DisplayDialog("Robot jumpscare", msg + "\n\nSave the scene to keep this.", "OK");
        }

        /// <summary>
        /// Samples the jumpscare clip to find when the grabbing (right) hand is furthest forward, and where it is
        /// relative to the robot's feet then. The Story Robot uses this to stand where that hand lands on the player's neck.
        /// </summary>
        public static string MeasureGrab(StoryRobot robot)
        {
            var anim = robot.animator;
            var clip = AssetDatabase.LoadAllAssetsAtPath(ChokePath).OfType<AnimationClip>().FirstOrDefault(c => c.name == "ChokeLift");
            var seated = AssetDatabase.LoadAllAssetsAtPath(StandPath).OfType<AnimationClip>().FirstOrDefault(c => c.name == "Seated");
            if (anim == null || clip == null) return "Couldn't measure the jumpscare grab (no Animator or ChokeLift clip).";
            var t = robot.transform;
            Vector3 best = Vector3.zero; float bestTime = 0f, bestZ = float.MinValue;
            for (float time = 0.3f; time <= clip.length * 0.55f; time += 1f / 30f)
            {
                clip.SampleAnimation(robot.gameObject, time);
                var hand = anim.GetBoneTransform(HumanBodyBones.RightHand);
                Vector3 local = Quaternion.Inverse(t.rotation) * (hand.position - t.position);
                if (local.z > bestZ) { bestZ = local.z; best = local; bestTime = time; }
            }
            // which way the chest faces at the grab (this clip twists the body sideways), from the shoulder line
            clip.SampleAnimation(robot.gameObject, bestTime);
            Vector3 across = anim.GetBoneTransform(HumanBodyBones.RightUpperArm).position - anim.GetBoneTransform(HumanBodyBones.LeftUpperArm).position;
            Vector3 chestFwd = Quaternion.Inverse(t.rotation) * Vector3.Cross(across, Vector3.up);
            float torsoYaw = Mathf.Atan2(chestFwd.x, chestFwd.z) * Mathf.Rad2Deg;
            Vector3 chestLocal = Quaternion.Inverse(t.rotation) * ((anim.GetBoneTransform(HumanBodyBones.RightUpperArm).position +
                                                                    anim.GetBoneTransform(HumanBodyBones.LeftUpperArm).position) * 0.5f - t.position);
            // how high the clip raises the hand after the grab (the player is lifted by this much)
            var lift = new AnimationCurve();
            float grabY = best.y, top = 0f;
            for (float time = bestTime; time <= clip.length; time += 1f / 15f)
            {
                clip.SampleAnimation(robot.gameObject, time);
                float dy = (Quaternion.Inverse(t.rotation) * (anim.GetBoneTransform(HumanBodyBones.RightHand).position - t.position)).y - grabY;
                top = Mathf.Max(top, dy);
                lift.AddKey(time, top);   // never comes back down: the player stays held up at the top
            }
            if (seated != null) seated.SampleAnimation(robot.gameObject, 0f);   // back to its seated pose in the editor
            Undo.RecordObject(robot, "Measure jumpscare grab");
            robot.grabHandLocal = best;
            robot.grabClipTime = bestTime;
            robot.grabTorsoYaw = torsoYaw;
            robot.grabChestLocal = chestLocal;
            robot.liftCurve = lift;
            if (robot.animatedJumpscareSeconds < 1.6f) robot.animatedJumpscareSeconds = 1.6f;   // long enough to see the lift before the fade
            EditorUtility.SetDirty(robot);
            EditorSceneManager.MarkSceneDirty(robot.gameObject.scene);
            return $"Jumpscare grab: hand at {best:F2} from the robot's feet, {bestTime:F2} s into the clip, chest turned {torsoYaw:F0} deg, lifts {top:F2} m.";
        }

        static Bounds PosedBounds(GameObject go, AnimationClip clip)
        {
            clip.SampleAnimation(go, 0f);
            var smr = go.GetComponentInChildren<SkinnedMeshRenderer>();
            var mesh = new Mesh();
            smr.BakeMesh(mesh, true);
            var verts = mesh.vertices;
            var m = smr.transform.localToWorldMatrix;
            var b = new Bounds(m.MultiplyPoint3x4(verts[0]), Vector3.zero);
            foreach (var v in verts) b.Encapsulate(m.MultiplyPoint3x4(v));
            Object.DestroyImmediate(mesh);
            return b;
        }

        static GameObject FindInScene(string name) =>
            Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                  .Where(t => t.name == name).Select(t => t.gameObject).FirstOrDefault();
    }
}
