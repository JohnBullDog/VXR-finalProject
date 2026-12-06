using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace VXR.Story
{
    /// <summary>
    /// A smooth walking line through floor points: straight runs joined by rounded corners (quadratic Bézier fillets
    /// that cut inside each corner, so the curve never swings wider than the original route), measured by distance.
    /// </summary>
    public class SplinePath
    {
        readonly List<Vector3> _pts = new List<Vector3>();
        readonly List<float> _dist = new List<float>();

        public float Length => _dist.Count > 0 ? _dist[_dist.Count - 1] : 0f;
        public Vector3 End => _pts.Count > 0 ? _pts[_pts.Count - 1] : Vector3.zero;

        /// <param name="corners">Route corners, from where it stands now to where it stops.</param>
        /// <param name="cornerRadius">How far before/after each corner the curve starts/ends (metres; shrinks on short legs).</param>
        public static SplinePath Through(IList<Vector3> corners, float cornerRadius = 0.6f)
        {
            var path = new SplinePath();
            var c = new List<Vector3>();
            foreach (var p in corners)
                if (c.Count == 0 || Flat(p - c[c.Count - 1]).sqrMagnitude > 0.0004f) c.Add(p);
            if (c.Count == 0) return path;
            path.Add(c[0]);
            for (int i = 1; i < c.Count - 1; i++)
            {
                Vector3 a = c[i - 1], b = c[i], d = c[i + 1];
                float inLen = Flat(b - a).magnitude, outLen = Flat(d - b).magnitude;
                float r = Mathf.Min(cornerRadius, inLen * 0.5f, outLen * 0.5f);
                Vector3 p0 = b + (a - b).normalized * r, p2 = b + (d - b).normalized * r;
                path.Add(p0);
                const int steps = 10;
                for (int k = 1; k <= steps; k++)
                {
                    float u = k / (float)steps;
                    path.Add((1 - u) * (1 - u) * p0 + 2 * (1 - u) * u * b + u * u * p2);
                }
            }
            if (c.Count > 1) path.Add(c[c.Count - 1]);
            return path;
        }

        void Add(Vector3 p)
        {
            if (_pts.Count > 0)
            {
                float d = Flat(p - _pts[_pts.Count - 1]).magnitude;
                if (d < 1e-4f) return;
                _dist.Add(_dist[_dist.Count - 1] + d);
            }
            else _dist.Add(0f);
            _pts.Add(p);
        }

        int Seg(float s)
        {
            int lo = 0, hi = _dist.Count - 1;
            while (hi - lo > 1) { int m = (lo + hi) / 2; if (_dist[m] <= s) lo = m; else hi = m; }
            return lo;
        }

        public Vector3 At(float s)
        {
            if (_pts.Count < 2) return End;
            s = Mathf.Clamp(s, 0f, Length);
            int i = Seg(s);
            float len = _dist[i + 1] - _dist[i];
            return Vector3.Lerp(_pts[i], _pts[i + 1], len > 0 ? (s - _dist[i]) / len : 0f);
        }

        /// <summary>Flat direction of travel at distance s.</summary>
        public Vector3 Direction(float s)
        {
            if (_pts.Count < 2) return Vector3.forward;
            var d = Flat(At(Mathf.Min(s + 0.05f, Length)) - At(Mathf.Max(s - 0.05f, 0f)));
            return d.sqrMagnitude > 1e-8f ? d.normalized : Flat(_pts[_pts.Count - 1] - _pts[0]).normalized;
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    }

    /// <summary>
    /// Moves a character along a <see cref="SplinePath"/> with its walk/run cycle playing in place (root motion off, the
    /// clip's own forward motion not baked into the pose), the cycle's playback speed matched to the ground speed so
    /// the feet don't slide. Speeds up and slows down smoothly, and turns gradually onto the curve.
    /// </summary>
    public class PathWalker
    {
        public float speed = 1.4f;            // cruising speed (m/s)
        public float clipSpeed = 1.4f;        // the cycle's own speed at normal playback (m/s); refined from the Animator as it goes
        public float accelerateSeconds = 0.6f;
        public float stopDistance = 0.9f;     // starts slowing this far from the end
        public float turnSharpness = 7f;      // how quickly it turns onto the path (higher = snappier)
        public float minAnimSpeed = 0.45f;    // slowest the cycle plays while it's still stepping
        public bool calibrate = true;         // learn the clip's speed from the Animator's root motion
        public System.Action<Vector3> onStep; // each frame, with the travel direction (knocking things aside etc.)

        /// <summary>Distance covered so far, and whether it's moving.</summary>
        public float Travelled { get; private set; }
        public float CurrentSpeed { get; private set; }

        public IEnumerator Follow(Transform t, Animator anim, SplinePath path, bool stopAtEnd = true)
        {
            if (path == null || path.Length < 0.01f) yield break;
            float s = 0f, v = CurrentSpeed, time = 0f, measured = 0f, measuredTime = 0f;
            float baseY = t.position.y;
            while (s < path.Length - 1e-3f)
            {
                float dt = Time.deltaTime;
                time += dt;
                float remaining = path.Length - s;
                float want = speed * Mathf.SmoothStep(0f, 1f, accelerateSeconds > 0 ? time / accelerateSeconds : 1f);
                if (stopAtEnd && remaining < stopDistance)
                    want = Mathf.Min(want, Mathf.Max(0.25f, speed * Mathf.Sqrt(remaining / stopDistance)));
                v = Mathf.MoveTowards(v, want, speed / Mathf.Max(0.05f, accelerateSeconds) * dt);
                s = Mathf.Min(path.Length, s + v * dt);

                var p = path.At(s);
                t.position = new Vector3(p.x, Mathf.Lerp(t.position.y, p.y, 1f - Mathf.Exp(-10f * dt)), p.z);
                var dir = path.Direction(Mathf.Min(s + 0.25f, path.Length));
                if (dir.sqrMagnitude > 1e-6f)
                    t.rotation = Quaternion.Slerp(t.rotation, Quaternion.LookRotation(dir, Vector3.up), 1f - Mathf.Exp(-turnSharpness * dt));

                if (anim != null)
                {
                    // learn how fast the cycle really travels (its root motion, which isn't applied)
                    if (calibrate && anim.speed > 0.2f && time > 0.4f)
                    {
                        float clipV = new Vector3(anim.velocity.x, 0f, anim.velocity.z).magnitude / anim.speed;
                        if (clipV > 0.2f && clipV < 10f) { measured += clipV * dt; measuredTime += dt; }
                        if (measuredTime > 0.5f) clipSpeed = Mathf.Lerp(clipSpeed, measured / measuredTime, 0.05f);
                    }
                    anim.speed = Mathf.Max(minAnimSpeed, v / Mathf.Max(0.1f, clipSpeed));
                }
                onStep?.Invoke(dir);
                CurrentSpeed = v; Travelled = s;
                yield return null;
            }
            if (stopAtEnd) CurrentSpeed = 0f;
        }

        /// <summary>
        /// While the Animator blends between poses that stand the body in different places over its feet marker (the
        /// stand-up ends with the body ahead of where it sat; the walk cycle is centred), slides the marker the other
        /// way so the body itself stays put.
        /// </summary>
        public static IEnumerator HoldBodyStill(Transform t, Animator anim, float seconds)
        {
            var hips = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Hips) : null;
            if (hips == null) yield break;
            Vector3 keep = hips.position;
            for (float f = 0f; f < seconds; f += Time.deltaTime)
            {
                yield return null;
                var d = keep - hips.position; d.y = 0f;
                t.position += d;
            }
        }

        /// <summary>Turns on the spot to face a direction, the walk cycle stepping slowly while it turns.</summary>
        public static IEnumerator TurnTo(Transform t, Vector3 dir, float degreesPerSecond = 120f)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-5f) yield break;
            var want = Quaternion.LookRotation(dir.normalized, Vector3.up);
            while (Quaternion.Angle(t.rotation, want) > 0.5f)
            {
                float a = Quaternion.Angle(t.rotation, want);
                float step = degreesPerSecond * Mathf.Clamp(a / 45f, 0.35f, 1f) * Time.deltaTime;   // eases in at the end
                t.rotation = Quaternion.RotateTowards(t.rotation, want, step);
                yield return null;
            }
            t.rotation = want;
        }
    }
}
