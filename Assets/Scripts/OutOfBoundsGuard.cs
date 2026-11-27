using UnityEngine;

namespace VXR
{
    /// <summary>
    /// Kill box: if the player falls under the map or ends up outside the playable area (hall + rooms),
    /// they're put back at the start position, facing down the hall. Checks the player's head (camera) position,
    /// so walking out through a gap in room-scale is caught as well as falling.
    /// Gizmos: green = playable area, red = kill plane.
    /// </summary>
    public class OutOfBoundsGuard : MonoBehaviour
    {
        [Tooltip("Playable area in world space (feet/head must stay inside).")]
        public Bounds playArea = new Bounds(new Vector3(-1f, 0.8f, 16f), new Vector3(7.5f, 5f, 34f));
        [Tooltip("Below this height the player is respawned (under the map).")]
        public float killY = -4f;

        [Header("Respawn")]
        public Vector3 respawnPosition = new Vector3(-0.9f, -1f, 1.4f);
        public float respawnYaw = 0f;
        [Tooltip("How long the player must be out of bounds before respawning (avoids triggering on a brief lean through a wall).")]
        public float graceSeconds = 0.4f;

        Transform _origin;     // the XR Origin transform that locomotion moves
        Camera _head;
        float _outFor;

        public int RespawnCount { get; private set; }

        void Start() => FindRig();

        void FindRig()
        {
            foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                if (mb.GetType().Name == "XROrigin") { _origin = mb.transform; break; }
            _head = Camera.main;
            if (_origin == null && _head != null) _origin = _head.transform.root;
        }

        void Update()
        {
            if (_origin == null || _head == null) { FindRig(); if (_origin == null || _head == null) return; }
            if (IsOutOfBounds(_head.transform.position, _origin.position))
            {
                _outFor += Time.deltaTime;
                if (_outFor >= graceSeconds) Respawn();
            }
            else _outFor = 0f;
        }

        public bool IsOutOfBounds(Vector3 head, Vector3 feet)
        {
            if (feet.y < killY || head.y < killY) return true;
            var flatHead = new Vector3(head.x, playArea.center.y, head.z);
            return !playArea.Contains(flatHead) || feet.y > playArea.max.y;
        }

        /// <summary>Moves the rig so the player's head is over the respawn point, facing respawnYaw.</summary>
        public void Respawn()
        {
            if (_origin == null || _head == null) FindRig();
            if (_origin == null) return;
            // turn the rig so the head's facing becomes respawnYaw
            float headYaw = _head != null ? _head.transform.eulerAngles.y : _origin.eulerAngles.y;
            Vector3 pivot = _head != null ? _head.transform.position : _origin.position;
            _origin.RotateAround(pivot, Vector3.up, respawnYaw - headYaw);
            // then move so the head is above the respawn point, feet on the floor
            Vector3 headFlat = _head != null ? _head.transform.position : _origin.position;
            Vector3 delta = new Vector3(respawnPosition.x - headFlat.x, 0f, respawnPosition.z - headFlat.z);
            _origin.position += delta;
            _origin.position = new Vector3(_origin.position.x, respawnPosition.y, _origin.position.z);
            var cc = _origin.GetComponent<CharacterController>();
            if (cc) { cc.enabled = false; cc.enabled = true; }      // reset controller state after the jump
            _outFor = 0f;
            RespawnCount++;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.2f, 1f, 0.3f, 0.6f);
            Gizmos.DrawWireCube(playArea.center, playArea.size);
            Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.35f);
            Gizmos.DrawCube(new Vector3(playArea.center.x, killY, playArea.center.z), new Vector3(playArea.size.x + 40f, 0.02f, playArea.size.z + 40f));
            Gizmos.color = Color.cyan;
            Gizmos.DrawSphere(respawnPosition, 0.15f);
        }
    }
}
