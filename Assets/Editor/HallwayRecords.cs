using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace VXR.EditorTools
{
    /// <summary>
    /// Makes the records grabbable and puts a record socket on the turntable. Each record gets On Play / On Stop
    /// events (wired to example effects) and a tint so they can be told apart.
    /// Runs as part of VXR > Set Up Baked Lighting; also VXR > Set Up Records.
    /// </summary>
    public static class HallwayRecords
    {
        const string ScenePath = "Assets/Scenes/Hallway.unity";
        const string MatDir = "Assets/Environment/Hallway/Materials/";
        const string PlatterName = "Cylinder.009";        // the turntable platter
        const string SeatedRecordName = "Cylinder.010";   // the record already on the turntable

        class Spec
        {
            public string obj, title, description, play, stop; public Color tint;
            public Spec(string o, string t, string d, Color c, string p, string s) { obj = o; title = t; description = d; tint = c; play = p; stop = s; }
        }

        static readonly Spec[] Records =
        {
            new Spec(SeatedRecordName,   "Silence",        "Already on the turntable. Nothing happens.",                   Color.white,                         null,                 null),
            new Spec("Vinyl_Record",     "Flicker Surge",  "The flickering light goes faster and harsher.",                new Color(1f, 0.82f, 0.55f),         "FlickerSurgeStart",  "FlickerSurgeStop"),
            new Spec("Vinyl_Record.001", "Call the Car",   "The truck drives past right away.",                            new Color(0.6f, 0.75f, 1f),          "CallCar",            null),
            new Spec("Vinyl_Record.002", "The Reveal",     "The flicker light stays on: the figure's silhouette holds.",   new Color(0.62f, 1f, 0.66f),         "RevealStart",        "RevealStop"),
            new Spec("Vinyl_Record.003", "Blood Moon",     "Moonlight and sky turn red.",                                  new Color(1f, 0.5f, 0.5f),           "BloodMoonStart",     "BloodMoonStop"),
        };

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
            var log = new List<string>();
            var all = hallway.GetComponentsInChildren<MeshRenderer>(true).ToDictionary(r => r.name, r => r, StringComparer.Ordinal);

            // effects host
            var fxGo = GameObject.Find("Record Effects") ?? new GameObject("Record Effects");
            var fx = GetOrAdd<VXR.RecordEffects>(fxGo);
            fx.flicker = UnityEngine.Object.FindFirstObjectByType<VXR.FlickerLight>();
            fx.car = UnityEngine.Object.FindFirstObjectByType<VXR.PassingLightLoop>();
            var moonGo = GameObject.Find("Moonlight (street only)");
            fx.moon = moonGo ? moonGo.GetComponent<Light>() : null;

            // sleeves inside the crates are decoration: no colliders, or the records would be pushed out
            foreach (var r in all.Values.Where(r => r.name.StartsWith("Record_Sleeves")))
                foreach (var c in r.GetComponents<Collider>()) UnityEngine.Object.DestroyImmediate(c);

            var grabs = new Dictionary<string, XRGrabInteractable>();
            foreach (var s in Records)
            {
                if (!all.TryGetValue(s.obj, out var r)) { log.Add("missing record " + s.obj); continue; }
                grabs[s.obj] = MakeGrabbable(r, s, fx);
                log.Add($"{s.title} ({s.obj})");
            }

            string socket = BuildSocket(all, grabs.TryGetValue(SeatedRecordName, out var seated) ? seated : null);
            EditorUtility.SetDirty(fx);
            return "records: " + string.Join(", ", log) + "\n" + socket;
        }

        static XRGrabInteractable MakeGrabbable(MeshRenderer r, Spec s, VXR.RecordEffects fx)
        {
            var go = r.gameObject;
            var mf = go.GetComponent<MeshFilter>();
            var mesh = mf.sharedMesh;

            // moves now: no static batching / lightmap; lit by light probes instead
            GameObjectUtility.SetStaticEditorFlags(go, 0);
            r.receiveGI = ReceiveGI.LightProbes;
            r.lightProbeUsage = LightProbeUsage.BlendProbes;
            r.shadowCastingMode = ShadowCastingMode.On;

            // collider: a box fitted to the disc (a moving body can't use a concave mesh collider)
            foreach (var c in go.GetComponents<Collider>()) UnityEngine.Object.DestroyImmediate(c);
            var box = go.AddComponent<BoxCollider>();
            box.center = mesh.bounds.center;
            box.size = Vector3.Max(mesh.bounds.size, new Vector3(0.004f, 0.004f, 0.004f));

            var rb = GetOrAdd<Rigidbody>(go);
            rb.mass = 0.18f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.useGravity = true;
            rb.isKinematic = true;              // rests where it was placed until first picked up (RecordRest)
            GetOrAdd<VXR.RecordRest>(go);

            // attach point at the disc centre, its up = the disc's face normal, so it lies flat on the platter
            var attach = go.transform.Find("RecordAttach") ?? new GameObject("RecordAttach").transform;
            attach.SetParent(go.transform, false);
            var b = r.bounds;
            Vector3 normal = b.size.x <= b.size.y && b.size.x <= b.size.z ? Vector3.right
                           : b.size.y <= b.size.z ? Vector3.up : Vector3.forward;
            Vector3 perp = Mathf.Abs(Vector3.Dot(normal, Vector3.forward)) > 0.9f ? Vector3.right : Vector3.forward;
            attach.SetPositionAndRotation(b.center, Quaternion.LookRotation(perp, normal));

            var grab = GetOrAdd<XRGrabInteractable>(go);
            grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            grab.throwOnDetach = true;
            grab.useDynamicAttach = true;      // hold it where you grabbed it; the socket still uses RecordAttach
            grab.attachTransform = attach;

            var data = GetOrAdd<VXR.RecordData>(go);
            data.title = s.title;
            data.description = s.description;
            Wire(data.onPlay, fx, s.play);
            Wire(data.onStop, fx, s.stop);

            // tint so the records can be told apart
            if (s.tint != Color.white)
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || mats[i].name.StartsWith("Record_")) continue;
                    string path = MatDir + "Record_" + string.Concat(s.title.Split(' ')) + "_" + i + ".mat";
                    var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (m == null) { m = new Material(mats[i]); AssetDatabase.CreateAsset(m, path); }
                    else m.CopyPropertiesFromMaterial(mats[i]);
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", s.tint);
                    EditorUtility.SetDirty(m);
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
            }
            EditorUtility.SetDirty(go);
            return grab;
        }

        // Unity objects override ==, so "GetComponent() ?? AddComponent()" never adds: check explicitly
        static T GetOrAdd<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        static void Wire(UnityEvent evt, VXR.RecordEffects fx, string method)
        {
            for (int i = evt.GetPersistentEventCount() - 1; i >= 0; i--) UnityEventTools.RemovePersistentListener(evt, i);
            if (string.IsNullOrEmpty(method)) return;
            var mi = typeof(VXR.RecordEffects).GetMethod(method);
            var action = (UnityAction)Delegate.CreateDelegate(typeof(UnityAction), fx, mi);
            UnityEventTools.AddPersistentListener(evt, action);
            evt.SetPersistentListenerState(evt.GetPersistentEventCount() - 1, UnityEventCallState.EditorAndRuntime);
        }

        static string BuildSocket(Dictionary<string, MeshRenderer> all, XRGrabInteractable seated)
        {
            if (!all.TryGetValue(PlatterName, out var platter)) return "platter not found: no socket";
            var old = GameObject.Find("Record Player Socket");
            if (old) UnityEngine.Object.DestroyImmediate(old);

            var pb = platter.bounds;
            var go = new GameObject("Record Player Socket");
            go.transform.position = new Vector3(pb.center.x, pb.max.y + 0.003f, pb.center.z);
            var trigger = go.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = 0.16f;

            var attach = new GameObject("RecordSeat").transform;   // spun by the RecordPlayer while playing
            attach.SetParent(go.transform, false);

            var socket = go.AddComponent<VXR.RecordSocketInteractor>();
            socket.attachTransform = attach;
            socket.showInteractableHoverMeshes = true;
            if (seated != null) socket.startingSelectedInteractable = seated;

            var player = go.AddComponent<VXR.RecordPlayer>();
            player.spinTransform = attach;
            EditorUtility.SetDirty(go);
            return $"record player socket at {go.transform.position:F3} (seated: {(seated ? seated.name : "none")})";
        }

        /// <summary>Batch test: play each record through the RecordPlayer and check its effect fired.</summary>
        public static void TestBatch()
        {
            var lines = new List<string>();
            try
            {
                EditorSceneManager.OpenScene(ScenePath);
                var player = UnityEngine.Object.FindFirstObjectByType<VXR.RecordPlayer>();
                var fx = UnityEngine.Object.FindFirstObjectByType<VXR.RecordEffects>();
                var records = UnityEngine.Object.FindObjectsByType<VXR.RecordData>(FindObjectsSortMode.None);
                lines.Add($"player={(player != null)} effects={(fx != null)} records={records.Length}: {string.Join(", ", records.Select(r => r.title))}");
                foreach (var r in records.OrderBy(r => r.title))
                {
                    var grab = r.GetComponent<XRGrabInteractable>();
                    var rb = r.GetComponent<Rigidbody>();
                    string before = State(fx);
                    player.Play(r);
                    string during = State(fx);
                    player.Stop();
                    string after = State(fx);
                    lines.Add($"{r.title,-14} grab={(grab != null)} rest={(r.GetComponent<VXR.RecordRest>() != null)} kinematicAtStart={(rb != null && rb.isKinematic)} static={GameObjectUtility.GetStaticEditorFlags(r.gameObject)} | before[{before}] playing[{during}] stopped[{after}]");
                }

                // physics settle check: 3 s of simulation, how far does each record move?
                var start = records.ToDictionary(r => r, r => r.transform.position);
                var mode = Physics.simulationMode;
                Physics.simulationMode = SimulationMode.Script;
                Physics.SyncTransforms();
                for (int i = 0; i < 150; i++) Physics.Simulate(0.02f);
                Physics.simulationMode = mode;
                foreach (var r in records.OrderBy(r => r.title))
                    lines.Add($"settle {r.title,-14} moved {Vector3.Distance(start[r], r.transform.position):F3} m, now y {r.transform.position.y:F2} (start {start[r].y:F2})");
            }
            catch (Exception ex) { lines.Add("ERROR " + ex); }
            File.WriteAllLines("Logs/vxr_records_test.txt", lines);
            EditorApplication.Exit(0);
        }

        static string State(VXR.RecordEffects fx)
        {
            if (fx == null) return "-";
            var f = fx.flicker; var m = fx.moon;
            return $"flicker x{(f ? f.speedMultiplier : 0):F1}/{(f ? f.peakMultiplier : 0):F1} hold={(f && f.holdOn)} moon={(m ? ColorUtility.ToHtmlStringRGB(m.color) : "-")}";
        }
    }
}
