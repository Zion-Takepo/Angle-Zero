using UnityEngine;
using AngleZero.Combat;

namespace AngleZero.Team
{
    /// <summary>
    /// Phase 3 §20.2/§20.17: the formal team-affiliation component every combat participant
    /// carries. This -- not GameObject name, Tag, Layer, or Hierarchy position -- is the single
    /// source of truth other systems (PlayerCombat, BotAI, WeaponController) must consult for
    /// friend-or-foe checks.
    ///
    /// <see cref="ActorId"/> is an explicit, authored identifier (e.g. "attacker_player"), never
    /// derived from the GameObject's name at runtime -- Step 3-2 will rename/duplicate these
    /// objects for the full 3v3 roster, and a name-derived ID would silently break the moment
    /// that happens.
    /// </summary>
    public class TeamMember : MonoBehaviour
    {
        [SerializeField] private string actorId;
        [SerializeField] private TeamId teamId = TeamId.Neutral;
        [SerializeField] private TeamRoster roster;

        private HealthComponent health;

        public string ActorId => actorId;
        public TeamId TeamId => teamId;

        // Lazily fetched (not Awake/Start): a sibling component on the same GameObject, so
        // GetComponent works whenever first asked regardless of Unity lifecycle timing, matching
        // the pattern already used throughout Combat/AI/Player (WeaponController.OwnerHealth,
        // BotAI.OwnHealth, etc.).
        public HealthComponent Health => health ??= GetComponent<HealthComponent>();

        public bool IsAlive => Health == null || !Health.IsDead;

        private void Start()
        {
            if (roster != null)
                roster.Register(this);
        }

        private void OnDestroy()
        {
            if (roster != null)
                roster.Unregister(this);
        }
    }
}
