using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VXR.Story;

namespace VXR.EditorTools.Story
{
    /// <summary>
    /// VXR > Story > Set Up Escape Table: the Escape ending's way out. The table barricading the doorway to the side
    /// hallway (Table_01 (1)) gets shoved along the wall by the robot partway through Theseus's line:
    ///  - picks where the table goes: along the wall first (whichever side is clear), else back into the room;
    ///  - finds the robot's walk from the desk to the side of the table it shoves from (RampageSetup's path finding);
    ///  - where it stands afterwards (in the doorway), the scrape sound on the table;
    ///  - takes Static Batching off the table (a batched mesh can't move in the build);
    ///  - EscapeWay, the Story Director's Escape Way, and Robot Clears The Way on the Escape ending.
    /// Run it again after moving the table, the robot or other furniture.
    /// </summary>
    public static class EscapeWaySetup
    {
        const string TableName = "Table_01 (1)";
        /// <summary>From the building into the side hallway (it runs off the east wall, along +x).</summary>
        static readonly Vector3 HallDir = Vector3.right;

        [MenuItem("VXR/Story/Set Up Escape Table", false, 28)]
        public static void Menu()
        {
            Debug.Log("[Escape] " + Run());
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }

        public static void Batch()
        {
            int code = 0;
            try
            {
                var scene = EditorSceneManager.OpenScene("Assets/Scenes/Hallway.unity");
                Debug.Log("[Escape] " + Run());
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                Debug.Log("[Escape] BATCH OK, scene saved");
            }
            catch (System.Exception e) { Debug.LogException(e); code = 1; }
            EditorApplication.Exit(code);
        }

        /// <summary>Top-down map (Logs/vxr_escape_map.txt) of where the robot fits between its desk and the table: . clear, # blocked, R robot, T table.</summary>
        public static void MapBatch()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Hallway.unity");
            var robot = Object.FindFirstObjectByType<StoryRobot>(FindObjectsInactive.Include);
            var table = GameObject.Find(TableName).transform;
            float y = robot.transform.position.y;
            var sb = new System.Text.StringBuilder();
            var names = new HashSet<string>();
            for (float z = 26f; z >= 7f; z -= 0.25f)
            {
                sb.Append($"{z,6:F2} ");
                for (float x = -4f; x <= 4f; x += 0.2f)
                {
                    var p = new Vector3(x, y, z);
                    char ch = RampageSetup.Clear(robot, p, 0.25f) ? '.' : '#';
                    if (!RampageSetup.Clear(robot, p, 0.25f))
                        foreach (var c in Physics.OverlapCapsule(p + Vector3.up * 0.37f, p + Vector3.up * 1.75f, 0.25f)) if (!c.transform.IsChildOf(robot.transform)) names.Add($"{c.name} {c.bounds.center:F1} {c.bounds.size:F1}");
                    if (Vector2.Distance(new Vector2(x, z), new Vector2(robot.transform.position.x, robot.transform.position.z)) < 0.15f) ch = 'R';
                    if (Vector2.Distance(new Vector2(x, z), new Vector2(table.position.x, table.position.z)) < 0.15f) ch = 'T';
                    sb.Append(ch);
                }
                sb.AppendLine();
            }
            sb.AppendLine("x from -4 to 4 step 0.2");
            foreach (var n in names.OrderBy(n => n)) sb.AppendLine(n);
            System.IO.File.WriteAllText("Logs/vxr_escape_map.txt", sb.ToString());
            EditorApplication.Exit(0);
        }

        public static string Run()
        {
            var log = new System.Text.StringBuilder();
            var director = Object.FindFirstObjectByType<StoryDirector>(FindObjectsInactive.Include);
            var robot = Object.FindFirstObjectByType<StoryRobot>(FindObjectsInactive.Include);
            var tableGo = GameObject.Find(TableName);
            if (director == null || robot == null || tableGo == null)
                throw new System.Exception($"Needs the Story Director, the robot and \"{TableName}\" (the table in the side hallway's doorway) in the open scene.");
            var table = tableGo.transform;
            var tableR = tableGo.GetComponentInChildren<Renderer>();
            var tableCols = tableGo.GetComponentsInChildren<Collider>();
            var tb = tableR.bounds;
            float floorY = robot.transform.position.y;
            log.AppendLine($"table: centre {tb.center:F2}, size {tb.size:F2}");

            // it can move in the build: no static batching (keeps its lighting flags)
            var flags = GameObjectUtility.GetStaticEditorFlags(tableGo);
            if ((flags & StaticEditorFlags.BatchingStatic) != 0)
            {
                Undo.RecordObject(tableGo, "Escape table");
                GameObjectUtility.SetStaticEditorFlags(tableGo, flags & ~StaticEditorFlags.BatchingStatic);
                log.AppendLine("took Static Batching off the table so it can move");
            }

            // what the robot sits on doesn't count (it stands up off it), as in the rampage
            RampageSetup._seat = new HashSet<Collider>(Physics.OverlapSphere(robot.transform.position + Vector3.up * 0.45f, 0.15f, ~0, QueryTriggerInteraction.Ignore)
                                                       .Where(c => !c.transform.IsChildOf(robot.transform)));
            var player = Object.FindFirstObjectByType<VXR.Seat>(FindObjectsInactive.Include);
            Vector3 playerAt = player != null && player.eyePoint != null ? player.eyePoint.position : robot.transform.position + Vector3.forward * 3f;

            // ---- where the table goes, and the side the robot shoves from
            Vector3 along = Vector3.Cross(Vector3.up, HallDir).normalized;   // along the doorway's wall
            var tries = new (Vector3 dir, float dist)[]
            {
                (-along, Extent(tb, along) * 2f + 0.25f),
                (along, Extent(tb, along) * 2f + 0.25f),
                (-HallDir, Extent(tb, HallDir) * 2f + 0.25f),
            };
            Vector3 slide = default, pushSpot = default; List<Vector3> walk = null;
            // full shove first, then shorter ones (a rack or wall a bit further along stops it early)
            foreach (var (dir, dist) in tries.SelectMany(t => new[] { 1f, 0.9f, 0.8f, 0.7f, 0.62f }.Select(f => (t.dir, t.dist * f))))
            {
                if (walk != null) break;
                var b = tb; b.center += dir * dist;
                if (!BoxClear(b, floorY, tableCols, robot, out var hit)) { log.AppendLine($"  slide {Name(dir)}: in the way: {hit}"); continue; }
                var spot = new Vector3(tb.center.x, floorY, tb.center.z) - dir * (Extent(tb, dir) + 0.45f);
                if (!RampageSetup.Clear(robot, spot)) { log.AppendLine($"  slide {Name(dir)}: no room to shove from"); continue; }
                var p = RampageSetup.FindPath(robot, robot.transform.position, spot, playerAt, 150);
                if (p == null) { log.AppendLine($"  slide {Name(dir)}: no clear walk to it ({RampageSetup.LastFail})"); continue; }
                slide = dir * dist; pushSpot = spot; walk = p;
                log.AppendLine($"  slide {Name(dir)} {dist:F2} m: walk {RampageSetup.Length(p):F1} m");
                break;
            }
            if (walk == null) throw new System.Exception(log + "nowhere clear to shove the table to (along the wall either way, or back into the room).");

            // ---- where it stands afterwards: in the doorway (checked with the table moved out of it)
            var oldPos = table.position;
            table.position = oldPos + slide;
            Physics.SyncTransforms();
            var standAt = new Vector3(tb.center.x, floorY, tb.center.z) + HallDir * 0.6f;
            if (!RampageSetup.Clear(robot, standAt)) standAt = new Vector3(tb.center.x, floorY, tb.center.z);
            if (!RampageSetup.Clear(robot, standAt)) log.AppendLine("WARNING: the doorway still looks blocked with the table moved");
            table.position = oldPos;
            Physics.SyncTransforms();

            // ---- build it
            var root = GameObject.Find("Escape Way");
            if (root != null) Undo.DestroyObjectImmediate(root);
            root = new GameObject("Escape Way");
            Undo.RegisterCreatedObjectUndo(root, "Escape Way");
            var way = root.AddComponent<EscapeWay>();
            way.robot = robot;
            way.table = table;
            var pathRoot = new GameObject("Walk To Table").transform;
            pathRoot.SetParent(root.transform, false);
            way.path = walk.Skip(1).Select((p, i) =>
            {
                var g = new GameObject("Point " + (i + 1)).transform;
                g.SetParent(pathRoot, false); g.position = p; return g;
            }).ToArray();
            way.tableTo = oldPos + slide;
            way.tableToRotation = table.rotation;
            way.standAt = standAt;
            way.startSeconds = 12f;

            var audio = table.Find("Scrape Audio")?.gameObject;
            if (audio == null)
            {
                audio = new GameObject("Scrape Audio");
                Undo.RegisterCreatedObjectUndo(audio, "Scrape audio");
                audio.transform.SetParent(table, false);
            }
            audio.transform.position = tb.center;
            way.tableAudio = audio.GetComponent<AudioSource>();
            if (way.tableAudio == null) way.tableAudio = audio.AddComponent<AudioSource>();
            var s = way.tableAudio;
            s.playOnAwake = false; s.spatialBlend = 1f; s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 2f; s.maxDistance = 30f; s.dopplerLevel = 0f;
            if (audio.GetComponent<SoundVolume>() == null) audio.AddComponent<SoundVolume>();
            way.scrape = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Scene/Table_Scrape.wav");
            if (way.scrape == null) log.AppendLine("WARNING: Assets/Audio/Scene/Table_Scrape.wav is missing (run Tools/MakeTableScrape.py)");

            // ---- the story
            Undo.RecordObject(director, "Escape Way");
            director.escapeWay = way;
            EditorUtility.SetDirty(director);
            var ending = director.trackStory != null ? director.trackStory.tracks.FirstOrDefault(t => t.ending != null && t.ending.name.Contains("Escape"))?.ending : null;
            if (ending != null)
            {
                Undo.RecordObject(director.trackStory, "Escape Way");
                ending.robotClearsWay = true;
                EditorUtility.SetDirty(director.trackStory);
                log.AppendLine("Escape ending: the robot clears the way");
            }
            else log.AppendLine("WARNING: no Escape ending in the Track Story");

            bool walkClip = robot.animator != null && robot.animator.runtimeAnimatorController is UnityEditor.Animations.AnimatorController ac
                            && ac.parameters.Any(p => p.name == way.walkTrigger);
            log.Append(walkClip ? "it walks with the Walk clip"
                : "no Walk clip on the robot yet: it jogs with the Run clip slowed down (add Characters/Robot/Animations/Robot_Walk_Loop.fbx and Rebuild Robot Animations)");
            return log.ToString();
        }

        /// <summary>Half the bounds' size along a flat axis.</summary>
        static float Extent(Bounds b, Vector3 dir) => Mathf.Abs(dir.x) * b.extents.x + Mathf.Abs(dir.z) * b.extents.z;

        static string Name(Vector3 d) => Mathf.Abs(d.x) > Mathf.Abs(d.z) ? (d.x > 0 ? "+x" : "-x") : (d.z > 0 ? "+z" : "-z");

        /// <summary>Nothing (but the table itself, the floor, the robot, loose props and the player) where the table would go.</summary>
        static bool BoxClear(Bounds b, float floorY, Collider[] own, StoryRobot robot, out string hit)
        {
            hit = null;
            float bottom = Mathf.Max(b.min.y, floorY) + 0.06f;   // clear of the floor
            var c = new Vector3(b.center.x, (bottom + b.max.y) / 2f, b.center.z);
            var half = new Vector3(b.extents.x * 0.95f, Mathf.Max(0.05f, (b.max.y - bottom) / 2f), b.extents.z * 0.95f);
            foreach (var h in Physics.OverlapBox(c, half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
            {
                if (own.Contains(h) || h.transform.IsChildOf(robot.transform) || h.attachedRigidbody != null || h is CharacterController) continue;
                if (h.bounds.max.y < floorY + 0.45f) continue;   // planks and clutter on the floor: it rides over / pushes through
                hit = $"{h.name} ({h.bounds.center:F2}, size {h.bounds.size:F2})";
                return false;
            }
            // and floor under it
            hit = "no floor";
            return Physics.Raycast(new Vector3(c.x, floorY + 0.3f, c.z), Vector3.down, 0.6f, ~0, QueryTriggerInteraction.Ignore);
        }
    }
}
