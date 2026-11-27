using System;
using UnityEngine;

namespace VXR
{
    /// <summary>
    /// Plays back a light-energy curve exported from Blender (flicker_*.json) on a loop.
    /// The brightest frame maps to <see cref="peakIntensity"/>.
    /// </summary>
    [RequireComponent(typeof(Light))]
    public class FlickerLight : MonoBehaviour
    {
        [Serializable]
        class FlickerData
        {
            public string light;
            public float fps = 30f;
            public int[] frames;
            public float[] energy_w;
        }

        public TextAsset curveJson;
        public float peakIntensity = 2f;
        [Tooltip("Random start offset so several flicker lights don't pulse in sync.")]
        public bool randomStart;

        [Header("Runtime controls (used by record effects)")]
        public float speedMultiplier = 1f;
        public float peakMultiplier = 1f;
        [Tooltip("Hold the light fully on instead of flickering.")]
        public bool holdOn;

        Light _light;
        float[] _values;
        float _fps = 30f;
        float _time;

        void Awake()
        {
            _light = GetComponent<Light>();
            if (curveJson == null) { enabled = false; return; }
            var data = JsonUtility.FromJson<FlickerData>(curveJson.text);
            _values = data.energy_w;
            _fps = data.fps > 0 ? data.fps : 30f;
            float max = 0f;
            foreach (var v in _values) max = Mathf.Max(max, v);
            if (max > 0f)
                for (int i = 0; i < _values.Length; i++) _values[i] /= max;
            if (randomStart) _time = UnityEngine.Random.value * _values.Length / _fps;
        }

        void Update()
        {
            if (_values == null || _values.Length == 0) return;
            if (holdOn) { _light.intensity = peakIntensity * peakMultiplier; return; }
            _time += Time.deltaTime * speedMultiplier;
            float f = (_time * _fps) % _values.Length;
            int i0 = (int)f;
            int i1 = (i0 + 1) % _values.Length;
            _light.intensity = peakIntensity * peakMultiplier * Mathf.Lerp(_values[i0], _values[i1], f - i0);
        }
    }
}
