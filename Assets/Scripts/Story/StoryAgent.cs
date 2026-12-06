using System.Collections;
using UnityEngine;

namespace VXR.Story
{
    /// <summary>
    /// The AAD agent sent to silence the player in the Silenced (comply) ending.
    /// He isn't in the room until the ending: the lights blink out and each time they come back he's somewhere new
    /// (the doorway behind the unit, then closer), then he walks up to the table, has a word with the handler and
    /// shoots. The screen cuts to black on the shot.
    ///
    /// Built by VXR > Story > Set Up Agent And Lights Out (model, animations, pistol, spawn points, timings).
    /// The Story Director runs <see cref="Silence"/> for a track ending with "Agent Silences" ticked.
    /// Uses <see cref="LightsOut"/> for the blinks (without one he just appears).
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class StoryAgent : MonoBehaviour
    {
        public Animator animator;
        [Tooltip("Empty = the scene's Lights Out.")]
        public LightsOut lightsOut;

        [Header("Where he appears")]
        [Tooltip("Each blink of the lights, he's standing at the next of these, facing the player.")]
        public Transform[] appearPoints;
        [Tooltip("Last blink: he's here, and walks to Stop At when the lights come back (along a smooth line, moved by the walk clip's own steps).")]
        public Transform walkFrom;
        [Tooltip("Where he stops, beside the table.")]
        public Transform stopAt;
        [Tooltip("Optional points the walk curves through between Walk From and Stop At.")]
        public Transform[] walkVia;

        [Header("Timing")]
        [Tooltip("Seconds after the ending starts before the first blink (his footsteps and the door are in the ending's line).")]
        public float firstBlinkAt = 8.8f;
        [Tooltip("Seconds between the lights coming back and the next blink.")]
        public float blinkGap = 2.6f;
        [Tooltip("How long each blink stays dark.")]
        public float darkSeconds = 0.9f;
        [Tooltip("Pause after the lights come back before he starts walking.")]
        public float walkDelay = 0.5f;

        [Header("Animation (set by the setup)")]
        public string readyTrigger = "Ready";
        public string walkTrigger = "Walk";
        [Tooltip("Length of the walk-to-stop clip (seconds).")]
        public float walkSeconds = 3.5f;
        [Tooltip("How far the walk-to-stop clip carries him (metres; used to place Walk From).")]
        public float walkDistance = 2f;
        [Tooltip("Optional Animator trigger for the shot. Empty = he stays in his stance and raises the pistol with IK.")]
        public string shootAnimTrigger = "";
        [Tooltip("Seconds to bring the pistol up to aim at the player (IK).")]
        public float raiseSeconds = 0.55f;
        [Tooltip("Held on aim before the shot.")]
        public float aimHoldSeconds = 0.35f;
        [Tooltip("Aim point below the player's eyes (metres).")]
        public float aimBelowEyes = 0.08f;

        [Header("Pistol in the hand (set by the setup)")]
        [Tooltip("The barrel's direction, in the right hand's space.")]
        public Vector3 barrelInHand = Vector3.forward;
        [Tooltip("The pistol's up (sights), in the right hand's space.")]
        public Vector3 upInHand = Vector3.up;
        [Tooltip("Unused since the pistol (the old rifle's foregrip).")]
        public float foregripDistance = 0.3f;
        [Tooltip("How far in front of his chest the pistol is held on aim (metres, arms out).")]
        public float pistolReach = 0.5f;
        [Tooltip("Optional: aim here instead of at the main camera (editor previews).")]
        public Transform aimTarget;
        [Tooltip("The pistol (its z = barrel, y = up). Used to correct the aim: humanoid IK turns the hand in the avatar's own frame, not the bone's.")]
        public Transform gun;
        [Tooltip("Seconds to turn to the player after the walk.")]
        public float turnSeconds = 0.6f;
        [Tooltip("How much his upper body follows his eyes onto the player (aims the pistol down at a seated player).")]
        [Range(0, 1)] public float lookBodyWeight = 0.45f;

        [Header("Voice and sound")]
        [Tooltip("3D, on his head.")]
        public AudioSource voice;
        [Tooltip("3D, at his feet/rifle: footsteps and the shot.")]
        public AudioSource body;
        public AudioClip askLine;
        [Tooltip("The handler's answer, from the computer.")]
        public AudioClip handlerReply;
        public AudioClip lastLine;
        public AudioClip steps;
        public AudioClip gunshot;
        [Tooltip("Beat between his last word and the shot.")]
        public float pauseBeforeShot = 0.4f;

        [Header("The shot")]
        public Light muzzleFlash;
        [Tooltip("The flash itself (bright sprites at the muzzle), shown with the light.")]
        public GameObject muzzleFlashVisual;
        [Tooltip("How long the flash shows before the cut to black (long enough to see it: ~6 frames at 72 Hz).")]
        public float flashSeconds = 0.09f;
        [Tooltip("Cut to black on the shot (otherwise the ending's normal fade).")]
        public bool cutToBlack = true;
        [Tooltip("Content option (GameSettings.AvoidGuns): seconds he stands over the player after the walk before the fade to the cell.")]
        public float gunFreeHoldSeconds = 1.5f;

        SplinePath _walkPath;
        float _walkS, _walkScale = 1f;
        bool _walking;

        /// <summary>While walking: his root motion moves him along the walk line instead of wherever the clip points.</summary>
        void OnAnimatorMove()
        {
            if (!_walking || _walkPath == null) return;
            var d = animator.deltaPosition; d.y = 0f;
            _walkS = Mathf.Min(_walkPath.Length, _walkS + d.magnitude * _walkScale);
            var p = _walkPath.At(_walkS);
            transform.position = new Vector3(p.x, transform.position.y, p.z);
            var dir = _walkPath.Direction(Mathf.Min(_walkS + 0.2f, _walkPath.Length));
            if (_walkS < _walkPath.Length - 0.05f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir, Vector3.up), 1f - Mathf.Exp(-8f * Time.deltaTime));
        }

        Transform _head;
        float _look;   // look-at IK weight
        float _aim;    // rifle-up IK weight
        float _kick;   // recoil, 1 -> 0
        Quaternion _aimRot;              // where the barrel should point this frame (set in the IK pass)
        Quaternion _goalFromAim;         // IK goal = aim rotation * this (learned: the avatar's hand frame vs. the gun)
        bool _goalKnown, _goalMeasured;
        Quaternion _animGoal;            // the animation's own right-hand goal (IK pass, weight 0)

        void Reset() => animator = GetComponent<Animator>();

        void Awake()
        {
            if (animator == null) animator = GetComponent<Animator>();
            if (muzzleFlash != null) muzzleFlash.enabled = false;
            if (muzzleFlashVisual != null) muzzleFlashVisual.SetActive(false);
        }

        Vector3 PlayerHead()
        {
            if (aimTarget != null) return aimTarget.position;
            if (_head == null && Camera.main != null) _head = Camera.main.transform;
            return _head != null ? _head.position : transform.position + transform.forward * 1.5f + Vector3.up * 1.2f;
        }

        Quaternion FacePlayer(Vector3 from)
        {
            var d = PlayerHead() - from; d.y = 0;
            return d.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(d.normalized, Vector3.up) : transform.rotation;
        }

        void Appear(Vector3 pos, Quaternion rot, string trigger)
        {
            animator.applyRootMotion = false;
            transform.SetPositionAndRotation(pos, rot);
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            animator.Rebind();
            animator.Update(0f);
            if (!string.IsNullOrEmpty(trigger)) animator.SetTrigger(trigger);
            _look = 1f; _aim = 0f;
            if (gun != null) gun.gameObject.SetActive(!GameSettings.AvoidGuns);   // content option: no pistol at all
        }

        /// <summary>For editor previews/tools: holds him looking at the player with the rifle raised by <paramref name="weight"/>.</summary>
        public void PreviewAim(float weight) { _look = 1f; _aim = Mathf.Clamp01(weight); }

        /// <summary>Hidden, back where it started (Restart reloads the scene anyway).</summary>
        public void Hide() => gameObject.SetActive(false);

        /// <summary>
        /// The whole Silenced sequence. Runs on the Story Director (this object starts inactive); the ending's line is
        /// already playing from the computer when it starts.
        /// </summary>
        public IEnumerator Silence(StoryDirector director)
        {
            var lo = lightsOut != null ? lightsOut : LightsOut.Instance;
            yield return new WaitForSeconds(firstBlinkAt);

            // he's there each time the lights come back
            if (appearPoints != null)
                foreach (var p in appearPoints)
                {
                    if (p == null) continue;
                    if (lo != null) yield return lo.Blink(darkSeconds, () => Appear(p.position, FacePlayer(p.position), readyTrigger));
                    else Appear(p.position, FacePlayer(p.position), readyTrigger);
                    yield return new WaitForSeconds(blinkGap);
                }

            // last blink: at the start of the walk
            if (walkFrom != null && stopAt != null)
            {
                var dir = stopAt.position - walkFrom.position; dir.y = 0;
                var rot = dir.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(dir.normalized, Vector3.up) : walkFrom.rotation;
                if (lo != null) yield return lo.Blink(darkSeconds, () => Appear(walkFrom.position, rot, readyTrigger));
                else Appear(walkFrom.position, rot, readyTrigger);
                yield return new WaitForSeconds(walkDelay);

                // the walk-to-stop clip's own steps carry him along a smooth line to his mark: each frame his root
                // motion is measured and he's moved that far along the line (scaled so he stops right on it)
                var route = new System.Collections.Generic.List<Vector3> { transform.position };
                if (walkVia != null) foreach (var v in walkVia) if (v != null) route.Add(v.position);
                route.Add(new Vector3(stopAt.position.x, transform.position.y, stopAt.position.z));
                _walkPath = SplinePath.Through(route, 0.5f);
                _walkS = 0f;
                _walkScale = Mathf.Clamp(_walkPath.Length / Mathf.Max(0.1f, walkDistance), 0.6f, 1.6f);
                _walking = true;
                animator.ResetTrigger(readyTrigger);   // still pending from the blink: it would cut the walk off at once
                animator.SetTrigger(walkTrigger);
                if (body != null && steps != null) { body.clip = steps; body.loop = false; body.Play(); }
                for (float w = 0f; w < walkSeconds + 1f; w += Time.deltaTime)
                {
                    if (_walkS >= _walkPath.Length - 0.01f) break;
                    var st = animator.GetCurrentAnimatorStateInfo(0);
                    if (w > 0.5f && st.IsName(walkTrigger) && st.normalizedTime >= 0.99f) break;
                    yield return null;
                }
                _walking = false;
                if (body != null) body.Stop();

                // settle: turn to the player, easing onto the mark
                Vector3 p0 = transform.position, p1 = _walkPath.End;
                Quaternion r0 = transform.rotation, r1 = FacePlayer(p1);
                for (float t = 0; t < turnSeconds; t += Time.deltaTime)
                {
                    float k = Mathf.SmoothStep(0, 1, t / turnSeconds);
                    transform.SetPositionAndRotation(Vector3.Lerp(p0, p1, k), Quaternion.Slerp(r0, r1, k));
                    yield return null;
                }
                transform.SetPositionAndRotation(p1, r1);
            }
            else if (!gameObject.activeSelf && stopAt != null)
                Appear(stopAt.position, FacePlayer(stopAt.position), readyTrigger);

            // content option (no guns): he stands over the player a moment; the director then fades to the cell
            if (GameSettings.AvoidGuns)
            {
                yield return new WaitForSeconds(gunFreeHoldSeconds);
                yield break;
            }

            // a word with the handler
            yield return new WaitForSeconds(0.4f);
            yield return Say(askLine);
            yield return director.HandlerSays(handlerReply);
            yield return new WaitForSeconds(0.3f);
            yield return Say(lastLine);
            yield return new WaitForSeconds(pauseBeforeShot);

            // the shot: pistol up onto the player, a beat, fire
            if (!string.IsNullOrEmpty(shootAnimTrigger)) animator.SetTrigger(shootAnimTrigger);
            for (float t = 0; t < raiseSeconds; t += Time.deltaTime)
            {
                _aim = Mathf.SmoothStep(0, 1, t / raiseSeconds);
                yield return null;
            }
            _aim = 1f;
            yield return new WaitForSeconds(aimHoldSeconds);
            _kick = 1f;
            if (body != null && gunshot != null) body.PlayOneShot(gunshot);
            else if (gunshot != null) SoundVolume.PlayAt(gunshot, transform.position + Vector3.up * 1.4f);
            Flash(true);
            yield return new WaitForSeconds(flashSeconds);   // the player sees the flash (and the kick) before the cut
            if (cutToBlack && director.fader != null) yield return director.fader.FadeOut(0f);
            Flash(false);
            _look = 0f;
            yield return new WaitForSeconds(gunshot != null ? Mathf.Min(gunshot.length, 2.5f) : 1f);   // the ringing, over black
        }

        /// <summary>The muzzle flash on/off (light + sprites, a random roll each shot).</summary>
        public void Flash(bool on)
        {
            if (muzzleFlash != null) muzzleFlash.enabled = on;
            if (muzzleFlashVisual != null)
            {
                if (on) muzzleFlashVisual.transform.localRotation = Quaternion.Euler(0, 0, Random.Range(0f, 360f));
                muzzleFlashVisual.SetActive(on);
            }
        }

        IEnumerator Say(AudioClip clip)
        {
            if (clip == null) yield break;
            if (voice != null) voice.PlayOneShot(clip);
            else SoundVolume.PlayAt(clip, transform.position + Vector3.up * 1.6f, 1f, SoundKind.Voices);
            yield return new WaitForSeconds(clip.length);
        }

        void Update()
        {
            if (_kick > 0f) _kick = Mathf.Max(0f, _kick - Time.deltaTime / 0.15f);
        }

        void LateUpdate()
        {
            if (gun == null || animator == null) return;
            var hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (hand == null) return;
            if (_aim <= 0f && _goalMeasured)
            {
                // not aiming: the hand is the animation's, so (goal -> gun) is visible here; first estimate of the offset
                var goalToGun = Quaternion.Inverse(_animGoal) * gun.rotation;
                _goalFromAim = Quaternion.Inverse(goalToGun);
                _goalKnown = true;
            }
            else if (_aim >= 0.98f && _goalKnown)
            {
                // aiming: nudge the offset by what's still off between the gun and the aim (converges in a few frames)
                var m = Quaternion.Inverse(_aimRot) * gun.rotation;
                _goalFromAim = Quaternion.Slerp(_goalFromAim, Quaternion.Inverse(m) * _goalFromAim, 0.5f);
            }
        }

        void OnAnimatorIK(int layer)
        {
            if (animator == null) return;
            var target = PlayerHead() - Vector3.up * aimBelowEyes;
            animator.SetLookAtWeight(_look, lookBodyWeight, 0.9f, 0f, 0.5f);
            if (_look > 0f) animator.SetLookAtPosition(target);

            if (_aim <= 0f)
            {
                _animGoal = animator.GetIKRotation(AvatarIKGoal.RightHand);
                _goalMeasured = true;
                animator.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f); animator.SetIKRotationWeight(AvatarIKGoal.RightHand, 0f);
                animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f); animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
                return;
            }
            // two-handed pistol: arms out in front of his chest, barrel on the player, the left hand cupping the right
            var rs = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var ls = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            Vector3 chest = rs != null && ls != null ? (rs.position + ls.position) * 0.5f : transform.position + Vector3.up * 1.45f;
            Vector3 aim = (target - chest).normalized;
            Vector3 grip = chest + aim * pistolReach + transform.right * 0.03f - Vector3.up * 0.09f - aim * (0.07f * _kick);
            aim = (target - grip).normalized;
            var aimRot = Quaternion.LookRotation(aim, Vector3.up) * Quaternion.Euler(-14f * _kick, 0, 0);   // muzzle climb
            _aimRot = aimRot;
            var handRot = _goalKnown ? aimRot * _goalFromAim
                                     : aimRot * Quaternion.Inverse(Quaternion.LookRotation(barrelInHand.normalized, upInHand.normalized));
            animator.SetIKPositionWeight(AvatarIKGoal.RightHand, _aim);
            animator.SetIKRotationWeight(AvatarIKGoal.RightHand, _aim);
            animator.SetIKPosition(AvatarIKGoal.RightHand, grip);
            animator.SetIKRotation(AvatarIKGoal.RightHand, handRot);
            Vector3 gunUp = aimRot * Vector3.up, gunRight = aimRot * Vector3.right;
            animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, _aim * 0.95f);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
            animator.SetIKPosition(AvatarIKGoal.LeftHand, grip - gunRight * 0.03f - gunUp * 0.045f + aim * 0.01f);
        }
    }
}
