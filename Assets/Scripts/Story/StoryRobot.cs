using System.Collections;
using System.Linq;
using UnityEngine;

namespace VXR.Story
{
    /// <summary>
    /// The robot across from the player: plays recordings through its speaker and triggers its animations.
    ///
    /// For the real model: put this component on it, drag its Animator into <see cref="animator"/>, and make the
    /// Animator Controller use the trigger names below (or type the names your controller uses). Story steps can also
    /// name their own triggers. While there's no Animator, the dummy uses simple placeholder motion
    /// (a bob while talking, a lunge at the player for the jumpscare).
    /// </summary>
    public class StoryRobot : MonoBehaviour
    {
        [Tooltip("The robot's speaker / mouth. Recordings play from here.")]
        public AudioSource voice;
        [Tooltip("The robot's Animator (leave empty while using the dummy).")]
        public Animator animator;

        [Header("Animator triggers (default names)")]
        public string talkTrigger = "Talk";
        [Tooltip("Fired when a recording ends, to go back to idle.")]
        public string idleTrigger = "Idle";
        public string jumpscareTrigger = "Jumpscare";

        [Header("Placeholder motion (only used when there's no Animator)")]
        public bool placeholderMotion = true;
        [Tooltip("What the robot lunges at. Empty = the player's camera.")]
        public Transform jumpscareTarget;
        [Tooltip("How far in front of the player's face the lunge stops (metres).")]
        public float jumpscareStopDistance = 0.45f;
        [Tooltip("Seconds a recording counts as when it has no audio clip yet (so the story can be tested without audio).")]
        public float silentRecordingSeconds = 3f;

        Vector3 _homePos;
        Quaternion _homeRot;
        bool UseDummy => placeholderMotion && animator == null;

        void Awake()
        {
            _homePos = transform.position;
            _homeRot = transform.rotation;
            if (voice == null) voice = GetComponentInChildren<AudioSource>();
        }

        /// <summary>Plays a recording with a talk animation; the coroutine ends when the recording is over.</summary>
        public IEnumerator Speak(AudioClip clip, string trigger)
        {
            Fire(string.IsNullOrEmpty(trigger) ? talkTrigger : trigger);
            float length = clip != null ? clip.length : silentRecordingSeconds;
            if (clip != null && voice != null) { voice.clip = clip; voice.Play(); }
            else if (clip == null) Debug.LogWarning($"[Story] {name}: no recording set, waiting {silentRecordingSeconds:0.#} s instead.", this);

            for (float t = 0; t < length; t += Time.deltaTime)
            {
                if (UseDummy)
                {
                    float bob = Mathf.Abs(Mathf.Sin(t * 9f)) * 0.012f;
                    transform.SetPositionAndRotation(_homePos + Vector3.up * bob,
                        _homeRot * Quaternion.Euler(Mathf.Sin(t * 2.3f) * 3f, Mathf.Sin(t * 1.7f) * 5f, 0f));
                }
                yield return null;
            }
            if (UseDummy) transform.SetPositionAndRotation(_homePos, _homeRot);
            Fire(idleTrigger);
        }

        /// <summary>Jumpscare: sound + lunge (or the Animator trigger). The coroutine ends when the lunge has landed.</summary>
        public IEnumerator Jumpscare(AudioClip sound, string trigger)
        {
            if (voice != null) voice.Stop();
            if (sound != null)
            {
                if (voice != null) voice.PlayOneShot(sound, 1f);
                else AudioSource.PlayClipAtPoint(sound, transform.position, 1f);
            }
            Fire(string.IsNullOrEmpty(trigger) ? jumpscareTrigger : trigger);
            if (!UseDummy) yield break;

            var target = jumpscareTarget != null ? jumpscareTarget : (Camera.main != null ? Camera.main.transform : null);
            if (target == null) yield break;
            Vector3 from = transform.position;
            Quaternion fromRot = transform.rotation;
            Vector3 to = target.position + target.forward * jumpscareStopDistance - Vector3.up * 0.25f;
            Quaternion toRot = Quaternion.LookRotation(target.position - to, Vector3.up);
            const float lunge = 0.14f;
            for (float t = 0; t < lunge; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, t / lunge);
                transform.SetPositionAndRotation(Vector3.Lerp(from, to, k), Quaternion.Slerp(fromRot, toRot, k));
                yield return null;
            }
            transform.SetPositionAndRotation(to, toRot);
        }

        /// <summary>Back to where it started (after a jumpscare lunge, for Continue).</summary>
        public void ResetPose()
        {
            if (voice != null) voice.Stop();
            transform.SetPositionAndRotation(_homePos, _homeRot);
            Fire(idleTrigger);
        }

        void Fire(string trigger)
        {
            if (animator == null || string.IsNullOrEmpty(trigger)) return;
            if (animator.parameters.Any(p => p.name == trigger && p.type == AnimatorControllerParameterType.Trigger))
                animator.SetTrigger(trigger);
            else
                Debug.LogWarning($"[Story] {name}: the Animator has no trigger called \"{trigger}\".", this);
        }
    }
}
