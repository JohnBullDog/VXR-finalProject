using UnityEngine;
using UnityEngine.Events;
using Unity.XR.CoreUtils;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace VXR
{
    /// <summary>
    /// A place to sit (the bench at the table). Point at it and press the trigger, or teleport/walk onto it, and the
    /// player sits: the view drops to a seated eye height, facing the table, whether the player is really standing
    /// or sitting. Teleporting or walking away stands them up again.
    ///
    /// Works by lowering the XR Origin's camera offset, so the character controller shrinks with the head instead of
    /// standing on the bench. For a future IK body: <see cref="hips"/> is where the pelvis goes while seated, and
    /// <see cref="onSat"/> / <see cref="onStood"/> are the hooks to switch the body to a sitting pose.
    /// </summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public class Seat : MonoBehaviour
    {
        /// <summary>The seat the player is on, or null.</summary>
        public static Seat Current { get; private set; }
        public static bool PlayerIsSeated => Current != null;
        /// <summary>Set while something else moves the player's view (e.g. the robot lifting them): the seat doesn't stand them up.</summary>
        public static bool HoldPosition { get; set; }

        [Tooltip("Where the player's eyes go when seated (its forward is the way they face).")]
        public Transform eyePoint;
        [Tooltip("Where the pelvis goes when seated (for a future IK body).")]
        public Transform hips;
        [Tooltip("Sit automatically when the player's head comes within this distance (metres, flat) of the eye point, " +
                 "e.g. after teleporting onto the bench. 0 = only by pointing at it.")]
        public float autoSitRadius = 0.35f;
        [Tooltip("Stand up when the head moves this far (flat) from the eye point, or the rig is moved (teleport).")]
        public float standUpDistance = 0.7f;

        public UnityEvent onSat = new UnityEvent();
        public UnityEvent onStood = new UnityEvent();

        XROrigin _origin;
        Transform _offset;
        float _offsetY;
        Vector3 _seatedOriginPos;
        float _sitCooldown;
        XRSimpleInteractable _interactable;

        void Awake()
        {
            HoldPosition = false;   // fresh scene (Restart reloads it)
            _interactable = GetComponent<XRSimpleInteractable>();
            _origin = FindFirstObjectByType<XROrigin>();
            if (_origin != null) _offset = _origin.CameraFloorOffsetObject != null ? _origin.CameraFloorOffsetObject.transform : null;
            if (eyePoint == null) eyePoint = transform;
        }

        void OnEnable() => _interactable.selectEntered.AddListener(OnSelected);
        void OnDisable()
        {
            _interactable.selectEntered.RemoveListener(OnSelected);
            if (Current == this) StandUp();
        }

        void OnSelected(SelectEnterEventArgs args)
        {
            if (args.interactorObject is UnityEngine.XR.Interaction.Toolkit.Interactors.XRSocketInteractor) return;
            if (Current != this) SitDown();
        }

        void Update()
        {
            if (_origin == null || _origin.Camera == null) return;
            _sitCooldown -= Time.deltaTime;
            var head = _origin.Camera.transform.position;
            Vector3 flat = Vector3.ProjectOnPlane(head - eyePoint.position, Vector3.up);

            if (HoldPosition) return;
            if (Current == this)
            {
                bool rigMoved = Vector3.ProjectOnPlane(_origin.transform.position - _seatedOriginPos, Vector3.up).magnitude > 0.05f;
                if (rigMoved || flat.magnitude > standUpDistance) StandUp();
            }
            else if (Current == null && autoSitRadius > 0 && _sitCooldown <= 0 && flat.magnitude < autoSitRadius)
                SitDown();
        }

        public void SitDown()
        {
            if (_origin == null || _offset == null) return;
            if (Current != null && Current != this) Current.StandUp();

            // face the way the seat faces, then put the head right above/at the eye point
            _origin.MatchOriginUpCameraForward(Vector3.up, Vector3.ProjectOnPlane(eyePoint.forward, Vector3.up).normalized);
            var cam = _origin.Camera.transform;
            Vector3 flatMove = Vector3.ProjectOnPlane(eyePoint.position - cam.position, Vector3.up);
            _origin.transform.position += flatMove;

            // drop the camera so the eyes are at the seated height, whatever the player's real head height is
            _offsetY = _offset.localPosition.y;
            float headAboveOffset = cam.position.y - _offset.position.y;
            var lp = _offset.localPosition;
            lp.y += (eyePoint.position.y - _offset.position.y) - headAboveOffset;
            _offset.localPosition = lp;

            _seatedOriginPos = _origin.transform.position;
            Current = this;
            onSat.Invoke();
        }

        public void StandUp()
        {
            if (Current != this) return;
            if (_offset != null)
            {
                var lp = _offset.localPosition; lp.y = _offsetY; _offset.localPosition = lp;
            }
            Current = null;
            _sitCooldown = 1.5f;   // don't sit straight back down while walking off
            onStood.Invoke();
        }
    }
}
