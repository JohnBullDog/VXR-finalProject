using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace VXR.Story
{
    /// <summary>
    /// The skeleton robot that stalks the player in the dark. It only ever appears where the player isn't looking
    /// (<see cref="EyeVisibilityCones"/>), in the open (the player could see it by turning round) and somewhere dark
    /// enough that it's hard to make out. When it appears a heartbeat starts and speeds up for a couple of seconds.
    ///
    /// - Left alone, it vanishes after a few seconds and comes back a little closer.
    /// - Hold the flashlight on it for a moment (<see cref="flashlightHoldSeconds"/>; a flick of the wrist passing over it
    ///   doesn't count) and it fades out, with a sound, and starts again from far away. The flashlight flickers while
    ///   it fades.
    /// - Any other light (the passing truck's headlight, a lamp flickering on) also makes it fade before it's lit, but it
    ///   comes back in the same place as soon as the light has passed.
    /// - Once it would come closer than <see cref="jumpscareDistance"/>, it appears right behind the player instead, and
    ///   lunges into their face (the jumpscare animation and scream) when they turn round or after a moment.
    ///
    /// It only appears in the room the player is in, never while a record is playing, and waits a random 1-3 minutes
    /// before it first comes and after the flashlight has caught it. Built by VXR > Story > Set Up Skeleton Stalker.
    /// </summary>
    public class SkeletonStalker : MonoBehaviour
    {
        [Header("Parts")]
        [Tooltip("The skeleton robot model (moved to each spot, shown and hidden).")]
        public Transform model;
        public Animator animator;
        [Tooltip("Optional: it waits for the story to start and stays away once it has ended.")]
        public StoryDirector director;
        public Flashlight flashlight;
        [Tooltip("Floor points it may appear at (made by the setup: open floor, room for its body).")]
        public Vector3[] spawnPoints;
        [Tooltip("Colliders light and sight pass through (window glass).")]
        public Collider[] seeThrough;
        [Tooltip("The rooms (bays between the pillar lines). It only appears in the room the player is in. Empty = anywhere.")]
        public Bounds[] rooms;

        [Header("Distance")]
        [Tooltip("How far away it first appears (and appears again after the flashlight has sent it away), metres.")]
        public float startDistance = 5.5f;
        [Tooltip("How much closer it comes each time it reappears.")]
        public float approachStep = 1.1f;
        [Tooltip("Coming closer than this means the jumpscare.")]
        public float jumpscareDistance = 1.8f;
        [Tooltip("How far a spot may be from the wanted distance.")]
        public float distanceTolerance = 0.6f;
        [Tooltip("It avoids this many of its last spots (when there is anywhere else to go).")]
        public int rememberSpots = 4;
        [Tooltip("A spot this close to one of its last spots counts as the same place (metres).")]
        public float sameSpotRadius = 1.2f;

        [Header("Timing (seconds)")]
        [Tooltip("Random wait (seconds) after the story starts before it first appears.")]
        public Vector2 startDelay = new Vector2(60f, 180f);
        [Tooltip("How long it stays each time it appears.")]
        public float presentSeconds = 4.5f;
        public Vector2 reappearDelay = new Vector2(3f, 7f);
        [Tooltip("Random wait after the flashlight has caught it, before it starts again.")]
        public Vector2 resetDelay = new Vector2(60f, 180f);
        [Tooltip("Random wait after a jumpscare.")]
        public Vector2 afterScareDelay = new Vector2(60f, 180f);
        [Tooltip("Fade when the flashlight comes its way.")]
        public float flashlightFadeSeconds = 0.35f;
        [Tooltip("Fade when another light comes its way.")]
        public float lightFadeSeconds = 0.2f;
        [Tooltip("Fade when it leaves while the player is looking at it.")]
        public float leaveFadeSeconds = 0.8f;
        [Tooltip("Longest it waits for another light to pass before giving up on that spot.")]
        public float maxLightWait = 8f;

        [Header("Darkness")]
        [Tooltip("Baked light (light probes) at its chest must be below this for it to appear.")]
        public float maxBakedLight = 0.035f;
        [Tooltip("Light from realtime lights (intensity / distance squared) that counts as lit.")]
        public float maxRealtimeLight = 0.04f;
        [Tooltip("How far ahead (seconds) it predicts where a moving light will be.")]
        public float lightLookAhead = 0.4f;

        [Header("Flashlight")]
        [Tooltip("Seconds the beam has to stay on it before it fades, so a flick of the wrist passing over it doesn't send it away.")]
        public float flashlightHoldSeconds = 0.25f;
        [Tooltip("It won't appear where the beam's edge is within this many degrees (more if the beam is swinging fast).")]
        public float warnDegrees = 20f;
        [Tooltip("Roughly half its body width (metres), for whether the beam touches it.")]
        public float bodyRadius = 0.45f;

        [Header("Heartbeat")]
        [Tooltip("2D source near the player's head.")]
        public AudioSource heartbeat;
        [Tooltip("One beat (lub-dub).")]
        public AudioClip heartbeatClip;
        public float heartbeatStartBpm = 72f;
        public float heartbeatPeakBpm = 140f;
        [Tooltip("Seconds it takes to speed up.")]
        public float heartbeatRampSeconds = 2.5f;
        [Tooltip("Seconds to fade out once it's gone.")]
        public float heartbeatFadeSeconds = 1.8f;

        [Header("Sounds")]
        [Tooltip("3D, on the robot.")]
        public AudioSource body;
        [Tooltip("When the flashlight sends it away.")]
        public AudioClip vanishClip;
        public AudioClip scareClip;

        [Header("Jumpscare")]
        public string standState = "Stand";
        public string jumpscareState = "Jumpscare";
        [Tooltip("How far in front of the player it stands for the lunge (its head lunges about 0.9 m forward, ending just in front of their face).")]
        public float faceDistance = 1.35f;
        [Tooltip("Where in the jumpscare clip to start (seconds): just before the lunge.")]
        public float jumpscareStartSeconds = 0.55f;
        [Tooltip("Height of its skull in the lunge above its feet (metres); it's raised or lowered (a little) to put that at the player's eyes.")]
        public float lungeHeadHeight = 1.5f;
        public float maxHeightShift = 0.3f;
        [Tooltip("Seconds it waits behind the player for them to turn round before lunging anyway.")]
        public float lungeAfter = 3f;
        public float scareSeconds = 2.4f;
        [Tooltip("Seconds into the lunge before the game over (fade to black, end menu) starts.")]
        public float gameOverAfter = 1.2f;
        [Tooltip("Hold the player in place during the lunge (head pinned, turned to face it), like the desk robot's grab.")]
        public bool holdPlayer = true;
        [Tooltip("Roughly how long (seconds) it takes to pull the player's head back to where it was grabbed.")]
        public float holdPullSeconds = 0.15f;

        /// <summary>Other systems can keep it away (each adds one while it must stay hidden).</summary>
        public static int Blockers;

        /// <summary>How far away it will appear next.</summary>
        public float NextDistance => _distance;
        public bool IsShowing => _showing;

        Transform _head;
        Renderer[] _renderers;
        readonly List<(Renderer r, int index, Color baseColor, Color emission)> _materials = new List<(Renderer, int, Color, Color)>();
        MaterialPropertyBlock _mpb;
        bool _showing;
        float _distance;
        Vector3 _spot;
        float _floorY;

        // heartbeat
        bool _hbActive;
        float _hbUrgency, _hbVolume, _hbNext, _hbBaseVolume = 1f;

        // light tracking
        readonly List<Light> _lights = new List<Light>();
        readonly Dictionary<Light, (Vector3 pos, Vector3 fwd)> _lastLight = new Dictionary<Light, (Vector3, Vector3)>();
        readonly Dictionary<Light, (Vector3 vel, Vector3 turn)> _lightVel = new Dictionary<Light, (Vector3, Vector3)>();
        float _nextLightScan;
        float _beamHold;
        Vector3 _lastBeamFwd;
        float _beamTurnSpeed;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        enum Outcome { Timeout, Flashlight, OtherLight, Blocked }

        void Awake()
        {
            if (model == null) model = transform.childCount > 0 ? transform.GetChild(0) : transform;
            if (animator == null) animator = model.GetComponentInChildren<Animator>(true);
            _renderers = model.GetComponentsInChildren<Renderer>(true);
            _mpb = new MaterialPropertyBlock();
            foreach (var r in _renderers)
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    _materials.Add((r, i,
                        m.HasProperty(BaseColorId) ? m.GetColor(BaseColorId) : Color.white,
                        m.HasProperty(EmissionId) ? m.GetColor(EmissionId) : Color.black));
                }
            }
            if (heartbeat != null) _hbBaseVolume = heartbeat.volume;
            _distance = startDistance;
            Hide();
        }

        void OnDisable()
        {
            if (flashlight != null) flashlight.flicker = 1f;
            if (_holding) ReleasePlayer();
        }

        Transform Head
        {
            get
            {
                if (_head == null && Camera.main != null) _head = Camera.main.transform;
                return _head;
            }
        }

        /// <summary>Kept away: before the story starts, while a record (or the handler after it) is playing, and once the
        /// story has ended. It only comes while the director is waiting for the next record.</summary>
        bool Blocked => Blockers > 0 || Head == null || (director != null && !director.IsWaitingForRecord);

        IEnumerator Start()
        {
            // wait for the story to start, then a random while longer (if that runs out mid-record, Cycle waits for it to end)
            while (Blocked) yield return new WaitForSeconds(1f);
            yield return new WaitForSeconds(Random.Range(startDelay.x, startDelay.y));
            while (true) yield return Cycle();
        }

        // ------------------------------------------------------------------ the loop

        IEnumerator Cycle()
        {
            if (Blocked) { yield return new WaitForSeconds(1f); yield break; }
            if (_distance < jumpscareDistance - 0.01f) { yield return Jumpscare(); yield break; }
            if (!FindSpot(_distance, out var spot)) { yield return new WaitForSeconds(0.5f); yield break; }

            Appear(spot);
            StartHeartbeat();
            _beamHold = 0f;
            var outcome = Outcome.Timeout;
            float left = presentSeconds;
            while (true)
            {
                outcome = Outcome.Timeout;
                while (left > 0f)
                {
                    left -= Time.deltaTime;
                    FacePlayer();
                    if (Blocked) { outcome = Outcome.Blocked; break; }
                    // the beam has to stay on it for a moment (a wrist flick passing over it doesn't count)
                    FlashlightThreat(out bool lit);
                    _beamHold = lit ? _beamHold + Time.deltaTime : Mathf.Max(0f, _beamHold - Time.deltaTime * 2f);
                    if (_beamHold >= flashlightHoldSeconds) { outcome = Outcome.Flashlight; break; }
                    if (LitSoon(ChestOf(_spot))) { outcome = Outcome.OtherLight; break; }
                    yield return null;
                }
                if (outcome != Outcome.OtherLight) break;

                // another light is coming: gone before it arrives, back in the same spot once it has passed
                yield return Fade(lightFadeSeconds, false);
                float waited = 0f;
                while (waited < maxLightWait && (LitSoon(ChestOf(_spot)) || SpotVisible(_spot) || Blocked))
                {
                    waited += Time.deltaTime;
                    yield return null;
                }
                if (waited >= maxLightWait || Blocked) { outcome = Outcome.Timeout; break; }
                Appear(_spot);
            }

            switch (outcome)
            {
                case Outcome.Flashlight:
                    // Gradually slow and fade the player's heartbeat
                    StopHeartbeat(2.5f);
                    if (body != null && vanishClip != null) body.PlayOneShot(vanishClip);
                    yield return Fade(flashlightFadeSeconds, true);
                    //StopHeartbeat();
                    _distance = startDistance;
                    yield return new WaitForSeconds(Random.Range(resetDelay.x, resetDelay.y));
                    break;
                case Outcome.Blocked:
                    yield return Fade(_showing && SpotVisible(_spot) ? leaveFadeSeconds : 0f, false);
                    StopHeartbeat();
                    break;
                default:
                    // left alone: it goes (out of sight if it can) and comes back closer
                    if (_showing) yield return Fade(SpotVisible(_spot) ? leaveFadeSeconds : 0f, false);
                    StopHeartbeat();
                    _distance -= approachStep;
                    yield return new WaitForSeconds(Random.Range(reappearDelay.x, reappearDelay.y));
                    break;
            }
        }

        IEnumerator Jumpscare()
        {
            // right behind the player, out of sight (if there's a dark enough spot there; otherwise straight to the lunge)
            float waitedForSpot = 0f;
            Vector3 spot = default;
            bool behind;
            while (!(behind = FindSpot(1.1f, out spot, 0.5f)) && waitedForSpot < 4f)
            {
                if (Blocked) yield break;
                waitedForSpot += 0.25f;
                yield return new WaitForSeconds(0.25f);
            }
            StartHeartbeat();
            _hbUrgency = 1f;
            if (behind)
            {
                Appear(spot);
                for (float t = 0f; t < lungeAfter && !SpotVisible(_spot); t += Time.deltaTime)
                {
                    FacePlayer();
                    if (Blocked) { Hide(); StopHeartbeat(); yield break; }
                    yield return null;
                }
            }
            else yield return new WaitForSeconds(1.2f);   // just the racing heartbeat first

            // lunge into their face
            var head = Head;
            Vector3 fwd = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.ProjectOnPlane(head.up, Vector3.up);
            fwd.Normalize();
            Vector3 at = head.position + fwd * faceDistance;
            float floor = FloorBelow(head.position, _floorY);
            at.y = floor + Mathf.Clamp(head.position.y - floor - lungeHeadHeight, -maxHeightShift, maxHeightShift);
            Appear(at);
            model.rotation = Quaternion.LookRotation(-fwd, Vector3.up);
            if (animator != null && !string.IsNullOrEmpty(jumpscareState)) animator.PlayInFixedTime(jumpscareState, 0, jumpscareStartSeconds);
            if (holdPlayer) StartCoroutine(HoldPlayer(head.position));
            if (scareClip != null)
            {
                if (heartbeat != null) heartbeat.PlayOneShot(scareClip, 1f / Mathf.Max(0.05f, _hbBaseVolume));
                else if (body != null) body.PlayOneShot(scareClip);
            }
            StopHeartbeat(0.3f);
            bool killed = false;
            for (float t = 0f; t < scareSeconds; t += Time.deltaTime)
            {
                if (flashlight != null) flashlight.flicker = Random.value < 0.5f ? Random.Range(0f, 0.3f) : 1f;
                // it kills the player: the game over fade starts while its face is still in theirs
                if (!killed && t >= gameOverAfter && director != null) { director.GameOverFromElsewhere(); killed = true; }
                yield return null;
            }
            if (flashlight != null) flashlight.flicker = 1f;
            // stay put behind the black screen until the player picks Continue (or the scene restarts)
            while (killed && director != null && director.IsFinished) yield return null;
            ReleasePlayer();
            Hide();
            _distance = startDistance;
            yield return new WaitForSeconds(Random.Range(afterScareDelay.x, afterScareDelay.y));
        }

        // ------------------------------------------------------------------ holding the player (like the desk robot's grab)

        bool _holding;
        Transform _holdOffset, _holdOrigin;
        Vector3 _holdOffsetStart, _holdOriginPos;
        Quaternion _holdOriginRot;

        /// <summary>
        /// Pins the player's head where it was when it lunged and keeps them turned to its skull: their view rides on
        /// the camera offset (the rig stays on the floor), so walking or leaning away does nothing. Undone by
        /// <see cref="ReleasePlayer"/>.
        /// </summary>
        IEnumerator HoldPlayer(Vector3 pin)
        {
            var origin = FindFirstObjectByType<Unity.XR.CoreUtils.XROrigin>();
            if (origin == null || origin.Camera == null || origin.CameraFloorOffsetObject == null) yield break;
            var cam = origin.Camera.transform;
            _holdOffset = origin.CameraFloorOffsetObject.transform;
            _holdOffsetStart = _holdOffset.localPosition;
            _holdOrigin = origin.transform;
            _holdOriginPos = _holdOrigin.position; _holdOriginRot = _holdOrigin.rotation;
            VXR.Seat.HoldPosition = true;
            var skull = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            _holding = true;
            while (_holding)
            {
                float k = 1f - Mathf.Exp(-Time.deltaTime / Mathf.Max(0.01f, holdPullSeconds / 3f));
                _holdOffset.position += (pin - cam.position) * k;
                Vector3 face = (skull != null ? skull.position : model.position + Vector3.up * lungeHeadHeight) - cam.position;
                float yaw = Vector3.SignedAngle(Vector3.ProjectOnPlane(cam.forward, Vector3.up),
                                                Vector3.ProjectOnPlane(face, Vector3.up), Vector3.up);
                origin.RotateAroundCameraUsingOriginUp(yaw * k);
                yield return null;
            }
        }

        /// <summary>Puts the player back where they were before the hold (for Continue).</summary>
        void ReleasePlayer()
        {
            _holding = false;
            if (_holdOffset != null) { _holdOffset.localPosition = _holdOffsetStart; _holdOffset = null; }
            if (_holdOrigin != null) { _holdOrigin.SetPositionAndRotation(_holdOriginPos, _holdOriginRot); _holdOrigin = null; }
            VXR.Seat.HoldPosition = false;
        }

        // ------------------------------------------------------------------ showing and hiding

        void Appear(Vector3 floorPoint)
        {
            Remember(floorPoint);
            _spot = floorPoint;
            _floorY = floorPoint.y;
            model.position = floorPoint;
            FacePlayer(true);
            SetFade(1f);
            foreach (var r in _renderers) if (r != null) r.enabled = true;
            if (animator != null)
            {
                animator.enabled = true;
                if (!string.IsNullOrEmpty(standState)) animator.Play(standState, 0, 0f);
            }
            _showing = true;
        }

        void Hide()
        {
            foreach (var r in _renderers) if (r != null) r.enabled = false;
            if (animator != null) animator.enabled = false;
            _showing = false;
        }

        /// <summary>Fades it to black (into the dark), then hides it. With <paramref name="guardBeam"/> the flashlight
        /// flickers whenever its beam is on it meanwhile, so it's never actually lit.</summary>
        IEnumerator Fade(float seconds, bool guardBeam)
        {
            if (!_showing) yield break;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                SetFade(1f - t / seconds);
                if (guardBeam && flashlight != null)
                {
                    FlashlightThreat(out bool onIt);
                    flashlight.flicker = onIt ? (Random.value < 0.75f ? 0f : Random.Range(0.05f, 0.2f)) : 1f;
                }
                yield return null;
            }
            if (flashlight != null) flashlight.flicker = 1f;
            Hide();
        }

        void SetFade(float k)
        {
            foreach (var (r, i, baseColor, emission) in _materials)
            {
                if (r == null) continue;
                r.GetPropertyBlock(_mpb, i);
                var c = baseColor * k; c.a = baseColor.a;
                _mpb.SetColor(BaseColorId, c);
                _mpb.SetColor(EmissionId, emission * k);
                r.SetPropertyBlock(_mpb, i);
            }
        }

        void FacePlayer(bool snap = false)
        {
            var head = Head;
            if (head == null || model == null) return;
            Vector3 to = Vector3.ProjectOnPlane(head.position - model.position, Vector3.up);
            if (to.sqrMagnitude < 1e-4f) return;
            var want = Quaternion.LookRotation(to, Vector3.up);
            model.rotation = snap ? want : Quaternion.RotateTowards(model.rotation, want, 90f * Time.deltaTime);
        }

        // ------------------------------------------------------------------ where it can be

        static Vector3 ChestOf(Vector3 floorPoint) => floorPoint + Vector3.up * 1.1f;

        readonly List<Vector3> _recent = new List<Vector3>();

        /// <summary>
        /// A dark floor point out of the player's view, in their room, about <paramref name="distance"/> away; never one
        /// of its last few spots if anywhere else will do. When nothing is that far out (a small room), any of the
        /// farthest good spots closer in, at random.
        /// </summary>
        bool FindSpot(float distance, out Vector3 spot, float tolerance = -1f)
        {
            spot = default;
            if (spawnPoints == null || spawnPoints.Length == 0 || Head == null) return false;
            if (tolerance < 0f) tolerance = distanceTolerance;
            var head = Head.position;
            var room = RoomOf(head);
            var picks = new List<Vector3>();
            for (int pass = 0; pass < 2 && picks.Count == 0; pass++)
            {
                float tol = tolerance * (pass + 1);
                foreach (var p in spawnPoints)
                    if (Mathf.Abs(FlatDistance(p, head) - distance) <= tol && Good(p, room)) picks.Add(p);
            }
            // not where it has just been
            picks = picks.FindAll(p => !NearRecent(p, _recent.Count));
            if (picks.Count < 3 && distance > jumpscareDistance)
            {
                // little or nothing new that far out (a small room): add the farthest good spots closer in
                var closer = new List<(Vector3 p, float d)>();
                foreach (var p in spawnPoints)
                {
                    float d = FlatDistance(p, head);
                    if (d >= jumpscareDistance && d <= distance && !NearRecent(p, _recent.Count) && !picks.Contains(p) && Good(p, room)) closer.Add((p, d));
                }
                float far = 0f;
                foreach (var c in closer) far = Mathf.Max(far, c.d);
                foreach (var c in closer) if (c.d >= far - approachStep) picks.Add(c.p);
            }
            if (picks.Count == 0)
            {
                // everywhere good is somewhere it has just been: anywhere but the very last spot
                foreach (var p in spawnPoints)
                {
                    float d = FlatDistance(p, head);
                    if (d >= Mathf.Min(jumpscareDistance, distance - tolerance) && d <= distance + tolerance && !NearRecent(p, 1) && Good(p, room)) picks.Add(p);
                }
            }
            if (picks.Count == 0) return false;
            spot = picks[Random.Range(0, picks.Count)];
            return true;
        }

        /// <summary>Where it has been (coming back to the same spot after a passing light doesn't count twice).</summary>
        void Remember(Vector3 floorPoint)
        {
            if (_recent.Count > 0 && (_recent[_recent.Count - 1] - floorPoint).sqrMagnitude < 1e-4f) return;
            _recent.Add(floorPoint);
            while (_recent.Count > Mathf.Max(1, rememberSpots)) _recent.RemoveAt(0);
        }

        bool Good(Vector3 p, int room) => InRoom(room, p) && !SpotVisible(p) && InTheOpen(p) && Dark(p);

        static float FlatDistance(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

        /// <summary>Within <see cref="sameSpotRadius"/> of one of its last <paramref name="last"/> spots?</summary>
        bool NearRecent(Vector3 p, int last)
        {
            for (int i = Mathf.Max(0, _recent.Count - last); i < _recent.Count; i++)
                if (FlatDistance(p, _recent[i]) < sameSpotRadius) return true;
            return false;
        }

        /// <summary>The room the player is in (index into <see cref="rooms"/>), the nearest if between two; -1 = no rooms set.</summary>
        int RoomOf(Vector3 p)
        {
            if (rooms == null || rooms.Length == 0) return -1;
            int best = 0; float bestD = float.MaxValue;
            for (int i = 0; i < rooms.Length; i++)
            {
                var b = rooms[i];
                var flat = new Vector3(p.x, b.center.y, p.z);
                float d = b.Contains(flat) ? 0f : Vector3.Distance(b.ClosestPoint(flat), flat);
                if (d < bestD) { bestD = d; best = i; }
            }
            return best;
        }

        bool InRoom(int room, Vector3 p)
        {
            if (room < 0) return true;
            var b = rooms[room];
            return b.Contains(new Vector3(p.x, b.center.y, p.z));
        }

        /// <summary>Would any part of it be in either eye's view at this floor point?</summary>
        bool SpotVisible(Vector3 p)
        {
            const float margin = 0.15f;
            return EyeVisibilityCones.IsSphereVisible(p + Vector3.up * 0.4f, bodyRadius + margin)
                || EyeVisibilityCones.IsSphereVisible(p + Vector3.up * 1.05f, bodyRadius + margin)
                || EyeVisibilityCones.IsSphereVisible(p + Vector3.up * 1.7f, bodyRadius + margin);
        }

        /// <summary>The player could see it from where they stand by turning round (nothing in between).</summary>
        bool InTheOpen(Vector3 p)
        {
            var head = Head.position;
            return Clear(head, p + Vector3.up * 1.6f) && Clear(head, p + Vector3.up * 0.9f);
        }

        bool Dark(Vector3 p)
        {
            var chest = ChestOf(p);
            if (BakedLight(chest) > maxBakedLight) return false;
            if (LitSoon(chest)) return false;
            if (FlashlightThreatAt(chest, out _)) return false;
            return true;
        }

        float BakedLight(Vector3 point)
        {
            if (LightsOut.IsDark) return 0f;
            if (LightmapSettings.lightProbes == null || LightmapSettings.lightProbes.count == 0) return 0f;
            LightProbes.GetInterpolatedProbe(point, null, out SphericalHarmonicsL2 sh);
            var dir = Head != null ? (Head.position - point).normalized : Vector3.up;
            var res = new Color[1];
            sh.Evaluate(new[] { dir }, res);
            return res[0].r * 0.3f + res[0].g * 0.59f + res[0].b * 0.11f;
        }

        bool Clear(Vector3 a, Vector3 b)
        {
            var d = b - a;
            float len = d.magnitude;
            if (len < 1e-3f) return true;
            foreach (var h in Physics.RaycastAll(a, d / len, len, ~0, QueryTriggerInteraction.Ignore))
            {
                if (IsSeeThrough(h.collider)) continue;
                if (model != null && h.collider.transform.IsChildOf(model)) continue;
                if (Head != null && h.collider.transform.root == Head.root) continue;   // the player's own body and hands
                if (flashlight != null && h.collider.transform.IsChildOf(flashlight.transform)) continue;
                return false;
            }
            return true;
        }

        bool IsSeeThrough(Collider c)
        {
            if (seeThrough == null) return false;
            foreach (var s in seeThrough) if (s == c) return true;
            return false;
        }

        float FloorBelow(Vector3 from, float fallback)
        {
            foreach (var h in Physics.RaycastAll(from, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore))
                if (Head == null || h.collider.transform.root != Head.root) return h.point.y;
            return fallback;
        }

        // ------------------------------------------------------------------ lights

        /// <summary>Is the beam about to reach it (or on it already)?</summary>
        bool FlashlightThreat(out bool onIt) => FlashlightThreatAt(ChestOf(_spot), out onIt);

        bool FlashlightThreatAt(Vector3 chest, out bool onIt)
        {
            onIt = false;
            if (flashlight == null || !flashlight.IsOn || flashlight.beam == null) return false;
            var beam = flashlight.beam.transform;
            Vector3 to = chest - beam.position;
            float dist = to.magnitude;
            if (dist > flashlight.beam.range + bodyRadius) return false;
            float angle = Vector3.Angle(beam.forward, to);
            float body = Mathf.Atan2(bodyRadius + 0.5f, Mathf.Max(dist, 0.01f)) * Mathf.Rad2Deg;   // half its width and height
            float edge = angle - body - flashlight.beam.spotAngle * 0.5f;                       // <= 0: the beam is on it
            float margin = Mathf.Max(warnDegrees, _beamTurnSpeed * flashlightFadeSeconds * 1.3f);
            if (edge > margin) return false;
            if (!Clear(beam.position, chest)) return false;
            onIt = edge <= 0f;
            return true;
        }

        /// <summary>Is (or will, within <see cref="lightLookAhead"/>) a light other than the flashlight be on this point?</summary>
        bool LitSoon(Vector3 point)
        {
            foreach (var l in _lights)
            {
                if (l == null || !l.isActiveAndEnabled || l.intensity <= 0f) continue;
                Vector3 pos = l.transform.position, fwd = l.transform.forward;
                if (Lit(l, pos, fwd, point)) return true;
                if (_lightVel.TryGetValue(l, out var v) && (v.vel.sqrMagnitude > 1e-4f || v.turn.sqrMagnitude > 1e-6f))
                {
                    var fwdAhead = (fwd + v.turn * lightLookAhead).normalized;
                    if (Lit(l, pos + v.vel * lightLookAhead, fwdAhead, point)) return true;
                }
            }
            return false;
        }

        bool Lit(Light l, Vector3 pos, Vector3 fwd, Vector3 point)
        {
            Vector3 to = point - pos;
            float d = to.magnitude;
            if (d > l.range + bodyRadius) return false;
            float spot = 1f;
            if (l.type == LightType.Spot)
            {
                float body = Mathf.Atan2(bodyRadius + 0.5f, Mathf.Max(d, 0.01f)) * Mathf.Rad2Deg;
                float angle = Vector3.Angle(fwd, to) - body;
                if (angle > l.spotAngle * 0.5f) return false;
                spot = angle < l.innerSpotAngle * 0.5f ? 1f : 0.5f;
            }
            float r = Mathf.Clamp01(d / Mathf.Max(0.01f, l.range));
            float falloff = Mathf.Pow(Mathf.Clamp01(1f - r * r * r * r), 2f);
            float level = l.intensity * spot * falloff / Mathf.Max(d * d, 0.25f);
            if (level < maxRealtimeLight) return false;
            return Clear(pos, point);
        }

        void ScanLights()
        {
            _lights.Clear();
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type == LightType.Directional) continue;               // the moon lights the street, not the room
                if (l.bakingOutput.isBaked && l.bakingOutput.lightmapBakeType == LightmapBakeType.Baked) continue;   // in the probes
                if (flashlight != null && l == flashlight.beam) continue;
                if (l.GetComponentInParent<FireflyHint>() != null) continue;
                _lights.Add(l);
            }
        }

        void Update()
        {
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            if (Time.unscaledTime >= _nextLightScan) { ScanLights(); _nextLightScan = Time.unscaledTime + 2f; }
            foreach (var l in _lights)
            {
                if (l == null) continue;
                var now = (l.transform.position, l.transform.forward);
                if (_lastLight.TryGetValue(l, out var last))
                {
                    var vel = (now.position - last.pos) / dt;
                    if (vel.magnitude > 60f) vel = Vector3.zero;   // a jump (the truck going back to the start of the road)
                    _lightVel[l] = (vel, (now.forward - last.fwd) / dt);
                }
                _lastLight[l] = now;
            }
            if (flashlight != null && flashlight.beam != null)
            {
                var f = flashlight.beam.transform.forward;
                float turn = _lastBeamFwd == Vector3.zero ? 0f : Vector3.Angle(_lastBeamFwd, f) / dt;
                _beamTurnSpeed = Mathf.Lerp(_beamTurnSpeed, turn, 1f - Mathf.Exp(-dt * 12f));
                _lastBeamFwd = f;
            }
            UpdateHeartbeat(Time.deltaTime);
        }

        // ------------------------------------------------------------------ heartbeat

        void StartHeartbeat()
        {
            if (!_hbActive) { _hbUrgency = 0f; _hbNext = 0f; }
            _hbActive = true;
        }

        void StopHeartbeat(float fadeSeconds = -1f)
        {
            _hbActive = false;
            if (fadeSeconds >= 0f) _hbFadeOverride = fadeSeconds;
        }

        float _hbFadeOverride = -1f;

        void UpdateHeartbeat(float dt)
        {
            if (heartbeat == null || heartbeatClip == null) return;
            if (_hbActive)
            {
                _hbVolume = Mathf.MoveTowards(_hbVolume, 1f, dt / 0.3f);
                _hbUrgency = Mathf.MoveTowards(_hbUrgency, 1f, dt / Mathf.Max(0.1f, heartbeatRampSeconds));
                _hbFadeOverride = -1f;
            }
            else
            {
                float fade = _hbFadeOverride >= 0f ? _hbFadeOverride : heartbeatFadeSeconds;
                _hbVolume = Mathf.MoveTowards(_hbVolume, 0f, dt / Mathf.Max(0.05f, fade));
                // Gradually reduce heartbeat pace after flashlight success
                float slowdown = _hbFadeOverride == 2.5f
                    ? 2.5f
                    : heartbeatFadeSeconds * 2f;
                //_hbUrgency = Mathf.MoveTowards(_hbUrgency, 0f, dt / (heartbeatFadeSeconds * 2f));
                _hbUrgency = Mathf.MoveTowards(_hbUrgency, 0f, dt / Mathf.Max(0.05f, slowdown));
            }
            if (_hbVolume <= 0f) return;
            _hbNext -= dt;
            if (_hbNext > 0f) return;
            float bpm = Mathf.Lerp(heartbeatStartBpm, heartbeatPeakBpm, Mathf.SmoothStep(0f, 1f, _hbUrgency));
            _hbNext = 60f / bpm;
            heartbeat.PlayOneShot(heartbeatClip, _hbVolume * (0.75f + 0.25f * _hbUrgency));
        }
    }
}
