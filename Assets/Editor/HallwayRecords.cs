using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace VXR.EditorTools
{
    /// <summary>
    /// The turntable's record socket, plus the helper that turns any record model into a grabbable record.
    /// The old demo records (and their light effects) are switched off: the story's records are placed by the team
    /// (GameObject > VXR > Make Story Record). Runs as part of VXR > Set Up Baked Lighting; also VXR > Set Up Records.
    /// </summary>
    public static class HallwayRecords
    {
        const string ScenePath = "Assets/Scenes/Hallway.unity";
        const string PlatterName = "Cylinder.009";        // the turntable platter

        /// <summary>The records that came with the room model; replaced by the story's own records.</summary>
        static readonly string[] DemoRecordNames = { "Cylinder.010", "Vinyl_Record", "Vinyl_Record.001", "Vinyl_Record.002", "Vinyl_Record.003" };

        [MenuItem("VXR/Set Up Records")]
        public static void Menu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath);
            Debug.Log(Setup(GameObject.Find("Hallway")));
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        }

        public static string Setup(GameObject hallway)
        {
            var all = hallway.GetComponentsInChildren<MeshRenderer>(true);

            // sleeves inside the crates are decoration: no colliders, or records would be pushed out
            foreach (var r in all.Where(r => r.name.StartsWith("Record_Sleeves")))
                foreach (var c in r.GetComponents<Collider>()) Object.DestroyImmediate(c);

            string removed = RemoveDemoRecords(hallway);
            var platter = all.FirstOrDefault(r => r.name == PlatterName);
            string socket = platter != null ? BuildSocket(platter) : "platter not found: no socket";
            return removed + "\n" + socket;
        }

        /// <summary>Switches off the room model's demo records and removes their light-effect host.</summary>
        public static string RemoveDemoRecords(GameObject hallway)
        {
            var names = new List<string>();
            foreach (var t in hallway.GetComponentsInChildren<Transform>(true))
                if (DemoRecordNames.Contains(t.name) && t.gameObject.activeSelf)
                {
                    Undo.RecordObject(t.gameObject, "Remove demo records");
                    t.gameObject.SetActive(false);
                    names.Add(t.name);
                }
            var fx = GameObject.Find("Record Effects");
            if (fx != null) { Undo.DestroyObjectImmediate(fx); names.Add("Record Effects"); }
            var socket = Object.FindFirstObjectByType<RecordSocketInteractor>(FindObjectsInactive.Include);
            if (socket != null && socket.startingSelectedInteractable != null)
            {
                Undo.RecordObject(socket, "Remove demo records");
                socket.startingSelectedInteractable = null;
                EditorUtility.SetDirty(socket);
            }
            return names.Count == 0 ? "demo records: already removed" : "demo records switched off: " + string.Join(", ", names);
        }

        /// <summary>
        /// Makes a record model grabbable and playable on the turntable: rigidbody (rests where placed until first
        /// picked up), a box collider, a seat point at the disc's centre, XR grab, and Record Data.
        /// </summary>
        public static RecordData MakeGrabbable(GameObject go)
        {
            var r = go.GetComponent<MeshRenderer>();
            var mesh = go.GetComponent<MeshFilter>().sharedMesh;

            // moves now: no static batching / lightmap; lit by light probes instead
            GameObjectUtility.SetStaticEditorFlags(go, 0);
            if (r != null)
            {
                r.receiveGI = ReceiveGI.LightProbes;
                r.lightProbeUsage = LightProbeUsage.BlendProbes;
                r.shadowCastingMode = ShadowCastingMode.On;
            }

            // collider: a box fitted to the disc (a moving body can't use a concave mesh collider)
            foreach (var c in go.GetComponents<Collider>()) Object.DestroyImmediate(c);
            var box = go.AddComponent<BoxCollider>();
            box.center = mesh.bounds.center;
            box.size = Vector3.Max(mesh.bounds.size, new Vector3(0.004f, 0.004f, 0.004f));

            var rb = GetOrAdd<Rigidbody>(go);
            rb.mass = 0.18f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.useGravity = true;
            rb.isKinematic = true;              // rests where it was placed until first picked up (RecordRest)
            GetOrAdd<RecordRest>(go);

            // seat point at the disc centre, its up = the disc's face normal, so it lies flat on the platter
            var found = go.transform.Find("RecordAttach");
            var attach = found != null ? found : new GameObject("RecordAttach").transform;
            RecordData.FitAttach(go.transform, attach);

            var grab = GetOrAdd<XRGrabInteractable>(go);
            grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            grab.throwOnDetach = true;
            grab.useDynamicAttach = true;      // hold it where you grabbed it; the socket still uses RecordAttach
            grab.attachTransform = attach;

            var data = GetOrAdd<RecordData>(go);
            EditorUtility.SetDirty(go);
            return data;
        }

        // Unity objects override ==, so "GetComponent() ?? AddComponent()" never adds: check explicitly
        static T GetOrAdd<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        // keeps the existing socket object (the Story Director points at its Record Player), just re-places it
        static string BuildSocket(MeshRenderer platter)
        {
            var pb = platter.bounds;
            var existing = Object.FindFirstObjectByType<RecordSocketInteractor>(FindObjectsInactive.Include);
            var go = existing != null ? existing.gameObject : new GameObject("Record Player Socket");
            go.name = "Record Player Socket";
            go.transform.position = new Vector3(pb.center.x, pb.max.y + 0.003f, pb.center.z);

            var trigger = GetOrAdd<SphereCollider>(go);
            trigger.isTrigger = true;
            trigger.radius = 0.16f;

            var seat = go.transform.Find("RecordSeat");
            var attach = seat != null ? seat : new GameObject("RecordSeat").transform;   // spun while playing
            attach.SetParent(go.transform, false);

            var socket = GetOrAdd<RecordSocketInteractor>(go);
            socket.attachTransform = attach;
            socket.showInteractableHoverMeshes = true;

            var player = GetOrAdd<RecordPlayer>(go);
            player.spinTransform = attach;
            EditorUtility.SetDirty(go);
            return $"record player socket at {go.transform.position:F3}";
        }
    }
}
