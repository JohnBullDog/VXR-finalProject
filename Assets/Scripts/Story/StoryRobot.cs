using System.Collections;
using System.Collections.Generic;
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

        [Header("Animated model jumpscare (used when there's an Animator)")]
        [Tooltip("Snap the model in front of the player before its jumpscare animation plays.")]
        public bool lungeWithAnimator = true;
        [Tooltip("How far in front of the player the model's feet land (metres). About an arm's reach for a grab.")]
        public float animatedStopDistance = 0.85f;
        [Tooltip("Seconds the jumpscare animation plays before the Story Director's hold and fade start.")]
        public float animatedJumpscareSeconds = 0.8f;

        [Header("Mechanical sounds")]
        [Tooltip("Where the servo / joint sounds come from (separate from the voice so they can overlap).")]
        public AudioSource mechanics;
        [Tooltip("Small servo whirs and clicks: when it shifts to talk, now and then while talking, and the odd twitch while it waits.")]
        public AudioClip[] movementSounds;
        [Tooltip("Played on the mechanics source as it lunges (the scream itself is the Jumpscare sound on the voice).")]
        public AudioClip[] jumpscareMovementSounds;
        [Range(0, 1)] public float movementVolume = 0.45f;
        [Tooltip("Random gap (seconds) between idle twitches. 0,0 = no idle twitches.")]
        public Vector2 idleTwitchSeconds = new Vector2(7f, 16f);
        [Tooltip("Random gap (seconds) between servo sounds while it talks.")]
        public Vector2 talkTwitchSeconds = new Vector2(1.5f, 4f);

        Vector3 _homePos;
        Quaternion _homeRot;
        bool UseDummy => placeholderMotion && animator == null;
        bool _talking, _scared;
        float _nextTwitch;

        void Awake()
        {
            _homePos = transform.position;
            _homeRot = transform.rotation;
            if (voice == null) voice = GetComponentInChildren<AudioSource>();
            ScheduleTwitch(idleTwitchSeconds);
        }

        void Update()
        {
            if (_scared || Time.time < _nextTwitch) return;
            if (!_talking && idleTwitchSeconds.y <= 0) return;
            PlayMovement(_talking ? 1f : 0.6f);
            ScheduleTwitch(_talking ? talkTwitchSeconds : idleTwitchSeconds);
        }

        void ScheduleTwitch(Vector2 range) => _nextTwitch = Time.time + Random.Range(range.x, Mathf.Max(range.x, range.y));

        void PlayMovement(float loudness, AudioClip[] set = null)
        {
            set = set ?? movementSounds;
            if (mechanics == null || set == null || set.Length == 0) return;
            var clip = set[Random.Range(0, set.Length)];
            if (clip == null) return;
            mechanics.pitch = Random.Range(0.9f, 1.12f);
            mechanics.PlayOneShot(clip, movementVolume * loudness);
        }

        /// <summary>
        /// Plays a recording with a talk animation, firing each cue's trigger when the recording reaches its time.
        /// The coroutine ends when the recording is over.
        /// </summary>
        public IEnumerator Speak(AudioClip clip, string trigger, IList<RobotCue> cues = null, bool settle = true)
        {
            var pending = cues == null ? new List<RobotCue>()
                        : cues.Where(c => c != null && !string.IsNullOrEmpty(c.trigger)).OrderBy(c => c.time).ToList();
            int nextCue = 0;
            Fire(string.IsNullOrEmpty(trigger) ? talkTrigger : trigger);
            _talking = true;
            PlayMovement(1f);
            ScheduleTwitch(talkTwitchSeconds);
            float length = clip != null ? clip.length : silentRecordingSeconds;
            if (clip != null && voice != null) { voice.clip = clip; voice.Play(); }
            else if (clip == null) Debug.LogWarning($"[Story] {name}: no recording set, waiting {silentRecordingSeconds:0.#} s instead.", this);

            for (float t = 0; t < length; t += Time.deltaTime)
            {
                while (nextCue < pending.Count && t >= pending[nextCue].time)
                {
                    Fire(pending[nextCue].trigger);
                    PlayMovement(0.8f);   // joints whir as it moves
                    nextCue++;
                }
                if (UseDummy)
                {
                    float bob = Mathf.Abs(Mathf.Sin(t * 9f)) * 0.012f;
                    transform.SetPositionAndRotation(_homePos + Vector3.up * bob,
                        _homeRot * Quaternion.Euler(Mathf.Sin(t * 2.3f) * 3f, Mathf.Sin(t * 1.7f) * 5f, 0f));
                }
                yield return null;
            }
            if (UseDummy) transform.SetPositionAndRotation(_homePos, _homeRot);
            _talking = false;
            if (!settle) yield break;   // e.g. an ending that leaves it standing
            Fire(idleTrigger);
            PlayMovement(0.8f);   // settling back
            ScheduleTwitch(idleTwitchSeconds);
        }

        /// <summary>
        /// Cuts a recording off (the player pulled the record): voice stops, it twitches and settles back.
        /// Call after stopping the coroutine that runs <see cref="Speak"/>.
        /// </summary>
        public void StopSpeaking(string trigger = null)
        {
            if (voice != null) voice.Stop();
            if (UseDummy) transform.SetPositionAndRotation(_homePos, _homeRot);
            Fire(string.IsNullOrEmpty(trigger) ? idleTrigger : trigger);
            _talking = false;
            PlayMovement(1.2f, jumpscareMovementSounds);   // a jolt as the signal drops
            ScheduleTwitch(idleTwitchSeconds);
        }

        /// <summary>Jumpscare: sound + lunge (or the Animator trigger). The coroutine ends when the lunge has landed.</summary>
        public IEnumerator Jumpscare(AudioClip sound, string trigger)
        {
            if (voice != null) voice.Stop();
            _scared = true; _talking = false;
            if (sound != null)
            {
                if (voice != null) voice.PlayOneShot(sound, 1f);
                else AudioSource.PlayClipAtPoint(sound, transform.position, 1f);
            }
            StartCoroutine(ScareMechanics());
            var target = jumpscareTarget != null ? jumpscareTarget : (Camera.main != null ? Camera.main.transform : null);
            if (!UseDummy)
            {
                // Animated model: appear right in front of the player (feet on the floor, facing them), then animate.
                if (lungeWithAnimator && target != null)
                {
                    Vector3 fwd = Vector3.ProjectOnPlane(target.forward, Vector3.up);
                    if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.ProjectOnPlane(_homePos - target.position, Vector3.up);
                    fwd.Normalize();
                    Vector3 spot = target.position + fwd * animatedStopDistance;
                    spot.y = _homePos.y;
                    transform.SetPositionAndRotation(spot, Quaternion.LookRotation(-fwd, Vector3.up));
                }
                Fire(string.IsNullOrEmpty(trigger) ? jumpscareTrigger : trigger);
                if (animatedJumpscareSeconds > 0) yield return new WaitForSeconds(animatedJumpscareSeconds);
                yield break;
            }
            Fire(string.IsNullOrEmpty(trigger) ? jumpscareTrigger : trigger);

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

        /// <summary>Joint slam as it lunges, then servos straining as it grabs and lifts.</summary>
        IEnumerator ScareMechanics()
        {
            PlayMovement(1f, jumpscareMovementSounds);
            yield return new WaitForSeconds(0.5f);
            PlayMovement(1.4f);
            yield return new WaitForSeconds(0.9f);
            PlayMovement(1.6f);
        }

        /// <summary>Back to where it started (after a jumpscare lunge, for Continue).</summary>
        public void ResetPose()
        {
            if (voice != null) voice.Stop();
            _scared = false; _talking = false;
            ScheduleTwitch(idleTwitchSeconds);
            transform.SetPositionAndRotation(_homePos, _homeRot);
            Fire(idleTrigger);
        }

        /// <summary>Fires an Animator trigger on the robot (warns if the Animator doesn't have it).</summary>
        public void Trigger(string trigger) => Fire(trigger);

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
