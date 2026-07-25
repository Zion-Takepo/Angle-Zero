using UnityEngine;
using AngleZero.Combat;
using AngleZero.Team;

namespace AngleZero.Objective
{
    /// <summary>
    /// Phase 3 §20.6: the formal Bomb-possession marker. Deliberately not tied to PlayerController
    /// -- Phase3BombController reads this component's own ActorId/HasBomb/Team/Health rather than
    /// assuming "the Player" specifically, so a future Carrier change (bomb drop/pickup, a
    /// different holder) only means moving this component, not rewriting the bomb system.
    /// <see cref="CarrierActorId"/> is an explicit, authored identifier (matching TeamMember's own
    /// ActorId convention), never derived from GameObject name.
    /// </summary>
    public class BombCarrier : MonoBehaviour
    {
        [SerializeField] private string carrierActorId;
        [SerializeField] private bool hasBombAtRoundStart = true;

        private bool hasBomb;
        private bool initialized;
        private TeamMember teamMember;
        private HealthComponent health;

        public string CarrierActorId => carrierActorId;
        public bool HasBomb => EnsureInitialized().hasBomb;

        // Lazily fetched (not Awake/Start), matching the pattern used throughout Combat/AI/Player/
        // Team. Null means "no team/health to check" for rigs that don't wire them.
        public TeamMember TeamMember => teamMember ??= GetComponent<TeamMember>();
        public HealthComponent Health => health ??= GetComponent<HealthComponent>();

        private BombCarrier EnsureInitialized()
        {
            if (!initialized)
            {
                initialized = true;
                hasBomb = hasBombAtRoundStart;
            }
            return this;
        }

        /// <summary>Only Phase3BombController calls this (on plant completion). Kept internal-by-
        /// convention rather than a public setter so nothing else can silently grant/revoke
        /// possession.</summary>
        public void ClearBomb()
        {
            EnsureInitialized();
            hasBomb = false;
        }
    }
}
