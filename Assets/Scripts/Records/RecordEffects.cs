using UnityEngine;

namespace VXR
{
    /// <summary>
    /// Example effects the records trigger. Each pair is wired to a record's On Play / On Stop events;
    /// add your own methods here (or hook any other component's methods up in the Inspector).
    /// </summary>
    public class RecordEffects : MonoBehaviour
    {
        public FlickerLight flicker;
        public PassingLightLoop car;
        public Light moon;

        [Header("Flicker Surge")]
        public float surgeSpeed = 2.5f;
        public float surgeBrightness = 1.8f;

        [Header("Blood Moon")]
        public Color bloodMoonColor = new Color(0.9f, 0.12f, 0.08f);
        public float bloodMoonIntensity = 0.6f;
        public Color bloodSkyTint = new Color(0.78f, 0.28f, 0.25f, 0.5f);

        bool _init;
        Color _moonColor; float _moonIntensity;
        Material _skyInstance;

        void Awake() => Init();

        void Init()
        {
            if (_init) return;
            _init = true;
            if (flicker == null) flicker = FindFirstObjectByType<FlickerLight>();
            if (car == null) car = FindFirstObjectByType<PassingLightLoop>();
            if (moon == null) { var g = GameObject.Find("Moonlight (street only)"); if (g) moon = g.GetComponent<Light>(); }
            if (moon != null) { _moonColor = moon.color; _moonIntensity = moon.intensity; }
        }

        // ---- Flicker Surge: the flicker light goes faster and harsher
        public void FlickerSurgeStart() { Init(); if (flicker) { flicker.speedMultiplier = surgeSpeed; flicker.peakMultiplier = surgeBrightness; } }
        public void FlickerSurgeStop() { Init(); if (flicker) { flicker.speedMultiplier = 1f; flicker.peakMultiplier = 1f; } }

        // ---- Call the Car: the truck drives past right away
        public void CallCar() { Init(); if (car) car.DriveNow(); }

        // ---- Lights Out: the power blinks out (see LightsOut). Start = out until Stop; Blink = one short blink.
        public void LightsOutStart() { if (LightsOut.Instance) LightsOut.Instance.GoDark(); }
        public void LightsOutStop() { if (LightsOut.Instance) LightsOut.Instance.LightsOn(); }
        public void LightsOutBlink() { if (LightsOut.Instance) LightsOut.Instance.BlinkNow(); }

        // ---- The Reveal: the flicker light holds on, so the character's silhouette stays visible
        public void RevealStart() { Init(); if (flicker) flicker.holdOn = true; }
        public void RevealStop() { Init(); if (flicker) flicker.holdOn = false; }

        // ---- Blood Moon: moonlight and sky turn red
        public void BloodMoonStart()
        {
            Init();
            if (moon) { moon.color = bloodMoonColor; moon.intensity = bloodMoonIntensity; }
            SetSkyTint(bloodSkyTint);
        }

        public void BloodMoonStop()
        {
            Init();
            if (moon) { moon.color = _moonColor; moon.intensity = _moonIntensity; }
            SetSkyTint(new Color(0.5f, 0.5f, 0.5f, 0.5f));
        }

        void SetSkyTint(Color c)
        {
            var sky = RenderSettings.skybox;
            if (sky == null || !sky.HasProperty("_Tint")) return;
            if (_skyInstance == null) { _skyInstance = new Material(sky); RenderSettings.skybox = _skyInstance; }   // don't edit the asset
            _skyInstance.SetColor("_Tint", c);
        }
    }
}
