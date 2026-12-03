using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace VXR
{
    /// <summary>
    /// Lights-out event: the power cuts for a moment ("a blink"), the room goes black, and things can move or appear
    /// while nobody can see. Use it from code or from any UnityEvent (a record, a seat, a trigger):
    /// <code>
    /// yield return LightsOut.Instance.Blink(1.2f, () => monster.position = closer);   // move it in the dark
    /// LightsOut.Instance.BlinkNow();                                                   // UnityEvent-friendly
    /// LightsOut.Instance.GoDark(); ... LightsOut.Instance.LightsOn();                  // stay dark as long as you like
    /// yield return LightsOut.Instance.Stutter(0.6f);                                   // flicker hard, no blackout
    /// </code>
    /// While it's dark: every realtime light is off (flicker, the truck's headlight; not the ones in Keep On), the
    /// baked lighting is swapped for black (lightmaps, light probes, reflection probes), the flashlight is dead (its
    /// switch just clicks), the truck outside is gone, video screens are off and the tube hum stops.
    /// Everything comes back exactly as it was. Built by VXR > Story > Set Up Agent And Lights Out.
    /// </summary>
    public class LightsOut : MonoBehaviour
    {
        public static LightsOut Instance { get; private set; }
        /// <summary>True while the lights are out (any LightsOut in the scene).</summary>
        public static bool IsDark => Instance != null && Instance._dark;

        [Header("What goes dark")]
        [Tooltip("Switch off every enabled realtime/mixed light in the scene (except Keep On).")]
        public bool realtimeLights = true;
        [Tooltip("Lights that stay on through a blackout (e.g. the moonlight on the street).")]
        public Light[] keepOn;
        [Tooltip("Swap the baked lighting (lightmaps, light probes, reflection probes) for black.")]
        public bool bakedLighting = true;
        [Tooltip("The flashlight dies: its beam goes out and the switch only clicks until the lights come back.")]
        public bool flashlightDies = true;
        [Tooltip("The truck outside disappears (and pauses) so its headlights can't light the room.")]
        public bool stopCars = true;
        [Tooltip("Video screens (the desk computer) go black.")]
        public bool screensOff = true;
        [Tooltip("The fluorescent hum stops.")]
        public bool humsStop = true;
        [Tooltip("Extra renderers to hide while it's dark (glowing props, signs...).")]
        public Renderer[] hideInDark;
        [Tooltip("Darkens the whole view a little more while it's dark (also the windows and the sky outside). 0 = off.")]
        [Range(0, 1)] public float extraDarkness = 0.45f;
        [Tooltip("VXR/ScreenFade (set by the setup menu so it's included in builds).")]
        public Shader fadeShader;

        [Header("Blink")]
        [Tooltip("Seconds of darkness when no length is given.")]
        public float defaultDarkSeconds = 1.2f;
        [Tooltip("How many times the lights stutter before they go (and when they come back).")]
        public int stutters = 2;
        [Tooltip("Length of one stutter (seconds).")]
        public float stutterSeconds = 0.06f;

        [Header("Sound")]
        public AudioSource sfx;
        public AudioClip powerDown;
        public AudioClip powerUp;

        [Header("Events")]
        public UnityEvent onDark = new UnityEvent();
        public UnityEvent onLight = new UnityEvent();

        bool _dark;
        int _blinks;   // nested Blink calls: the lights only come back when the last one ends

        // saved state
        LightmapData[] _lightmaps, _darkLightmaps;
        LightProbes _probes, _darkProbes;
        float _reflectionIntensity;
        readonly List<Light> _lightsOff = new List<Light>();
        readonly List<(ReflectionProbe probe, float intensity)> _reflectionProbes = new List<(ReflectionProbe, float)>();
        readonly List<Renderer> _hidden = new List<Renderer>();
        readonly List<Flashlight> _flashlights = new List<Flashlight>();
        readonly List<PassingLightLoop> _cars = new List<PassingLightLoop>();
        readonly List<LightHum> _hums = new List<LightHum>();
        Transform _veil;
        Material _veilMat;

        void Awake()
        {
            if (Instance != null && Instance != this) Debug.LogWarning("[LightsOut] more than one in the scene; using the last one", this);
            Instance = this;
        }

        void OnDestroy()
        {
            if (_dark) Apply(false);
            if (_darkProbes != null) Kill(_darkProbes);
            if (_veil != null) Kill(_veil.gameObject);
            if (Instance == this) Instance = null;
        }

        static void Kill(UnityEngine.Object o) { if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }

        // ------------------------------------------------------------------ API

        /// <summary>
        /// The lights stutter and go out for <paramref name="darkSeconds"/> (default: Default Dark Seconds), then come
        /// back. <paramref name="whileDark"/> runs the moment it's black: move or spawn things there.
        /// </summary>
        public IEnumerator Blink(float darkSeconds = -1f, Action whileDark = null)
        {
            if (darkSeconds < 0) darkSeconds = defaultDarkSeconds;
            _blinks++;
            try
            {
                if (!_dark) yield return StutterThen(true);
                whileDark?.Invoke();
                if (darkSeconds > 0) yield return new WaitForSeconds(darkSeconds);
            }
            finally { _blinks--; }
            if (_blinks == 0 && _dark) yield return StutterThen(false);
        }

        /// <summary>One blink of the default length (for UnityEvents: records, seats, triggers...).</summary>
        public void BlinkNow() => StartCoroutine(Blink());

        /// <summary>Blink for a given number of seconds (for UnityEvents).</summary>
        public void BlinkFor(float seconds) => StartCoroutine(Blink(seconds));

        /// <summary>Lights out until <see cref="LightsOn"/> (with the stutter and sound).</summary>
        public void GoDark() { if (!_dark) StartCoroutine(StutterThen(true)); }

        /// <summary>Lights back on (with the stutter and sound).</summary>
        public void LightsOn() { if (_dark) StartCoroutine(StutterThen(false)); }

        /// <summary>Instant, silent switch (no stutter): true = dark.</summary>
        public void SetDark(bool dark) { if (dark != _dark) { Apply(dark); (dark ? onDark : onLight).Invoke(); } }

        /// <summary>The lights flicker hard for a while but don't stay out.</summary>
        public IEnumerator Stutter(float seconds)
        {
            if (_dark) yield break;
            for (float t = 0; t < seconds; )
            {
                float off = UnityEngine.Random.Range(0.03f, 0.12f), on = UnityEngine.Random.Range(0.04f, 0.2f);
                Apply(true); yield return new WaitForSeconds(off);
                Apply(false); yield return new WaitForSeconds(on);
                t += off + on;
            }
        }

        IEnumerator StutterThen(bool dark)
        {
            if (dark && sfx != null && powerDown != null) sfx.PlayOneShot(powerDown);
            if (!dark && sfx != null && powerUp != null) sfx.PlayOneShot(powerUp);
            // flicker: dark-light-dark... ending in the new state
            for (int i = 0; i < stutters; i++)
            {
                Apply(dark); yield return new WaitForSeconds(stutterSeconds * UnityEngine.Random.Range(0.6f, 1.4f));
                Apply(!dark); yield return new WaitForSeconds(stutterSeconds * UnityEngine.Random.Range(0.8f, 2f));
            }
            Apply(dark);
            (dark ? onDark : onLight).Invoke();
        }

        // ------------------------------------------------------------------ the switch

        void Apply(bool dark)
        {
            if (dark == _dark) return;
            _dark = dark;
            if (dark) Off(); else On();
        }

        void Off()
        {
            if (realtimeLights)
            {
                _lightsOff.Clear();
                foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                {
                    bool baked = l.bakingOutput.isBaked && l.bakingOutput.lightmapBakeType == LightmapBakeType.Baked;   // lives in the lightmaps
                    if (!l.enabled || baked || Array.IndexOf(keepOn ?? Array.Empty<Light>(), l) >= 0) continue;
                    l.enabled = false;
                    _lightsOff.Add(l);
                }
            }
            if (bakedLighting) BakedOff();
            if (flashlightDies)
            {
                _flashlights.Clear();
                foreach (var f in FindObjectsByType<Flashlight>(FindObjectsSortMode.None))
                {
                    _flashlights.Add(f);
                    f.powerCut = true;
                    f.Refresh();
                }
            }
            if (stopCars)
            {
                _cars.Clear();
                foreach (var c in FindObjectsByType<PassingLightLoop>(FindObjectsSortMode.None)) { c.SetBlackout(true); _cars.Add(c); }
            }
            if (humsStop)
            {
                _hums.Clear();
                foreach (var h in FindObjectsByType<LightHum>(FindObjectsSortMode.None)) { h.powerCut = true; _hums.Add(h); }
            }
            _hidden.Clear();
            if (screensOff)
                foreach (var s in FindObjectsByType<VideoScreen>(FindObjectsSortMode.None))
                    if (s.screen != null && s.screen.enabled) { s.screen.enabled = false; _hidden.Add(s.screen); }
            if (hideInDark != null)
                foreach (var r in hideInDark)
                    if (r != null && r.enabled) { r.enabled = false; _hidden.Add(r); }
            Veil(extraDarkness);
        }

        void On()
        {
            foreach (var l in _lightsOff) if (l != null) l.enabled = true;
            _lightsOff.Clear();
            if (bakedLighting) BakedOn();
            foreach (var f in _flashlights)
                if (f != null) { f.powerCut = false; f.Refresh(); }   // back to wherever its switch is now
            _flashlights.Clear();
            foreach (var c in _cars) if (c != null) c.SetBlackout(false);
            _cars.Clear();
            foreach (var h in _hums) if (h != null) h.powerCut = false;
            _hums.Clear();
            foreach (var r in _hidden) if (r != null) r.enabled = true;
            _hidden.Clear();
            Veil(0f);
        }

        void BakedOff()
        {
            _lightmaps = LightmapSettings.lightmaps;
            if (_lightmaps != null && _lightmaps.Length > 0)
            {
                if (_darkLightmaps == null || _darkLightmaps.Length != _lightmaps.Length)
                {
                    _darkLightmaps = new LightmapData[_lightmaps.Length];
                    for (int i = 0; i < _lightmaps.Length; i++)
                        _darkLightmaps[i] = new LightmapData
                        {
                            lightmapColor = Texture2D.blackTexture,
                            lightmapDir = _lightmaps[i].lightmapDir,
                            shadowMask = _lightmaps[i].shadowMask,
                        };
                }
                LightmapSettings.lightmaps = _darkLightmaps;
            }
            _probes = LightmapSettings.lightProbes;
            if (_probes != null && _probes.count > 0)
            {
                if (_darkProbes == null)
                {
                    _darkProbes = Instantiate(_probes);   // a copy: the scene's own probe data is never touched
                    _darkProbes.bakedProbes = new UnityEngine.Rendering.SphericalHarmonicsL2[_probes.count];
                }
                LightmapSettings.lightProbes = _darkProbes;
            }
            _reflectionProbes.Clear();
            foreach (var p in FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None))
            {
                _reflectionProbes.Add((p, p.intensity));
                p.intensity = 0f;
            }
            _reflectionIntensity = RenderSettings.reflectionIntensity;
            RenderSettings.reflectionIntensity = 0f;
        }

        void BakedOn()
        {
            if (_lightmaps != null) LightmapSettings.lightmaps = _lightmaps;
            if (_probes != null) LightmapSettings.lightProbes = _probes;
            foreach (var (p, i) in _reflectionProbes) if (p != null) p.intensity = i;
            _reflectionProbes.Clear();
            RenderSettings.reflectionIntensity = _reflectionIntensity;
        }

        // a black quad just in front of the eyes (under the story's own fader)
        void Veil(float alpha)
        {
            if (alpha <= 0.001f) { if (_veil != null) _veil.gameObject.SetActive(false); return; }
            var cam = Camera.main;
            if (cam == null) return;
            if (_veil == null || _veil.parent != cam.transform)
            {
                if (_veil != null) Kill(_veil.gameObject);
                var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
                go.name = "Lights Out Veil";
                go.hideFlags = HideFlags.DontSave;
                Kill(go.GetComponent<Collider>());
                _veil = go.transform;
                _veil.SetParent(cam.transform, false);
                _veil.localPosition = new Vector3(0, 0, cam.nearClipPlane + 0.03f);   // the story fader sits at +0.02, in front
                _veil.localScale = Vector3.one * 2f;
                var shader = fadeShader != null ? fadeShader : Shader.Find("VXR/ScreenFade");
                _veilMat = new Material(shader);
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = _veilMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            _veilMat.SetColor("_Color", new Color(0, 0, 0, alpha));
            _veil.gameObject.SetActive(true);
        }
    }
}
