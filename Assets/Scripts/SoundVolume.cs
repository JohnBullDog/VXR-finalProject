using UnityEngine;

namespace VXR
{
    /// <summary>The three volume sliders of the Settings Menu.</summary>
    public enum SoundKind { Effects, Voices, Music }

    /// <summary>
    /// Puts an AudioSource under one of the Settings Menu's volume sliders: its volume becomes
    /// (the volume set here) x (the slider's gain, 0..2, 1 at the middle). Past what AudioSource.volume can do (1),
    /// a <see cref="VolumeBoost"/> on the same object amplifies the rest. Set the volume on this component, not on the AudioSource.
    /// A script that drives an AudioSource's volume itself multiplies by <see cref="GameSettings.Volume"/> instead.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class SoundVolume : MonoBehaviour
    {
        public SoundKind kind = SoundKind.Effects;
        [Range(0f, 1f)] public float volume = 1f;

        AudioSource _src;

        void Awake() { _src = GetComponent<AudioSource>(); Apply(); }
        void OnEnable() { GameSettings.Changed += Apply; Apply(); }
        void OnDisable() { GameSettings.Changed -= Apply; }

        /// <summary>Switches the kind at runtime (e.g. a speaker that plays both voices and music).</summary>
        public void SetKind(SoundKind k) { kind = k; Apply(); }

        public void Apply()
        {
            if (_src == null) _src = GetComponent<AudioSource>();
            // Increase dialogue volume by 50%.
            float voiceBoost = kind == SoundKind.Voices ? 2.0f : 1f;

            if (_src != null) VolumeBoost.Set(_src, volume * GameSettings.Volume(kind)* voiceBoost);
        }

        /// <summary>Sets the kind of <paramref name="src"/>'s sounds, if it has a Sound Volume.</summary>
        public static void SetKind(AudioSource src, SoundKind k)
        {
            var sv = src != null ? src.GetComponent<SoundVolume>() : null;
            if (sv != null) sv.SetKind(k);
        }

        /// <summary>AudioSource.PlayClipAtPoint that follows the volume slider of <paramref name="kind"/>.</summary>
        public static void PlayAt(AudioClip clip, Vector3 position, float volume = 1f, SoundKind kind = SoundKind.Effects)
        {
            if (clip == null) return;
            // like AudioSource.PlayClipAtPoint, but able to go above full volume when the slider is turned up
            var go = new GameObject("One shot audio");
            go.transform.position = position;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip; src.spatialBlend = 1f;
            // Increase standalone dialogue volume by 50%
            float voiceBoost = kind == SoundKind.Voices ? 1.5f : 1f;
            VolumeBoost.Set(src, volume * GameSettings.Volume(kind)* voiceBoost);
            src.Play();
            Object.Destroy(go, clip.length * (Time.timeScale < 0.01f ? 0.01f : Time.timeScale));
        }
    }

    /// <summary>
    /// Turns an AudioSource up past full volume (AudioSource.volume stops at 1): multiplies its samples by the rest of the
    /// gain, with a soft limit so loud peaks round off instead of crackling. Added and enabled only while needed, so a
    /// source at or below normal volume costs nothing.
    /// </summary>
    [DisallowMultipleComponent]
    public class VolumeBoost : MonoBehaviour
    {
        volatile float _gain = 1f;

        /// <summary>Sets <paramref name="src"/> to <paramref name="volume"/> (may be above 1).</summary>
        public static void Set(AudioSource src, float volume)
        {
            volume = Mathf.Max(0f, volume);
            src.volume = Mathf.Min(1f, volume);
            var b = src.GetComponent<VolumeBoost>();
            if (volume <= 1.001f) { if (b != null) b.enabled = false; return; }
            if (b == null) b = src.gameObject.AddComponent<VolumeBoost>();
            b._gain = volume;
            b.enabled = true;
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            float g = _gain;
            for (int i = 0; i < data.Length; i++)
            {
                float x = data[i] * g;
                float a = x < 0f ? -x : x;
                if (a > 0.8f)   // soft knee: 0.8 .. 1 instead of a hard clip
                {
                    float over = a - 0.8f;
                    a = 0.8f + 0.2f * over / (over + 0.2f);
                    x = x < 0f ? -a : a;
                }
                data[i] = x;
            }
        }
    }
}
