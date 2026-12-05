using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Video;
using VXR.Story;

namespace VXR.EditorTools.Story
{
    /// <summary>
    /// A small test story built from placeholder media (Tools/MakeStoryTestPlaceholders.ps1, Tools/MakeRecordLabels.ps1 -Test),
    /// for trying the whole loop before the real recordings, videos and records exist.
    ///
    /// Test story:
    ///   Prompt 1 "Who called that night?"   The Phone Call -> Prompt 2 | The Accident -> jumpscare |
    ///                                        any other record (Static) -> plays, then keep waiting
    ///   Prompt 2 "What happened after?"     The Accident -> Ending A | The Argument -> Ending B (two right answers) |
    ///                                        The Phone Call -> jumpscare | any other record -> jumpscare (unconnected)
    /// Records: The Phone Call + The Accident appear at Prompt 1, The Argument at Prompt 2, Static is always available.
    /// Everything goes under "Story Test Placeholders" in the scene and Assets/Story/Test; remove it before pushing.
    /// </summary>
    public static class StoryTestBuilder
    {
        const string Dir = "Assets/Story/Test";
        const string GraphPath = Dir + "/Test Story.asset";
        const string MainStoryPath = "Assets/Story/Main Story.asset";
        const string ParentName = "Story Test Placeholders";

        struct Rec { public string key, title, clip; public bool always; }
        static readonly Rec[] Records =
        {
            new Rec { key = "PhoneCall", title = "The Phone Call", clip = "Rec_PhoneCall" },
            new Rec { key = "Accident",  title = "The Accident",   clip = "Rec_Accident" },
            new Rec { key = "Argument",  title = "The Argument",   clip = "Rec_Argument" },
            new Rec { key = "Static",    title = "Static",         clip = "Rec_Static", always = true },
        };
        // test records go where the room model's demo records sat (in the crate)
        static readonly string[] Spots = { "Vinyl_Record", "Vinyl_Record.001", "Vinyl_Record.002", "Vinyl_Record.003" };

        [MenuItem("VXR/Story/Test/Build Test Story In Open Scene", false, 40)]
        public static void BuildMenu()
        {
            string result = Build(out bool ok);
            Debug.Log("[Story test] " + result);
            EditorUtility.DisplayDialog("Test story", result + (ok ? "\n\nSave the scene, then press Play." : ""), "OK");
        }

        [MenuItem("VXR/Story/Test/Remove Test Story From Open Scene", false, 41)]
        public static void RemoveMenu()
        {
            string result = Remove();
            Debug.Log("[Story test] " + result);
            EditorUtility.DisplayDialog("Test story", result + "\n\nSave the scene. The Assets/Story/Test folder can be deleted too.", "OK");
        }

        /// <summary>Unity.exe -batchmode -quit -projectPath &lt;project&gt; -executeMethod VXR.EditorTools.Story.StoryTestBuilder.BuildBatch</summary>
        public static void BuildBatch() => Batch(true);
        public static void RemoveBatch() => Batch(false);

        static void Batch(bool build)
        {
            int code = 0;
            try
            {
                var scene = EditorSceneManager.OpenScene("Assets/Scenes/Hallway.unity");
                bool ok = true;
                string result = build ? Build(out ok) : Remove();
                Debug.Log("[Story test] " + result);
                if (!ok) code = 1;
                else { EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets(); Debug.Log("[Story test] BATCH OK, scene saved"); }
            }
            catch (System.Exception e) { Debug.LogError("[Story test] failed: " + e); code = 1; }
            EditorApplication.Exit(code);
        }

        public static string Build(out bool ok)
        {
            ok = false;
            var director = Object.FindFirstObjectByType<StoryDirector>(FindObjectsInactive.Include);
            if (director == null) return "No Story Director in the open scene: run VXR > Story > Set Up Story In Open Scene first.";

            // media
            AudioClip Audio(string n) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{Dir}/Audio/{n}.wav");
            VideoClip Video(string n) => AssetDatabase.LoadAssetAtPath<VideoClip>($"{Dir}/Video/{n}.mp4");
            if (Audio("Rec_PhoneCall") == null || Video("Prompt_1") == null)
                return "Placeholder media missing: run Tools/MakeStoryTestPlaceholders.ps1 (and Tools/MakeRecordLabels.ps1 -Test) first.";

            // template record model (the room model's demo record, switched off by the story setup)
            var template = Find(Spots[0]);
            var templateMesh = template != null ? template.GetComponent<MeshFilter>() : null;
            var templateRenderer = template != null ? template.GetComponent<MeshRenderer>() : null;
            if (templateMesh == null || templateRenderer == null) return "Couldn't find the room model's record (Vinyl_Record) to copy.";

            // rebuild the placeholder records from scratch
            var old = Find(ParentName);
            if (old != null) Undo.DestroyObjectImmediate(old);
            var parent = new GameObject(ParentName);
            Undo.RegisterCreatedObjectUndo(parent, "Build test story");
            SceneManager.MoveGameObjectToScene(parent, director.gameObject.scene);

            var recs = new StoryRecord[Records.Length];
            for (int i = 0; i < Records.Length; i++)
            {
                var r = Records[i];
                recs[i] = LoadOrCreate<StoryRecord>($"{Dir}/Records/Test_{r.key}.asset");
                recs[i].title = r.title;
                recs[i].recording = Audio(r.clip);
                recs[i].notes = "TEST PLACEHOLDER (Assets/Story/Test). Text-to-speech, not the real recording.";
                EditorUtility.SetDirty(recs[i]);

                var spot = Find(Spots[i]) ?? template;
                var go = new GameObject("TEST Record - " + r.title);
                go.transform.SetParent(parent.transform, false);
                go.transform.SetPositionAndRotation(spot.transform.position, spot.transform.rotation);
                go.transform.localScale = spot.transform.lossyScale;
                go.AddComponent<MeshFilter>().sharedMesh = templateMesh.sharedMesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = LabelMaterial(r.key, templateRenderer.sharedMaterial);

                var data = HallwayRecords.MakeGrabbable(go);
                data.story = recs[i];
                data.title = r.title;
                data.alwaysAvailable = r.always;
                EditorUtility.SetDirty(data);
            }

            // the test story graph
            var g = LoadOrCreate<StoryGraph>(GraphPath);
            g.nodes.Clear();
            StoryRecord rec(string key) => recs[System.Array.FindIndex(Records, x => x.key == key)];
            var start = new StartNode { label = "Start (test)", delay = 2f, position = new Vector2(0, 200) };
            var p1 = new PromptNode { label = "Prompt 1: who called?", promptVideo = Video("Prompt_1"), position = new Vector2(320, 120),
                notes = "Right: The Phone Call. Wrong: The Accident. Static (always available) just plays, then waits again." };
            var p2 = new PromptNode { label = "Prompt 2: what happened after?", promptVideo = Video("Prompt_2"), position = new Vector2(820, 40),
                notes = "Two right answers, two branches: The Accident -> Ending A, The Argument -> Ending B." };
            var scare = new JumpscareNode { label = "Wrong: jumpscare", position = new Vector2(820, 560) };
            var endA = new EndingNode { label = "Ending A", finalLine = Audio("End_A_Line"), position = new Vector2(1320, 0) };
            var endB = new EndingNode { label = "Ending B", finalLine = Audio("End_B_Line"), position = new Vector2(1320, 300) };

            start.next = p1.guid;
            p1.choices.Add(new StoryChoice { record = rec("PhoneCall"), next = p2.guid });
            p1.choices.Add(new StoryChoice { record = rec("Accident"), next = scare.guid });
            p1.otherRecordsNext = p1.guid;                              // other records: play, then keep waiting
            p2.choices.Add(new StoryChoice { record = rec("Accident"), next = endA.guid });
            p2.choices.Add(new StoryChoice { record = rec("Argument"), next = endB.guid });
            p2.choices.Add(new StoryChoice { record = rec("PhoneCall"), next = scare.guid });
            // p2 "Other records" left unconnected on purpose: counts as wrong (jumpscare)
            g.nodes.AddRange(new StoryNode[] { start, p1, p2, scare, endA, endB });
            EditorUtility.SetDirty(g);

            Undo.RecordObject(director, "Build test story");
            director.story = g;
            EditorUtility.SetDirty(director);
            EditorSceneManager.MarkSceneDirty(director.gameObject.scene);
            AssetDatabase.SaveAssets();
            ok = true;
            return $"Built the test story: {Records.Length} test records under \"{ParentName}\", story \"{GraphPath}\" set on the Story Director.";
        }

        public static string Remove()
        {
            var parts = new System.Collections.Generic.List<string>();
            var parent = Find(ParentName);
            if (parent != null) { Undo.DestroyObjectImmediate(parent); parts.Add($"removed \"{ParentName}\""); }
            var director = Object.FindFirstObjectByType<StoryDirector>(FindObjectsInactive.Include);
            var test = AssetDatabase.LoadAssetAtPath<StoryGraph>(GraphPath);
            if (director != null && (director.story == null || director.story == test))
            {
                Undo.RecordObject(director, "Remove test story");
                director.story = AssetDatabase.LoadAssetAtPath<StoryGraph>(MainStoryPath);
                EditorUtility.SetDirty(director);
                EditorSceneManager.MarkSceneDirty(director.gameObject.scene);
                parts.Add("Story Director set back to Main Story");
            }
            return parts.Count == 0 ? "No test story in the open scene." : string.Join(", ", parts) + ".";
        }

        static Material LabelMaterial(string key, Material baseMat)
        {
            string path = $"{Dir}/Labels/Test_{key}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(baseMat); AssetDatabase.CreateAsset(m, path); }
            else m.CopyPropertiesFromMaterial(baseMat);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/Labels/Record_{key}_Color.png");
            if (tex != null)
            {
                if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
                if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            }
            // paper is ~73% white and matte, so the flashlight held close doesn't white the label out
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.8f, 0.8f, 0.8f, 1f));
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.15f);
            EditorUtility.SetDirty(m);
            return m;
        }

        static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a != null) return a;
            EnsureFolder(System.IO.Path.GetDirectoryName(path).Replace('\\', '/'));
            a = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        static GameObject Find(string name)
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
