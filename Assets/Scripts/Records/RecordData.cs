using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace VXR
{
    /// <summary>
    /// A record that can be put on the record player. Hook anything up to On Play / On Stop in the Inspector
    /// (sounds, lights, animations...). On Play fires when it's seated on the turntable, On Stop when it's taken off.
    /// </summary>
    public class RecordData : MonoBehaviour
    {
        public string title = "Record";
        [TextArea] public string description;

        [Header("Story")]
        [Tooltip("Which story record this is (right-click > Create > VXR Story > Record). The story graph's prompts refer to that asset.")]
        public Story.StoryRecord story;
        [Tooltip("Ticked: the record is in the scene from the start and can be played at any time.\n" +
                 "Unticked: it stays hidden until a prompt that lists it comes up (then it stays out).")]
        public bool alwaysAvailable;

        [Header("Extra events (optional)")]
        public UnityEvent onPlay = new UnityEvent();
        public UnityEvent onStop = new UnityEvent();

        void Awake()
        {
            // re-fit the seat point every load, so a record that was set up from its (tilted) resting pose
            // still lies flat and spins true on the turntable
            var grab = GetComponent<XRGrabInteractable>();
            if (grab != null && grab.attachTransform != null && grab.attachTransform != transform)
                FitAttach(transform, grab.attachTransform);
        }

        /// <summary>
        /// Puts <paramref name="attach"/> at the disc's centre with its up axis along the disc's face normal.
        /// Uses the mesh's own (local) bounds: the disc is flat in mesh space, so its thinnest local axis is
        /// exactly the normal, however the record happens to be tilted in the scene. (World-space bounds of a
        /// tilted disc pick a slightly wrong axis, which made records sit lopsided and wobble while spinning.)
        /// </summary>
        public static void FitAttach(Transform record, Transform attach)
        {
            var mf = record.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;
            Bounds b = mf.sharedMesh.bounds;
            Vector3 s = Vector3.Scale(b.size, Abs(record.lossyScale));   // compare thickness in real size
            Vector3 normal = s.x <= s.y && s.x <= s.z ? Vector3.right
                           : s.y <= s.z ? Vector3.up : Vector3.forward;
            Vector3 perp = normal == Vector3.forward ? Vector3.right : Vector3.forward;
            attach.SetParent(record, false);
            attach.localPosition = b.center;
            attach.localRotation = Quaternion.LookRotation(perp, normal);
        }

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
    }
}
