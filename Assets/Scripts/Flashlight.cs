using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace VXR
{
    /// <summary>
    /// A flashlight you can pick up (grip) and switch on and off (trigger while holding it).
    /// It can't be lost: once the player has picked it up, letting go puts it in a holster on their chest, still on
    /// (or off) as they left it, shining the way they face. Grab it from the chest to hold it again.
    /// Built by VXR > Props > Add Flashlight. The beam is a realtime spot light; its lens glows while it's on.
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class Flashlight : MonoBehaviour
    {
        public Light beam;
        [Tooltip("Glows while the light is on.")]
        public Renderer lens;
        public Color lensOnColor = new Color(1f, 0.93f, 0.78f);
        public float lensOnIntensity = 3f;
        public bool startOn;

        [Header("Holster (so it can't be lost)")]
        [Tooltip("After the first pickup, letting go puts it on the player's chest instead of dropping it.")]
        public bool returnToHolster = true;
        [Tooltip("Where the holster sits, from the head, turned with the way the player faces: right, up, forward (metres).")]
        public Vector3 holsterOffset = new Vector3(0.14f, -0.42f, 0.1f);
        [Tooltip("Tilts the holstered beam down a little (degrees) so it lights the floor ahead.")]
        public float holsterPitch = 12f;
        [Tooltip("Optional: a body transform to sit on instead of following the head (for a future IK body's chest).")]
        public Transform holsterAnchor;

        [Header("Sound")]
        public AudioSource clickSource;
        public AudioClip onClick;
        public AudioClip offClick;

        [Header("Close-up glare")]
        [Tooltip("Eases the beam down when it's pointed at something close (like your eyes adapting), so labels and " +
                 "paper don't white out up close. Full brightness at and beyond Full Brightness Distance.")]
        public bool closeRangeCompensation = true;
        [Tooltip("At this distance (metres) and further, the beam is at full brightness. Closer than this, it's dimmed " +
                 "so the lit surface stays about as bright as it would be here. Raise it if close things still white out.")]
        public float fullBrightnessDistance = 2.2f;
        [Tooltip("The beam never drops below this fraction of its brightness, however close.")]
        [Range(0.01f, 1f)] public float minCloseBrightness = 0.04f;
        [Tooltip("How fast the beam adapts (higher = quicker).")]
        public float adaptSpeed = 12f;
        [Tooltip("What the close-range check can hit (the player's own body and hands are ignored).")]
        public LayerMask closeRangeLayers = ~0;

        [Header("Quest cost")]
        [Tooltip("Realtime shadows from the beam. Looks much better in the dark; turn off if the frame rate dips.")]
        public bool castShadows = true;

        XRGrabInteractable _grab;
        Rigidbody _rb;
        Collider[] _colliders;
        Material _lensMat;
        Transform _head;
        bool _owned;
        /// <summary>True while the beam is actually shining.</summary>
        public bool IsOn { get; private set; }
        /// <summary>Where the switch is (on can still be dark during a power cut).</summary>
        public bool WantsOn { get; private set; }
        public bool IsHolstered { get; private set; }

        /// <summary>Set by <see cref="LightsOut"/>: the beam won't light (the switch still clicks) until it's cleared.</summary>
        [System.NonSerialized] public bool powerCut;

        /// <summary>
        /// Brightness multiplier for the beam (1 = normal). Set every frame by something that wants it to flicker
        /// (the Skeleton Stalker, so the beam never quite reaches it); put it back to 1 when done.
        /// </summary>
        [System.NonSerialized] public float flicker = 1f;
        float _beamIntensity = -1f;
        float _closeScale = 1f;
        readonly RaycastHit[] _hits = new RaycastHit[8];

        void Awake()
        {
            _grab = GetComponent<XRGrabInteractable>();
            _rb = GetComponent<Rigidbody>();
            _colliders = GetComponentsInChildren<Collider>();
            if (lens != null) _lensMat = lens.material;   // instance
            if (beam != null) beam.shadows = castShadows ? LightShadows.Soft : LightShadows.None;
            Set(startOn, false);
        }

        void OnEnable()
        {
            _grab.activated.AddListener(OnActivated);
            _grab.selectEntered.AddListener(OnGrabbed);
            _grab.selectExited.AddListener(OnReleased);
        }

        void OnDisable()
        {
            _grab.activated.RemoveListener(OnActivated);
            _grab.selectEntered.RemoveListener(OnGrabbed);
            _grab.selectExited.RemoveListener(OnReleased);
        }

        void OnActivated(ActivateEventArgs _) => Toggle();

        public void Toggle() => Set(!WantsOn, true);

        /// <summary>Re-applies the switch position (after a power cut ends, say).</summary>
        public void Refresh() => Set(WantsOn, false);

        public void Set(bool on, bool click = true)
        {
            WantsOn = on;
            IsOn = on && !powerCut;
            if (beam != null) beam.enabled = IsOn;
            if (_lensMat != null)
            {
                if (IsOn) { _lensMat.EnableKeyword("_EMISSION"); _lensMat.SetColor("_EmissionColor", lensOnColor * lensOnIntensity); }
                else _lensMat.SetColor("_EmissionColor", Color.black);
            }
            var clip = on ? onClick : offClick;
            if (click && clickSource != null && clip != null) clickSource.PlayOneShot(clip);
        }

        // ---------------------------------------------------------------- holster

        void OnGrabbed(SelectEnterEventArgs args)
        {
            if (args.interactorObject is XRSocketInteractor) return;
            _owned = true;
            IgnorePlayerBody();
            SetHolstered(false);
        }

        void OnReleased(SelectExitEventArgs args)
        {
            if (!returnToHolster || !_owned || args.interactorObject is XRSocketInteractor) return;
            if (!_grab.isSelected) StartCoroutine(HolsterNextFrame());   // after the grab has restored its rigidbody
        }

        IEnumerator HolsterNextFrame()
        {
            yield return null;
            if (!_grab.isSelected) Holster();
        }

        /// <summary>Puts the flashlight in the chest holster (also used to give it to the player from a script).</summary>
        public void Holster()
        {
            _owned = true;
            SetHolstered(true);
            FollowHolster();
        }

        void SetHolstered(bool on)
        {
            IsHolstered = on;
            if (_rb != null)
            {
                if (on) { _rb.linearVelocity = Vector3.zero; _rb.angularVelocity = Vector3.zero; _rb.isKinematic = true; }
                _rb.useGravity = !on;   // when grabbed, the grab itself handles the rigidbody
            }
            // stays a solid collider (the hands' grab ignores triggers); it just never collides with the player's body
            IgnorePlayerBody();
        }

        bool _ignoringBody;

        /// <summary>So the holstered (or held) flashlight never shoves the player's character controller around.</summary>
        void IgnorePlayerBody()
        {
            if (_ignoringBody) return;
            var origin = FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
            if (origin == null) return;
            foreach (var body in origin.GetComponentsInChildren<Collider>(true))
                foreach (var c in _colliders)
                    if (c != null && body != null && !body.transform.IsChildOf(transform)) Physics.IgnoreCollision(c, body, true);
            _ignoringBody = true;
        }

        void LateUpdate()
        {
            if (beam != null)
            {
                if (_beamIntensity < 0f) _beamIntensity = beam.intensity;
                float target = closeRangeCompensation && IsOn ? CloseRangeScale() : 1f;
                _closeScale = Mathf.Lerp(_closeScale, target, 1f - Mathf.Exp(-adaptSpeed * Time.deltaTime));
                beam.intensity = _beamIntensity * Mathf.Clamp01(flicker) * _closeScale;
            }
            if (IsHolstered) FollowHolster();
        }

        /// <summary>
        /// How much to dim the beam for the nearest thing in front of it: a point light falls off with distance², so
        /// scaling by (distance / fullBrightnessDistance)² keeps a close surface as bright as one at that distance.
        /// </summary>
        float CloseRangeScale()
        {
            if (fullBrightnessDistance <= 0f) return 1f;
            var t = beam.transform;
            // a thin cone-ish probe: a small sphere so the edge of a record or a hand-held label still counts
            int n = Physics.SphereCastNonAlloc(t.position, 0.03f, t.forward, _hits, fullBrightnessDistance,
                                               closeRangeLayers, QueryTriggerInteraction.Ignore);
            float nearest = fullBrightnessDistance;
            for (int i = 0; i < n; i++)
            {
                var c = _hits[i].collider;
                if (c == null || c.transform.IsChildOf(transform) || IsPlayerBody(c)) continue;
                float d = _hits[i].distance > 0f ? _hits[i].distance : 0.01f;
                if (d < nearest) nearest = d;
            }
            float k = nearest / fullBrightnessDistance;
            return Mathf.Max(minCloseBrightness, k * k);
        }

        Unity.XR.CoreUtils.XROrigin _origin;
        bool IsPlayerBody(Collider c)
        {
            if (_origin == null) _origin = FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
            return _origin != null && c.transform.IsChildOf(_origin.transform);
        }

        void FollowHolster()
        {
            if (holsterAnchor != null) { transform.SetPositionAndRotation(holsterAnchor.position, holsterAnchor.rotation); return; }
            if (_head == null) _head = Camera.main != null ? Camera.main.transform : null;
            if (_head == null) return;
            Vector3 fwd = Vector3.ProjectOnPlane(_head.forward, Vector3.up);
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.ProjectOnPlane(_head.up, Vector3.up);
            var yaw = Quaternion.LookRotation(fwd.normalized, Vector3.up);
            transform.SetPositionAndRotation(_head.position + yaw * holsterOffset, yaw * Quaternion.Euler(holsterPitch, 0f, 0f));
        }
    }
}
