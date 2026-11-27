using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace VXR
{
    /// <summary>Socket that only accepts records (objects with a <see cref="RecordData"/>).</summary>
    public class RecordSocketInteractor : XRSocketInteractor
    {
        public override bool CanHover(IXRHoverInteractable interactable) =>
            base.CanHover(interactable) && interactable.transform.GetComponent<RecordData>() != null;

        public override bool CanSelect(IXRSelectInteractable interactable) =>
            base.CanSelect(interactable) && interactable.transform.GetComponent<RecordData>() != null;
    }
}
