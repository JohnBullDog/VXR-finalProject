using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace VXR
{
    /// <summary>Socket that only accepts records (objects with a <see cref="RecordData"/>).</summary>
    public class RecordSocketInteractor : XRSocketInteractor
    {
        [Tooltip("Off: new records can't be put on (the Story Director turns this off while the robot is talking, " +
                 "during a jumpscare and after an ending). A record that's already on stays on.")]
        public bool acceptRecords = true;

        bool Allowed(IXRInteractable interactable) =>
            interactable.transform.GetComponent<RecordData>() != null &&
            (acceptRecords || (interactable is IXRSelectInteractable s && IsSelecting(s)));

        public override bool CanHover(IXRHoverInteractable interactable) =>
            base.CanHover(interactable) && Allowed(interactable);

        public override bool CanSelect(IXRSelectInteractable interactable) =>
            base.CanSelect(interactable) && Allowed(interactable);
    }
}
