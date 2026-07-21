using System;
using UnityEngine;
using AngleZero.Objective;
using AngleZero.Player;

namespace AngleZero.Match
{
    /// <summary>
    /// Round/match state machine from spec §7: prep phase (10s) -> main phase (150s) -> a round
    /// resolves via one of §7.2's conditions (bomb exploded, bomb defused, a side eliminated) or
    /// §7.6's timeout (defenders win). First to <see cref="roundsToWin"/> wins the match --
    /// spec gives "4-5 rounds" as a range; 4 is used as the concrete value, favoring the shorter
    /// end since the spec's own rationale for the range is "short, mobile-appropriate length."
    ///
    /// "No respawn" (spec §7.4) isn't separate logic here -- it falls out of HealthComponent
    /// never having a revive path, so a death during a round simply stays dead for that round.
    ///
    /// Team/role elimination detection isn't wired in yet: there's no opposing entity to check
    /// against until step 11 adds the Bot. NotifyAttackersEliminated/NotifyDefendersEliminated
    /// are the hooks step 11 will call.
    /// </summary>
    public class MatchManager : MonoBehaviour
    {
        [SerializeField] private float prepDuration = 10f;
        [SerializeField] private float mainDuration = 150f;
        [SerializeField] private int roundsToWin = 4;
        [SerializeField] private DroneOperator[] droneOperatorsToResetEachRound;
        [SerializeField] private BombPlanter[] bombPlantersToResetEachRound;
        [SerializeField] private BombDefuser[] defusersToNotifyOnPlant;

        private bool roundDecided;

        public RoundPhase CurrentPhase { get; private set; } = RoundPhase.Prep;
        public int CurrentRoundNumber { get; private set; }
        public int AttackerRoundWins { get; private set; }
        public int DefenderRoundWins { get; private set; }
        public float PhaseTimeRemaining { get; private set; }
        public RoundWinner? MatchWinner { get; private set; }

        public event Action<RoundPhase> PhaseChanged;
        public event Action<RoundWinner, int, int> RoundEnded;
        public event Action<RoundWinner> MatchEnded;

        private void Start()
        {
            // Event subscriptions aren't serialized data, so this can't happen via the Editor
            // bootstrap that wires the object references -- it has to run when the scene
            // actually plays, same reasoning as MatchEliminationBridge.
            if (bombPlantersToResetEachRound != null)
                foreach (var planter in bombPlantersToResetEachRound)
                    if (planter != null)
                        ObservePlanter(planter, defusersToNotifyOnPlant);

            StartNewMatch();
        }

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        public void StartNewMatch()
        {
            CurrentRoundNumber = 0;
            AttackerRoundWins = 0;
            DefenderRoundWins = 0;
            MatchWinner = null;
            StartNextRound();
        }

        /// <summary>No-op if the match is already decided.</summary>
        public void StartNextRound()
        {
            if (MatchWinner != null)
                return;

            CurrentRoundNumber++;
            ResetRoundScopedResources();
            CurrentPhase = RoundPhase.Prep;
            PhaseTimeRemaining = prepDuration;
            roundDecided = false;
            PhaseChanged?.Invoke(CurrentPhase);
        }

        private void ResetRoundScopedResources()
        {
            if (droneOperatorsToResetEachRound != null)
                foreach (var op in droneOperatorsToResetEachRound)
                    op?.ResetForNewRound();

            if (bombPlantersToResetEachRound != null)
                foreach (var planter in bombPlantersToResetEachRound)
                    planter?.ResetForNewRound();
        }

        public void Tick(float deltaTime)
        {
            if (roundDecided || CurrentPhase == RoundPhase.Ended)
                return;

            PhaseTimeRemaining = Mathf.Max(0f, PhaseTimeRemaining - deltaTime);

            if (PhaseTimeRemaining > 0f)
                return;

            if (CurrentPhase == RoundPhase.Prep)
            {
                CurrentPhase = RoundPhase.Main;
                PhaseTimeRemaining = mainDuration;
                PhaseChanged?.Invoke(CurrentPhase);
            }
            else if (CurrentPhase == RoundPhase.Main)
            {
                DeclareRoundWinner(RoundWinner.Defenders); // spec §7.6: timeout favors the defusing side
            }
        }

        /// <summary>Wires a bomb-planter's future plants into round-outcome handling, without
        /// this class needing to know how/when planting happens.</summary>
        public void ObservePlanter(BombPlanter planter) => ObservePlanter(planter, null);

        /// <summary>As above, and also points the given defusers at whatever bomb gets planted --
        /// a BombDefuser's target has to come from somewhere (spec §7.5's defuse action needs a
        /// bomb to defuse), and this is that connection.</summary>
        public void ObservePlanter(BombPlanter planter, BombDefuser[] defusersToNotify)
        {
            planter.BombPlanted += bomb =>
            {
                bomb.OnExploded += NotifyBombExploded;
                bomb.OnDefused += NotifyBombDefused;

                if (defusersToNotify != null)
                    foreach (var defuser in defusersToNotify)
                        defuser?.SetTargetBomb(bomb);
            };
        }

        public void NotifyBombExploded() => DeclareRoundWinner(RoundWinner.Attackers);
        public void NotifyBombDefused() => DeclareRoundWinner(RoundWinner.Defenders);
        public void NotifyAttackersEliminated() => DeclareRoundWinner(RoundWinner.Defenders);
        public void NotifyDefendersEliminated() => DeclareRoundWinner(RoundWinner.Attackers);

        private void DeclareRoundWinner(RoundWinner winner)
        {
            if (roundDecided || MatchWinner != null)
                return;

            roundDecided = true;
            CurrentPhase = RoundPhase.Ended;
            PhaseChanged?.Invoke(CurrentPhase);

            if (winner == RoundWinner.Attackers)
                AttackerRoundWins++;
            else
                DefenderRoundWins++;

            RoundEnded?.Invoke(winner, AttackerRoundWins, DefenderRoundWins);

            if (AttackerRoundWins >= roundsToWin || DefenderRoundWins >= roundsToWin)
            {
                MatchWinner = AttackerRoundWins > DefenderRoundWins ? RoundWinner.Attackers : RoundWinner.Defenders;
                MatchEnded?.Invoke(MatchWinner.Value);
            }
        }
    }
}
