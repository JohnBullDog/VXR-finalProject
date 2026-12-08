using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

namespace VXR
{
    // Ensure that the GameObject has an AudioSource component.
    [RequireComponent(typeof(AudioSource))]
    public class AmbientDucking : MonoBehaviour
    {
        // ================================
        // 1. Audio Ducking Configuration
        // ================================

        // Background volume during dialogue (15%).
        private const float DuckVolume = 0.15f;

        // Speed of volume reduction and restoration.
        private const float FadeSpeed = 3f;

        // Current audio gain.
        // 1.0 = original volume.
        // 0.15 = reduced background volume.
        // Volatile allows access from the audio processing thread.
        private volatile float gain = 1f;

        // Stores existing SoundVolume components
        // to identify dialogue sources.
        private static readonly List<SoundVolume> voices
            = new List<SoundVolume>();


        // ================================
        // 2. Initialize Audio Ducking
        // ================================

        // Automatically executes after the initial scene loads.
        [RuntimeInitializeOnLoadMethod(
            RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Initialize()
        {
            // Remove any previous registration to avoid duplicates.
            SceneManager.sceneLoaded -= Setup;

            // Register Setup to execute whenever a scene loads.
            SceneManager.sceneLoaded += Setup;

            // Configure audio ducking for the current scene.
            Setup(SceneManager.GetActiveScene(),
                LoadSceneMode.Single);
        }


        // ================================
        // 3. Identify Audio Sources
        // ================================

        private static void Setup(Scene scene, LoadSceneMode mode)
        {
            // Only apply audio ducking to the Hallway scene.
            // Other scenes remain unaffected.
            if (scene.name != "Hallway") return;

            // Clear previously stored audio components.
            voices.Clear();

            // Find and store all active SoundVolume components.
            // These components already manage the game's
            // Effects, Voices and Music volume settings.
            voices.AddRange(FindObjectsByType<SoundVolume>(
                FindObjectsSortMode.None));

            // Locate the parent GameObject containing
            // the environmental background sounds.
            GameObject ambient = GameObject.Find("Scene Audio");

            // Check whether the background audio object exists.
            if (ambient != null)
            {
                // Find all AudioSources under Scene Audio,
                // including sources on inactive child objects.
                foreach (AudioSource source in
                    ambient.GetComponentsInChildren<AudioSource>(true))
                {
                    // Enable ducking for each background source.
                    // Includes rain, city ambience and light hum.
                    AddDucking(source);
                }
            }

            // Find all active passing vehicle components.
            foreach (PassingLightLoop vehicle in
                FindObjectsByType<PassingLightLoop>(
                    FindObjectsSortMode.None))
            {
                // Enable ducking for the vehicle's engine audio.
                // Vehicle movement and lighting remain unchanged.
                //AddDucking(vehicle.engine);
            }
        }


        // ================================
        // 4. Attach Ducking Component
        // ================================

        private static void AddDucking(AudioSource source)
        {
            // Ensure that the audio source exists.
            // Also check that ducking has not already been added.
            if (source != null &&
                source.GetComponent<AmbientDucking>() == null)
            {
                // Attach this component during runtime.
                // No permanent scene modification is required.
                source.gameObject.AddComponent<AmbientDucking>();
            }
        }


        // ================================
        // 5. Detect Dialogue Playback
        // ================================

        // Update executes once per frame.
        private void Update()
        {
            // Assume no dialogue is currently playing.
            bool dialoguePlaying = false;

            // Check the previously collected audio components.
            foreach (SoundVolume voice in voices)
            {
                // Skip missing components and audio sources
                // that are not categorized as Voices.
                if (voice == null ||
                    voice.kind != SoundKind.Voices)
                    continue;

                // Retrieve the associated AudioSource.
                AudioSource source =
                    voice.GetComponent<AudioSource>();

                // Check whether this voice source is playing.
                if (source != null && source.isPlaying)
                {
                    // Dialogue is currently active.
                    dialoguePlaying = true;

                    // Stop searching because one active
                    // dialogue source is sufficient.
                    break;
                }
            }

            // ================================
            // 6. Adjust Background Volume
            // ================================

            // During dialogue, target 15% background volume.
            // Otherwise, target the original volume.
            float target = dialoguePlaying ? DuckVolume : 1f;

            // Gradually move the current gain toward the target.
            // This prevents abrupt volume changes.
            // Unscaled time makes the transition independent
            // of the game's timeScale setting.
            gain = Mathf.MoveTowards(
                gain,
                target,
                Time.unscaledDeltaTime * FadeSpeed);
        }


        // ================================
        // 7. Apply Audio Ducking
        // ================================

        // Unity calls this method when processing audio samples.
        private void OnAudioFilterRead(float[] data, int channels)
        {
            // Read the current gain once for this audio buffer.
            float currentGain = gain;

            // Iterate through every audio sample.
            for (int i = 0; i < data.Length; i++)
            {
                // Multiply the sample by the current gain.
                // This reduces the background sound without
                // changing its original AudioSource volume
                // or the player's volume slider settings.
                data[i] *= currentGain;
            }
        }
    }
}