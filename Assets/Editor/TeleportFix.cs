using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace VXR.EditorTools
{
    /// <summary>
    /// VXR > Fix Teleport (Open Scene): teleporting needs the floor and the controllers' teleport rays on the same
    /// interaction layer. The rig's Teleport Interactors only look for the "Teleport" interaction layer, and the floors
    /// were made on Default, so no spot was ever valid. This puts every Teleportation Area on the teleport rays' layer,
    /// and takes the colliders off the small rubble on the hallway floor (it caught the teleport arc and blocked the
    /// player; nothing else needs it). VXR > Hallway > Place Player At Start puts the rig at PLAYER_START (the far end
    /// of the hall from the desk), facing down the hall.
    /// Batch: -executeMethod VXR.EditorTools.TeleportFix.Batch (Cell and Hallway, saved).
    /// </summary>
    public static class TeleportFix
    {
        /// <summary>The interaction layer the starter rig's Teleport Interactors use.</summary>
        public static InteractionLayerMask TeleportLayer()
        {
            var ray = Object.FindObjectsByType<XRRayInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                            .FirstOrDefault(r => r.name.Contains("Teleport"));
            if (ray != null && ray.interactionLayers.value != 0) return ray.interactionLayers;
            int m = InteractionLayerMask.GetMask("Teleport");
            return m != 0 ? (InteractionLayerMask)m : (InteractionLayerMask)(1 << 31);
        }

        /// <summary>For setup tools: a new Teleportation Area (added by type) on the teleport layer.</summary>
        public static void SetLayer(Component area)
        {
            if (area is BaseTeleportationInteractable t) t.interactionLayers = TeleportLayer();
        }

        [MenuItem("VXR/Fix Teleport (Open Scene)", false, 60)]
        public static void Menu()
        {
            Debug.Log("[Teleport] " + Run());
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }

        [MenuItem("VXR/Hallway/Place Player At Start", false, 61)]
        public static void PlaceMenu()
        {
            Debug.Log("[Teleport] " + PlaceRigAtStart());
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        }

        public static void Batch()
        {
            int code = 0;
            try
            {
                foreach (var path in new[] { "Assets/Scenes/Cell.unity", "Assets/Scenes/Hallway.unity" })
                {
                    var scene = EditorSceneManager.OpenScene(path);
                    string log = Run();
                    if (path.Contains("Hallway")) log += "\n" + PlaceRigAtStart();
                    EditorSceneManager.SaveScene(scene);
                    Debug.Log($"[Teleport] {path}: {log}");
                }
                Debug.Log("[Teleport] BATCH OK");
            }
            catch (System.Exception e) { Debug.LogException(e); code = 1; }
            EditorApplication.Exit(code);
        }

        public static string Run()
        {
            var layer = TeleportLayer();
            int areas = 0;
            float floorY = float.MaxValue;
            foreach (var a in Object.FindObjectsByType<TeleportationArea>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Undo.RecordObject(a, "Teleport layer");
                a.interactionLayers = layer;
                EditorUtility.SetDirty(a);
                areas++;
                foreach (var c in a.GetComponents<Collider>()) floorY = Mathf.Min(floorY, c.bounds.max.y);
            }

            // small rubble lying on the floor: no collider (walk over it, teleport past it)
            int rubble = 0;
            if (floorY < float.MaxValue)
                foreach (var c in Object.FindObjectsByType<MeshCollider>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    var b = c.bounds;
                    if (c.GetComponent<TeleportationArea>() != null || c.attachedRigidbody != null) continue;
                    if (b.min.y > floorY + 0.1f || b.max.y > floorY + 0.3f || b.size.x * b.size.z > 0.35f) continue;
                    if (c.GetComponentInChildren<MonoBehaviour>(true) != null) continue;   // anything with behaviour on it
                    Undo.DestroyObjectImmediate(c);
                    rubble++;
                }
            return $"{areas} teleport floor pieces on interaction layer {layer.value}; colliders taken off {rubble} pieces of floor rubble";
        }

        public static string PlaceRigAtStart()
        {
            var start = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(t => t.name == "PLAYER_START");
            var rig = Object.FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>(FindObjectsInactive.Include);
            if (start == null || rig == null) return "no PLAYER_START or XR Origin in the scene";
            var aim = start.Find("PLAYER_START_Aim");
            var rot = rig.transform.rotation;
            if (aim != null)
            {
                var d = aim.position - start.position; d.y = 0;
                if (d.sqrMagnitude > 1e-4f) rot = Quaternion.LookRotation(d.normalized, Vector3.up);
            }
            Undo.RecordObject(rig.transform, "Player start");
            rig.transform.SetPositionAndRotation(start.position, rot);
            return $"player starts at {start.position:F2} facing yaw {rot.eulerAngles.y:F0} (the far end of the hall from the desk)";
        }
    }
}
