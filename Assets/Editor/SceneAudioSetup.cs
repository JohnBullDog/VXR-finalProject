using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VXR.Story;

namespace VXR.EditorTools
{
    /// <summary>
    /// VXR > Audio > Set Up Scene Audio: places the hallway's sound emitters (sounds in Assets/Audio/Scene,
    /// made by Tools/MakeSceneAudio.py). Safe to run again: it rebuilds the "Scene Audio" object.
    ///  - rain at every window, fluorescent hum at every overhead light (the flicker light buzzes and crackles with it),
    ///  - very quiet city ambience out on the street,
    ///  - the passing truck's engine (rides on FX_PassingLight),
    ///  - the robot's servo sounds and its jumpscare scream.
    /// </summary>
    public static class SceneAudioSetup
    {
        const string Dir = "Assets/Audio/Scene/";
        const string RootName = "Scene Audio";
        const float HallWindowWallX = -4.5f;   // see docs/scene-overview.md (Coordinates)

        [MenuItem("VXR/Audio/Set Up Scene Audio", false, 40)]
        public static void Menu()
        {
            string log = Run();
            EditorUtility.DisplayDialog("Scene audio", log + "\nSave the scene to keep this.", "OK");
        }

        /// <summary>Unity.exe -batchmode -quit -projectPath &lt;project&gt; -executeMethod VXR.EditorTools.SceneAudioSetup.Batch</summary>
        public static void Batch()
        {
            int code = 0;
            try
            {
                var scene = EditorSceneManager.OpenScene("Assets/Scenes/Hallway.unity");
                Debug.Log("[Audio] " + Run());
                EditorSceneManager.SaveScene(scene);
                Debug.Log("[Audio] BATCH OK, scene saved");
            }
            catch (System.Exception e) { Debug.LogError("[Audio] failed: " + e); code = 1; }
            EditorApplication.Exit(code);
        }

        static AudioClip Clip(string file) => AssetDatabase.LoadAssetAtPath<AudioClip>(Dir + file);

        public static string Run()
        {
            ConfigureImports();
            var log = new System.Text.StringBuilder();

            var old = GameObject.Find(RootName);
            if (old != null) Undo.DestroyObjectImmediate(old);
            var root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Scene audio");

            // 1. rain at the windows (just inside the glass)
            var rainGroup = Child(root.transform, "Rain (windows)", Vector3.zero);
            int windows = 0, emitters = 0;
            // only the hall's window wall (x ≈ -4.5); other Window_* pieces in the FBX sit outside the building
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                                    .Where(r => r.name.StartsWith("Window_") && Mathf.Abs(r.bounds.center.x - HallWindowWallX) < 1.5f)
                                    .OrderBy(r => r.bounds.center.z))
            {
                var b = r.bounds;
                // two emitters along each (6 m) window, just inside the glass
                foreach (float k in new[] { -0.25f, 0.25f })
                {
                    var c = new Vector3(b.center.x + 0.15f, b.center.y, b.center.z + b.size.z * k);
                    var src = Source(Child(rainGroup, $"Rain {r.name} {(k < 0 ? "A" : "B")}", c).gameObject, Clip("Rain_Window_Loop.wav"), 0.45f, 1.2f, 9f, true);
                    src.spread = 90f;
                    emitters++;
                }
                windows++;
            }
            log.AppendLine($"rain: {windows} windows, {emitters} emitters" + (windows == 0 ? " (WARNING: no Window_* on the window wall)" : ""));

            // 2. overhead lights hum; the flicker one follows its light
            var lightGroup = Child(root.transform, "Light Hum", Vector3.zero);
            int lamps = 0;
            var lightsRoot = GameObject.Find("Lights");
            if (lightsRoot != null)
            {
                foreach (var l in lightsRoot.GetComponentsInChildren<Light>(true).Where(l => l.transform.position.y > 1.2f))
                {
                    bool flicker = l.GetComponent<FlickerLight>() != null;
                    var go = Child(lightGroup, "Hum " + l.name, l.transform.position).gameObject;
                    var src = Source(go, Clip("Light_Hum_Loop.wav"), flicker ? 0.35f : 0.2f, 0.4f, 6f, true);
                    var hum = go.AddComponent<LightHum>();
                    hum.volume = src.volume;
                    if (flicker) { hum.source = l; hum.tick = Clip("Light_Tick.wav"); }
                    lamps++;
                }
            }
            log.AppendLine($"light hum: {lamps} lights" + (lightsRoot == null ? " (WARNING: no 'Lights' object)" : ""));

            // 3. city ambience: out on the street, very quiet, wide
            var cityGroup = Child(root.transform, "City (street)", Vector3.zero);
            foreach (var z in new[] { 6f, 22f })
            {
                var src = Source(Child(cityGroup, "City " + z, new Vector3(-12f, 3f, z)).gameObject, Clip("City_Ambience_Loop.wav"), 0.12f, 10f, 40f, true);
                src.spread = 160f;
                src.rolloffMode = AudioRolloffMode.Linear;
            }
            log.AppendLine("city: 2 street emitters (very low)");

            // 4. the passing truck
            var loop = Object.FindFirstObjectByType<PassingLightLoop>(FindObjectsInactive.Include);
            if (loop != null)
            {
                var old2 = loop.transform.Find("Engine Audio");
                if (old2 != null) Undo.DestroyObjectImmediate(old2.gameObject);
                var go = new GameObject("Engine Audio");
                Undo.RegisterCreatedObjectUndo(go, "Scene audio");
                go.transform.SetParent(loop.transform, false);
                var src = Source(go, Clip("Car_Pass_Loop.wav"), 0.8f, 3f, 35f, false);
                src.playOnAwake = false;
                src.dopplerLevel = 1.2f;
                src.spread = 40f;
                Undo.RecordObject(loop, "Scene audio");
                loop.engine = src;
                EditorUtility.SetDirty(loop);
                log.AppendLine("car: engine on " + loop.name);
            }
            else log.AppendLine("WARNING: no PassingLightLoop (car) found");

            // 5. robot
            var robot = Object.FindFirstObjectByType<StoryRobot>(FindObjectsInactive.Include);
            log.AppendLine(robot != null ? SetUpRobot(robot) : "WARNING: no Story Robot found");

            EditorSceneManager.MarkSceneDirty(root.scene);
            return log.ToString();
        }

        /// <summary>Servo emitter on the robot's chest + clips, and the jumpscare scream as the Story Director's default.</summary>
        public static string SetUpRobot(StoryRobot robot)
        {
            if (Clip("Robot_Servo_1.wav") == null) return "robot: no robot sounds in " + Dir;
            Undo.RecordObject(robot, "Robot sounds");
            var anim = robot.animator;
            var chest = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.UpperChest) ?? anim.GetBoneTransform(HumanBodyBones.Chest) : null;
            var parent = chest != null ? chest : robot.transform;

            var old = robot.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Robot Mechanics");
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
            var go = new GameObject("Robot Mechanics");
            Undo.RegisterCreatedObjectUndo(go, "Robot sounds");
            go.transform.SetParent(parent, false);
            var src = Source(go, null, 1f, 0.5f, 10f, false);
            src.playOnAwake = false;

            robot.mechanics = src;
            robot.movementSounds = new[] { "Robot_Servo_1.wav", "Robot_Servo_2.wav", "Robot_Servo_3.wav", "Robot_Servo_4.wav" }.Select(Clip).ToArray();
            robot.jumpscareMovementSounds = new[] { Clip("Robot_Clank.wav") };
            EditorUtility.SetDirty(robot);

            var director = Object.FindFirstObjectByType<StoryDirector>(FindObjectsInactive.Include);
            if (director != null)
            {
                Undo.RecordObject(director, "Robot sounds");
                director.defaultJumpscareSound = Clip("Robot_Jumpscare.wav");
                if (Clip("Record_Scratch.wav") != null) director.escapeSound = Clip("Record_Scratch.wav");
                EditorUtility.SetDirty(director);
            }
            return "robot: servo sounds on " + parent.name + ", jumpscare scream set as the Story Director's default";
        }

        // ------------------------------------------------------------------ helpers

        static Transform Child(Transform parent, string name, Vector3 worldPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            return go.transform;
        }

        static AudioSource Source(GameObject at, AudioClip clip, float volume, float minDist, float maxDist, bool loopAndPlay)
        {
            var src = at.AddComponent<AudioSource>();
            src.clip = clip;
            src.volume = volume;
            src.loop = loopAndPlay;
            src.playOnAwake = loopAndPlay;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = minDist;
            src.maxDistance = maxDist;
            src.dopplerLevel = 0f;
            return src;
        }

        static void ConfigureImports()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { Dir.TrimEnd('/') }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = (AudioImporter)AssetImporter.GetAtPath(path);
                bool loop = path.EndsWith("_Loop.wav");
                imp.forceToMono = true;
                imp.loadInBackground = loop;
                var s = imp.defaultSampleSettings;
                s.loadType = loop ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = loop ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
                s.quality = 0.5f;
                s.preloadAudioData = true;
                imp.defaultSampleSettings = s;
                imp.SaveAndReimport();
            }
        }
    }
}
