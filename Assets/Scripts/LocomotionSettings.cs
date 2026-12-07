using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;
using UnityEngine.XR.Interaction.Toolkit.Samples.StarterAssets;

namespace VXR
{
    /// <summary>
    /// Applies the movement options (<see cref="GameSettings.SmoothMotion"/>, <see cref="GameSettings.ComfortVignette"/>)
    /// to the XR rig in every scene: when a scene loads and whenever a setting changes (the pause menu, the cell TV).
    /// Needs no object in the scene.
    /// - Smooth motion: each controller's <see cref="ControllerInputActionManager.smoothMotionEnabled"/> (the left stick
    ///   walks instead of teleporting; turning stays as the rig has it).
    /// - Comfort vignette: the rig's <see cref="TunnelingVignetteController"/> (the starter assets' TunnelingVignette).
    /// </summary>
    public static class LocomotionSettings
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            GameSettings.Changed -= Apply;
            GameSettings.Changed += Apply;
            Apply();
        }

        static void OnSceneLoaded(Scene s, LoadSceneMode m) => Apply();

        public static void Apply()
        {
            bool smooth = GameSettings.SmoothMotion;
            foreach (var c in Object.FindObjectsByType<ControllerInputActionManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                c.smoothMotionEnabled = smooth;

            bool vignette = GameSettings.ComfortVignette;
            foreach (var v in Object.FindObjectsByType<TunnelingVignetteController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (v.gameObject.activeSelf != vignette) v.gameObject.SetActive(vignette);
        }
    }
}
