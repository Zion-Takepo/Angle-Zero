using UnityEngine;
using AngleZero.Combat;
using AngleZero.Input;
using AngleZero.Round;

namespace AngleZero.Player
{
    /// <summary>
    /// Dedicated peek button per spec §2.3: held down, offsets sideways by a fixed amount;
    /// released, snaps straight back to the cover position (no offset). The head anchor leans
    /// further out than the body anchor while peeking, which is what makes it possible for the
    /// body's line to a shooter to stay blocked by cover while the head's clears it (§2.4).
    /// Outside of peeking both anchors sit at zero offset, i.e. coincide with the character
    /// center -- matching §2.2's concentric zones.
    ///
    /// The offset is applied in world space (not the anchors' local space) so the lean direction
    /// stays tied to the cover's geometry and doesn't swing around as the character's aim/facing
    /// rotates -- lean-around-a-corner is about the wall, not which way you're currently looking.
    /// </summary>
    public class PeekController : MonoBehaviour
    {
        [SerializeField] private InputReader input;
        [SerializeField] private Transform bodyPivot;
        [SerializeField] private Transform headAnchor;
        [SerializeField] private float bodyPeekOffset = 0.5f;
        [SerializeField] private float headExtraPeekOffset = 0.3f;
        [SerializeField] private Vector3 peekWorldDirection = Vector3.right;

        // Phase 3 Step 3-3: optional round gate, same null-permissive pattern as PlayerController.
        [SerializeField] private Phase3RoundController roundController;

        private HealthComponent health;

        // Lazily fetched (not Awake/Start), matching PlayerController/DroneOperator's own pattern.
        // Null (no HealthComponent, e.g. existing test rigs) means "no death state to check".
        private HealthComponent Health => health ??= GetComponent<HealthComponent>();

        /// <summary>Phase 3 Step 3-4: whether the last Apply() call actually leaned (not just
        /// whether the button is currently held) -- Phase3BombController reads this to satisfy
        /// spec's "Peek等の強制姿勢中ではない" plant-start condition.</summary>
        public bool IsPeeking { get; private set; }

        private void Update()
        {
            // Phase 3 Step 3-7: a dead Player can no longer peek. PlayerController/DroneOperator
            // already guard their own actions on Health.IsDead; this component previously had
            // no such check at all (harmless while nothing renders post-death, but Step 3-7's own
            // explicit "Peek不可" spectating requirement makes it worth closing directly rather
            // than relying on that side effect).
            bool peeking = input != null && input.PeekHeld && (Health == null || !Health.IsDead);
            if (roundController != null && !roundController.ActionsAllowed)
                peeking = false;
            Apply(peeking);
        }

        /// <summary>Applies (or clears) the peek offset. Split out from Update so tests can drive
        /// it deterministically without needing a live InputReader.</summary>
        public void Apply(bool peeking)
        {
            IsPeeking = peeking;

            Vector3 direction = peekWorldDirection.normalized;
            Vector3 basePosition = transform.position;

            bodyPivot.position = peeking ? basePosition + direction * bodyPeekOffset : basePosition;
            headAnchor.position = peeking
                ? basePosition + direction * (bodyPeekOffset + headExtraPeekOffset)
                : basePosition;
        }
    }
}
