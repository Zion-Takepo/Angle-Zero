using UnityEngine;
using AngleZero.Objective;
using AngleZero.Team;

namespace AngleZero.Round
{
    /// <summary>
    /// Phase 3 Step 3-6: the single, scene-local evaluator of "has the round been won, by whom,
    /// and why" (spec §20.10-§20.16). Plain scene MonoBehaviour, no DontDestroyOnLoad/static
    /// state, matching every other Phase 3 controller's own reasoning (Step 3-9's Scene reload
    /// discards it for free).
    ///
    /// Deliberately does NOT own the outcome itself -- <see cref="Phase3RoundController"/> does
    /// (Winner/EndReason/TryDeclareRoundEnded), the same way Phase3BombController stayed the sole
    /// owner of BombState in Step 3-4/3-5 even once other components needed to react to it. This
    /// class only decides *which* winner/reason applies, by re-reading the current state of
    /// TeamRoster/Phase3BombController/Phase3RoundController fresh every call and applying spec's
    /// priority order -- it never reacts to a single event in isolation, so it never has to guess
    /// which of several independent systems' events fired "first" within a frame. Because every
    /// condition it checks is sticky (IsTeamEliminated, BombState.Defused/Exploded, RoundTimeExpired
    /// all stay true forever once set), evaluating priority-ordered conditions fresh each call is
    /// exactly equivalent to reacting to whichever one becomes true "first": if two become true in
    /// the same frame before this class gets a chance to run in between, it sees both at once and
    /// spec's own priority order (and the §20.15 simultaneous-wipe override below) decides the
    /// outcome deterministically regardless of which underlying system actually mutated its own
    /// state a few CPU cycles earlier.
    /// </summary>
    public class Phase3RoundOutcomeController : MonoBehaviour
    {
        [SerializeField] private Phase3RoundController roundController;
        [SerializeField] private Phase3BombController bombController;
        [SerializeField] private TeamRoster roster;

        private void Update()
        {
            Evaluate();
        }

        /// <summary>Exposed separately from Update so tests can drive it deterministically,
        /// matching every other Phase 3 controller's own Tick()/Evaluate() convention. No-op once
        /// the round is already decided (spec's "勝敗は一度だけ確定") -- checked here too, not just
        /// inside TryDeclareRoundEnded, so a decided round doesn't even bother re-deriving a
        /// (discarded) winner/reason every frame.</summary>
        public void Evaluate()
        {
            if (roundController == null || roundController.IsRoundDecided)
                return;

            switch (roundController.CurrentState)
            {
                case RoundState.Active:
                    EvaluatePrePlant();
                    break;
                case RoundState.BombPlanted:
                    EvaluatePostPlant();
                    break;
                // Initializing/Countdown: nothing can be won or lost yet.
                // Ended: already decided (or ended by some other future path); nothing left to evaluate.
            }
        }

        /// <summary>Spec §20.16's "Bomb未設置" priority (2. 防衛側全滅, 3. 攻撃側全滅, 4. 時間切れ --
        /// priority 1, "Bomb設置完了", is structural: the moment a plant completes,
        /// Phase3BombController synchronously advances RoundState to BombPlanted, so this method
        /// is simply never reached for that tick at all; EvaluatePostPlant takes over instead).
        /// Spec §20.15's simultaneous-wipe override (both teams eliminated at once -> Defenders
        /// win) is checked first, ahead of the single-team priority order, since naively checking
        /// "Defenders eliminated" first would otherwise silently award Attackers a win the spec
        /// explicitly carves out an exception for.</summary>
        private void EvaluatePrePlant()
        {
            if (roster == null)
                return;

            bool defendersEliminated = roster.IsTeamEliminated(TeamId.Defenders);
            bool attackersEliminated = roster.IsTeamEliminated(TeamId.Attackers);

            if (defendersEliminated && attackersEliminated)
            {
                // Independent judgment: RoundEndReason has no dedicated "both wiped" value, so the
                // existing AttackersEliminated (its only other Defenders-win mapping) is reused --
                // it remains literally true (the Attackers were, in fact, also eliminated) even
                // though this specific case is decided by §20.15's override rather than the normal
                // single-team priority check below.
                roundController.TryDeclareRoundEnded(TeamId.Defenders, RoundEndReason.AttackersEliminated);
                return;
            }

            if (defendersEliminated)
            {
                roundController.TryDeclareRoundEnded(TeamId.Attackers, RoundEndReason.DefendersEliminated);
                return;
            }

            if (attackersEliminated)
            {
                roundController.TryDeclareRoundEnded(TeamId.Defenders, RoundEndReason.AttackersEliminated);
                return;
            }

            if (roundController.RoundTimeExpired)
                roundController.TryDeclareRoundEnded(TeamId.Defenders, RoundEndReason.TimeExpired);
        }

        /// <summary>Spec §20.16's "Bomb設置後" priority (1. 解除完了時刻, 2. 爆発時刻, 3. 防衛側全滅,
        /// 4. 攻撃側全滅は即勝敗条件にしない). Priorities 1/2 are already resolved deterministically
        /// at the BombState level by Phase3DefuseCoordinator's own same-tick race logic (Step 3-5)
        /// -- only one of Defused/Exploded can ever become true, so checking Defused before
        /// Exploded here simply reads off whichever one already won, rather than re-resolving the
        /// race itself. Attackers-eliminated is deliberately never checked (spec §20.13/§20.15: the
        /// round keeps going, Bomb continues, until it resolves via defuse/explosion or the
        /// defenders are also wiped).</summary>
        private void EvaluatePostPlant()
        {
            if (bombController == null)
                return;

            if (bombController.CurrentState == BombState.Defused)
            {
                roundController.TryDeclareRoundEnded(TeamId.Defenders, RoundEndReason.BombDefused);
                return;
            }

            if (bombController.CurrentState == BombState.Exploded)
            {
                roundController.TryDeclareRoundEnded(TeamId.Attackers, RoundEndReason.BombExploded);
                return;
            }

            if (roster != null && roster.IsTeamEliminated(TeamId.Defenders))
                roundController.TryDeclareRoundEnded(TeamId.Attackers, RoundEndReason.DefendersEliminated);
        }
    }
}
