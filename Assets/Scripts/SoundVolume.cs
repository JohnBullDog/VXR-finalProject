using UnityEngine;

namespace VXR
{
    /// <summary>The three volume sliders of the Settings Menu.</summary>
    public enum SoundKind { Effects, Voices, Music }

    /// <summary>
    /// Puts an AudioSource under one of the Settings Menu's volume sliders: its volume becomes
    /// (the volume set here) x (the slider). Set the volume on this component, not on the AudioSource.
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
            if (_src != null) _src.volume = volume * GameSettings.Volume(kind);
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
            if (clip != null) AudioSource.PlayClipAtPoint(clip, position, volume * GameSettings.Volume(kind));
        }
    }
}
