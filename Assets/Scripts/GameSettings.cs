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

        /// <summary>Volume (0..1) of one kind of sound. Saved; every <see cref="SoundVolume"/> source follows it.</summary>
        public static float Volume(SoundKind kind) => PlayerPrefs.GetFloat("vxr.settings.volume." + kind, 1f);

        public static void SetVolume(SoundKind kind, float value)
        {
            value = Mathf.Clamp01(value);
            if (Mathf.Approximately(value, Volume(kind))) return;
            PlayerPrefs.SetFloat("vxr.settings.volume." + kind, value);
            PlayerPrefs.Save();
            Changed?.Invoke();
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
