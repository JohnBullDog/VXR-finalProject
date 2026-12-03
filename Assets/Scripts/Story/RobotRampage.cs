using System.Collections;
using System.Linq;
using UnityEngine;

namespace VXR.Story
{
    /// <summary>
    /// The Rampage ending: after its line the robot roars (the lights stutter), runs past the player to the window wall
    /// and crashes out through a window (<see cref="WindowBreak"/>), drops to the street and runs off into the night.
    /// The Story Director runs <see cref="Rampage"/> for a track ending with Robot Breaks Out ticked.
    ///
    /// Animations are Animator triggers on the robot; a trigger the controller doesn't have is skipped (the robot then
    /// keeps its last pose while it moves). Drop the clips into Characters/Robot/Animations as Robot_Roar_Hold.fbx,
    /// Robot_Run_Loop.fbx and Robot_Leap_Hold.fbx and run VXR > Story > Rebuild Robot Animations.
    /// Made by VXR > Story > Set Up Robot Rampage.
    /// </summary>
    public class RobotRampage : MonoBehaviour
    {
        public StoryRobot robot;
        public WindowBreak window;
        [Tooltip("Floor points it runs through, in order; the last one is where it leaps from.")]
        public Transform[] path;

        [Header("Window")]
        [Tooltip("Middle of the hole it goes through, at the height its feet clear the sill.")]
        public Vector3 holePoint;
        [Tooltip("From inside to outside, flat.")]
        public Vector3 outward = Vector3.left;
        [Tooltip("Ground height outside (where it lands).")]
        public float groundY = -4f;
        [Tooltip("Which way it runs off along the street after landing.")]
        public Vector3 streetDir = Vector3.forward;

        [Header("Animator triggers (skipped if the controller doesn't have them)")]
        public string standTrigger = "Stand";
        public string roarTrigger = "Roar";
        public string runTrigger = "Run";
        public string leapTrigger = "Leap";

        [Header("Timing")]
        public float pauseBeforeRoar = 0.4f;
        [Tooltip("Seconds of the roar animation before it runs (the clip is 5.4 s; it cuts into the run).")]
        public float roarSeconds = 3.6f;
        [Tooltip("Seconds into the roar animation that the roar sound starts (when the mouth opens).")]
        public float roarSoundDelay = 0.6f;
        [Tooltip("Lights stutter while it roars (Lights Out). 0 = no stutter.")]
        public float stutterSeconds = 1.4f;
        [Tooltip("Matches the Run clip's stride (about 4.5 m/s).")]
        public float runSpeed = 4.5f;
        [Tooltip("Seconds to reach full speed.")]
        public float accelerateSeconds = 0.5f;
        public float turnDegreesPerSecond = 540f;
        [Tooltip("Leap: where to start in the leap clip (seconds), so it picks up mid-stride from the run.")]
        public float leapStartSeconds = 0.2f;
        [Tooltip("Leap clip playback speed (the clip's own run-up is slower than the run).")]
        public float leapAnimSpeed = 1.5f;
        [Tooltip("Forward speed of the leap clip at normal speed (m/s); times Leap Anim Speed while it plays.")]
        public float leapClipForwardSpeed = 2.65f;
        [Tooltip("How far in front of its feet its shoulders hit the glass (metres): the window breaks then.")]
        public float hitAhead = 0.45f;
        [Tooltip("Seconds it keeps running off along the street (heard, not seen) before the ending fades.")]
        public float runOffSeconds = 4f;
        [Tooltip("Seconds of quiet (rain through the hole) after it's gone.")]
        public float afterSeconds = 1.5f;

        [Header("Sound")]
        [Tooltip("On the robot: roar and footsteps (3D).")]
        public AudioSource body;
        public AudioClip roar;
        [Tooltip("Looping iron footsteps while it runs.")]
        public AudioClip runSteps;

        bool Has(string trigger) => robot != null && robot.animator != null && !string.IsNullOrEmpty(trigger) &&
                                    robot.animator.parameters.Any(p => p.name == trigger);

        void Fire(string trigger, string fallback = null)
        {
            if (Has(trigger)) robot.Trigger(trigger);
            else if (Has(fallback)) robot.Trigger(fallback);
        }

        /// <summary>The whole break-out; ends once the robot is gone and the room has gone quiet.</summary>
        public IEnumerator Rampage(StoryDirector director)
        {
            if (robot == null) yield break;
            var t = robot.transform;
            var lo = director != null && director.lightsOut != null ? director.lightsOut : LightsOut.Instance;

            // ---- roar
            Fire(standTrigger);
            if (pauseBeforeRoar > 0) yield return new WaitForSeconds(pauseBeforeRoar);
            Fire(roarTrigger);
            if (roarSoundDelay > 0) yield return new WaitForSeconds(roarSoundDelay);
            if (body != null && roar != null) body.PlayOneShot(roar);
            if (lo != null && stutterSeconds > 0) StartCoroutine(lo.Stutter(stutterSeconds));
            yield return new WaitForSeconds(Mathf.Max(0f, roarSeconds - roarSoundDelay));

            // ---- run past the player to the window
            Fire(runTrigger, standTrigger);
            if (body != null && runSteps != null) { body.clip = runSteps; body.loop = true; body.Play(); }
            float speed = 0f, time = 0f;
            foreach (var p in path)
            {
                if (p == null) continue;
                while (true)
                {
                    Vector3 to = p.position - t.position; to.y = 0f;
                    time += Time.deltaTime;
                    speed = runSpeed * Mathf.Clamp01(time / Mathf.Max(0.01f, accelerateSeconds));
                    float step = speed * Time.deltaTime;
                    if (to.magnitude <= step) { t.position = new Vector3(p.position.x, p.position.y, p.position.z); break; }
                    t.position += to.normalized * step;
                    t.position = new Vector3(t.position.x, Mathf.Lerp(t.position.y, p.position.y, 0.2f), t.position.z);
                    Turn(t, to);
                    yield return null;
                }
            }

            // ---- leap through the window. The leap clip lifts it (its feet clear the sill at the top of the jump);
            // the root stays at floor height and is carried straight out through the hole at the clip's pace,
            // then falls once it's past the wall.
            if (Has(leapTrigger)) { robot.animator.CrossFadeInFixedTime(leapTrigger, 0.12f, 0, leapStartSeconds); robot.animator.speed = leapAnimSpeed; }
            else Fire(runTrigger);
            if (body != null) body.Stop();
            Vector3 h = new Vector3(holePoint.x, t.position.y, holePoint.z);
            Vector3 dirOut = Vector3.ProjectOnPlane(h - t.position, Vector3.up).normalized;
            float vForward = Has(leapTrigger) ? leapClipForwardSpeed * leapAnimSpeed : runSpeed;
            float vY = 0f;
            for (float f = 0f; f < 4f; f += Time.deltaTime)
            {
                var pos = t.position + dirOut * vForward * Time.deltaTime;
                float past = Vector3.Dot(pos - h, outward);           // > 0: outside the glass
                if (!window.IsBroken && past > -hitAhead) Smash(lo);
                if (past > 0.25f)                                       // clear of the wall: nothing under it but the street
                {
                    vY += Physics.gravity.y * Time.deltaTime;
                    pos.y += vY * Time.deltaTime;
                }
                t.position = pos;
                Turn(t, dirOut);
                if (pos.y <= groundY || pos.y < h.y - 2.5f) break;   // well below the sill: out of sight
                yield return null;
            }
            if (!window.IsBroken) Smash(lo);
            if (robot.animator != null) robot.animator.speed = 1f;
            t.position = new Vector3(t.position.x, groundY, t.position.z);
            SetVisible(false);   // gone from view: below the window, into the dark

            // ---- heard running off down the street
            if (body != null && runSteps != null) { body.clip = runSteps; body.loop = true; body.Play(); }
            Vector3 dir = Vector3.ProjectOnPlane(streetDir, Vector3.up).normalized;
            float startVol = body != null ? body.volume : 1f;
            for (float f = 0f; f < runOffSeconds; f += Time.deltaTime)
            {
                t.position += dir * runSpeed * Time.deltaTime;
                if (body != null) body.volume = startVol * (1f - f / runOffSeconds);
                yield return null;
            }
            if (body != null) { body.Stop(); body.volume = startVol; body.loop = false; }
            if (afterSeconds > 0) yield return new WaitForSeconds(afterSeconds);
        }

        void Smash(LightsOut lo)
        {
            if (window != null) window.Break();
            if (lo != null) StartCoroutine(lo.Stutter(0.5f));
        }

        void Turn(Transform t, Vector3 dir)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-5f) return;
            t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(dir, Vector3.up), turnDegreesPerSecond * Time.deltaTime);
        }

        void SetVisible(bool on)
        {
            foreach (var r in robot.GetComponentsInChildren<Renderer>(true)) r.enabled = on;
        }
    }
}
