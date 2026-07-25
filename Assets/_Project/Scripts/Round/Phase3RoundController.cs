using System;
using UnityEngine;
using AngleZero.Player;
using AngleZero.Team;

namespace AngleZero.Round
{
    /// <summary>
    /// Phase 3 Step 3-3: the single, scene-local owner of round progress (spec §20.4). Deliberately
    /// a plain scene MonoBehaviour with plain instance fields -- not DontDestroyOnLoad, not static
    /// -- so a Scene reload (Step 3-9) discards all round state for free, the same reasoning
    /// TeamRoster (Step 3-1) already documents for itself. Never scans the Scene per frame;
    /// everything it needs (TeamRoster, the Drone(s) to force-stop on Ended) is wired once via the
    /// Editor bootstrap.
    ///
    /// Every other system (PlayerController, PlayerCombat, PeekController, DroneOperator,
    /// BombPlanter, BombDefuser, BreachItemUser, BotAI) reads this controller's permission
    /// properties through an optional serialized reference that defaults to null -- exactly the
    /// pattern Step 3-2 established for BotAI's own optional TeamRoster/follow/patrol fields, so
    /// every pre-Phase-3 test rig that never wires a controller keeps behaving exactly as before.
    /// </summary>
    public class Phase3RoundController : MonoBehaviour
    {
        [SerializeField] private TeamRoster teamRoster;
        [SerializeField] private DroneOperator[] droneOperatorsToStopOnEnded;

        private readonly Phase3RoundSettings settings = Phase3RoundSettingsCatalog.Default;
        private bool initialized;
        private bool rosterValidated;

        public RoundState CurrentState { get; private set; } = RoundState.Initializing;
        public float CountdownRemaining { get; private set; }
        public float ActiveRoundRemaining { get; private set; }
        public bool RoundTimeExpired { get; private set; }
        public TeamRoster Roster => teamRoster;

        /// <summary>3/2/1 while Countdown is running, 0 the rest of the time -- never 0 or 4
        /// mid-countdown, since CountdownRemaining only ever ranges (0, CountdownDuration] while
        /// this state is active.</summary>
        public int CountdownDisplaySeconds =>
            CurrentState == RoundState.Countdown
                ? Mathf.Clamp(Mathf.CeilToInt(CountdownRemaining), 1, Mathf.CeilToInt(settings.CountdownDuration))
                : 0;

        /// <summary>Player/Bot movement, aim, firing, Peek, Breach: allowed only while the round
        /// is actually live (spec §20.4's Active/BombPlanted rows).</summary>
        public bool ActionsAllowed => CurrentState == RoundState.Active || CurrentState == RoundState.BombPlanted;

        /// <summary>Always false in Step 3-3: no formal Bomb Carrier/plant system exists yet
        /// (that's Step 3-4). Deliberately not state-dependent so a stray real plant can never
        /// complete through this step's own gating, regardless of future state-transition intent.</summary>
        public bool BombPlantAllowed => false;

        // Phase 3 Step 3-5: pushed by Phase3BombController's own SetState choke point whenever
        // BombState changes (see that file's own doc for why this is a push, not a pull -- it
        // keeps this class from needing to depend on AngleZero.Objective/BombState at all).
        // Defaults false, matching Step 3-3's original "no formal Bomb system yet" value for
        // every state before a Bomb is ever Planted.
        private bool bombDefuseAllowedFromBombState;

        /// <summary>Phase 3 Step 3-5 (spec §20.9): true only while the round is actually
        /// BombPlanted *and* the Bomb itself is in a defusable state (Planted or Defusing --
        /// Carried/Planting can't reach BombPlanted at all, and Defused/Exploded are terminal).
        /// Deliberately checks both, not just RoundState == BombPlanted alone, so a resolved Bomb
        /// (already Defused or Exploded) can never re-open a defuse window before Step 3-6 moves
        /// the round on to Ended.</summary>
        public bool BombDefuseAllowed => CurrentState == RoundState.BombPlanted && bombDefuseAllowedFromBombState;

        /// <summary>Called only by Phase3BombController's own SetState. Not intended for any other
        /// caller -- public rather than internal only because BombState/Phase3BombController live
        /// in a different namespace within the same assembly (AngleZero.Objective), matching every
        /// other cross-namespace wiring in this project (no assembly boundary to enforce with
        /// `internal`).</summary>
        public void SetBombDefuseAllowedFromBombState(bool allowed)
        {
            bombDefuseAllowedFromBombState = allowed;
        }

        /// <summary>Phase 3 Step 3-6 (spec §20.10/§20.11/§20.12): the round's formal outcome, set
        /// exactly once by <see cref="TryDeclareRoundEnded"/>. Null until then, so "not yet
        /// decided" and "decided" are never ambiguous.</summary>
        public TeamId? Winner { get; private set; }
        public RoundEndReason? EndReason { get; private set; }
        public bool IsRoundDecided => Winner.HasValue;

        public event Action OnRoundInitialized;
        public event Action OnCountdownStarted;
        public event Action OnRoundStarted;
        public event Action<RoundState> OnRoundStateChanged;
        public event Action OnRoundTimeExpired;
        public event Action OnBombPlantedStateEntered;
        public event Action OnRoundEndedStateEntered;

        /// <summary>Carries the winner and reason together, fired at most once per round --
        /// distinct from <see cref="OnRoundEndedStateEntered"/> (which only announces the bare
        /// state transition and already existed for Step 3-3/3-5's own force-stop wiring).</summary>
        public event Action<TeamId, RoundEndReason> OnRoundEndDecided;

        private void Start()
        {
            InitializeRound();
        }

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        /// <summary>Exposed separately from Start so EditMode-style tests (which never enter Play
        /// and so never fire Start) can drive it directly. Guards against double-initialization --
        /// a second call (accidental re-entry, or a test calling it explicitly after Start already
        /// ran) is a no-op.</summary>
        public void InitializeRound()
        {
            if (initialized)
                return;
            initialized = true;

            CurrentState = RoundState.Initializing;
            CountdownRemaining = settings.CountdownDuration;
            ActiveRoundRemaining = settings.ActiveRoundDuration;
            RoundTimeExpired = false;

            OnRoundInitialized?.Invoke();

            EnterCountdown();
        }

        /// <summary>Core Gameplay Rework 1-1, Fix B: validates the roster on the first <see
        /// cref="Tick"/> rather than inside <see cref="InitializeRound"/> (i.e. Start()). Unity does
        /// not guarantee Start() call order across different GameObjects, so this controller's own
        /// Start() could legitimately run before one or more of the six TeamMember.Start() calls that
        /// register into the roster -- reading TotalCount() synchronously inside InitializeRound()
        /// raced that order and produced a false-positive "not 3v3" warning on a real scene, even
        /// though registration always finishes correctly before the round is ever Active. Every
        /// GameObject's Start() (across the whole Scene) is guaranteed to run before any GameObject's
        /// first Update() in the same frame, so deferring the check to the first Tick() -- called
        /// from Update() -- observes the roster only once every Start() has already run, while still
        /// catching a genuine, persistent shortfall (e.g. a test rig that never wires the full 3v3
        /// roster at all) exactly as before.</summary>
        private void ValidateRosterOnce()
        {
            if (rosterValidated)
                return;
            rosterValidated = true;

            if (teamRoster == null)
                Debug.LogWarning("Phase3RoundController: no TeamRoster reference wired.");
            else if (teamRoster.TotalCount(TeamId.Attackers) != 3 || teamRoster.TotalCount(TeamId.Defenders) != 3)
                Debug.LogWarning("Phase3RoundController: TeamRoster does not report the formal 3v3 roster.");
        }

        /// <summary>Exposed separately from Update so tests can drive round time deterministically,
        /// matching the Tick(deltaTime) convention already used by MatchManager/WeaponController/
        /// BotAI throughout this project.</summary>
        public void Tick(float deltaTime)
        {
            ValidateRosterOnce();

            switch (CurrentState)
            {
                case RoundState.Countdown:
                    CountdownRemaining = Mathf.Max(0f, CountdownRemaining - deltaTime);
                    if (CountdownRemaining <= 0f)
                        EnterActive();
                    break;

                case RoundState.Active:
                    if (!RoundTimeExpired)
                    {
                        ActiveRoundRemaining = Mathf.Max(0f, ActiveRoundRemaining - deltaTime);
                        if (ActiveRoundRemaining <= 0f)
                        {
                            RoundTimeExpired = true;
                            OnRoundTimeExpired?.Invoke();
                        }
                    }
                    break;

                // Initializing: transitions out synchronously inside InitializeRound, never ticks.
                // BombPlanted: the normal round timer is frozen (spec's own BombPlanted DoD);
                // Step 3-4 owns the Bomb fuse timer separately.
                // Ended: everything is frozen.
            }
        }

        /// <summary>Explicit Step 3-4 entry point (spec's "TryEnterBombPlanted" example). Only
        /// valid from Active -- rejects Initializing/Countdown/BombPlanted/Ended sources (the
        /// latter two both being a no-op "already there or terminal" case) without throwing or
        /// silently corrupting state.</summary>
        public bool TryEnterBombPlanted()
        {
            if (CurrentState != RoundState.Active)
            {
                Debug.LogWarning($"Phase3RoundController: rejected BombPlanted transition from {CurrentState}.");
                return false;
            }

            SetState(RoundState.BombPlanted);
            OnBombPlantedStateEntered?.Invoke();
            return true;
        }

        /// <summary>Explicit Step 3-6/3-9 entry point. Valid from Active or BombPlanted only;
        /// forces any in-progress Drone operation to stop (spec's Ended Drone gate) since Ended's
        /// own permission gate only blocks *new* activation, not an already-running one.</summary>
        public bool TryEnterEnded()
        {
            if (CurrentState != RoundState.Active && CurrentState != RoundState.BombPlanted)
            {
                Debug.LogWarning($"Phase3RoundController: rejected Ended transition from {CurrentState}.");
                return false;
            }

            SetState(RoundState.Ended);

            if (droneOperatorsToStopOnEnded != null)
            {
                foreach (DroneOperator droneOperator in droneOperatorsToStopOnEnded)
                {
                    if (droneOperator != null && droneOperator.IsOperatingDrone)
                        droneOperator.StopOperating();
                }
            }

            OnRoundEndedStateEntered?.Invoke();
            return true;
        }

        /// <summary>Phase 3 Step 3-6: the single entry point that both transitions RoundState to
        /// Ended AND records the formal outcome, in one atomic call -- so
        /// Winner/EndReason/IsRoundDecided and CurrentState == Ended can never disagree about
        /// whether (or why) the round is over. Only Phase3RoundOutcomeController's own
        /// priority-ordered evaluator calls this. Idempotent by construction: a round already
        /// decided rejects every further call outright (spec's "勝敗は一度だけ確定"), and
        /// TryEnterEnded's own Active/BombPlanted-only guard rejects an out-of-order call the same
        /// way it always has.</summary>
        public bool TryDeclareRoundEnded(TeamId winner, RoundEndReason reason)
        {
            if (IsRoundDecided)
                return false;
            if (!TryEnterEnded())
                return false;

            Winner = winner;
            EndReason = reason;
            OnRoundEndDecided?.Invoke(winner, reason);
            return true;
        }

        private void EnterCountdown()
        {
            SetState(RoundState.Countdown);
            CountdownRemaining = settings.CountdownDuration;
            OnCountdownStarted?.Invoke();
        }

        private void EnterActive()
        {
            CountdownRemaining = 0f;
            SetState(RoundState.Active);
            OnRoundStarted?.Invoke();
        }

        /// <summary>Central choke point for every state change: setting the same state twice is a
        /// silent no-op (no duplicate OnRoundStateChanged), matching spec's "同じStateへの再設定で
        /// 再発火しない".</summary>
        private void SetState(RoundState newState)
        {
            if (CurrentState == newState)
                return;

            CurrentState = newState;
            OnRoundStateChanged?.Invoke(newState);
        }
    }
}
