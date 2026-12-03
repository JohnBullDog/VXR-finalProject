using System;
using UnityEngine;

namespace VXR
{
    /// <summary>
    /// Player options, saved between sessions (PlayerPrefs). Changed from the in-game Settings Menu.
    /// </summary>
    public static class GameSettings
    {
        const string FirefliesKey = "vxr.settings.fireflyHints";

        /// <summary>Most a volume slider can turn a sound up: x2 (+6 dB) at the right end.</summary>
        public const float MaxGain = 2f;

        /// <summary>
        /// Volume slider position (0..1) of one kind of sound. Saved. The middle (0.5, the default) plays sounds at the
        /// level they were mixed at; left turns them down to silence, right turns them up to <see cref="MaxGain"/>.
        /// </summary>
        public static float Level(SoundKind kind) => PlayerPrefs.GetFloat("vxr.settings.level." + kind, 0.5f);

        public static void SetLevel(SoundKind kind, float value)
        {
            value = Mathf.Clamp01(value);
            if (Mathf.Approximately(value, Level(kind))) return;
            PlayerPrefs.SetFloat("vxr.settings.level." + kind, value);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        /// <summary>
        /// Gain (0..<see cref="MaxGain"/>) for one kind of sound from its slider: 1 at the middle. Every
        /// <see cref="SoundVolume"/> source follows it (above 1 it boosts the sound past what AudioSource.volume allows).
        /// </summary>
        public static float Volume(SoundKind kind)
        {
            float l = Level(kind);
            return l <= 0.5f ? l * 2f : Mathf.Lerp(1f, MaxGain, (l - 0.5f) * 2f);
        }

        /// <summary>Fires whenever a setting changes.</summary>
        public static event Action Changed;

        /// <summary>Fireflies gather around the next record when the player is stuck. Off by default.</summary>
        public static bool FireflyHints
        {
            get => PlayerPrefs.GetInt(FirefliesKey, 0) == 1;
            set
            {
                if (value == FireflyHints) return;
                PlayerPrefs.SetInt(FirefliesKey, value ? 1 : 0);
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }
    }
}
