using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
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

        [Tooltip("The player must be sitting (at a Seat) to put a record on or take one off. " +
                 "Ignored if the scene has no Seat.")]
        public bool requireSeated = true;

        Seat _anySeat;
        readonly SeatedOnlyFilter _seatedOnly = new SeatedOnlyFilter();

        protected override void Start()
        {
            base.Start();
            _anySeat = FindFirstObjectByType<Seat>(FindObjectsInactive.Include);
            _seatedOnly.owner = this;
        }

        bool SeatOk => !requireSeated || _anySeat == null || Seat.PlayerIsSeated;

        bool Allowed(IXRInteractable interactable) =>
            interactable.transform.GetComponent<RecordData>() != null &&
            ((acceptRecords && SeatOk) || (interactable is IXRSelectInteractable s && IsSelecting(s)));

        public override bool CanHover(IXRHoverInteractable interactable) =>
            base.CanHover(interactable) && Allowed(interactable);

        public override bool CanSelect(IXRSelectInteractable interactable) =>
            base.CanSelect(interactable) && Allowed(interactable);

        // while a record is on, hands can only take it off when the player is seated
        protected override void OnSelectEntered(SelectEnterEventArgs args)
        {
            base.OnSelectEntered(args);
            if (args.interactableObject is XRBaseInteractable i) i.selectFilters.Add(_seatedOnly);
        }

        protected override void OnSelectExited(SelectExitEventArgs args)
        {
            base.OnSelectExited(args);
            if (args.interactableObject is XRBaseInteractable i) i.selectFilters.Remove(_seatedOnly);
        }

        class SeatedOnlyFilter : IXRSelectFilter
        {
            public RecordSocketInteractor owner;
            public bool canProcess => true;
            public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable) =>
                interactor is XRSocketInteractor || owner == null || owner.SeatOk;
        }
    }
}
