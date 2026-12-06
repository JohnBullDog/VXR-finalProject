using System.Collections;
using System.Linq;
using UnityEngine;

namespace VXR.Story
{
    /// <summary>
    /// The Rampage ending: after its line the robot roars (the lights stutter), charges sideways to the window beside
    /// the player, ploughing through the crates in its way (<see cref="knockAside"/>), stops to stare back at the player,
    /// then crashes out through the window in slow motion with a flash outside (<see cref="WindowBreak"/>), drops to the
    /// street and runs off into the night.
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
        [Tooltip("Standing still after running (the stand-up's last pose).")]
        public string standStillTrigger = "StandStill";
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
        public float turnDegreesPerSecond = 300f;
        [Tooltip("How far before and after each corner of the route it starts curving (metres).")]
        public float cornerRadius = 0.9f;
        [Tooltip("Leap: where to start in the leap clip (seconds), so it picks up mid-stride from the run.")]
        public float leapStartSeconds = 0.2f;
        [Tooltip("Leap clip playback speed (the clip's own run-up is slower than the run).")]
        public float leapAnimSpeed = 1.5f;
        [Tooltip("Forward speed of the leap clip at normal speed (m/s); times Leap Anim Speed while it plays.")]
        public float leapClipForwardSpeed = 2.65f;
        [Tooltip("How far in front of its feet its shoulders hit the glass (metres): the window breaks then.")]
        public float hitAhead = 0.45f;
        [Header("Crates in its way")]
        [Tooltip("Props in its lane (kinematic until hit): it ploughs through them and they go flying. Set by the setup.")]
        public Rigidbody[] knockAside;
        public AudioClip knockSound;
        [Tooltip("How hard it throws them (metres per second).")]
        public float knockSpeed = 4.5f;

        [Header("Readability (so the player sees what happens)")]
        [Tooltip("Run speed and the run animation together, so its feet don't slide (1 = the clip's own 4.5 m/s).")]
        [Range(0.4f, 1f)] public float runSpeedScale = 0.75f;
        [Tooltip("At the run-up it stops, turns to stare at the player this long (with a growl), then turns and goes " +
                 "for the window: time for the player to turn and watch. 0 = no stop.")]
        public float lookBackSeconds = 0.8f;
        [Tooltip("Time scale while it hits the glass (1 = no slow motion).")]
        [Range(0.1f, 1f)] public float smashSlowMotion = 0.35f;
        [Tooltip("Real seconds of slow motion, from just before the glass breaks.")]
        public float slowMotionSeconds = 0.9f;
        [Tooltip("A flash outside the window as it breaks, so the robot's silhouette and the glass show. 0 = none.")]
        public float flashIntensity = 18f;
        public Color flashColor = new Color(0.8f, 0.85f, 1f);

        [Tooltip("Seconds it keeps running off along the street (heard, not seen) before the ending fades.")]
        public float runOffSeconds = 4f;
        [Tooltip("Seconds of quiet (rain through the hole) after it's gone.")]
        public float afterSeconds = 1.5f;

        [Header("Sound")]
        [Tooltip("On the robot: footsteps (3D). The scream plays from the robot's voice source.")]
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
            var scream = robot.voice != null ? robot.voice : body;   // its own source: stopping the footsteps mustn't cut it
            if (scream != null && roar != null) scream.PlayOneShot(roar);
            if (lo != null && stutterSeconds > 0) StartCoroutine(lo.Stutter(stutterSeconds));
            yield return new WaitForSeconds(Mathf.Max(0f, roarSeconds - roarSoundDelay));

            // ---- run past the player to the window
            Fire(runTrigger, standTrigger);
            if (robot.animator != null) robot.animator.speed = runSpeedScale;
            if (body != null && runSteps != null) { body.clip = runSteps; body.loop = true; body.pitch = Mathf.Lerp(0.85f, 1f, runSpeedScale); body.Play(); }
            // the roar leaves its body off its feet marker: settle into the run on the spot first, then
            // along a smooth line through the route's corners, the run cycle in step with its speed
            if (robot.animator != null) robot.animator.speed = 0.5f;
            yield return PathWalker.HoldBodyStill(t, robot.animator, 0.3f);
            var route = new System.Collections.Generic.List<Vector3> { t.position };
            foreach (var p in path) if (p != null) route.Add(p.position);
            var walker = new PathWalker
            {
                speed = runSpeed * runSpeedScale, clipSpeed = runSpeed, accelerateSeconds = accelerateSeconds,
                stopDistance = lookBackSeconds > 0f ? 1.6f : 0f, turnSharpness = 6f, minAnimSpeed = 0.5f,
                onStep = d => KnockNearby(t, d),
            };
            yield return walker.Follow(t, robot.animator, SplinePath.Through(route, cornerRadius), stopAtEnd: lookBackSeconds > 0f);

            if (body != null) { body.Stop(); body.pitch = 1f; }
            if (robot.animator != null) robot.animator.speed = 1f;

            // ---- the look back: it stops in front of the window and stares at the player, then turns to the glass
            if (lookBackSeconds > 0f)
            {
                Fire(standStillTrigger, standTrigger);
                var cam = Camera.main != null ? Camera.main.transform : null;
                Vector3 toWindow = Vector3.ProjectOnPlane(new Vector3(holePoint.x, t.position.y, holePoint.z) - t.position, Vector3.up);
                for (float f = 0f; f < lookBackSeconds; f += Time.deltaTime)
                {
                    if (cam != null) Turn(t, cam.position - t.position);
                    if (f < Time.deltaTime && scream != null && roar != null && !scream.isPlaying) scream.PlayOneShot(roar, 0.6f);   // still screaming? let it carry on
                    yield return null;
                }
                for (float f = 0f; f < 0.35f; f += Time.deltaTime) { Turn(t, toWindow); yield return null; }
                Fire(runTrigger);
                yield return new WaitForSeconds(0.2f);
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
            bool slowed = false;
            for (float f = 0f; f < 4f; f += Time.deltaTime)
            {
                var pos = t.position + dirOut * vForward * Time.deltaTime;
                float past = Vector3.Dot(pos - h, outward);           // > 0: outside the glass
                if (!slowed && past > -hitAhead - 0.5f) { slowed = true; StartCoroutine(SlowMotion()); }
                if (!window.IsBroken && past > -hitAhead) { Smash(lo); StartCoroutine(Flash()); }
                if (past > 0.25f)                                       // clear of the wall: nothing under it but the street
                {
                    vY += Physics.gravity.y * Time.deltaTime;
                    pos.y += vY * Time.deltaTime;
                }
                t.position = pos;
                KnockNearby(t, dirOut);
                Turn(t, dirOut);
                if (pos.y <= groundY || pos.y < h.y - 2.5f) break;   // well below the sill: out of sight
                yield return null;
            }
            if (!window.IsBroken) { Smash(lo); StartCoroutine(Flash()); }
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

        readonly System.Collections.Generic.HashSet<Rigidbody> _knocked = new System.Collections.Generic.HashSet<Rigidbody>();

        /// <summary>Throws any crate within reach out of the robot's way: forward and to the side, tumbling.</summary>
        void KnockNearby(Transform t, Vector3 travel)
        {
            if (knockAside == null) return;
            foreach (var rb in knockAside)
            {
                if (rb == null || _knocked.Contains(rb)) continue;
                var c = rb.GetComponent<Collider>();
                var b = c != null ? c.bounds : new Bounds(rb.position, Vector3.one * 0.5f);
                Vector3 closest = b.ClosestPoint(new Vector3(t.position.x, b.center.y, t.position.z));
                Vector3 flat = closest - t.position; flat.y = 0f;
                if (flat.magnitude > 0.55f) continue;
                _knocked.Add(rb);
                ReleaseRecordsOn(b);
                var side = Vector3.Cross(Vector3.up, travel).normalized;
                float sign = Vector3.Dot(b.center - t.position, side) >= 0f ? 1f : -1f;
                var dir = (travel * 0.8f + side * sign * 1f).normalized;
                rb.isKinematic = false;
                rb.AddForce(dir * knockSpeed * Random.Range(0.8f, 1.15f) + Vector3.up * Random.Range(1.8f, 3f), ForceMode.VelocityChange);
                rb.AddTorque(Random.onUnitSphere * 6f, ForceMode.VelocityChange);
                if (knockSound != null) SoundVolume.PlayAt(knockSound, b.center, 0.9f);
            }
        }

        /// <summary>A record lying on a crate that's knocked over falls with it.</summary>
        static void ReleaseRecordsOn(Bounds b)
        {
            var top = new Bounds(new Vector3(b.center.x, b.max.y + 0.1f, b.center.z), new Vector3(b.size.x, 0.25f, b.size.z));
            foreach (var r in FindObjectsByType<RecordData>(FindObjectsSortMode.None))
            {
                var rb = r.GetComponent<Rigidbody>();
                if (rb != null && rb.isKinematic && top.Contains(r.transform.position)) { rb.isKinematic = false; rb.WakeUp(); }
            }
        }

        IEnumerator SlowMotion()
        {
            if (smashSlowMotion >= 0.999f || slowMotionSeconds <= 0f) yield break;
            float fixedDt = Time.fixedDeltaTime;
            Time.timeScale = smashSlowMotion; Time.fixedDeltaTime = fixedDt * smashSlowMotion;
            yield return new WaitForSecondsRealtime(slowMotionSeconds);
            for (float f = 0f; f < 0.25f; f += Time.unscaledDeltaTime)   // ease back
            {
                Time.timeScale = Mathf.Lerp(smashSlowMotion, 1f, f / 0.25f);
                Time.fixedDeltaTime = fixedDt * Time.timeScale;
                yield return null;
            }
            Time.timeScale = 1f; Time.fixedDeltaTime = fixedDt;
        }

        IEnumerator Flash()
        {
            if (flashIntensity <= 0f) yield break;
            var go = new GameObject("Rampage Flash");
            go.transform.position = holePoint + outward.normalized * 2.5f + Vector3.up * 1.2f;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = flashColor; l.range = 14f; l.shadows = LightShadows.None;
            l.renderMode = LightRenderMode.ForcePixel;
            // two quick strikes, like lightning, in real time (the slow motion doesn't drag them out)
            float[] at = { 0f, 0.09f, 0.16f, 0.3f }, level = { 1f, 0.15f, 0.8f, 0f };
            for (int i = 0; i < at.Length; i++)
            {
                l.intensity = flashIntensity * level[i];
                if (i + 1 < at.Length) yield return new WaitForSecondsRealtime(at[i + 1] - at[i]);
            }
            Destroy(go);
        }

        void OnDisable()
        {
            if (Time.timeScale != 1f && Time.timeScale == smashSlowMotion) Time.timeScale = 1f;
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
