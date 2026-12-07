using System.Collections;
using UnityEngine;

namespace VXR.Story
{
    /// <summary>
    /// The mannequin in the back storage room. It never moves while the player can see it.
    /// <list type="bullet">
    /// <item>It starts just inside the door. The first time the player walks within <see cref="fallDistance"/> of it,
    /// it topples over toward them (swinging aside only if a prop is in the way) with a hollow plastic clatter. It stays
    /// down until they have seen it lying there and looked away; then it is standing again where it was (only if standing
    /// there wouldn't be in view either). It only falls once.</item>
    /// <item>While the player is in the room with it (<see cref="area"/>), each time they have looked at it (for
    /// <see cref="lookSeconds"/>) and then look away, it has a <see cref="moveChance"/> to be somewhere else: a random
    /// clear spot in the room that the player can't see from where they are, at least <see cref="keepAway"/> from
    /// them, turned roughly toward them, silently. (Not from outside the room, so looking at it through the
    /// glass door doesn't move it away from the door before the fall.)</item>
    /// </list>
    /// "Can see it" is the player's two eye cones (<see cref="EyeVisibilityCones"/> on the camera) plus a clear line from
    /// the head to some part of it (walls hide it; <see cref="seeThrough"/> colliders such as the glass door don't).
    /// Set up by VXR > Story > Dress Back Room.
    /// </summary>
    public class CreepyMannequin : MonoBehaviour
    {
        [Header("Seeing it")]
        [Tooltip("The player has to look at it this long for it to count.")]
        public float lookSeconds = 0.35f;
        [Tooltip("And look away this long before it moves (or gets back up).")]
        public float awaySeconds = 0.3f;
        [Tooltip("Colliders the player sees through (the glass door into the back room).")]
        public Collider[] seeThrough;

        [Header("Moving while unseen")]
        [Range(0f, 1f)] public float moveChance = 0.5f;
        [Tooltip("How far it may turn away from facing the player at its new spot (degrees, either way).")]
        public float faceSpread = 25f;
        [Tooltip("The room's floor (world; only x and z are used): where it may go, and where the player has to be for it to move.")]
        public Bounds area = new Bounds(new Vector3(-1.24f, 0f, 29.41f), new Vector3(6.32f, 4f, 5.48f));
        [Tooltip("It never ends up closer to the player than this.")]
        public float keepAway = 1.5f;
        public float bodyRadius = 0.24f;

        [Header("Falling over")]
        [Tooltip("Walking this close (across the floor) knocks it over, once.")]
        public float fallDistance = 1.2f;
        public float fallSeconds = 0.65f;

        [Header("Sound")]
        public AudioSource sound;
        public AudioClip fallClip;
        public float fallVolume = 1f;

        enum State { Standing, Falling, Down }
        State _state;
        bool _hasFallen, _lookedAt;
        float _seenFor, _awayFor;
        Vector3 _standPos;
        Quaternion _standRot;
        Renderer[] _renderers;
        Transform _head;

        public bool HasFallen => _hasFallen;
        public bool IsDown => _state != State.Standing;
        public bool Seen { get; private set; }
        public int Moves { get; private set; }

        Transform Head
        {
            get
            {
                if (_head == null && Camera.main != null) _head = Camera.main.transform;
                return _head;
            }
        }

        void Awake()
        {
            _renderers = GetComponentsInChildren<Renderer>();
            _standPos = transform.position;
            _standRot = transform.rotation;
        }

        void Update()
        {
            if (Head == null) return;
            Seen = Visible();
            if (Seen) { _seenFor += Time.deltaTime; _awayFor = 0f; if (_seenFor >= lookSeconds) _lookedAt = true; }
            else { _awayFor += Time.deltaTime; _seenFor = 0f; }

            switch (_state)
            {
                case State.Standing:
                    if (!_hasFallen && FlatDistance(Head.position, transform.position) < fallDistance)
                    {
                        StartCoroutine(Fall());
                        return;
                    }
                    if (_lookedAt && _awayFor >= awaySeconds)
                    {
                        _lookedAt = false;
                        if (InArea(Head.position, 0f) && Random.value < moveChance) TryMove();
                    }
                    break;
                case State.Down:
                    if (_lookedAt && _awayFor >= awaySeconds)   // seen lying there, then looked away: back on its feet, if standing wouldn't be seen either
                    {
                        transform.GetPositionAndRotation(out var downPos, out var downRot);
                        transform.SetPositionAndRotation(_standPos, _standRot);
                        if (Visible()) { transform.SetPositionAndRotation(downPos, downRot); break; }
                        _state = State.Standing;
                        _lookedAt = false;
                    }
                    break;
            }
        }

        // ------------------------------------------------------------------ shifting

        /// <summary>To a random clear spot in the room the player can't see, facing roughly toward them.</summary>
        void TryMove()
        {
            Vector3 head = Head.position;
            var oldPos = transform.position;
            var oldRot = transform.rotation;
            for (int attempt = 0; attempt < 40; attempt++)
            {
                var p = new Vector3(Random.Range(area.min.x, area.max.x), oldPos.y, Random.Range(area.min.z, area.max.z));
                if (!InArea(p, bodyRadius) || FlatDistance(head, p) < keepAway || FlatDistance(oldPos, p) < 0.5f || Blocked(p)) continue;
                var face = Flat(head - p).normalized;
                var rot = Quaternion.AngleAxis(Random.Range(-faceSpread, faceSpread), Vector3.up) * Quaternion.LookRotation(face, Vector3.up);
                transform.SetPositionAndRotation(p, rot);
                if (Visible()) continue;   // the player would see it there

                _standPos = p; _standRot = rot;
                Moves++;
                return;
            }
            transform.SetPositionAndRotation(oldPos, oldRot);   // nowhere hidden: stays put
        }

        bool InArea(Vector3 p, float margin) =>
            p.x > area.min.x + margin && p.x < area.max.x - margin && p.z > area.min.z + margin && p.z < area.max.z - margin;

        bool Blocked(Vector3 p)
        {
            foreach (var c in Physics.OverlapCapsule(p + Vector3.up * (0.04f + bodyRadius), p + Vector3.up * 1.6f, bodyRadius, ~0, QueryTriggerInteraction.Ignore))
            {
                if (c.transform.IsChildOf(transform)) continue;
                if (Head != null && c.transform.root == Head.root) continue;
                return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ falling

        IEnumerator Fall()
        {
            _state = State.Falling;
            _hasFallen = true;
            Vector3 basePos = transform.position;
            Quaternion baseRot = transform.rotation;
            Vector3 dir = FallDirection();

            // tip over the front edge of its feet in that direction
            float reach = 0.1f;
            foreach (var r in _renderers)
            {
                var b = r.bounds;
                reach = Mathf.Max(reach, Mathf.Abs(dir.x) * b.extents.x + Mathf.Abs(dir.z) * b.extents.z - Vector3.Dot(Flat(b.center - basePos), -dir));
            }
            reach = Mathf.Min(reach, 0.2f);
            Vector3 pivot = basePos + dir * reach;
            Vector3 axis = Vector3.Cross(Vector3.up, dir);

            // where it ends up: lying flat, lifted so it rests on the floor
            const float lie = 88f;
            transform.SetPositionAndRotation(basePos, baseRot);
            transform.RotateAround(pivot, axis, lie);
            float lift = basePos.y - LowestPoint();
            transform.SetPositionAndRotation(basePos, baseRot);

            Play(fallClip, fallVolume);
            float t = 0f;
            while (t < fallSeconds)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / fallSeconds);
                float a = lie * k * k;                      // speeding up as it goes, like a falling body
                transform.SetPositionAndRotation(basePos, baseRot);
                transform.RotateAround(pivot, axis, a);
                transform.position += Vector3.up * lift * k * k;
                yield return null;
            }
            // a small bounce
            for (float b = 0f; b < 0.22f; b += Time.deltaTime)
            {
                float a = lie - 6f * Mathf.Sin(Mathf.PI * b / 0.22f);
                transform.SetPositionAndRotation(basePos, baseRot);
                transform.RotateAround(pivot, axis, a);
                transform.position += Vector3.up * lift;
                yield return null;
            }
            transform.SetPositionAndRotation(basePos, baseRot);
            transform.RotateAround(pivot, axis, lie);
            transform.position += Vector3.up * lift;
            _awayFor = 0f;
            _lookedAt = false;   // it gets up only after the player has seen it lying there and looked away
            _state = State.Down;
        }

        /// <summary>Toward the player; if a prop is in the way, the nearest clear direction to that.</summary>
        Vector3 FallDirection()
        {
            Vector3 toward = Flat(Head.position - transform.position);
            toward = toward.sqrMagnitude > 1e-4f ? toward.normalized : Flat(transform.forward).normalized;
            foreach (float yaw in new[] { 0f, 25f, -25f, 50f, -50f, 80f, -80f })
            {
                var d = Quaternion.Euler(0f, yaw, 0f) * toward;
                if (RoomToLie(d)) return d;
            }
            return toward;
        }

        bool RoomToLie(Vector3 d)
        {
            foreach (float h in new[] { 0.35f, 0.9f })
            {
                var from = transform.position + Vector3.up * h;
                foreach (var hit in Physics.RaycastAll(from, d, 1.75f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (hit.collider.transform.IsChildOf(transform)) continue;
                    if (Head != null && hit.collider.transform.root == Head.root) continue;
                    return false;
                }
            }
            return true;
        }

        float LowestPoint()
        {
            float y = float.MaxValue;
            foreach (var r in _renderers) y = Mathf.Min(y, r.bounds.min.y);
            return y;
        }

        // ------------------------------------------------------------------ seeing

        /// <summary>Could the player see some part of it now: in an eye cone, with nothing solid in between?</summary>
        bool Visible()
        {
            if (_renderers == null || _renderers.Length == 0) return false;
            var b = _renderers[0].bounds;
            foreach (var r in _renderers) b.Encapsulate(r.bounds);
            var e = b.extents;
            Vector3 c = b.center;
            Vector3 major = e.x >= e.z ? new Vector3(e.x, 0f, 0f) : new Vector3(0f, 0f, e.z);
            var points = new[]
            {
                c, c + Vector3.up * e.y * 0.75f, c - Vector3.up * e.y * 0.6f, c + major * 0.65f, c - major * 0.65f,
            };
            var head = Head.position;
            foreach (var p in points)
                if (EyeVisibilityCones.IsSphereVisible(p, 0.12f) && Clear(head, p)) return true;
            return false;
        }

        bool Clear(Vector3 a, Vector3 b)
        {
            var d = b - a;
            float len = d.magnitude;
            if (len < 1e-3f) return true;
            foreach (var h in Physics.RaycastAll(a, d / len, len, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.transform.IsChildOf(transform)) continue;
                if (Head != null && h.collider.transform.root == Head.root) continue;   // the player's own body and hands
                if (seeThrough != null && System.Array.IndexOf(seeThrough, h.collider) >= 0) continue;
                return false;
            }
            return true;
        }

        // ------------------------------------------------------------------ helpers

        void Play(AudioClip clip, float volume)
        {
            if (sound == null || clip == null) return;
            sound.PlayOneShot(clip, volume * Mathf.Min(1f, GameSettings.Volume(SoundKind.Effects)));
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        static float FlatDistance(Vector3 a, Vector3 b) => Flat(a - b).magnitude;
    }
}
