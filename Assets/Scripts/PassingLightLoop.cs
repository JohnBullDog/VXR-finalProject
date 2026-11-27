using UnityEngine;

namespace VXR
{
    /// <summary>
    /// Car headlight that drives past the whole hallway outside the windows, then waits in the dark
    /// before the next pass. Replaces the Blender keyframed animation.
    /// </summary>
    public class PassingLightLoop : MonoBehaviour
    {
        public Light spot;

        [Header("Path (world space, outside the left wall)")]
        public Vector3 start = new Vector3(-10f, 0.2f, 38f);
        public Vector3 end = new Vector3(-10f, 0.2f, -4f);
        [Tooltip("Headlight direction: toward the building and along the direction of travel.")]
        public Vector3 beamDirection = new Vector3(0.61f, -0.02f, -0.79f);

        [Header("Timing")]
        [Tooltip("Metres per second along the path.")]
        public float speed = 6f;
        [Tooltip("Seconds of darkness between passes.")]
        public float pauseSeconds = 2.5f;
        [Tooltip("Ease in/out so the light doesn't pop at the ends of the hall.")]
        public float fadeDistance = 4f;

        [Header("Quest cost")]
        [Tooltip("Off by default: realtime shadows cost frame rate on Quest, and the solid window meshes would block the light.")]
        public bool castShadows = false;

        [Header("Brightness")]
        [Tooltip("Full brightness mid-pass (it fades in/out near the ends of the path).")]
        public float peakIntensity = 40f;

        float _time;

        public float TravelSeconds => Vector3.Distance(start, end) / Mathf.Max(0.01f, speed);
        public float CycleSeconds => TravelSeconds + pauseSeconds;

        void Start()
        {
            if (spot == null) spot = GetComponentInChildren<Light>();
            if (spot == null) { enabled = false; return; }
            spot.shadows = castShadows ? LightShadows.Hard : LightShadows.None;
        }

        void Update()
        {
            _time += Time.deltaTime;
            float c = _time % CycleSeconds;
            bool moving = c < TravelSeconds;
            spot.enabled = moving;
            if (moving) Place(c / TravelSeconds);
        }

        /// <summary>Puts the light at fraction u (0..1) of its pass. Also used by the editor preview.</summary>
        public void Place(float u)
        {
            if (spot == null) spot = GetComponentInChildren<Light>();
            transform.position = Vector3.Lerp(start, end, Mathf.Clamp01(u));
            if (spot == null) return;
            spot.transform.rotation = Quaternion.LookRotation(beamDirection.normalized, Vector3.up);
            float d = Vector3.Distance(start, end) * Mathf.Min(u, 1f - u);
            spot.intensity = peakIntensity * Mathf.SmoothStep(0f, 1f, fadeDistance > 0 ? d / fadeDistance : 1f);
        }
    }
}
