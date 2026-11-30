using UnityEngine;
using UnityEngine.Events;
using UnityEngine.XR.Interaction.Toolkit;

namespace VXR
{
    /// <summary>
    /// The turntable: when a record is seated in its socket the record spins and the record's On Play event fires;
    /// taking it off fires On Stop. Also raises player-level events for anything that cares which record is on.
    /// </summary>
    [RequireComponent(typeof(RecordSocketInteractor))]
    public class RecordPlayer : MonoBehaviour
    {
        [Tooltip("Revolutions per minute while a record is on.")]
        public float rpm = 33.3f;
        [Tooltip("Spun while playing; the socket keeps the record attached to it. Defaults to the socket's attach transform.")]
        public Transform spinTransform;

        [System.Serializable] public class RecordEvent : UnityEvent<string> { }
        public RecordEvent onRecordStarted = new RecordEvent();
        public UnityEvent onRecordStopped = new UnityEvent();

        RecordSocketInteractor _socket;
        RecordData _playing;
        public RecordData Playing => _playing;
        public RecordSocketInteractor Socket => _socket != null ? _socket : GetComponent<RecordSocketInteractor>();

        /// <summary>A record was put on the turntable (used by the Story Director).</summary>
        public event System.Action<RecordData> RecordSeated;

        void Awake()
        {
            _socket = GetComponent<RecordSocketInteractor>();
            if (spinTransform == null && _socket != null) spinTransform = _socket.attachTransform;
            _socket.selectEntered.AddListener(OnSeated);
            _socket.selectExited.AddListener(OnRemoved);
        }

        void OnDestroy()
        {
            if (_socket == null) return;
            _socket.selectEntered.RemoveListener(OnSeated);
            _socket.selectExited.RemoveListener(OnRemoved);
        }

        void OnSeated(SelectEnterEventArgs args) => Play(args.interactableObject.transform.GetComponent<RecordData>());
        void OnRemoved(SelectExitEventArgs args) => Stop();

        void Update()
        {
            if (_playing != null && spinTransform != null)
                spinTransform.Rotate(0f, rpm * 6f * Time.deltaTime, 0f, Space.Self);
        }

        /// <summary>Starts a record's events (called by the socket; public for testing / scripting).</summary>
        public void Play(RecordData record)
        {
            if (record == _playing) return;
            Stop();
            _playing = record;
            if (record == null) return;
            record.onPlay.Invoke();
            onRecordStarted.Invoke(record.title);
            RecordSeated?.Invoke(record);
        }

        public void Stop()
        {
            if (_playing == null) return;
            var r = _playing;
            _playing = null;
            r.onStop.Invoke();
            onRecordStopped.Invoke();
        }
    }
}
