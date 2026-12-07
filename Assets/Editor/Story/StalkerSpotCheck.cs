using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VXR.Story;


namespace VXR.EditorTools.Story
{
    /// <summary>
    /// Where the skeleton stalker can appear when the player sits at the record player looking at the robot: asks its
    /// spot finder many times at each approach distance and logs which spots come up, and how often a run of
    /// appearances repeats a spot (in the editor log).
    /// Batch: -executeMethod VXR.EditorTools.Story.StalkerSpotCheck.Batch
    /// </summary>
    public static class StalkerSpotCheck
    {
        public static void Batch()
        {
            int code = 0;
            try { Debug.Log("[SpotCheck]\n" + Run()); }
            catch (System.Exception e) { Debug.LogException(e); code = 1; }
            EditorApplication.Exit(code);
        }

        [MenuItem("VXR/Story/Check Stalker Spots")]
        public static void Menu() => Debug.Log("[SpotCheck]\n" + Run());

        static string Run()
        {
            if (Application.isBatchMode) EditorSceneManager.OpenScene("Assets/Scenes/Hallway.unity");
            var sb = new StringBuilder();
            var stalker = Object.FindFirstObjectByType<SkeletonStalker>(FindObjectsInactive.Include);
            var player = Object.FindFirstObjectByType<VXR.RecordPlayer>(FindObjectsInactive.Include);
            var robot = Object.FindFirstObjectByType<StoryRobot>(FindObjectsInactive.Include);
            sb.AppendLine($"record player {player.transform.position}, robot {robot.transform.position}, {stalker.spawnPoints.Length} spawn points, {stalker.rooms.Length} rooms");
            foreach (var cam0 in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                sb.AppendLine($"camera {cam0.name} at {cam0.transform.position} tag {cam0.tag}");
            // sit the player at the bench, looking across the record player at the robot
            foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None)) c.tag = "Untagged";
            var head = new Vector3(0f, 0.27f, 22.32f);
            var look = robot.transform.position + Vector3.up * 1.25f;
            var camGo = new GameObject("Seated Eyes") { tag = "MainCamera" };
            camGo.transform.SetPositionAndRotation(head, Quaternion.LookRotation(look - head));
            camGo.AddComponent<Camera>();
            var cones = camGo.AddComponent<EyeVisibilityCones>();
            var bf = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            typeof(EyeVisibilityCones).GetProperty("Instance", BindingFlags.Static | BindingFlags.Public).SetValue(null, cones);
            typeof(EyeVisibilityCones).GetField("xrCamera", bf).SetValue(cones, camGo.GetComponent<Camera>());
            typeof(EyeVisibilityCones).GetMethod("LateUpdate", bf).Invoke(cones, null);
            typeof(SkeletonStalker).GetField("_head", bf).SetValue(stalker, camGo.transform);
            var find = typeof(SkeletonStalker).GetMethod("FindSpot", bf);

            sb.AppendLine($"head {head}, looking at {look}");
            for (float d = stalker.startDistance; d > stalker.jumpscareDistance - 0.01f; d -= stalker.approachStep)
            {
                var counts = new Dictionary<Vector3, int>();
                int none = 0;
                for (int i = 0; i < 200; i++)
                {
                    var args = new object[] { d, null, -1f };
                    if (!(bool)find.Invoke(stalker, args)) { none++; continue; }
                    var spot = (Vector3)args[1];
                    counts[spot] = counts.TryGetValue(spot, out var n) ? n + 1 : 1;
                }
                sb.AppendLine($"distance {d:0.0}: {counts.Count} different spots, none found {none}x");
                foreach (var kv in counts.OrderByDescending(k => k.Value).Take(8))
                    sb.AppendLine($"   {kv.Key} x{kv.Value}  ({Vector3.Distance(Flat(kv.Key), Flat(head)):0.00} m)");
            }

            // a run of appearances (with memory): how often it lands where it has just been
            var appear = typeof(SkeletonStalker).GetMethod("Remember", bf);
            var seq = new List<Vector3>();
            for (int i = 0; i < 30; i++)
            {
                var args = new object[] { stalker.startDistance, null, -1f };   // the flashlight resets it to the start distance
                if (!(bool)find.Invoke(stalker, args)) break;
                var spot = (Vector3)args[1];
                appear.Invoke(stalker, new object[] { spot });
                seq.Add(spot);
            }
            int repeats = 0, twiceRunning = 0;
            for (int i = 1; i < seq.Count; i++)
            {
                if (Vector3.Distance(seq[i], seq[i - 1]) < 0.01f) twiceRunning++;
                for (int j = Mathf.Max(0, i - stalker.rememberSpots); j < i; j++) if (Vector3.Distance(Flat(seq[i]), Flat(seq[j])) < stalker.sameSpotRadius) { repeats++; break; }
            }
            sb.AppendLine($"30 start-distance appearances: {seq.Distinct().Count()} different spots, same spot twice running {twiceRunning}x, within {stalker.sameSpotRadius} m of one of its last {stalker.rememberSpots} {repeats}x");
            sb.AppendLine("   " + string.Join(" ", seq.Take(12).Select(v => $"({v.x:0.0},{v.z:0.0})")));

            // why so few: how many points each filter leaves at the first distance
            var room = (int)typeof(SkeletonStalker).GetMethod("RoomOf", bf).Invoke(stalker, new object[] { head });
            int inRoom = 0, ringed = 0, hidden = 0, open = 0, dark = 0;
            foreach (var pt in stalker.spawnPoints)
            {
                if (!(bool)typeof(SkeletonStalker).GetMethod("InRoom", bf).Invoke(stalker, new object[] { room, pt })) continue;
                inRoom++;
                float dd = Vector3.Distance(Flat(pt), Flat(head));
                if (Mathf.Abs(dd - stalker.startDistance) > stalker.distanceTolerance * 2f) continue;
                ringed++;
                if ((bool)typeof(SkeletonStalker).GetMethod("SpotVisible", bf).Invoke(stalker, new object[] { pt })) continue;
                hidden++;
                if (!(bool)typeof(SkeletonStalker).GetMethod("InTheOpen", bf).Invoke(stalker, new object[] { pt })) continue;
                open++;
                if (!(bool)typeof(SkeletonStalker).GetMethod("Dark", bf).Invoke(stalker, new object[] { pt })) continue;
                dark++;
            }
            sb.AppendLine($"room {room} {stalker.rooms[room]}: {inRoom} points in the room; within {stalker.startDistance}+-{stalker.distanceTolerance * 2f} m {ringed}; out of view {hidden}; in the open {open}; dark {dark}");
            Object.DestroyImmediate(camGo);
            return sb.ToString();
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
