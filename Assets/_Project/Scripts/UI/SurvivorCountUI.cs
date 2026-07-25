using UnityEngine;
using UnityEngine.UI;
using AngleZero.Team;

namespace AngleZero.UI
{
    /// <summary>
    /// §18 HUD, formally synced in Phase 3 Step 3-7: shows how many of each side are currently
    /// alive, read directly from <see cref="TeamRoster.AliveCount"/> -- the single source of truth
    /// spec §20.17 already established, never a fixed value, Scene object count, or the legacy
    /// Phase 1/2 MatchManager's own single-combatant-per-side bookkeeping.
    ///
    /// Previously (Fix 12) this held two explicit HealthComponent[] arrays wired to exactly one
    /// Attacker (the Player) and one Defender (the original single Bot) -- a Phase 1 1v1
    /// placeholder that never reflected the formal 3v3 roster Step 3-2 introduced. Replaced
    /// outright rather than kept as a fallback: nothing in the real scene needs the old array path
    /// once TeamRoster exists, and keeping both would risk the exact "二重表示"/"旧ロジックへ戻る"
    /// failure mode spec explicitly warns against.
    /// </summary>
    public class SurvivorCountUI : MonoBehaviour
    {
        [SerializeField] private TeamRoster roster;
        [SerializeField] private Text countText;

        private void Update()
        {
            Tick();
        }

        /// <summary>Exposed separately from Update so tests can drive it deterministically. A
        /// plain per-frame read of TeamRoster.AliveCount (not an event subscription) -- spec
        /// explicitly permits this ("毎フレームAliveCountを読むだけの軽量表示は許可"), and
        /// TeamRoster's own bookkeeping is already O(team size) with no Scene scan, so there's no
        /// meaningful cost to avoid by adding event-subscription plumbing TeamRoster doesn't
        /// otherwise expose.</summary>
        public void Tick()
        {
            if (countText == null || roster == null)
                return;

            countText.text = $"{roster.AliveCount(TeamId.Attackers)} vs {roster.AliveCount(TeamId.Defenders)}";
        }
    }
}
