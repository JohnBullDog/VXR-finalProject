using UnityEngine;

namespace VXR
{
    /// <summary>
    /// A car (with its headlight) that drives down the road outside the windows, then waits a random time in the
    /// dark before the next pass. Children of this object (the truck model, the headlight) travel with it.
    /// </summary>
    public class PassingLightLoop : MonoBehaviour
    {
        public Light spot;
        [Tooltip("Optional car model; hidden while waiting between passes.")]
        public GameObject car;
        [Tooltip("Optional engine/tyre loop that rides on the car (3D, with doppler); plays only while it drives.")]
        public AudioSource engine;
        [Range(0, 1)] public float engineVolume = 0.8f;

        [Header("Path (world space, along the road)")]
        public Vector3 start = new Vector3(-7.6f, -0.3f, 40f);
        public Vector3 end = new Vector3(-7.6f, -0.3f, -6f);
        [Tooltip("Headlight direction: forward along the road and toward the windows.")]
        public Vector3 beamDirection = new Vector3(0.62f, 0.12f, -0.78f);

        [Header("Timing")]
        [Tooltip("Metres per second along the path.")]
        public float speed = 6f;
        [Tooltip("Random wait between passes (seconds), picked fresh each time.")]
        public float minPause = 2f;
        public float maxPause = 10f;
        [Tooltip("Ease the light in/out so it doesn't pop at the ends of the road.")]
        public float fadeDistance = 4f;

        [Header("Brightness")]
        [Tooltip("Full brightness mid-pass (it fades in/out near the ends of the path).")]
        public float peakIntensity = 40f;

        [Header("Quest cost")]
        [Tooltip("Realtime shadows from the chosen casters (walls, windows, characters, table). Turn off if the frame rate dips.")]
        public bool castShadows = true;

        float _t;            // time into the current phase
        bool _driving;
        float _wait;

        public float TravelSeconds => Vector3.Distance(start, end) / Mathf.Max(0.01f, speed);

        void Start()
        {
            if (spot == null) spot = GetComponentInChildren<Light>();
            if (spot == null) { enabled = false; return; }
            spot.shadows = castShadows ? LightShadows.Hard : LightShadows.None;
            BeginWait();     // first pass after a random delay too
        }

        void Update()
        {
            _t += Time.deltaTime;
            if (_driving)
            {
                float u = _t / TravelSeconds;
                if (u >= 1f) { BeginWait(); return; }
                Place(u);
            }
            else if (_t >= _wait)
            {
                _driving = true; _t = 0f;
                SetVisible(true);
                Place(0f);
            }
        }

        bool _blackout;

        /// <summary>
        /// Used by <see cref="LightsOut"/>: true hides the car and its headlight and pauses it where it is;
        /// false brings it back exactly as it was (mid-pass or waiting).
        /// </summary>
        public void SetBlackout(bool on)
        {
            if (on == _blackout) return;
            _blackout = on;
            enabled = !on;
            if (on)
            {
                if (spot) spot.enabled = false;
                if (car) car.SetActive(false);
                if (engine && Application.isPlaying) engine.Pause();
            }
            else if (_driving)
            {
                if (spot) spot.enabled = true;
                if (car) car.SetActive(true);
                if (engine && Application.isPlaying) engine.UnPause();
            }
        }

        /// <summary>Starts the next pass right away (if the car isn't already driving).</summary>
        public void DriveNow()
        {
            if (!_driving) _t = _wait;
        }

        void BeginWait()
        {
            _driving = false; _t = 0f;
            _wait = Random.Range(Mathf.Min(minPause, maxPause), Mathf.Max(minPause, maxPause));
            SetVisible(false);
        }

        void SetVisible(bool on)
        {
            if (spot) spot.enabled = on;
            if (car) car.SetActive(on);
            if (engine && Application.isPlaying)
            {
                if (on) { 
                    // Randomize engine pitch for each passing vehicle
                    engine.pitch = Random.Range(0.90f, 1.10f);
                    engine.time = Random.value * (engine.clip ? engine.clip.length : 0f); 
                    engine.Play(); 
                }
                else engine.Stop();
            }
        }

        /// <summary>Puts the car/light at fraction u (0..1) of its pass. Also used by the editor preview.</summary>
        public void Place(float u)
        {
            if (spot == null) spot = GetComponentInChildren<Light>();
            transform.position = Vector3.Lerp(start, end, Mathf.Clamp01(u));
            if (engine)   // fade the engine in/out at the ends of the road, like the headlight
            {
                float de = Vector3.Distance(start, end) * Mathf.Min(u, 1f - u);
                engine.volume = engineVolume * GameSettings.Volume(SoundKind.Effects) * Mathf.SmoothStep(0f, 1f, fadeDistance > 0 ? de / (fadeDistance * 1.5f) : 1f);
            }
            Vector3 travel = end - start;
            if (travel.sqrMagnitude > 1e-6f)
                transform.rotation = Quaternion.LookRotation(new Vector3(travel.x, 0f, travel.z).normalized, Vector3.up);
            if (spot == null) return;
            spot.transform.rotation = Quaternion.LookRotation(beamDirection.normalized, Vector3.up);
            float d = Vector3.Distance(start, end) * Mathf.Min(u, 1f - u);
            spot.intensity = peakIntensity * Mathf.SmoothStep(0f, 1f, fadeDistance > 0 ? d / fadeDistance : 1f);
        }
    }
}
