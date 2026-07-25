using System;
using UnityEngine;
using AngleZero.Combat;
using AngleZero.Input;
using AngleZero.Player;
using AngleZero.Round;
using AngleZero.Team;

namespace AngleZero.Objective
{
    /// <summary>
    /// Phase 3 Step 3-4: the single, scene-local owner of bomb-carrying/planting state (spec
    /// §20.6/§20.7). Plain scene MonoBehaviour, no DontDestroyOnLoad/static state -- the same
    /// reasoning TeamRoster/Phase3RoundController already document for themselves, so a Scene
    /// reload (Step 3-9) discards it for free.
    ///
    /// Reads InputReader directly (matching Phase3RoundController's own self-contained Update()),
    /// rather than routing through BombPlanter's own legacy Update() -- see BombPlanter's own doc
    /// for why that pre-existing 8s/BombSite-array debug path is left completely untouched instead
    /// of reused: this is a full, independent replacement of it, not a wrapper around it.
    /// </summary>
    public class Phase3BombController : MonoBehaviour
    {
        private const string FormalCarrierActorId = "attacker_player";

        [SerializeField] private BombCarrier carrier;
        [SerializeField] private BombSite siteA;
        [SerializeField] private BombSite siteB;
        [SerializeField] private Bomb bombPrefab;
        [SerializeField] private Phase3RoundController roundController;
        [SerializeField] private InputReader input;
        [SerializeField] private DroneOperator droneOperator;
        [SerializeField] private PeekController peekController;
        [SerializeField] private LayerMask obstructionMask;

        private readonly Phase3RoundSettings settings = Phase3RoundSettingsCatalog.Default;

        private float plantElapsed;
        private BombSiteId plantingSiteId;
        private bool subscribed;

        public BombState CurrentState { get; private set; } = BombState.Carried;
        public BombCarrier Carrier => carrier;
        public bool IsPlanting => CurrentState == BombState.Planting;
        public float PlantElapsed => plantElapsed;
        public float PlantRemaining => Mathf.Max(0f, settings.PlantDuration - plantElapsed);
        public float PlantProgress01 => Mathf.Clamp01(plantElapsed / settings.PlantDuration);
        public BombSiteId? CandidateSiteId { get; private set; }
        public BombSiteId? PlantedSiteId { get; private set; }
        public Vector3? PlantedPosition { get; private set; }
        public Bomb PlantedBomb { get; private set; }

        /// <summary>Phase 3 Step 3-5: the single real-time source for the armed Bomb's countdown
        /// (spec §20.5's 35s). 0 before a Bomb exists or once it has resolved.</summary>
        public float BombRemaining => PlantedBomb != null ? PlantedBomb.RemainingFuse : 0f;
        public bool IsBombResolved => PlantedBomb == null || PlantedBomb.IsResolved;

        public event Action OnPlantStarted;
        public event Action OnPlantCancelled;
        public event Action OnBombPlanted;
        public event Action<BombState> OnBombStateChanged;
        public event Action OnDefuseStarted;
        public event Action OnDefuseCancelled;
        public event Action OnBombDefused;
        public event Action OnBombExploded;

        private void OnEnable()
        {
            SubscribeToCarrierHealth();
        }

        private void OnDisable()
        {
            UnsubscribeFromCarrierHealth();
        }

        private void OnDestroy()
        {
            UnsubscribeFromCarrierHealth();
        }

        private void SubscribeToCarrierHealth()
        {
            if (subscribed || carrier == null || carrier.Health == null)
                return;

            carrier.Health.Damaged += OnCarrierDamaged;
            carrier.Health.Died += OnCarrierDied;
            subscribed = true;
        }

        private void UnsubscribeFromCarrierHealth()
        {
            if (!subscribed || carrier == null || carrier.Health == null)
                return;

            carrier.Health.Damaged -= OnCarrierDamaged;
            carrier.Health.Died -= OnCarrierDied;
            subscribed = false;
        }

        private void OnCarrierDamaged()
        {
            if (IsPlanting)
                CancelPlant();
        }

        private void OnCarrierDied()
        {
            if (IsPlanting)
                CancelPlant();
        }

        private void Update()
        {
            Tick(Time.deltaTime, input != null && input.InteractHeld);
        }

        /// <summary>Exposed separately from Update so tests can drive it deterministically,
        /// matching the Tick(deltaTime) convention already used throughout this project.</summary>
        public void Tick(float deltaTime, bool interactHeld)
        {
            // Covers a carrier wired via reflection/SerializedObject after this component's own
            // OnEnable already ran with carrier == null (its normal construction order in both
            // the Editor bootstrap and synthetic test rigs) -- Update() alone wouldn't reach this
            // for EditMode tests, which call Tick() directly and never enter Play.
            SubscribeToCarrierHealth();

            if (CurrentState == BombState.Planting)
            {
                TickPlanting(deltaTime, interactHeld);
                return;
            }

            if (CurrentState != BombState.Carried)
            {
                CandidateSiteId = null;
                return; // Planted/Defusing/Defused/Exploded: nothing to do in Step 3-4.
            }

            CandidateSiteId = FindCandidateSite();

            if (interactHeld && CandidateSiteId != null && CanStartPlanting())
                StartPlanting(CandidateSiteId.Value);
        }

        private void TickPlanting(float deltaTime, bool interactHeld)
        {
            if (!CanContinuePlanting(interactHeld))
            {
                CancelPlant();
                return;
            }

            plantElapsed += deltaTime;
            if (plantElapsed >= settings.PlantDuration)
                CompletePlant();
        }

        /// <summary>Spec §20.7's full plant-start checklist. Every condition must hold; a missing
        /// one silently means "not yet", never an exception or a partial state change.</summary>
        private bool CanStartPlanting()
        {
            if (roundController == null || roundController.CurrentState != RoundState.Active)
                return false;
            if (roundController.RoundTimeExpired)
                return false;
            if (carrier == null || !carrier.HasBomb)
                return false;
            if (CurrentState != BombState.Carried)
                return false;
            if (PlantedBomb != null)
                return false;
            if (carrier.Health == null || carrier.Health.IsDead)
                return false;
            if (carrier.TeamMember == null || carrier.TeamMember.TeamId != TeamId.Attackers)
                return false;
            if (carrier.CarrierActorId != FormalCarrierActorId)
                return false;
            if (droneOperator != null && droneOperator.IsOperatingDrone)
                return false;
            if (peekController != null && peekController.IsPeeking)
                return false;
            if (input != null && input.FireHeld)
                return false;

            return true;
        }

        /// <summary>Re-checked every tick while Planting; any failure cancels immediately (spec's
        /// interrupt list). Held input and "still inside the same Site" are checked separately
        /// from CanStartPlanting's one-time gate, since those two are the ones that can change
        /// mid-plant on their own even when nothing else does.</summary>
        private bool CanContinuePlanting(bool interactHeld)
        {
            if (!interactHeld)
                return false;
            if (roundController == null || roundController.CurrentState != RoundState.Active)
                return false;
            if (carrier == null || carrier.Health == null || carrier.Health.IsDead)
                return false;

            BombSiteId? currentSite = FindCandidateSite();
            return currentSite == plantingSiteId;
        }

        private BombSiteId? FindCandidateSite()
        {
            if (carrier == null)
                return null;

            Vector2 carrierPosition = carrier.transform.position;
            bool inA = IsWithinUnobstructedRange(siteA, carrierPosition);
            bool inB = IsWithinUnobstructedRange(siteB, carrierPosition);

            if (inA && inB)
            {
                Debug.LogWarning("Phase3BombController: carrier is inside both BombSite triggers simultaneously; treating as no valid candidate.");
                return null;
            }

            if (inA)
                return BombSiteId.A;
            if (inB)
                return BombSiteId.B;
            return null;
        }

        /// <summary>Spec's "壁越し、別室、隣接通路から設置できない": in range is necessary but not
        /// sufficient -- an unobstructed line to the Site's own anchor is also required, the same
        /// Physics2D.Linecast primitive gunfire/vision already use (LineOfSight).</summary>
        private bool IsWithinUnobstructedRange(BombSite site, Vector2 carrierPosition)
        {
            if (site == null)
                return false;
            if (!site.IsWithinRange(carrierPosition))
                return false;

            return LineOfSight.IsClear(carrierPosition, site.PlantAnchor.position, obstructionMask);
        }

        private void StartPlanting(BombSiteId siteId)
        {
            plantingSiteId = siteId;
            plantElapsed = 0f;
            SetState(BombState.Planting);
            OnPlantStarted?.Invoke();
        }

        private void CancelPlant()
        {
            plantElapsed = 0f;
            CandidateSiteId = null;
            SetState(BombState.Carried);
            OnPlantCancelled?.Invoke();
        }

        /// <summary>
        /// Spec §20.16's "設置完了 &gt; 時間切れ/死亡" priority, made structural rather than
        /// order-dependent: the moment plantElapsed reaches the 3s threshold this method commits
        /// every irreversible plant-completion side effect (BombState, carrier possession, the
        /// world Bomb, the RoundState transition) in one synchronous call, before returning
        /// control to whatever caller (Tick) invoked it. A same-frame Died event arriving from
        /// TickPlanting's own deltaTime step cannot race this: CanContinuePlanting is checked
        /// (and, if it fails, CancelPlant taken) strictly *before* plantElapsed is advanced each
        /// tick, so a death that already happened this frame cancels the plant before completion
        /// is ever attempted; a death that would only happen on a *later* frame cannot retroactively
        /// un-plant a Bomb that already finished planting on an earlier one.
        /// </summary>
        private void CompletePlant()
        {
            plantElapsed = settings.PlantDuration;
            BombSiteId site = plantingSiteId;
            BombSite target = site == BombSiteId.A ? siteA : siteB;

            carrier.ClearBomb();

            PlantedSiteId = site;
            PlantedPosition = target.PlantAnchor.position;
            PlantedBomb = SpawnOrActivateBomb(target);
            PlantedBomb.Arm(settings.BombDuration);

            CandidateSiteId = null;
            SetState(BombState.Planted);
            OnBombPlanted?.Invoke();

            roundController?.TryEnterBombPlanted();
        }

        private Bomb SpawnOrActivateBomb(BombSite target)
        {
            Bomb bomb = Instantiate(bombPrefab, target.PlantAnchor.position, target.PlantAnchor.rotation);
            bomb.gameObject.SetActive(true);
            return bomb;
        }

        /// <summary>Phase 3 Step 3-5: advances the armed Bomb's fuse (spec §20.5's 35s, spec's own
        /// "BombPlanted中だけ減少"/"Endedで停止" wording made structural via the RoundState guard
        /// below rather than a separate Ended-specific branch). Deliberately NOT called from this
        /// component's own Update() -- once a Phase3DefuseCoordinator is wired (the real scene,
        /// from this step on) it becomes the sole real-play driver of this method, so the fuse and
        /// the 5s defuse race it against are always advanced by one caller in one deterministic
        /// order per frame instead of two independent Update()s racing (see the Coordinator's own
        /// doc for the full reasoning). Isolated EditMode tests call this directly, exactly like
        /// this class's own Tick(deltaTime, interactHeld) already is called directly by tests
        /// rather than through Update().</summary>
        public void TickBombTimer(float deltaTime)
        {
            if (roundController == null || roundController.CurrentState != RoundState.BombPlanted)
                return;
            if (PlantedBomb == null || PlantedBomb.IsResolved)
                return;

            PlantedBomb.Tick(deltaTime);

            if (PlantedBomb.Exploded && CurrentState != BombState.Exploded)
            {
                // Legal from either Planted or Defusing (spec's own transition table lists both) --
                // SetState doesn't need to special-case which one it came from.
                SetState(BombState.Exploded);
                OnBombExploded?.Invoke();
            }
        }

        /// <summary>Phase 3 Step 3-5 (spec §20.9's start checklist, the structural half of it --
        /// candidate/range/occlusion/enemy-sighted checks are Phase3DefuseCoordinator's job since
        /// those need the assigned defender Bot's own position/vision, which this class has no
        /// reason to know about). Only legal from Planted, matching the spec's allowed
        /// Planted -> Defusing transition; Carried/Planting/Defusing/Defused/Exploded all reject.</summary>
        public bool TryStartDefusing()
        {
            if (roundController == null || roundController.CurrentState != RoundState.BombPlanted)
                return false;
            if (CurrentState != BombState.Planted)
                return false;
            if (PlantedBomb == null || PlantedBomb.IsResolved)
                return false;

            SetState(BombState.Defusing);
            OnDefuseStarted?.Invoke();
            return true;
        }

        /// <summary>Only legal from Defusing (spec's Defusing -> Planted transition); a no-op
        /// (returns false) once the Bomb has already resolved to Defused/Exploded, so a stray
        /// cancel request arriving after resolution can never revive/replant it.</summary>
        public bool CancelDefusing()
        {
            if (CurrentState != BombState.Defusing)
                return false;

            SetState(BombState.Planted);
            OnDefuseCancelled?.Invoke();
            return true;
        }

        /// <summary>Only legal from Defusing (spec's Defusing -> Defused transition). The Bomb's
        /// own TryDefuse() freezes its remaining-fuse bookkeeping; this method then mirrors that
        /// into the formal BombState and fires the one Step 3-6-facing event.</summary>
        public bool CompleteDefuse()
        {
            if (CurrentState != BombState.Defusing)
                return false;
            if (PlantedBomb == null || PlantedBomb.IsResolved)
                return false;

            PlantedBomb.TryDefuse();
            SetState(BombState.Defused);
            OnBombDefused?.Invoke();
            return true;
        }

        private void SetState(BombState newState)
        {
            if (CurrentState == newState)
                return;

            CurrentState = newState;
            OnBombStateChanged?.Invoke(newState);

            // Phase 3 Step 3-5: the single choke point that keeps Phase3RoundController.
            // BombDefuseAllowed in sync (spec: allowed only while BombState is Planted or
            // Defusing). Pushing a plain bool into Round rather than giving
            // Phase3RoundController a BombState-typed reference back to this class keeps
            // AngleZero.Round from needing to depend on AngleZero.Objective at all, avoiding a
            // two-way namespace dependency even though Objective already depends on Round.
            roundController?.SetBombDefuseAllowedFromBombState(
                newState == BombState.Planted || newState == BombState.Defusing);
        }
    }
}
