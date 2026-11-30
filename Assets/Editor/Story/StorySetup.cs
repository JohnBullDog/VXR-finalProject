using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VXR.Story;

namespace VXR.EditorTools.Story
{
    /// <summary>Menu items for setting the story up in a scene and for turning a model into a story record.</summary>
    public static class StorySetup
    {
        const string StoryFolder = "Assets/Story";
        const string RecordsFolder = "Assets/Story/Records";
        const string MainStoryPath = "Assets/Story/Main Story.asset";
        const string RobotPlaceholderName = "Character_Placeholder";

        [MenuItem("VXR/Story/Set Up Story In Open Scene", false, 20)]
        public static void SetUpStory()
        {
            var director = Run(out string log, out string error);
            if (director == null) { EditorUtility.DisplayDialog("Story setup", error, "OK"); return; }
            Selection.activeObject = director;
            StoryGraphWindow.Open(director.story);
            EditorUtility.DisplayDialog("Story setup", log + "\nSave the scene to keep this.", "OK");
        }

        /// <summary>
        /// Command line (Unity closed): opens the Hallway scene, sets the story up, saves, quits.
        /// Unity.exe -batchmode -quit -projectPath &lt;project&gt; -executeMethod VXR.EditorTools.Story.StorySetup.SetUpStoryBatch
        /// </summary>
        public static void SetUpStoryBatch()
        {
            int code = 0;
            try
            {
                var scene = EditorSceneManager.OpenScene("Assets/Scenes/Hallway.unity");
                var director = Run(out string log, out string error);
                if (director == null) { Debug.LogError("[Story] setup failed: " + error); code = 1; }
                else
                {
                    EditorSceneManager.SaveScene(scene);
                    AssetDatabase.SaveAssets();
                    Debug.Log("[Story] BATCH SETUP OK, scene saved");
                }
            }
            catch (System.Exception e) { Debug.LogError("[Story] setup failed: " + e); code = 1; }
            EditorApplication.Exit(code);
        }

        static StoryDirector Run(out string summary, out string error)
        {
            summary = error = null;
            var log = new System.Text.StringBuilder();

            // turntable (and remove the old demo records)
            var hallway = GameObject.Find("Hallway");
            if (hallway != null) log.AppendLine(HallwayRecords.RemoveDemoRecords(hallway));
            var player = Object.FindFirstObjectByType<RecordPlayer>(FindObjectsInactive.Include);
            if (player == null && hallway != null) { log.AppendLine(HallwayRecords.Setup(hallway)); player = Object.FindFirstObjectByType<RecordPlayer>(FindObjectsInactive.Include); }
            if (player == null)
            {
                error = "No record player (turntable socket) found in the open scene. Run VXR > Set Up Records first.";
                return null;
            }

            // director
            var director = Object.FindFirstObjectByType<StoryDirector>(FindObjectsInactive.Include);
            if (director == null)
            {
                var go = new GameObject("Story Director");
                Undo.RegisterCreatedObjectUndo(go, "Set up story");
                director = go.AddComponent<StoryDirector>();
                log.AppendLine("created Story Director");
            }
            Undo.RecordObject(director, "Set up story");
            director.recordPlayer = player;
            if (director.computer == null) director.computer = Object.FindFirstObjectByType<VideoScreen>(FindObjectsInactive.Include);
            log.AppendLine(director.computer != null ? "computer: " + director.computer.name : "WARNING: no computer screen (VideoScreen) found");

            var fader = director.GetComponent<ScreenFader>();
            if (fader == null) fader = Undo.AddComponent<ScreenFader>(director.gameObject);
            fader.fadeShader = Shader.Find("VXR/ScreenFade");
            director.fader = fader;

            // Restart / Continue menu (a normal world-space canvas the team can restyle)
            if (director.endMenu == null) director.endMenu = Object.FindFirstObjectByType<StoryEndMenu>(FindObjectsInactive.Include);
            if (director.endMenu == null)
            {
                director.endMenu = StoryEndMenu.CreateDefault();
                Undo.RegisterCreatedObjectUndo(director.endMenu.gameObject, "Set up story");
                SceneManager.MoveGameObjectToScene(director.endMenu.gameObject, director.gameObject.scene);
                log.AppendLine("created Story End Menu (Restart / Continue)");
            }

            // robot (the dummy until the real model arrives)
            if (director.robot == null) director.robot = Object.FindFirstObjectByType<StoryRobot>(FindObjectsInactive.Include);
            if (director.robot == null)
            {
                var dummy = FindInScene(RobotPlaceholderName);
                if (dummy != null) { director.robot = SetUpRobot(dummy); log.AppendLine("robot: " + dummy.name + " (dummy)"); }
                else log.AppendLine("WARNING: no robot found; add a Story Robot component to it and drag it into the Story Director");
            }

            // story graph
            if (director.story == null)
            {
                director.story = AssetDatabase.LoadAssetAtPath<StoryGraph>(MainStoryPath) ?? CreateStarterStory();
                log.AppendLine("story: " + AssetDatabase.GetAssetPath(director.story));
            }

            EditorUtility.SetDirty(director);
            EditorSceneManager.MarkSceneDirty(director.gameObject.scene);
            summary = log.ToString();
            Debug.Log("[Story] setup:\n" + summary);
            return director;
        }

        static StoryRobot SetUpRobot(GameObject dummy)
        {
            Undo.RegisterFullObjectHierarchyUndo(dummy, "Set up robot");
            foreach (var t in dummy.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);     // it moves now
            var robot = Undo.AddComponent<StoryRobot>(dummy);

            var r = dummy.GetComponentInChildren<Renderer>();
            var voiceGo = new GameObject("Robot Voice");
            Undo.RegisterCreatedObjectUndo(voiceGo, "Set up robot");
            voiceGo.transform.SetParent(dummy.transform, false);
            if (r != null)
            {
                var b = r.bounds;   // roughly mouth height: near the top of the model
                voiceGo.transform.position = new Vector3(b.center.x, b.max.y - b.size.y * 0.12f, b.center.z);
            }
            var src = voiceGo.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 1f;
            src.minDistance = 0.6f;
            src.maxDistance = 12f;
            robot.voice = src;
            return robot;
        }

        static StoryGraph CreateStarterStory()
        {
            EnsureFolder(StoryFolder);
            var g = ScriptableObject.CreateInstance<StoryGraph>();
            var start = new StartNode { position = new Vector2(0, 160) };
            var prompt = new PromptNode { label = "Prompt 1", position = new Vector2(340, 60),
                notes = "Example step: set the prompt video, add choices (records), and connect each choice to what happens next." };
            var scare = new JumpscareNode { position = new Vector2(780, 300) };
            var ending = new EndingNode { label = "Ending A", position = new Vector2(780, 0) };
            start.next = prompt.guid;
            prompt.otherRecordsNext = scare.guid;
            g.nodes.AddRange(new StoryNode[] { start, prompt, scare, ending });
            AssetDatabase.CreateAsset(g, MainStoryPath);
            AssetDatabase.SaveAssets();
            return g;
        }

        [MenuItem("GameObject/VXR/Make Story Record", false, 20)]
        public static void MakeStoryRecord()
        {
            EnsureFolder(RecordsFolder);
            foreach (var go in Selection.gameObjects.Where(g => g.GetComponent<MeshFilter>() != null))
            {
                Undo.RegisterFullObjectHierarchyUndo(go, "Make story record");
                var data = HallwayRecords.MakeGrabbable(go);
                if (data.story == null)
                {
                    var rec = ScriptableObject.CreateInstance<StoryRecord>();
                    rec.title = go.name;
                    string path = AssetDatabase.GenerateUniqueAssetPath($"{RecordsFolder}/{go.name}.asset");
                    AssetDatabase.CreateAsset(rec, path);
                    data.story = rec;
                    Debug.Log($"[Story] {go.name}: created story record {path}. Set its recording there.", rec);
                }
                data.title = data.story.DisplayName;
                EditorUtility.SetDirty(data);
                EditorSceneManager.MarkSceneDirty(go.scene);
            }
            AssetDatabase.SaveAssets();
        }

        [MenuItem("GameObject/VXR/Make Story Record", true)]
        static bool CanMakeStoryRecord() => Selection.gameObjects.Any(g => g.GetComponent<MeshFilter>() != null);

        static GameObject FindInScene(string name)
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
                foreach (var root in SceneManager.GetSceneAt(i).GetRootGameObjects())
                {
                    var t = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == name);
                    if (t != null) return t.gameObject;
                }
            return null;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
