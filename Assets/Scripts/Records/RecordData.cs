using UnityEngine;
using UnityEngine.Events;

namespace VXR
{
    /// <summary>
    /// A record that can be put on the record player. Hook anything up to On Play / On Stop in the Inspector
    /// (sounds, lights, animations...). On Play fires when it's seated on the turntable, On Stop when it's taken off.
    /// </summary>
    public class RecordData : MonoBehaviour
    {
        public string title = "Record";
        [TextArea] public string description;
        public UnityEvent onPlay = new UnityEvent();
        public UnityEvent onStop = new UnityEvent();
    }
}
