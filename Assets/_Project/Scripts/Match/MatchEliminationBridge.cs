using UnityEngine;
using AngleZero.Combat;

namespace AngleZero.Match
{
    /// <summary>
    /// Wires "a side's combatant died" to MatchManager's elimination notifications (spec §7.2's
    /// third win condition). This has to happen in Start() rather than via the Editor bootstrap
    /// that wires everything else, because C# event subscriptions aren't serialized fields --
    /// they don't survive from edit time into a Play session, so the subscription itself has to
    /// happen at runtime even though the object references are set up ahead of time.
    /// </summary>
    public class MatchEliminationBridge : MonoBehaviour
    {
        [SerializeField] private MatchManager matchManager;
        [SerializeField] private HealthComponent attackerHealth;
        [SerializeField] private HealthComponent defenderHealth;

        private void Start()
        {
            if (attackerHealth != null)
                attackerHealth.Died += matchManager.NotifyAttackersEliminated;

            if (defenderHealth != null)
                defenderHealth.Died += matchManager.NotifyDefendersEliminated;
        }
    }
}
