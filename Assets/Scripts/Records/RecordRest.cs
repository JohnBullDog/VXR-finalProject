using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace VXR
{
    /// <summary>
    /// Keeps a record exactly where it was placed (kinematic) until it's first picked up, so the records sit neatly
    /// in the crate at start. After that it's a normal physics object: let go of it and it falls.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class RecordRest : MonoBehaviour
    {
        Rigidbody _rb;
        XRBaseInteractable _interactable;

        void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _interactable = GetComponent<XRBaseInteractable>();
            _rb.isKinematic = true;
            if (_interactable != null) _interactable.selectExited.AddListener(OnReleased);
        }

        void OnDestroy()
        {
            if (_interactable != null) _interactable.selectExited.RemoveListener(OnReleased);
        }

        // Runs after XRGrabInteractable has restored the rigidbody state it cached on grab (kinematic), so this wins.
        void OnReleased(SelectExitEventArgs args) => _rb.isKinematic = false;
    }
}
