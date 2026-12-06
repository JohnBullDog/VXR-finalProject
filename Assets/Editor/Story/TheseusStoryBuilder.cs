using System.Collections.Generic;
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
    /// Builds the Theseus story (docs/voice-script.md) into the open scene with PLACEHOLDER media
    /// (Tools/MakeTheseusAudio.py, Tools/MakeTheseusScreens.py):
    ///  - 11 records: Comply 1-5, Entity 1-3, Truth 1-3, with their labels, placed where the script says they are,
    ///  - the Track Story asset (Assets/Story/Theseus/Theseus Story.asset), set on the Story Director,
    ///  - the robot's "Stand" animation for the Escape ending.
    /// Safe to run again: it rebuilds the records and the story asset. Replacing a placeholder audio/video file with
    /// the real one (same name) needs no rebuild.
    /// </summary>
    public static class TheseusStoryBuilder
    {
        const string Dir = "Assets/Story/Theseus";
        const string StoryPath = Dir + "/Theseus Story.asset";
        const string ParentName = "Theseus Records";

        /// <summary>One record: key, title, audio file, where it goes (x, z: dropped onto whatever is below), and where that is in words.</summary>
        struct Rec { public string key, title, audio, where; public Vector2 xz; }
        static readonly Rec[] Records =
        {
            new Rec { key = "C1", title = "Intake Log - Unit T",         audio = "REC_C1_IntakeLog",         xz = new Vector2(-0.12f, 22.98f), where = "the table" },
            new Rec { key = "C2", title = "Recovery - Team 2 Bodycam",   audio = "REC_C2_SceneRecording",    xz = new Vector2(-0.14f, 23.50f), where = "the table" },
            new Rec { key = "C3", title = "Access Log - Core",           audio = "REC_C3_AccessLog",         xz = new Vector2(0.90f, 17.00f),  where = "the low wooden pallet across the hall from the waiting chairs, halfway down the hall" },
            new Rec { key = "C4", title = "Carpenter - Dictation 41",    audio = "REC_C4_CarpenterNotes",    xz = new Vector2(0.10f, 23.62f),  where = "the table" },
            new Rec { key = "C5", title = "Order - Termination",         audio = "REC_C5_TerminationOrder",  xz = new Vector2(-0.99f, 31.70f), where = "the back storage room, on top of the drawer against the back wall" },
            new Rec { key = "E1", title = "A Gift for the Family",       audio = "REC_E1_AGiftForTheFamily", xz = new Vector2(1.90f, 21.10f),  where = "the server rack by the doorway to the hall (on the way to Comply 3)" },
            new Rec { key = "E2", title = "He Paid",                     audio = "REC_E2_HePaid",            xz = new Vector2(-0.50f, 5.50f),  where = "the rubble by the entrance" },
            new Rec { key = "E3", title = "What the Iron Is For",        audio = "REC_E3_WhatTheIronIsFor",  xz = new Vector2(-3.30f, 11.10f), where = "the top of the tall server rack by the windows" },
            new Rec { key = "T1", title = "Thread",                      audio = "REC_T1_Thread",            xz = new Vector2(-2.30f, 26.00f), where = "the server rack by the storage-room door (on the way to Comply 5)" },
            new Rec { key = "T2", title = "Theseus",                     audio = "REC_T2_Theseus",           xz = new Vector2(-3.70f, 8.10f),  where = "the low white crate under the windows, near the entrance" },
            new Rec { key = "T3", title = "Forgive Me",                  audio = "REC_T3_ForgiveMe",         xz = new Vector2(-3.80f, 14.70f), where = "the waiting chairs under the windows, halfway down the hall" },
        };

        [MenuItem("VXR/Story/Theseus/Build Theseus Story In Open Scene", false, 30)]
        public static void BuildMenu()
        {
            string result = Build(out bool ok);
            Debug.Log("[Theseus] " + result);
            EditorUtility.DisplayDialog("Theseus story", result + (ok ? "\n\nSave the scene, then press Play." : ""), "OK");
        }

        /// <summary>Unity.exe -batchmode -quit -projectPath &lt;project&gt; -executeMethod VXR.EditorTools.Story.TheseusStoryBuilder.BuildBatch</summary>
        public static void BuildBatch()
        {
            int code = 0;
            try
            {
                var scene = EditorSceneManager.OpenScene("Assets/Scenes/Hallway.unity");
                string result = Build(out bool ok);
                Debug.Log("[Theseus] " + result);
                if (!ok) code = 1;
                else { EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets(); Debug.Log("[Theseus] BATCH OK, scene saved"); }
            }
            catch (System.Exception e) { Debug.LogError("[Theseus] failed: " + e); code = 1; }
            EditorApplication.Exit(code);
        }

        /// <summary>
        /// Updates only the "where it is" text (record descriptions in the scene, StoryRecord notes) from the
        /// Records table, without rebuilding or moving anything.
        /// Unity.exe -batchmode -quit -projectPath . -executeMethod VXR.EditorTools.Story.TheseusStoryBuilder.RefreshLocationTextBatch
        /// </summary>
        public static void RefreshLocationTextBatch()
        {
            int code = 0;
            try
            {
                var scene = EditorSceneManager.OpenScene("Assets/Scenes/Hallway.unity");
                int n = 0;
                var data = Object.FindObjectsByType<RecordData>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var r in Records)
                {
                    var sr = AssetDatabase.LoadAssetAtPath<StoryRecord>($"{Dir}/Records/{r.key} {r.title}.asset");
                    if (sr != null) { sr.notes = $"Placeholder text-to-speech ({r.audio}.wav). Lies on {r.where}."; EditorUtility.SetDirty(sr); }
                    foreach (var d in data.Where(d => d.name == $"Record {r.key} - {r.title}"))
                    { d.description = r.where; EditorUtility.SetDirty(d); n++; }
                }
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
                Debug.Log($"[Theseus] location text refreshed on {n} records");
            }
            catch (System.Exception e) { Debug.LogError("[Theseus] failed: " + e); code = 1; }
            EditorApplication.Exit(code);
        }

        static AudioClip A(string n) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{Dir}/Audio/{n}.wav");
        static VideoClip V(string n) => AssetDatabase.LoadAssetAtPath<VideoClip>($"{Dir}/Video/{n}.mp4");

        public static string Build(out bool ok)
        {
            ok = false;
            var log = new System.Text.StringBuilder();
            var director = Object.FindFirstObjectByType<StoryDirector>(FindObjectsInactive.Include);
            if (director == null) return "No Story Director in the open scene: run VXR > Story > Set Up Story In Open Scene first.";
            ConfigureAudioImports();
            if (A("REC_C1_IntakeLog") == null || V("Prompt_Intro") == null)
                return "Placeholder media missing: run Tools/MakeTheseusAudio.py, then Tools/MakeTheseusScreens.py.";

            // robot: the Stand animation (Escape ending) is in Characters/Robot/Animations as Robot_Stand_Hold.fbx
            log.AppendLine(RobotModelSetup.RebuildAnimationsQuiet());

            // ---- the record assets + objects
            var template = FindInScene("Vinyl_Record");
            var mf = template != null ? template.GetComponent<MeshFilter>() : null;
            var mr = template != null ? template.GetComponent<MeshRenderer>() : null;
            if (mf == null || mr == null) return "Couldn't find the room model's record (Vinyl_Record) to copy.";

            var old = FindInScene(ParentName);
            if (old != null) Undo.DestroyObjectImmediate(old);
            var parent = new GameObject(ParentName);
            Undo.RegisterCreatedObjectUndo(parent, "Build Theseus story");
            SceneManager.MoveGameObjectToScene(parent, director.gameObject.scene);

            var recs = new Dictionary<string, StoryRecord>();
            var placed = new List<GameObject>();
            foreach (var r in Records)
            {
                var sr = LoadOrCreate<StoryRecord>($"{Dir}/Records/{r.key} {r.title}.asset");
                sr.title = $"{r.key}: {r.title}";
                sr.recording = A(r.audio);
                sr.notes = $"Placeholder text-to-speech ({r.audio}.wav). Lies on {r.where}.";
                EditorUtility.SetDirty(sr);
                recs[r.key] = sr;

                var go = new GameObject($"Record {r.key} - {r.title}");
                go.transform.SetParent(parent.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = LabelMaterial(r.key, mr.sharedMaterial);
                go.transform.localScale = template.transform.lossyScale;
                string where = PlaceOnSurface(go, mf.sharedMesh, r.xz, placed);
                placed.Add(go);
                var data = HallwayRecords.MakeGrabbable(go);
                data.story = sr;
                data.title = sr.title;
                data.description = r.where;
                data.alwaysAvailable = true;
                EditorUtility.SetDirty(data);
                log.AppendLine($"{r.key} on {where}");
            }

            // ---- the story
            var story = LoadOrCreate<TrackStory>(StoryPath);
            story.intro = V("Prompt_Intro");
            story.startDelay = 2f;
            story.startTrack = 0;
            story.backOnTrack = A("VO_Handler_BackOnTrack");
            story.pulledRecord = A("VO_Handler_Pulled");
            story.idleReminder = A("VO_Handler_Wait");
            story.idleReminderSeconds = 60f;
            story.notes = "Built by VXR > Story > Theseus > Build Theseus Story. Placeholder media: Tools/MakeTheseusAudio.py + MakeTheseusScreens.py. " +
                          "Script: docs/voice-script.md.";
            story.tracks = new List<StoryTrack>
            {
                new StoryTrack
                {
                    name = "Comply", outOfOrder = OutOfOrderRule.PlayMusic, outOfOrderClips = new[] { A("MUSIC_OutOfOrder") },
                    steps = new List<TrackStep>
                    {
                        new TrackStep { record = recs["C1"], nextPrompt = V("Prompt_C2") },
                        new TrackStep { record = recs["C2"], nextPrompt = V("Prompt_C3") },
                        new TrackStep { record = recs["C3"], handlerReaction = A("VO_P3_After"), nextPrompt = V("Prompt_C4") },
                        new TrackStep { record = recs["C4"], handlerReaction = A("VO_P4_After"), nextPrompt = V("Prompt_C5") },
                        new TrackStep { record = recs["C5"] },
                    },
                    // the AAD agent comes through the blinks of the lights (VXR > Story > Set Up Agent And Lights Out)
                    ending = new TrackEnding { name = "Ending: Silenced", line = A("END_Silenced"), speaker = EndingSpeaker.Computer, fadeSeconds = 1.5f, gameOver = true,
                                               agentSilences = true,
                                               screenLabel = EndingScreens.Silenced.label, screenTitle = EndingScreens.Silenced.title, screenText = EndingScreens.Silenced.text },
                },
                new StoryTrack
                {
                    name = "Entity", outOfOrder = OutOfOrderRule.Jumpscare,
                    outOfOrderClips = new[] { A("STING_Entity_NotYet"), A("STING_Entity_Greedy") },
                    steps = new List<TrackStep>
                    {
                        new TrackStep { record = recs["E1"], handlerReaction = A("VO_React_E1"), nextPrompt = V("Prompt_E2") },
                        new TrackStep { record = recs["E2"], handlerReaction = A("VO_React_E2"), nextPrompt = V("Prompt_E3") },
                        new TrackStep { record = recs["E3"], lockedIn = true },
                    },
                    ending = new TrackEnding { name = "Ending: Rampage", line = A("END_Rampage_Line"), speaker = EndingSpeaker.Robot,
                                               robotAnimation = "Stand", robotBreaksOut = true,   // out through the window (RobotRampage)
                                               afterFade = A("END_Rampage_After"), fadeSeconds = 1.5f, gameOver = true,
                                               screenLabel = EndingScreens.Rampage.label, screenTitle = EndingScreens.Rampage.title, screenText = EndingScreens.Rampage.text },
                },
                new StoryTrack
                {
                    name = "Truth", outOfOrder = OutOfOrderRule.Jumpscare,
                    outOfOrderClips = new[] { A("STING_Truth_Corrupt"), A("STING_Truth_Wrong") },
                    steps = new List<TrackStep>
                    {
                        new TrackStep { record = recs["T1"], handlerReaction = A("VO_React_T1"), nextPrompt = V("Prompt_T2") },
                        new TrackStep { record = recs["T2"], handlerReaction = A("VO_React_T2"), nextPrompt = V("Prompt_T3") },
                        new TrackStep { record = recs["T3"] },
                    },
                    ending = new TrackEnding { name = "Ending: Escape", line = A("END_Escape_Line"), speaker = EndingSpeaker.Robot,
                                               robotAnimation = "Stand", afterFade = A("END_Escape_After"), fadeSeconds = 3f, gameOver = false,
                                               flickerLightsSeconds = 1.6f,     // "the lights flicker hard"
                                               robotClearsWay = true,          // shoves the table out of the side hallway (EscapeWay)
                                               screenLabel = EndingScreens.Theseus.label, screenTitle = EndingScreens.Theseus.title, screenText = EndingScreens.Theseus.text },
                },
            };
            EditorUtility.SetDirty(story);

            Undo.RecordObject(director, "Build Theseus story");
            director.trackStory = story;
            EditorUtility.SetDirty(director);
            EditorSceneManager.MarkSceneDirty(director.gameObject.scene);
            AssetDatabase.SaveAssets();
            ok = true;
            return $"Built the Theseus story: {Records.Length} records under \"{ParentName}\", \"{StoryPath}\" set on the Story Director.\n" + log;
        }

        /// <summary>Drops the disc onto whatever is under (x, z), lying on the surface, label side up.</summary>
        internal static string PlaceOnSurface(GameObject go, Mesh mesh, Vector2 xz, List<GameObject> ignore)
        {
            Vector3 s = Vector3.Scale(mesh.bounds.size, go.transform.localScale);
            Vector3 n = s.x <= s.y && s.x <= s.z ? Vector3.right : s.y <= s.z ? Vector3.up : Vector3.forward;   // disc's face normal (local)
            float half = Vector3.Scale(mesh.bounds.extents, go.transform.localScale).magnitude > 0 ? Vector3.Dot(Vector3.Scale(mesh.bounds.extents, go.transform.localScale), n) : 0.002f;

            var hits = Physics.RaycastAll(new Vector3(xz.x, 2.4f, xz.y), Vector3.down, 5f)
                              .Where(h => !ignore.Any(g => h.collider.transform.IsChildOf(g.transform)))
                              .OrderBy(h => h.distance).ToArray();
            Vector3 point = hits.Length > 0 ? hits[0].point : new Vector3(xz.x, -1f, xz.y);
            Vector3 up = hits.Length > 0 && hits[0].normal.y > 0.5f ? hits[0].normal : Vector3.up;
            float yaw = (xz.x * 37f + xz.y * 53f) % 360f;   // a different turn for each disc
            var rot = Quaternion.AngleAxis(yaw, up) * Quaternion.FromToRotation(n, up);
            Vector3 centre = rot * Vector3.Scale(mesh.bounds.center, go.transform.localScale);
            go.transform.SetPositionAndRotation(point + up * (half + 0.004f) - centre, rot);
            return hits.Length > 0 ? hits[0].collider.name : "the floor (nothing hit)";
        }

        internal static void ConfigureAudioImports()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { Dir + "/Audio" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var imp = (AudioImporter)AssetImporter.GetAtPath(path);
                var s = imp.defaultSampleSettings;
                bool longClip = path.Contains("/REC_") || path.Contains("/END_") || path.Contains("MUSIC");
                if (imp.forceToMono && s.loadType == (longClip ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad)) continue;
                imp.forceToMono = true;
                imp.loadInBackground = longClip;
                s.loadType = longClip ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.5f;
                imp.defaultSampleSettings = s;
                imp.SaveAndReimport();
            }
        }

        static Material LabelMaterial(string key, Material baseMat)
        {
            string path = $"{Dir}/Labels/Record_{key}.mat";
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
