using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace VXR.Story
{
    /// <summary>
    /// The Escape ending's way out: partway through Theseus's line ("Stay close") the robot walks from the desk to the
    /// table barricading the doorway to the side hallway, shoves it along the wall out of the way (a heavy scrape),
    /// steps into the doorway and turns back to the player. The Story Director starts <see cref="ClearTheWay"/> for a
    /// track ending with Robot Clears The Way ticked, alongside the line.
    ///
    /// It walks along a smooth line through the route's corners (<see cref="SplinePath"/>, <see cref="PathWalker"/>) with
    /// its Walk cycle (Characters/Robot/Animations/Robot_Walk_Loop.fbx, set up by VXR > Story > Set Up Robot Walking)
    /// stepping in time with its speed; without a Walk clip it jogs with the Run cycle slowed down.
    /// Made by VXR > Story > Set Up Escape Table.
    /// </summary>
    public class EscapeWay : MonoBehaviour
    {
        public StoryRobot robot;
        [Tooltip("The table in the doorway.")]
        public Transform table;
        [Tooltip("Floor points from the robot's place at the desk to where it shoves the table, in order.")]
        public Transform[] path;

        [Header("The shove")]
        [Tooltip("Where the table ends up (out of the doorway, along the wall).")]
        public Vector3 tableTo;
        public Quaternion tableToRotation = Quaternion.identity;
        [Tooltip("Where it stands afterwards: in the doorway, then it turns back to the player.")]
        public Vector3 standAt;

        [Header("Timing")]
        [Tooltip("Seconds into the ending's line before it sets off (after \"Stay close\").")]
        public float startSeconds = 12f;
        [Tooltip("Seconds it braces against the table before it moves.")]
        public float braceSeconds = 0.5f;
        [Tooltip("Seconds the table takes to slide out of the way.")]
        public float pushSeconds = 1.6f;

        [Header("Moving")]
        public string walkTrigger = "Walk";
        public string runTrigger = "Run";
        public string standTrigger = "Stand";
        [Tooltip("Standing still after walking (the stand-up's last pose); falls back to Stand Trigger.")]
        public string standStillTrigger = "StandStill";
        [Tooltip("Walking speed with the Walk clip (m/s).")]
        public float walkSpeed = 1.2f;
        [Tooltip("The Walk clip's own speed at normal playback (m/s); refined from the clip as it walks.")]
        public float walkClipSpeed = 1.6f;
        [Tooltip("How far before and after each corner of the route it starts curving (metres).")]
        public float cornerRadius = 0.6f;
        [Tooltip("How fast it turns on the spot (degrees per second).")]
        public float turnInPlaceDegrees = 140f;
        [Tooltip("No Walk clip: it jogs at this speed with the Run clip slowed to match (m/s).")]
        public float jogSpeed = 2.4f;
        [Tooltip("The Run clip's own speed at normal playback (m/s).")]
        public float runClipSpeed = 4.5f;

        [Header("Sound")]
        [Tooltip("On the table (3D).")]
        public AudioSource tableAudio;
        public AudioClip scrape;

        /// <summary>Still walking or shoving.</summary>
        public bool IsBusy { get; private set; }

        bool Has(string trigger) => robot != null && robot.animator != null && !string.IsNullOrEmpty(trigger) &&
                                    robot.animator.parameters.Any(p => p.name == trigger);

        /// <summary>The whole thing: wait, walk over, shove the table aside, step into the doorway, face the player.</summary>
        public IEnumerator ClearTheWay()
        {
            if (robot == null || table == null) yield break;
            IsBusy = true;
            if (startSeconds > 0) yield return new WaitForSeconds(startSeconds);
            var t = robot.transform;
            var anim = robot.animator;
            float animSpeed = anim != null ? anim.speed : 1f;

            // ---- walk over to the table along a smooth line through the route's corners
            var route = new List<Vector3> { t.position };
            if (path != null) route.AddRange(path.Where(p => p != null).Select(p => p.position));
            var line = SplinePath.Through(route, cornerRadius);
            var walker = Walker();
            StartCycle();
            yield return PathWalker.HoldBodyStill(t, anim, 0.4f);   // from the stand-up's pose into the walk without sliding
            route[0] = t.position;
            line = SplinePath.Through(route, cornerRadius);
            yield return PathWalker.TurnTo(t, line.Direction(0f), turnInPlaceDegrees);   // turns away from the desk, stepping
            yield return walker.Follow(t, anim, line);

            // ---- brace and shove: it leans into the table and walks it along the wall
            Vector3 shove = Flat(tableTo - table.position);
            yield return PathWalker.TurnTo(t, shove, turnInPlaceDegrees);
            StandStill(animSpeed);
            if (braceSeconds > 0) yield return new WaitForSeconds(braceSeconds);
            if (tableAudio != null && scrape != null) tableAudio.PlayOneShot(scrape);
            Vector3 fromPos = table.position, robotFrom = t.position;
            Quaternion fromRot = table.rotation;
            StartCycle();
            Vector3 last = t.position;
            for (float f = 0f; f < pushSeconds; f += Time.deltaTime)
            {
                // a hard shove that slows as the table drags to a stop
                float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(f / pushSeconds), 2.2f);
                table.SetPositionAndRotation(Vector3.Lerp(fromPos, tableTo, k), Quaternion.Slerp(fromRot, tableToRotation, k));
                t.position = robotFrom + (table.position - fromPos) * 0.85f;   // keeps its hands on it
                float v = Time.deltaTime > 0 ? Flat(t.position - last).magnitude / Time.deltaTime : 0f;
                last = t.position;
                if (anim != null) anim.speed = Mathf.Max(0.3f, v / Mathf.Max(0.1f, walker.clipSpeed));   // its steps keep up with the table
                yield return null;
            }
            table.SetPositionAndRotation(tableTo, tableToRotation);
            StandStill(animSpeed);
            yield return new WaitForSeconds(0.4f);

            // ---- into the doorway, then back round to the player
            var toDoor = SplinePath.Through(new List<Vector3> { t.position, standAt }, cornerRadius);
            if (toDoor.Length > 0.05f)
            {
                StartCycle();
                yield return PathWalker.TurnTo(t, toDoor.Direction(0f), turnInPlaceDegrees);
                walker = Walker();
                yield return walker.Follow(t, anim, toDoor);
            }
            var cam = Camera.main != null ? Camera.main.transform : null;
            if (cam != null) yield return PathWalker.TurnTo(t, cam.position - t.position, turnInPlaceDegrees);
            StandStill(animSpeed);
            IsBusy = false;
        }

        PathWalker Walker() => new PathWalker
        {
            speed = Has(walkTrigger) ? walkSpeed : jogSpeed,
            clipSpeed = Has(walkTrigger) ? walkClipSpeed : runClipSpeed,
            accelerateSeconds = 0.7f, stopDistance = 1.0f,
        };

        /// <summary>The walk cycle (or a slowed run without one), stepping slowly until the walker sets its pace.</summary>
        void StartCycle()
        {
            if (Has(walkTrigger)) robot.Trigger(walkTrigger);
            else if (Has(runTrigger)) robot.Trigger(runTrigger);
            if (robot.animator != null) robot.animator.speed = 0.5f;
        }

        void StandStill(float animSpeed)
        {
            if (Has(standStillTrigger)) robot.Trigger(standStillTrigger);
            else if (Has(standTrigger)) robot.Trigger(standTrigger);
            if (robot.animator != null) robot.animator.speed = animSpeed;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    }
}
