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

        const string SmoothKey = "vxr.settings.smoothMotion";
        const string VignetteKey = "vxr.settings.comfortVignette";

        /// <summary>
        /// Off (default): the thumbstick teleports (push forward, aim, release) and snap-turns.
        /// On: the left thumbstick walks smoothly. Applied to the rig by <see cref="LocomotionSettings"/>.
        /// </summary>
        public static bool SmoothMotion
        {
            get => PlayerPrefs.GetInt(SmoothKey, 0) == 1;
            set
            {
                if (value == SmoothMotion) return;
                PlayerPrefs.SetInt(SmoothKey, value ? 1 : 0);
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }

        /// <summary>The comfort vignette narrows the view while moving (it helps with motion sickness). On by default.</summary>
        public static bool ComfortVignette
        {
            get => PlayerPrefs.GetInt(VignetteKey, 1) == 1;
            set
            {
                if (value == ComfortVignette) return;
                PlayerPrefs.SetInt(VignetteKey, value ? 1 : 0);
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }

        const string AvoidGunsKey = "vxr.settings.avoidGuns";

        /// <summary>
        /// Content option for players who find guns distressing, asked in the cell briefing. On: the agent never shows
        /// or fires his pistol, and the Silenced ending fades from his walk-up to the execution order in the cell
        /// instead of the shot. Off by default.
        /// </summary>
        public static bool AvoidGuns
        {
            get => PlayerPrefs.GetInt(AvoidGunsKey, 0) == 1;
            set
            {
                if (value == AvoidGuns) return;
                PlayerPrefs.SetInt(AvoidGunsKey, value ? 1 : 0);
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }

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
