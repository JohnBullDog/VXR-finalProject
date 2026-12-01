using UnityEngine;

namespace VXR
{
    /// <summary>
    /// Fluorescent hum for an overhead light. With a <see cref="source"/> light, the hum follows its brightness
    /// (so a flickering tube buzzes and cuts out with it) and a crackle plays when the tube catches or drops out.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class LightHum : MonoBehaviour
    {
        [Tooltip("The light this hum belongs to. Empty = a steady hum.")]
        public Light source;
        [Tooltip("Hum volume when the light is at this intensity or brighter. 0 = use the light's intensity at start.")]
        public float fullIntensity;
        [Tooltip("Volume when the light is at full brightness.")]
        [Range(0, 1)] public float volume = 0.25f;
        [Tooltip("Volume that stays while the tube is dark (the ballast still buzzes a little).")]
        [Range(0, 1)] public float darkVolume = 0.04f;

        [Header("Crackle when the tube catches / drops out")]
        public AudioClip tick;
        [Tooltip("Brightness jump (fraction of full) that counts as the tube catching or dropping.")]
        public float tickThreshold = 0.35f;
        public float tickCooldown = 0.12f;
        [Range(0, 1)] public float tickVolume = 0.35f;

        AudioSource _audio;
        float _last;
        float _cooldown;

        void Awake()
        {
            _audio = GetComponent<AudioSource>();
            _audio.loop = true;
            if (_audio.clip != null) _audio.time = Random.value * _audio.clip.length;   // tubes don't hum in phase
            if (source != null && fullIntensity <= 0) fullIntensity = Mathf.Max(0.001f, source.intensity);
        }

        void OnEnable()
        {
            if (_audio != null && _audio.clip != null && !_audio.isPlaying) _audio.Play();
        }

        void Update()
        {
            if (source == null) { _audio.volume = volume; return; }
            float k = source.enabled && source.gameObject.activeInHierarchy ? Mathf.Clamp01(source.intensity / fullIntensity) : 0f;
            _audio.volume = Mathf.Lerp(darkVolume, volume, k);
            _audio.pitch = 0.97f + 0.03f * k;

            _cooldown -= Time.deltaTime;
            if (tick != null && _cooldown <= 0 && Mathf.Abs(k - _last) >= tickThreshold)
            {
                _audio.PlayOneShot(tick, tickVolume * Random.Range(0.7f, 1f));
                _cooldown = tickCooldown;
            }
            _last = k;
        }
    }
}
