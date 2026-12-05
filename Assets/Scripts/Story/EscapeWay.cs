using System.Collections;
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
    /// It walks with the Animator's Walk trigger if the robot has one (Characters/Robot/Animations/Robot_Walk_Loop.fbx,
    /// then VXR > Story > Rebuild Robot Animations); otherwise it jogs with the Run clip slowed down.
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
        [Tooltip("Walking speed with the Walk clip (m/s).")]
        public float walkSpeed = 1.4f;
        [Tooltip("No Walk clip: it jogs at this speed with the Run clip slowed to match (m/s).")]
        public float jogSpeed = 2.4f;
        [Tooltip("The Run clip's own speed at normal playback (m/s).")]
        public float runClipSpeed = 4.5f;
        public float turnDegreesPerSecond = 300f;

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
            float animSpeed = robot.animator != null ? robot.animator.speed : 1f;

            // ---- walk over to the table
            float speed = StartMoving();
            if (path != null)
                foreach (var p in path)
                    if (p != null) yield return MoveTo(t, p.position, speed);

            // ---- brace and shove: it leans into the table and walks it along the wall
            Vector3 shove = Flat(tableTo - table.position);
            Halt(animSpeed);
            yield return Face(t, shove);
            if (braceSeconds > 0) yield return new WaitForSeconds(braceSeconds);
            if (tableAudio != null && scrape != null) tableAudio.PlayOneShot(scrape);
            Vector3 fromPos = table.position, robotFrom = t.position;
            Quaternion fromRot = table.rotation;
            if (Has(walkTrigger)) robot.Trigger(walkTrigger);
            for (float f = 0f; f < pushSeconds; f += Time.deltaTime)
            {
                // a hard shove that slows as the table drags to a stop
                float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(f / pushSeconds), 2.2f);
                table.SetPositionAndRotation(Vector3.Lerp(fromPos, tableTo, k), Quaternion.Slerp(fromRot, tableToRotation, k));
                t.position = robotFrom + (table.position - fromPos) * 0.85f;   // keeps its hands on it
                yield return null;
            }
            table.SetPositionAndRotation(tableTo, tableToRotation);
            Halt(animSpeed);
            yield return new WaitForSeconds(0.3f);

            // ---- into the doorway, then back round to the player
            speed = StartMoving();
            yield return MoveTo(t, standAt, speed);
            Halt(animSpeed);
            var cam = Camera.main != null ? Camera.main.transform : null;
            if (cam != null) yield return Face(t, cam.position - t.position);
            IsBusy = false;
        }

        float StartMoving()
        {
            if (Has(walkTrigger)) { robot.Trigger(walkTrigger); robot.animator.speed = 1f; return walkSpeed; }
            if (Has(runTrigger)) { robot.Trigger(runTrigger); robot.animator.speed = jogSpeed / Mathf.Max(0.1f, runClipSpeed); }
            return jogSpeed;
        }

        void Halt(float animSpeed)
        {
            if (Has(standTrigger)) robot.Trigger(standTrigger);
            if (robot.animator != null) robot.animator.speed = animSpeed;
        }

        IEnumerator MoveTo(Transform t, Vector3 to, float speed)
        {
            while (true)
            {
                Vector3 d = Flat(to - t.position);
                float step = speed * Time.deltaTime;
                if (d.magnitude <= step) { t.position = new Vector3(to.x, to.y, to.z); yield break; }
                t.position += d.normalized * step;
                t.position = new Vector3(t.position.x, Mathf.Lerp(t.position.y, to.y, 0.2f), t.position.z);
                Turn(t, d);
                yield return null;
            }
        }

        IEnumerator Face(Transform t, Vector3 dir)
        {
            dir = Flat(dir);
            if (dir.sqrMagnitude < 1e-5f) yield break;
            var want = Quaternion.LookRotation(dir, Vector3.up);
            while (Quaternion.Angle(t.rotation, want) > 1f)
            {
                t.rotation = Quaternion.RotateTowards(t.rotation, want, turnDegreesPerSecond * Time.deltaTime);
                yield return null;
            }
            t.rotation = want;
        }

        void Turn(Transform t, Vector3 dir)
        {
            dir = Flat(dir);
            if (dir.sqrMagnitude < 1e-5f) return;
            t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(dir, Vector3.up), turnDegreesPerSecond * Time.deltaTime);
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    }
}
