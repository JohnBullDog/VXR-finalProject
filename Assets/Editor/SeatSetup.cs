using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace VXR.EditorTools
{
    /// <summary>
    /// VXR > Props > Add Bench Seat: makes the bench at the table (Hallway/Bench) a Seat. Point at it and press the
    /// trigger (or step onto it) to sit; the record player only takes or gives back records while seated.
    /// Run again to rebuild it.
    /// </summary>
    public static class SeatSetup
    {
        const string Name = "Bench Seat";
        const string BenchName = "Bench";
        const float SeatedEyeHeight = 0.74f;   // eyes above the seat surface for an average adult

        [MenuItem("VXR/Props/Add Bench Seat", false, 61)]
        public static void Menu()
        {
            string msg = Build();
            EditorUtility.DisplayDialog("Bench seat", msg + "\n\nSave the scene to keep it.", "OK");
        }

        public static string Build()
        {
            var bench = FindRenderer(BenchName);
            if (bench == null) return "Couldn't find the bench (Hallway/Bench).";
            var old = GameObject.Find(Name);
            if (old != null) Undo.DestroyObjectImmediate(old);

            var b = bench.bounds;
            // the player sits facing the table: from the bench toward the table / robot
            var table = FindRenderer("Table");
            Vector3 toTable = table != null ? Vector3.ProjectOnPlane(table.bounds.center - b.center, Vector3.up).normalized : Vector3.forward;
            var facing = Quaternion.LookRotation(toTable, Vector3.up);

            var root = new GameObject(Name);
            Undo.RegisterCreatedObjectUndo(root, "Add bench seat");
            root.transform.SetPositionAndRotation(new Vector3(b.center.x, b.max.y, b.center.z), facing);

            // what the player points at / steps onto: the bench's top, a little taller so it's easy to hit
            var col = root.AddComponent<BoxCollider>();
            col.isTrigger = false;   // solid, so XR rays can point at it and the body can't climb onto the bench
            var local = Quaternion.Inverse(facing) * b.size;
            col.size = new Vector3(Mathf.Abs(local.x) + 0.05f, 0.25f, Mathf.Abs(local.z) + 0.05f);
            col.center = new Vector3(0f, 0.1f, 0f);

            var hips = new GameObject("Hips").transform;
            hips.SetParent(root.transform, false);
            hips.localPosition = new Vector3(0f, 0.08f, -0.02f);
            var eye = new GameObject("Eye Point").transform;
            eye.SetParent(root.transform, false);
            eye.localPosition = new Vector3(0f, SeatedEyeHeight, 0.06f);   // head slightly forward of the hips

            var interactable = root.AddComponent<XRSimpleInteractable>();
            interactable.colliders.Add(col);
            var seat = root.AddComponent<VXR.Seat>();
            seat.eyePoint = eye;
            seat.hips = hips;

            // the record player needs the player seated
            foreach (var socket in Object.FindObjectsByType<VXR.RecordSocketInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Undo.RecordObject(socket, "Add bench seat");
                socket.requireSeated = true;
                EditorUtility.SetDirty(socket);
            }

            EditorSceneManager.MarkSceneDirty(root.scene);
            Selection.activeGameObject = root;
            return $"Bench seat added on {bench.name}, eyes at {eye.position:F2}, facing {toTable:F2}. " +
                   "Point at the bench and press the trigger (or step onto it) to sit; teleport or walk away to stand.";
        }

        static Renderer FindRenderer(string name)
        {
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (r.name == name) return r;
            return null;
        }
    }
}
