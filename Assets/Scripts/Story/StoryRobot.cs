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
        public float animatedJumpscareSeconds = 1.6f;

        [Header("Grab and lift (animated jumpscare)")]
        [Tooltip("Where the grabbing (right) hand is at the moment of the grab, relative to the robot's feet. " +
                 "Measured from the jumpscare clip by VXR > Story > Measure Robot Jumpscare Grab.")]
        public Vector3 grabHandLocal = new Vector3(0.26f, 1.48f, 0.88f);
        [Tooltip("Seconds into the jumpscare clip when the hand closes on the player (measured with the hand position).")]
        public float grabClipTime = 2f;
        [Tooltip("Lift the player's view with the robot's hand after the grab.")]
        public bool liftPlayer = true;
        [Tooltip("Roughly how long (seconds) it takes to pull the player's head up to the hand at the grab.")]
        public float grabPullSeconds = 0.3f;
        [Tooltip("How far below the eyes the hand grabs (metres): the neck.")]
        public float neckBelowEyes = 0.18f;
        [Tooltip("Which way the chest faces at the grab, relative to the feet (degrees; the clip twists the body). " +
                 "Measured by VXR > Story > Measure Robot Jumpscare Grab.")]
        public float grabTorsoYaw;
        [Tooltip("Middle of the shoulders at the grab, relative to the feet (measured).")]
        public Vector3 grabChestLocal = new Vector3(-0.1f, 1.35f, 0.3f);
        [Tooltip("How far in front of the player's throat its chest stops (metres): about an arm's reach.")]
        public float grabChestDistance = 0.45f;
        [Tooltip("Log what blocks each spot it tries for the jumpscare.")]
        public bool debugPlacement;
        [Tooltip("How high the clip raises the hand after the grab, by clip time (measured): the player is lifted this much.")]
        public AnimationCurve liftCurve = AnimationCurve.Linear(1.6f, 0f, 3.2f, 0.5f);
        [Tooltip("How far back (metres) it starts its lunge at the player.")]
        public float lungeDistance = 1.6f;
        [Tooltip("Seconds the lunge takes.")]
        public float lungeSeconds = 0.45f;
        [Tooltip("While lifting, turn the player to face the robot (it comes from the side when the table is in the way).")]
        public bool turnPlayerToFace = true;
        [Range(0, 1)] [Tooltip("How much the chest turns toward the player's face during the jumpscare (the head always does).")]
        public float lookBodyWeight = 0.45f;
        [Range(0, 1)] [Tooltip("Head turning toward the player while it plays a recording. 0 = never.")]
        public float talkLookWeight = 0.5f;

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
            _lookTarget = jumpscareTarget != null ? jumpscareTarget : Camera.main != null ? Camera.main.transform : null;   // looks at you while it talks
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
                // Animated model: lunge in to where its grabbing hand closes on the player's neck, chest square to
                // them, looking into their face; then lift them with the hand.
                if (lungeWithAnimator && target != null)
                {
                    PlaceForGrab(target, out var spot, out var rot);
                    Vector3 toPlayer = Vector3.ProjectOnPlane(target.position - spot, Vector3.up).normalized;
                    float back = lungeDistance;
                    Vector3 start = spot - toPlayer * back;
                    while (back > 0.2f && !SpotIsClear(start)) { back -= 0.25f; start = spot - toPlayer * back; }
                    transform.SetPositionAndRotation(start, rot);
                    StartCoroutine(Lunge(start, spot));
                }
                _lookTarget = target;
                Fire(string.IsNullOrEmpty(trigger) ? jumpscareTrigger : trigger);
                if (liftPlayer) StartCoroutine(GrabAndLift());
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

        /// <summary>
        /// Where to stand for the grab: chest squared up to the player, close enough for the right hand to reach their
        /// throat (the hand is put there by IK). Tries straight ahead of the player first; if the table or a wall is
        /// in the way (e.g. seated at the table), comes from the side or behind (the player is then turned to face it).
        /// </summary>
        void PlaceForGrab(Transform head, out Vector3 spot, out Quaternion rot)
        {
            Vector3 neck = head.position - Vector3.up * neckBelowEyes;
            Vector3 fwd = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.ProjectOnPlane(_homePos - head.position, Vector3.up);
            fwd.Normalize();
            var chestFlat = new Vector3(grabChestLocal.x, 0f, grabChestLocal.z);
            var untwist = Quaternion.Euler(0f, -grabTorsoYaw, 0f);   // the clip twists the body: turn the feet so the chest faces them
            spot = default; rot = default;
            // in front if possible; it may stand a little further off (past the end of a bench) and yank the player in
            foreach (float a in new[] { 0f, -40f, 40f, -70f, 70f, -100f, 100f, -140f, 140f, 180f })
                foreach (float extra in new[] { 0f, 0.25f, 0.5f })
                {
                    Vector3 dir = Quaternion.Euler(0f, a, 0f) * fwd;           // from the player toward the robot
                    rot = Quaternion.LookRotation(-dir, Vector3.up) * untwist;
                    spot = neck + dir * (grabChestDistance + extra) - rot * chestFlat;
                    spot.y = _homePos.y;
                    if (SpotIsClear(spot)) return;
                }
            rot = Quaternion.LookRotation(-fwd, Vector3.up) * untwist;   // nowhere clear: straight ahead anyway
            spot = neck + fwd * grabChestDistance - rot * chestFlat; spot.y = _homePos.y;
        }

        /// <summary>Rushes from the start point to the grab spot: fast off the mark, slowing as it arrives.</summary>
        IEnumerator Lunge(Vector3 from, Vector3 to)
        {
            for (float t = 0f; t < lungeSeconds && _scared; t += Time.deltaTime)
            {
                float u = t / lungeSeconds;
                transform.position = Vector3.LerpUnclamped(from, to, 1f - (1f - u) * (1f - u) * (1f - u));
                yield return null;
            }
            if (_scared) transform.position = to;
        }

        // ---- looking at the player (look-at IK: needs IK Pass on the Animator layer, set by the robot setup)
        Transform _lookTarget;
        float _lookWeight;

        void LateUpdate()
        {
            float want = _lookTarget == null ? 0f : _scared ? 1f : _talking ? talkLookWeight : 0f;
            _lookWeight = Mathf.MoveTowards(_lookWeight, want, Time.deltaTime * 4f);
        }

        float _handIK;          // 0..1: the right hand reaching for / holding the player's throat
        Vector3 _throat;        // where it is

        void OnAnimatorIK(int layer)
        {
            if (animator == null) return;
            if (_lookTarget != null && _lookWeight > 0.001f)
            {
                animator.SetLookAtWeight(_lookWeight, _scared ? lookBodyWeight : 0.1f, 1f, 1f, 0.6f);
                animator.SetLookAtPosition(_lookTarget.position);
            }
            animator.SetIKPositionWeight(AvatarIKGoal.RightHand, _handIK);
            if (_handIK > 0f) animator.SetIKPosition(AvatarIKGoal.RightHand, _throat);
        }

        /// <summary>Room for the robot's body (above seat height, so it can stand beside a bench) without the table, walls or shelves in it.</summary>
        bool SpotIsClear(Vector3 feet)
        {
            // the capsule's bottom is at 0.76 m: above a bench seat, below a table top
            var hits = Physics.OverlapCapsule(feet + Vector3.up * 0.98f, feet + Vector3.up * 1.7f, 0.22f, ~0, QueryTriggerInteraction.Ignore);
            foreach (var c in hits)
            {
                if (c.transform.IsChildOf(transform) || c.attachedRigidbody != null) continue;    // itself, records, props
                if (c is CharacterController) continue;                                          // the player
                if (debugPlacement) Debug.Log($"[Story] grab spot {feet:F2} blocked by {c.name}", c);
                return false;
            }
            return true;
        }

        Transform _liftOffset, _liftOrigin;
        Vector3 _liftOffsetStart, _liftOriginPos;
        Quaternion _liftOriginRot;

        float JumpscareClipTime()
        {
            var st = animator.GetCurrentAnimatorStateInfo(0);
            if (!st.IsName(jumpscareTrigger)) return -1f;
            var clips = animator.GetCurrentAnimatorClipInfo(0);
            float len = clips.Length > 0 && clips[0].clip != null ? clips[0].clip.length : 0f;
            return len > 0f ? Mathf.Clamp01(st.normalizedTime) * len : -1f;
        }

        /// <summary>
        /// The right hand reaches for the player's throat (IK) and closes on it at the grab; then the player is lifted
        /// by as much as the clip raises its hand, turned to face the robot, and held up there.
        /// </summary>
        IEnumerator GrabAndLift()
        {
            var origin = FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
            if (origin == null || origin.Camera == null || origin.CameraFloorOffsetObject == null || animator == null) yield break;
            var cam = origin.Camera.transform;
            var robotHead = animator.GetBoneTransform(HumanBodyBones.Head);
            Vector3 Throat() => cam.position - Vector3.up * neckBelowEyes
                                + Vector3.ProjectOnPlane(transform.position - cam.position, Vector3.up).normalized * 0.05f;

            // reach: the hand moves onto the throat over the half second before the grab
            float clipT;
            while (_scared && ((clipT = JumpscareClipTime()) < grabClipTime))
            {
                _throat = Throat();
                _handIK = clipT < 0f ? 0f : Mathf.Clamp01((clipT - (grabClipTime - 0.5f)) / 0.5f);
                yield return null;
            }
            if (!_scared) yield break;
            _handIK = 1f;

            // the player's view rides on the camera offset (the rig itself stays on the floor), restored by ResetPose
            _liftOffset = origin.CameraFloorOffsetObject.transform;
            _liftOffsetStart = _liftOffset.localPosition;
            _liftOrigin = origin.transform;
            _liftOriginPos = _liftOrigin.position; _liftOriginRot = _liftOrigin.rotation;
            VXR.Seat.HoldPosition = true;   // being carried isn't walking away from the bench

            Vector3 grabNeck = cam.position - Vector3.up * neckBelowEyes;
            // a seated player is yanked up to the robot's grabbing height first, then lifted
            float baseY = Mathf.Max(grabNeck.y, transform.position.y + grabHandLocal.y);
            while (_scared)
            {
                clipT = JumpscareClipTime();
                float lift = clipT >= 0f && liftCurve != null && liftCurve.length > 0 ? liftCurve.Evaluate(clipT) : _lastLift;
                _lastLift = Mathf.Max(_lastLift, lift);
                // held at arm's length in front of its chest (yanked in if it grabbed from further off), drawn in a
                // little as it lifts so the throat stays in reach, like the clip's hand
                Vector3 chest = transform.position + transform.rotation * new Vector3(grabChestLocal.x, 0f, grabChestLocal.z);
                Vector3 outward = Vector3.ProjectOnPlane(grabNeck - chest, Vector3.up).normalized;
                Vector3 flat = chest + outward * (grabChestDistance - Mathf.Min(0.2f, _lastLift * 0.4f));
                Vector3 want = new Vector3(flat.x, baseY + _lastLift, flat.z);
                Vector3 neck = cam.position - Vector3.up * neckBelowEyes;
                float k = 1f - Mathf.Exp(-Time.deltaTime / Mathf.Max(0.01f, grabPullSeconds / 3f));
                _liftOffset.position += (want - neck) * k;
                if (turnPlayerToFace && robotHead != null)   // face it (it may have grabbed from the side)
                {
                    float yaw = Vector3.SignedAngle(Vector3.ProjectOnPlane(cam.forward, Vector3.up),
                                                    Vector3.ProjectOnPlane(robotHead.position - cam.position, Vector3.up), Vector3.up);
                    origin.RotateAroundCameraUsingOriginUp(yaw * k);
                }
                _throat = Throat();
                yield return null;
            }
        }
        float _lastLift;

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
            if (_liftOffset != null) { _liftOffset.localPosition = _liftOffsetStart; _liftOffset = null; }   // put the player down
            if (_liftOrigin != null) { _liftOrigin.SetPositionAndRotation(_liftOriginPos, _liftOriginRot); _liftOrigin = null; }
            _lookTarget = null;
            _handIK = 0f; _lastLift = 0f;
            VXR.Seat.HoldPosition = false;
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
            {
                // clear any trigger still waiting (e.g. the Idle a finished recording fires): otherwise it would run
                // right after this one and undo it; that's what sent the jumpscare straight back to sitting
                foreach (var p in animator.parameters)
                    if (p.type == AnimatorControllerParameterType.Trigger && p.name != trigger) animator.ResetTrigger(p.name);
                animator.SetTrigger(trigger);
            }
            else
                Debug.LogWarning($"[Story] {name}: the Animator has no trigger called \"{trigger}\".", this);
        }
    }
}
