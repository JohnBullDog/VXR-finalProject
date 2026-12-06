using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using VXR.Story;

namespace VXR.EditorTools.Story
{
    /// <summary>
    /// VXR > Story > Set Up Robot Rampage: the Rampage ending's break-out.
    ///  - a damaged copy of the window wall next to the robot (one column of panes and bars knocked out, jagged shards
    ///    left in the frame), swapped in when it breaks (WindowBreak);
    ///  - glass particles: shards bursting out, a few falling inside and staying on the floor, a puff of dust;
    ///  - the robot's run: a clear path from its chair, past the player, to the run-up in front of that column;
    ///  - RobotRampage on the robot, the Story Director's Rampage, and the Rampage ending set to use it.
    /// Run it again after moving furniture or the robot.
    /// </summary>
    public static class RampageSetup
    {
        const string WindowName = "Window_02.001";
        const string Dir = "Assets/Environment/FX";
        const string Audio = "Assets/Story/Theseus/Audio";

        [MenuItem("VXR/Story/Set Up Robot Rampage", false, 27)]
        public static void Menu()
        {
            Debug.Log("[Rampage] " + Run());
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }

        /// <summary>Like Batch, but only reports (Logs/vxr_rampage_dryrun.txt); the scene isn't saved.</summary>
        public static void DryRunBatch()
        {
            int code = 0;
            try
            {
                EditorSceneManager.OpenScene("Assets/Scenes/Hallway.unity");
                string r; try { r = Run(); } catch (System.Exception e) { r = e.Message; }
                // what stands between the robot and the window beside the player
                var rb = Object.FindFirstObjectByType<StoryRobot>(FindObjectsInactive.Include);
                var box = new Bounds(new Vector3(-2.6f, rb.transform.position.y + 0.9f, 24.1f), new Vector3(3.8f, 1.6f, 3.6f));
                var found = Physics.OverlapBox(box.center, box.extents, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)
                    .Where(c => !c.transform.IsChildOf(rb.transform))
                    .Select(c => $"{c.name} [{c.GetType().Name}] center {c.bounds.center:F2} size {c.bounds.size:F2} static={c.gameObject.isStatic} rb={(c.attachedRigidbody != null)}")
                    .Distinct();
                r += "\nobstacles between the robot and the left window:\n  " + string.Join("\n  ", found);
                r += $"\nrobot at {rb.transform.position:F2}";
                System.IO.File.WriteAllText("Logs/vxr_rampage_dryrun.txt", r);
            }
            catch (System.Exception e) { Debug.LogError(e); code = 1; }
            EditorApplication.Exit(code);
        }

        public static void Batch()
        {
            int code = 0;
            try
            {
                var scene = EditorSceneManager.OpenScene("Assets/Scenes/Hallway.unity");
                Debug.Log("[Rampage] " + Run());
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                Debug.Log("[Rampage] BATCH OK, scene saved");
            }
            catch (System.Exception e) { Debug.LogException(e); code = 1; }
            EditorApplication.Exit(code);
        }

        /// <summary>Batch: rebuild the robot's Animator (new clips in Characters/Robot/Animations), then set up the rampage.</summary>
        public static void BatchWithAnimations()
        {
            int code = 0;
            try
            {
                var scene = EditorSceneManager.OpenScene("Assets/Scenes/Hallway.unity");
                Debug.Log("[Rampage] " + RobotModelSetup.RebuildAnimationsQuiet());
                Debug.Log("[Rampage] " + Run());
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                Debug.Log("[Rampage] BATCH OK, scene saved");
            }
            catch (System.Exception e) { Debug.LogException(e); code = 1; }
            EditorApplication.Exit(code);
        }

        public static string Run()
        {
            var log = new System.Text.StringBuilder();
            var director = Object.FindFirstObjectByType<StoryDirector>(FindObjectsInactive.Include);
            var robot = Object.FindFirstObjectByType<StoryRobot>(FindObjectsInactive.Include);
            var winGo = GameObject.Find(WindowName);
            if (director == null || robot == null || winGo == null) throw new System.Exception("Needs the Story Director, the robot and " + WindowName + " in the open scene.");
            var intact = winGo.GetComponent<MeshRenderer>();
            var mesh = winGo.GetComponent<MeshFilter>().sharedMesh;
            int glassSub = System.Array.FindIndex(intact.sharedMaterials, m => m != null && m.name.Contains("Glass"));
            int frameSub = System.Array.FindIndex(intact.sharedMaterials, m => m != null && m.name.StartsWith("Frame"));
            if (glassSub < 0 || frameSub < 0) throw new System.Exception("window has no glass / frame material");

            // ---- the window's geometry: its columns of panes, and which way is out
            var wt = winGo.transform;
            var verts = mesh.vertices;
            var gTris = mesh.GetTriangles(glassSub);
            var glassW = gTris.Select(i => wt.TransformPoint(verts[i])).ToArray();
            float glassX = glassW.Average(p => p.x);
            Vector3 outward = Vector3.ProjectOnPlane(winGo.GetComponent<Renderer>().bounds.center - robot.transform.position, Vector3.up);
            outward = Mathf.Abs(outward.x) > Mathf.Abs(outward.z) ? new Vector3(Mathf.Sign(outward.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(outward.z));
            if (Mathf.Abs(outward.x) < 0.5f) throw new System.Exception("expected a window wall along Z");
            // each pane is a separate little box; panes stacked at the same z make a column
            var panes = Panes(gTris, glassW);
            var colBounds = panes.GroupBy(b => Mathf.Round(b.center.z * 10f))
                                 .Select(g => (z0: g.Min(b => b.min.z), z1: g.Max(b => b.max.z), y0: g.Min(b => b.min.y), y1: g.Max(b => b.max.y)))
                                 .OrderBy(c => c.z0).ToList();
            log.AppendLine($"window: {colBounds.Count} columns of panes, out = {outward}");

            // ---- the run: find a clear path from the robot to the run-up in front of each column; take the shortest
            float floorY = robot.transform.position.y;
            // what it sits on (the stool) doesn't count: it stands up off it
            _seat = new HashSet<Collider>(Physics.OverlapSphere(robot.transform.position + Vector3.up * 0.45f, 0.15f, ~0, QueryTriggerInteraction.Ignore)
                                          .Where(c => !c.transform.IsChildOf(robot.transform)));
            log.AppendLine("robot sits on: " + string.Join(", ", _seat.Select(c => c.name)));
            var player = Object.FindFirstObjectByType<VXR.Seat>(FindObjectsInactive.Include);
            Vector3 playerAt = player != null && player.eyePoint != null ? player.eyePoint.position : robot.transform.position;
            List<Vector3> best = null; (float z0, float z1, float y0, float y1) col = default;
            foreach (var c in colBounds)
            {
                float cz = (c.z0 + c.z1) / 2f;
                var runUp = new Vector3(glassX - outward.x * 1.3f, floorY, cz);   // the leap clip peaks about 1.3 m after take-off
                var p = FindPath(robot, robot.transform.position, runUp, playerAt);
                bool ahead = cz > playerAt.z + 0.3f;   // in front of the seated player, so they see the whole break-out
                log.AppendLine($"  column z {c.z0:F2}..{c.z1:F2}{(ahead ? " (in front of the player)" : "")}: " +
                               (p == null ? (Clear(robot, runUp) ? "no clear run" : "run-up spot blocked") : $"path {Length(p):F1} m"));
                // prefer a column the player can see from the bench; among those (or if none), the shortest run
                bool bestAhead = best != null && (col.z0 + col.z1) / 2f > playerAt.z + 0.3f;
                if (p != null && (best == null || (ahead && !bestAhead) || (ahead == bestAhead && Length(p) < Length(best)))) { best = p; col = c; }
            }
            log.AppendLine("floor map (. room for the robot, # blocked, P player, R robot):" + Map(robot, floorY, playerAt));

            // ---- the window beside the player: it charges sideways (never at the player) and ploughs through the
            // crates in the way, which are knocked flying as it reaches them (RobotRampage.knockAside)
            var knock = new List<Rigidbody>();
            var beside = colBounds.Where(c => (c.z0 + c.z1) / 2f > playerAt.z - 0.2f)
                                  .OrderBy(c => Mathf.Abs((c.z0 + c.z1) / 2f - playerAt.z)).ToList();
            if (beside.Count > 0)
            {
                var c = beside[0];
                float cz = (c.z0 + c.z1) / 2f;
                var start = robot.transform.position;
                var p1 = new Vector3(start.x + outward.x * 1.45f, floorY, start.z - 0.2f);    // out from behind the table, sideways
                var runUp = new Vector3(glassX - outward.x * 1.3f, floorY, cz);
                var lane = new List<Vector3> { start, p1, runUp };
                var holeFloor = new Vector3(glassX, floorY, cz);
                var props = LaneProps(robot, new[] { start, p1, runUp, holeFloor }, floorY, winGo);
                if (props != null)
                {
                    best = lane; col = c;
                    foreach (var go in props)
                    {
                        var flags = GameObjectUtility.GetStaticEditorFlags(go);
                        GameObjectUtility.SetStaticEditorFlags(go, flags & ~(StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.NavigationStatic));
                        foreach (var mc in go.GetComponents<MeshCollider>()) { Undo.RecordObject(mc, "Rampage"); mc.convex = true; }
                        var rb = go.GetComponent<Rigidbody>(); if (rb == null) rb = Undo.AddComponent<Rigidbody>(go);
                        rb.isKinematic = true; rb.mass = 12f; rb.interpolation = RigidbodyInterpolation.Interpolate;
                        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                        knock.Add(rb);
                    }
                    log.AppendLine($"run: at the window beside the player (column z {c.z0:F2}..{c.z1:F2}), ploughing through " +
                                   (knock.Count == 0 ? "nothing" : string.Join(", ", knock.Select(k => k.name))));
                }
                else log.AppendLine("the window beside the player is blocked by something it can't knock aside; using the clear run");
            }
            if (best == null)
            {
                var map = new System.Text.StringBuilder().Append(Map(robot, floorY, playerAt));
                var rp = robot.transform.position;
                for (float dx = -1.4f; dx <= 1.41f; dx += 0.2f)
                {
                    var p = rp + new Vector3(dx, 0, 0);
                    var hits = Physics.OverlapCapsule(p + Vector3.up * 0.28f, p + Vector3.up * 1.75f, 0.16f, ~0, QueryTriggerInteraction.Ignore)
                        .Where(c => !c.transform.IsChildOf(robot.transform) && c.attachedRigidbody == null).Select(c => c.name);
                    map.AppendLine($"at x {p.x:F1}: " + string.Join(", ", hits) + (Physics.Raycast(p + Vector3.up * 0.3f, Vector3.down, 0.6f) ? "" : " (no floor)"));
                }
                throw new System.Exception(log + "no clear run from the robot to any column of the window (x -4.4 .. 2.0):" + map);
            }

            // ---- the damaged window
            var brokenMesh = BuildBrokenMesh(mesh, wt, glassSub, frameSub, col, glassX);
            var meshPath = Dir + "/Window_Broken.asset";
            AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(brokenMesh, meshPath);

            var root = GameObject.Find("Robot Rampage");
            if (root != null) Undo.DestroyObjectImmediate(root);
            root = new GameObject("Robot Rampage");
            Undo.RegisterCreatedObjectUndo(root, "Robot Rampage");

            var brokenGo = new GameObject(WindowName + " (Broken)");
            brokenGo.transform.SetParent(root.transform, false);
            brokenGo.transform.SetPositionAndRotation(wt.position, wt.rotation);
            brokenGo.transform.localScale = wt.lossyScale;
            brokenGo.layer = winGo.layer;
            brokenGo.AddComponent<MeshFilter>().sharedMesh = brokenMesh;
            var br = brokenGo.AddComponent<MeshRenderer>();
            br.sharedMaterials = intact.sharedMaterials;
            br.shadowCastingMode = intact.shadowCastingMode;
            br.receiveShadows = intact.receiveShadows;
            br.renderingLayerMask = intact.renderingLayerMask;
            br.lightProbeUsage = LightProbeUsage.Off;
            br.reflectionProbeUsage = intact.reflectionProbeUsage;
            brokenGo.SetActive(false);

            float cz0 = (col.z0 + col.z1) / 2f;
            var hole = new Vector3(glassX, (col.y0 + col.y1) / 2f, cz0);
            var breakGo = new GameObject("Window Break");
            breakGo.transform.SetParent(root.transform, false);
            breakGo.transform.position = hole;
            var wb = breakGo.AddComponent<WindowBreak>();
            wb.intact = intact;
            wb.broken = br;
            wb.holeCentreLocal = brokenGo.transform.InverseTransformPoint(hole);
            wb.smash = Clip("SFX_GlassBreak");
            wb.smashSource = breakGo.AddComponent<AudioSource>();
            Spatial(wb.smashSource, 2f, 35f);
            breakGo.AddComponent<SoundVolume>().volume = 1f;
            wb.louderOutside = Object.FindObjectsByType<SoundVolume>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                                     .Where(s => s.name.Contains(WindowName) || Vector3.Distance(s.transform.position, hole) < 3.5f)
                                     .Where(s => s.GetComponent<AudioSource>() != null && s.GetComponent<AudioSource>().loop).ToArray();

            // ---- particles
            var size = new Vector3(col.z1 - col.z0, col.y1 - col.y0, 0.05f);
            wb.bursts = new[]
            {
                Shards(breakGo.transform, "Glass Out", hole, outward, size, 260, new Vector2(2.5f, 6f), new Vector2(0.03f, 0.12f), 3f, false),
                Shards(breakGo.transform, "Glass In", hole, -outward, size, 70, new Vector2(0.6f, 2.2f), new Vector2(0.02f, 0.07f), 900f, true),
                Dust(breakGo.transform, hole, outward, size),
            };
            log.AppendLine($"broken window: column z {col.z0:F2}..{col.z1:F2}, {wb.louderOutside.Length} outside sounds get louder");

            // ---- the run
            var rampage = Undo.AddComponent<RobotRampage>(root);
            rampage.robot = robot;
            rampage.window = wb;
            var pathRoot = new GameObject("Rampage Path").transform;
            pathRoot.SetParent(root.transform, false);
            rampage.path = best.Select((p, i) =>
            {
                var g = new GameObject("Point " + (i + 1)).transform;
                g.SetParent(pathRoot, false); g.position = p; return g;
            }).ToArray();
            rampage.knockAside = knock.ToArray();
            rampage.knockSound = Clip("SFX_RobotClank"); if (rampage.knockSound == null) rampage.knockSound = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Scene/Robot_Clank.wav");
            rampage.outward = outward;
            rampage.holePoint = new Vector3(glassX, col.y0 + 0.05f, cz0);   // feet just over the sill
            rampage.groundY = GroundOutside(hole + outward * 2.5f, floorY - 4f);
            rampage.streetDir = Vector3.back;
            rampage.roar = Clip("SFX_RobotScream") ?? Clip("SFX_RobotRoar");
            rampage.runSteps = Clip("SFX_RobotRun");
            var audioGo = robot.transform.Find("Rampage Audio")?.gameObject;
            if (audioGo == null)
            {
                audioGo = new GameObject("Rampage Audio");
                Undo.RegisterCreatedObjectUndo(audioGo, "Rampage audio");
                audioGo.transform.SetParent(robot.transform, false);
                audioGo.transform.localPosition = Vector3.up * 1.0f;
            }
            rampage.body = audioGo.GetComponent<AudioSource>();
            if (rampage.body == null) rampage.body = audioGo.AddComponent<AudioSource>();
            Spatial(rampage.body, 2.5f, 45f);
            if (audioGo.GetComponent<SoundVolume>() == null) audioGo.AddComponent<SoundVolume>();
            log.AppendLine($"run: {best.Count} points, {Length(best):F1} m; outside ground at y {rampage.groundY:F2}");

            // ---- the story
            Undo.RecordObject(director, "Rampage");
            director.rampage = rampage;
            EditorUtility.SetDirty(director);
            var ending = director.trackStory != null ? director.trackStory.tracks.FirstOrDefault(t => t.ending != null && t.ending.name.Contains("Rampage"))?.ending : null;
            if (ending != null)
            {
                Undo.RecordObject(director.trackStory, "Rampage");
                ending.robotBreaksOut = true;
                ending.robotAttacks = false;
                ending.robotAnimation = "Stand";
                ending.afterFade = Clip("END_Rampage_After");
                EditorUtility.SetDirty(director.trackStory);
                log.AppendLine("Rampage ending: the robot breaks out (no choke lift)");
            }
            else log.AppendLine("WARNING: no Rampage ending in the Track Story");

            var triggers = robot.animator != null && robot.animator.runtimeAnimatorController is UnityEditor.Animations.AnimatorController ac
                ? ac.parameters.Select(p => p.name).ToList() : new List<string>();
            var missing = new[] { rampage.roarTrigger, rampage.runTrigger, rampage.leapTrigger }.Where(t => !triggers.Contains(t)).ToList();
            log.Append(missing.Count == 0 ? "all rampage animations are there"
                : "animations still missing (skipped until added): " + string.Join(", ", missing));
            return log.ToString();
        }

        /// <summary>Bounds of each separate piece of glass (triangles joined by shared corners).</summary>
        static List<Bounds> Panes(int[] tris, Vector3[] world)
        {
            var parent = new Dictionary<Vector3Int, Vector3Int>();
            Vector3Int K(Vector3 p) { var k = Vector3Int.RoundToInt(p * 1000f); if (!parent.ContainsKey(k)) parent[k] = k; return k; }
            Vector3Int F(Vector3Int k) { while (parent[k] != k) k = parent[k] = parent[parent[k]]; return k; }
            for (int i = 0; i < tris.Length; i += 3)
            {
                var a = F(K(world[i])); parent[F(K(world[i + 1]))] = a; parent[F(K(world[i + 2]))] = a;
            }
            var boxes = new Dictionary<Vector3Int, Bounds>();
            for (int i = 0; i < world.Length; i++)
            {
                var r = F(K(world[i]));
                if (boxes.TryGetValue(r, out var b)) { b.Encapsulate(world[i]); boxes[r] = b; } else boxes[r] = new Bounds(world[i], Vector3.zero);
            }
            return boxes.Values.ToList();
        }

        // ------------------------------------------------------------------ damaged window mesh

        static Mesh BuildBrokenMesh(Mesh src, Transform wt, int glassSub, int frameSub, (float z0, float z1, float y0, float y1) col, float glassX)
        {
            var v = src.vertices.ToList();
            var n = src.normals.ToList();
            var tg = src.tangents.Length == v.Count ? src.tangents.ToList() : null;
            var uv = src.uv.ToList();
            var uv2 = src.uv2.Length == v.Count ? src.uv2.ToList() : null;
            Vector3 W(int i) => wt.TransformPoint(src.vertices[i]);
            bool InHole(Vector3 c, float marginZ, float marginY) =>
                c.z > col.z0 + marginZ && c.z < col.z1 - marginZ && c.y > col.y0 + marginY && c.y < col.y1 - marginY;

            var subs = new List<List<int>>();
            for (int s = 0; s < src.subMeshCount; s++)
            {
                var tri = src.GetTriangles(s);
                var keep = new List<int>();
                for (int i = 0; i < tri.Length; i += 3)
                {
                    Vector3 c = (W(tri[i]) + W(tri[i + 1]) + W(tri[i + 2])) / 3f;
                    bool drop = (s == glassSub && InHole(c, -0.02f, -0.02f))          // every pane of the column
                             || (s == frameSub && InHole(c, 0.07f, 0.03f) && Mathf.Abs(c.x - glassX) < 0.2f);   // the bars across it
                    if (!drop) keep.AddRange(new[] { tri[i], tri[i + 1], tri[i + 2] });
                }
                subs.Add(keep);
            }

            // jagged shards still stuck in the frame, all round the hole
            var glassVerts = src.GetTriangles(glassSub).Distinct().Where(i => InHole(W(i), -0.03f, -0.03f)).ToArray();
            var rnd = new System.Random(7);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            int Add(Vector3 world, Vector3 normal)
            {
                var local = wt.InverseTransformPoint(world);
                int near = glassVerts.Length > 0 ? glassVerts.OrderBy(i => (W(i) - world).sqrMagnitude).First() : 0;
                v.Add(local); n.Add(wt.InverseTransformDirection(normal).normalized); uv.Add(src.uv[near]);
                if (uv2 != null) uv2.Add(src.uv2[near]);
                if (tg != null) tg.Add(src.tangents[near]);
                return v.Count - 1;
            }
            var shards = subs[glassSub];
            void Edge(Vector3 a, Vector3 b, Vector3 inward)
            {
                float len = (b - a).magnitude;
                int count = Mathf.Max(2, Mathf.RoundToInt(len / 0.09f));
                Vector3 prev = a;
                for (int k = 1; k <= count; k++)
                {
                    Vector3 next = Vector3.Lerp(a, b, k / (float)count);
                    if (rnd.NextDouble() < 0.82)   // a few gaps where the glass fell out to the frame
                    {
                        float depth = rnd.NextDouble() < 0.15 ? R(0.22f, 0.4f) : R(0.03f, 0.17f);   // the odd long dagger
                        Vector3 tip = Vector3.Lerp(prev, next, R(0.2f, 0.8f)) + inward * depth + new Vector3(R(-0.006f, 0.006f), 0, 0);
                        foreach (var face in new[] { Vector3.left, Vector3.right })   // both sides
                        {
                            int i0 = Add(prev, face), i1 = Add(next, face), i2 = Add(tip, face);
                            if (face.x < 0) shards.AddRange(new[] { i0, i1, i2 }); else shards.AddRange(new[] { i0, i2, i1 });
                        }
                    }
                    prev = next;
                }
            }
            float x = glassX, e = 0.005f;
            Edge(new Vector3(x, col.y0 + e, col.z0), new Vector3(x, col.y0 + e, col.z1), Vector3.up);       // bottom
            Edge(new Vector3(x, col.y1 - e, col.z0), new Vector3(x, col.y1 - e, col.z1), Vector3.down);     // top
            Edge(new Vector3(x, col.y0, col.z0 + e), new Vector3(x, col.y1, col.z0 + e), Vector3.forward);  // sides
            Edge(new Vector3(x, col.y0, col.z1 - e), new Vector3(x, col.y1, col.z1 - e), Vector3.back);

            var m = new Mesh { name = "Window_Broken" };
            m.indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv);
            if (uv2 != null) m.SetUVs(1, uv2);
            if (tg != null) m.SetTangents(tg);
            m.subMeshCount = subs.Count;
            for (int s = 0; s < subs.Count; s++) m.SetTriangles(subs[s], s);
            m.RecalculateBounds();
            return m;
        }

        // ------------------------------------------------------------------ particles

        static ParticleSystem Shards(Transform parent, string name, Vector3 at, Vector3 dir, Vector3 size, int count,
                                     Vector2 speed, Vector2 scale, float life, bool settle)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(dir, Vector3.up));
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false; main.loop = false; main.duration = 0.3f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(scale.x, scale.y);
            main.startRotation3D = true;
            main.startRotationX = main.startRotationY = main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = count + 10;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.8f, 0.9f, 0.95f, 0.55f), new Color(0.65f, 0.75f, 0.7f, 0.4f));
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(count * 0.7f)), new ParticleSystem.Burst(0.08f, (short)(count * 0.3f)) });
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = size;
            sh.randomDirectionAmount = 0.35f;
            var rot = ps.rotationOverLifetime;
            rot.enabled = true; rot.separateAxes = true;
            rot.x = rot.y = rot.z = new ParticleSystem.MinMaxCurve(-12f, 12f);
            if (settle)
            {
                var col = ps.collision;
                col.enabled = true;
                col.type = ParticleSystemCollisionType.World;
                col.mode = ParticleSystemCollisionMode.Collision3D;
                col.quality = ParticleSystemCollisionQuality.Medium;
                col.dampen = 0.75f; col.bounce = 0.15f; col.lifetimeLoss = 0f;
                col.collidesWith = ~0;
                var lim = ps.limitVelocityOverLifetime;   // slide to a stop on the floor
                lim.enabled = true; lim.drag = 1.5f;
                rot.enabled = false;   // they come to rest flat-ish instead of spinning on the floor
            }
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = ShardMesh();
            r.sharedMaterial = GlassMaterial();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.alignment = ParticleSystemRenderSpace.World;
            return ps;
        }

        static ParticleSystem Dust(Transform parent, Vector3 at, Vector3 dir, Vector3 size)
        {
            var go = new GameObject("Dust");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(at, Quaternion.LookRotation(dir, Vector3.up));
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false; main.loop = false; main.duration = 0.3f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 1.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = -0.02f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startColor = new Color(0.55f, 0.55f, 0.52f, 0.28f);
            var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 40) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = size; sh.randomDirectionAmount = 1f;
            var sol = ps.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.6f));
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var limit = ps.limitVelocityOverLifetime; limit.enabled = true; limit.drag = 2f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = DustMaterial();
            r.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        static Mesh ShardMesh()
        {
            const string p = Dir + "/GlassShard.asset";
            var m = AssetDatabase.LoadAssetAtPath<Mesh>(p);
            if (m != null) return m;
            m = new Mesh { name = "GlassShard" };
            var pts = new[] { new Vector3(-0.5f, -0.35f, 0), new Vector3(0.45f, -0.5f, 0), new Vector3(0.1f, 0.6f, 0), new Vector3(-0.2f, 0.3f, 0) };
            m.vertices = pts.Concat(pts).ToArray();
            m.normals = Enumerable.Repeat(Vector3.back, 4).Concat(Enumerable.Repeat(Vector3.forward, 4)).ToArray();
            m.uv = pts.Concat(pts).Select(q => new Vector2(q.x + 0.5f, q.y + 0.5f)).ToArray();
            m.triangles = new[] { 0, 2, 1, 0, 3, 2, 4, 5, 6, 4, 6, 7 };
            m.RecalculateBounds();
            AssetDatabase.CreateAsset(m, p);
            return m;
        }

        static Material GlassMaterial()
        {
            const string p = Dir + "/GlassShard.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Particles/Lit")); AssetDatabase.CreateAsset(m, p); }
            Transparent(m);
            m.SetColor("_BaseColor", new Color(0.85f, 0.92f, 0.95f, 0.6f));
            m.SetFloat("_Smoothness", 0.95f);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Cull", 0f);
            m.SetColor("_EmissionColor", new Color(0.05f, 0.06f, 0.07f));
            m.EnableKeyword("_EMISSION");
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material DustMaterial()
        {
            const string p = Dir + "/WindowDust.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(m, p); }
            Transparent(m);
            m.SetTexture("_BaseMap", AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd"));
            m.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(m);
            return m;
        }

        static void Transparent(Material m)
        {
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
        }

        /// <summary>
        /// The loose props (crates, boxes, small devices) in the robot's lane, and anything stacked on them. Null if the
        /// lane is blocked by something that can't be knocked aside (furniture over 1.3 m, walls, the table, the bench).
        /// </summary>
        static List<GameObject> LaneProps(StoryRobot robot, Vector3[] lane, float floorY, GameObject window)
        {
            var hits = new HashSet<Collider>();
            for (int i = 1; i < lane.Length; i++)
            {
                float r = i == 1 ? 0.2f : 0.38f;   // it squeezes out from behind the table, then barrels through
                int n = Mathf.CeilToInt(Vector3.Distance(lane[i - 1], lane[i]) / 0.1f);
                for (int k = 0; k <= n; k++)
                {
                    var p = Vector3.Lerp(lane[i - 1], lane[i], k / (float)n);
                    foreach (var c in Physics.OverlapCapsule(p + Vector3.up * (0.08f + r), p + Vector3.up * 1.8f, r, ~0, QueryTriggerInteraction.Ignore))
                        hits.Add(c);
                }
            }
            var props = new List<GameObject>();
            foreach (var c in hits)
            {
                if (c.transform.IsChildOf(robot.transform) || c is CharacterController || c.gameObject == window) continue;
                if (_seat != null && _seat.Contains(c)) continue;
                if (c.GetComponentInParent<RecordData>() != null) continue;
                if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) continue;
                var b = c.bounds;
                if (b.min.y < floorY - 0.15f) continue;                         // floor, walls: not in the lane (the capsule clears the floor)
                if (b.size.y > 1.3f || Mathf.Max(b.size.x, b.size.z) > 1.4f)
                {
                    Debug.Log($"[Rampage] lane blocked by {c.name} ({b.size:F2})");
                    return null;
                }
                if (c.GetComponent<Renderer>() == null) continue;
                props.Add(c.gameObject);
            }
            // whatever sits on a knocked prop goes with it
            for (bool added = true; added;)
            {
                added = false;
                foreach (var c in Object.FindObjectsByType<MeshCollider>(FindObjectsSortMode.None))
                {
                    if (props.Contains(c.gameObject) || c.GetComponent<Renderer>() == null) continue;
                    var b = c.bounds;
                    if (b.size.y > 1.3f || Mathf.Max(b.size.x, b.size.z) > 1.4f) continue;
                    if (props.Any(p => { var pb = p.GetComponent<Collider>().bounds;
                                         return Mathf.Abs(b.min.y - pb.max.y) < 0.08f && b.min.x < pb.max.x && b.max.x > pb.min.x && b.min.z < pb.max.z && b.max.z > pb.min.z; }))
                    { props.Add(c.gameObject); added = true; }
                }
            }
            return props;
        }

        /// <summary>Where the robot fits (. clear, # blocked, P player, R robot), seen from above, +z up the page.</summary>
        static string Map(StoryRobot robot, float floorY, Vector3 playerAt)
        {
            var map = new System.Text.StringBuilder().AppendLine();
            for (float z = 27f; z >= 19f; z -= Cell)
            {
                for (float x = -4.4f; x <= 2.0f; x += Cell)
                {
                    var p = new Vector3(x, floorY, z);
                    char ch = Vector2.Distance(new Vector2(x, z), new Vector2(playerAt.x, playerAt.z)) < 0.25f ? 'P'
                            : Vector2.Distance(new Vector2(x, z), new Vector2(robot.transform.position.x, robot.transform.position.z)) < 0.15f ? 'R'
                            : Clear(robot, p, Vector2.Distance(new Vector2(x, z), new Vector2(robot.transform.position.x, robot.transform.position.z)) < 1.4f ? 0.16f : 0.3f) ? '.' : '#';
                    map.Append(ch);
                }
                map.AppendLine($"  z {z:F1}");
            }
            return map.ToString();
        }

        // ------------------------------------------------------------------ path finding

        const float Cell = 0.2f;

        /// <summary>Grid search over the floor for a route with room for the robot's body; keeps away from the player's seat.</summary>
        /// <summary>Why the last <see cref="FindPath"/> failed.</summary>
        internal static string LastFail;

        internal static List<Vector3> FindPath(StoryRobot robot, Vector3 from, Vector3 to, Vector3 player, int maxCells = 60)
        {
            float y = from.y;
            Vector2Int C(Vector3 p) => new Vector2Int(Mathf.RoundToInt(p.x / Cell), Mathf.RoundToInt(p.z / Cell));
            Vector3 P(Vector2Int c) => new Vector3(c.x * Cell, y, c.y * Cell);
            var clear = new Dictionary<Vector2Int, bool>();
            bool Ok(Vector2Int c)
            {
                if (clear.TryGetValue(c, out var ok)) return ok;
                var p = P(c);
                ok = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(player.x, player.z)) > 0.6f && Clear(robot, p, Radius(p));
                clear[c] = ok; return ok;
            }
            var goal = C(to);
            LastFail = "the end point itself isn't clear";
            if (!Ok(goal)) return null;
            // start where it stands (its chair is right behind it; it squeezes out sideways, so it's let off tighter there)
            float Radius(Vector3 p) => Vector2.Distance(new Vector2(p.x, p.z), new Vector2(from.x, from.z)) < 1.4f ? 0.16f : 0.3f;
            var start = C(from);
            clear[start] = true;
            var starts = new List<Vector2Int> { start };

            var prev = new Dictionary<Vector2Int, Vector2Int>();
            var q = new Queue<Vector2Int>();
            foreach (var s in starts) { prev[s] = s; q.Enqueue(s); }
            var dirs = new[] { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1),
                               new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(-1, -1) };
            while (q.Count > 0 && !prev.ContainsKey(goal))
            {
                var c = q.Dequeue();
                if ((c - start).sqrMagnitude > maxCells * maxCells) continue;
                foreach (var d in dirs)
                {
                    var nb = c + d;
                    if (prev.ContainsKey(nb) || !Ok(nb)) continue;
                    if (d.x != 0 && d.y != 0 && (!Ok(c + new Vector2Int(d.x, 0)) || !Ok(c + new Vector2Int(0, d.y)))) continue;
                    prev[nb] = c; q.Enqueue(nb);
                }
            }
            if (!prev.ContainsKey(goal))
            {
                var near = prev.Keys.OrderBy(k => (k - goal).sqrMagnitude).First();
                var np = P(near); var dir = (to - np); dir.y = 0;
                var probe = np + dir.normalized * Cell;
                var blockers = Physics.OverlapCapsule(probe + Vector3.up * 0.42f, probe + Vector3.up * 1.75f, 0.3f, ~0, QueryTriggerInteraction.Ignore)
                                      .Where(c => !c.transform.IsChildOf(robot.transform) && c.attachedRigidbody == null).Select(c => c.name);
                LastFail = $"got as close as {np:F2} ({Vector3.Distance(np, to):F1} m short); next step blocked by {string.Join(", ", blockers)}";
                return null;
            }
            var cells = new List<Vector2Int>();
            for (var c = goal; ; c = prev[c]) { cells.Add(c); if (prev[c] == c) break; }
            cells.Reverse();

            // keep only the corners: drop points the straight line between neighbours already clears
            var pts = cells.Select(P).ToList();
            var outPts = new List<Vector3> { pts[0] };
            int i0 = 0;
            while (i0 < pts.Count - 1)
            {
                int j = pts.Count - 1;
                while (j > i0 + 1 && !LineClear(robot, pts[i0], pts[j], player)) j--;
                outPts.Add(pts[j]); i0 = j;
            }
            outPts[outPts.Count - 1] = to;
            return outPts;
        }

        static bool LineClear(StoryRobot robot, Vector3 a, Vector3 b, Vector3 player)
        {
            int n = Mathf.CeilToInt(Vector3.Distance(a, b) / 0.1f);
            for (int i = 0; i <= n; i++)
            {
                var p = Vector3.Lerp(a, b, i / (float)n);
                float r = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(a.x, a.z)) < 1.4f && i < n / 2 ? 0.16f : 0.3f;
                if (Vector2.Distance(new Vector2(p.x, p.z), new Vector2(player.x, player.z)) <= 0.6f || !Clear(robot, p, r)) return false;
            }
            return true;
        }

        /// <summary>Room for the robot's body standing here (low boxes count; the robot, records and the player don't).</summary>
        internal static HashSet<Collider> _seat;

        internal static bool Clear(StoryRobot robot, Vector3 feet, float r = 0.3f)
        {
            var hits = Physics.OverlapCapsule(feet + Vector3.up * (0.12f + r), feet + Vector3.up * 1.75f, r, ~0, QueryTriggerInteraction.Ignore);
            foreach (var c in hits)
            {
                if (c.transform.IsChildOf(robot.transform) || c.attachedRigidbody != null || c is CharacterController) continue;
                if (_seat != null && _seat.Contains(c)) continue;
                if (c.bounds.max.y < feet.y + 0.3f) continue;   // rubble and planks on the floor: it steps over them
                return false;
            }
            // and floor under it
            return Physics.Raycast(feet + Vector3.up * 0.3f, Vector3.down, 0.6f, ~0, QueryTriggerInteraction.Ignore);
        }

        static float GroundOutside(Vector3 at, float fallback)
        {
            return Physics.Raycast(new Vector3(at.x, at.y + 1f, at.z), Vector3.down, out var hit, 30f, ~0, QueryTriggerInteraction.Ignore)
                ? hit.point.y : fallback;
        }

        internal static float Length(List<Vector3> p) { float l = 0; for (int i = 1; i < p.Count; i++) l += Vector3.Distance(p[i - 1], p[i]); return l; }

        static AudioClip Clip(string n) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{Audio}/{n}.wav");

        static void Spatial(AudioSource s, float min, float max)
        {
            s.playOnAwake = false; s.spatialBlend = 1f; s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = min; s.maxDistance = max; s.dopplerLevel = 0f;
        }
    }
}
