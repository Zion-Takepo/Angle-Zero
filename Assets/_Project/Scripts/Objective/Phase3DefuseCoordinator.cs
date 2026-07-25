using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using AngleZero.AI;
using AngleZero.Combat;
using AngleZero.Round;
using AngleZero.Team;
using AngleZero.Vision;

namespace AngleZero.Objective
{
    /// <summary>
    /// Phase 3 Step 3-5: the single, scene-local owner of "who is defusing, how far along, and why
    /// it stopped" (spec §20.9). Plain scene MonoBehaviour, no DontDestroyOnLoad/static state --
    /// the same reasoning TeamRoster/Phase3RoundController/Phase3BombController already document
    /// for themselves.
    ///
    /// This class does NOT own BombState itself -- Phase3BombController remains the single owner
    /// of that (TryStartDefusing/CancelDefusing/CompleteDefuse/TickBombTimer, all added there in
    /// this same step), matching the precedent that component already set for Bomb ownership in
    /// Step 3-4. This class instead owns the parts that genuinely need a defender Bot's own
    /// position/vision to decide: which candidate to assign, whether it's in range/unobstructed,
    /// whether a sighted enemy should interrupt it, and the deterministic defuse-vs-explosion race
    /// resolution (which needs both timers in one place to be truly Update()-order-independent --
    /// see Tick()'s own doc).
    ///
    /// Once wired (the real scene, from this step on), Phase3BombController's own Update() no
    /// longer needs to drive TickBombTimer itself -- this class becomes the sole real-play caller
    /// of it, exactly one call per frame, so the Bomb fuse and the 5s defuse clock it races against
    /// are always advanced together in one deterministic order instead of by two independent
    /// Update()s whose relative order Unity does not guarantee.
    /// </summary>
    public class Phase3DefuseCoordinator : MonoBehaviour
    {
        [SerializeField] private Phase3BombController bombController;
        [SerializeField] private Phase3RoundController roundController;
        [SerializeField] private TeamRoster roster;
        [SerializeField] private BotAI[] defenders;
        [SerializeField] private LayerMask obstructionMask;

        // Matches BotAI's own default vision numbers (spec §5.2) -- the enemy-sighted interrupt
        // check (spec §20.9's "敵視認判定は既存BotAIの正式視認・遮蔽判定を再利用") reuses the same
        // VisionShape/LineOfSight primitives BotAI itself uses, just evaluated from the defusing
        // Bot's own facing/position rather than through a live BotAI.Tick() (which is suspended).
        [SerializeField] private float visionNearRadius = 4f;
        [SerializeField] private float visionFarConeHalfAngleDegrees = 50f;
        [SerializeField] private float visionFarRange = 15f;

        private readonly Phase3RoundSettings settings = Phase3RoundSettingsCatalog.Default;

        private BotAI assignedDefuser;
        private float defuseElapsed;
        private HealthComponent subscribedHealth;

        public BotAI AssignedDefuser => assignedDefuser;
        public bool HasAssignment => assignedDefuser != null;
        public bool IsDefusing => bombController != null && bombController.CurrentState == BombState.Defusing;

        /// <summary>Spec's "再割当待ちか": the Bomb still needs a defuser but none is currently
        /// assigned (every candidate dead/unreachable, or the round just entered BombPlanted and
        /// selection hasn't run yet).</summary>
        public bool IsReassignmentPending =>
            assignedDefuser == null && bombController != null && bombController.CurrentState == BombState.Planted;

        public float DefuseElapsed => defuseElapsed;
        public float DefuseRemaining => Mathf.Max(0f, settings.DefuseDuration - defuseElapsed);
        public float DefuseProgress01 => Mathf.Clamp01(defuseElapsed / settings.DefuseDuration);

        public string DefuserActorId =>
            assignedDefuser != null ? assignedDefuser.GetComponent<TeamMember>()?.ActorId : null;

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        /// <summary>Exposed separately from Update so tests can drive it deterministically,
        /// matching the Tick(deltaTime) convention already used throughout this project. This is
        /// also the *only* place that resolves the defuse-vs-explosion race (spec §20.9's "解除と
        /// 爆発の競合"): both the Bomb's remaining fuse and this defuse's remaining time are read
        /// once, compared analytically for which would occur first *within this single deltaTime
        /// step*, and exactly one outcome is committed -- never two independent Update() calls
        /// (one ticking the Bomb, one ticking defuse progress) whose relative order within the same
        /// frame Unity does not guarantee.</summary>
        public void Tick(float deltaTime)
        {
            if (bombController == null || roundController == null)
                return;

            if (bombController.PlantedBomb == null)
                return; // no Bomb yet to coordinate around

            if (roundController.CurrentState != RoundState.BombPlanted)
            {
                // Spec's own interrupt list includes "RoundState変更"; the Bomb fuse itself only
                // ever advances during BombPlanted (Phase3BombController.TickBombTimer's own
                // guard), so leaving this state also means "stop ticking it here".
                if (bombController.CurrentState == BombState.Defusing)
                    CancelDefuse(reassignEligible: true);
                return;
            }

            if (bombController.CurrentState == BombState.Defusing && assignedDefuser != null)
            {
                TickDefusing(deltaTime);
                return;
            }

            // Sole real-play driver of the Bomb fuse once this Coordinator is wired (see class doc).
            bombController.TickBombTimer(deltaTime);

            if (bombController.CurrentState != BombState.Planted)
                return; // Defused/Exploded this same tick: nothing left to coordinate

            EnsureAssignment();
            if (assignedDefuser == null)
                return;

            TickApproach();
        }

        private void EnsureAssignment()
        {
            if (assignedDefuser != null && IsValidCandidate(assignedDefuser) && IsReachable(assignedDefuser))
                return;

            if (assignedDefuser != null)
                assignedDefuser.SetMoveOverrideTarget(null);

            assignedDefuser = SelectDefuser();
            if (assignedDefuser != null)
                assignedDefuser.SetMoveOverrideTarget(bombController.PlantedBomb.transform);
        }

        /// <summary>Spec §20.9: nearest valid+reachable candidate; ties broken by Actor ID
        /// (ordinal string compare over defender_bot_01/02/03) so the choice never depends on
        /// Unity's array/collection enumeration order and never varies run-to-run.</summary>
        private BotAI SelectDefuser()
        {
            if (defenders == null || bombController.PlantedBomb == null)
                return null;

            Vector2 bombPosition = bombController.PlantedBomb.transform.position;

            return defenders
                .Where(bot => bot != null && IsValidCandidate(bot) && IsReachable(bot))
                .OrderBy(bot => ((Vector2)bot.transform.position - bombPosition).sqrMagnitude)
                .ThenBy(bot => bot.GetComponent<TeamMember>()?.ActorId, StringComparer.Ordinal)
                .FirstOrDefault();
        }

        private bool IsValidCandidate(BotAI bot)
        {
            var member = bot.GetComponent<TeamMember>();
            if (member == null || member.TeamId != TeamId.Defenders)
                return false;
            if (roster != null && !roster.Survivors.Contains(member))
                return false;

            var health = bot.GetComponent<HealthComponent>();
            return health == null || !health.IsDead;
        }

        /// <summary>Spec explicitly forbids a full pathfinding rewrite; this is the minimal
        /// "not obviously on the other side of a wall" heuristic it does permit -- an unobstructed
        /// Physics2D.Linecast from the Bot to the Bomb, the same LineOfSight primitive
        /// Phase3BombController's own plant-range check (and gunfire/vision project-wide) already
        /// use. It does not guarantee a walkable route exists (no navmesh), only that the two
        /// points aren't separated by the Wall-layer geometry this project already treats as the
        /// universal occlusion/blocking primitive. Re-evaluated every non-Defusing tick (not just
        /// once at assignment time), so a candidate that stops being reachable gets reassigned
        /// automatically via EnsureAssignment rather than needing a separate stuck-timeout.</summary>
        private bool IsReachable(BotAI bot)
        {
            if (bombController.PlantedBomb == null)
                return false;

            Vector2 from = bot.transform.position;
            Vector2 to = bombController.PlantedBomb.transform.position;
            return LineOfSight.IsClear(from, to, obstructionMask);
        }

        private void TickApproach()
        {
            if (assignedDefuser.State == BotState.Engaging)
                return; // let it fight; the next non-Engaging tick resumes the approach

            Vector2 defuserPosition = assignedDefuser.transform.position;
            Vector2 bombPosition = bombController.PlantedBomb.transform.position;
            float distance = Vector2.Distance(defuserPosition, bombPosition);
            if (distance > settings.DefuseRange)
                return;
            if (!LineOfSight.IsClear(defuserPosition, bombPosition, obstructionMask))
                return;

            StartDefuse();
        }

        private void StartDefuse()
        {
            if (!bombController.TryStartDefusing())
                return;

            defuseElapsed = 0f;
            assignedDefuser.SetMoveOverrideTarget(null);
            assignedDefuser.ExternalActionsSuspended = true;
            SubscribeDamageAndDeath(assignedDefuser);
        }

        private void TickDefusing(float deltaTime)
        {
            if (!IsValidCandidate(assignedDefuser))
            {
                // Death is handled immediately by OnDefuserDied (subscribed below); this is the
                // safety net for any other way a candidate could stop being valid mid-defuse.
                CancelDefuse(reassignEligible: true);
                return;
            }

            Vector2 defuserPosition = assignedDefuser.transform.position;
            Vector2 bombPosition = bombController.PlantedBomb.transform.position;
            float distance = Vector2.Distance(defuserPosition, bombPosition);
            if (distance > settings.DefuseRange)
            {
                CancelDefuse(reassignEligible: true);
                return;
            }
            if (!LineOfSight.IsClear(defuserPosition, bombPosition, obstructionMask))
            {
                CancelDefuse(reassignEligible: true);
                return;
            }

            if (IsEnemySighted(assignedDefuser) && !UrgentContinuePreferred())
            {
                CancelDefuse(reassignEligible: true);
                return;
            }

            // Deterministic race resolution (see Tick()'s own doc): both remaining times are read
            // BEFORE either timer advances this step, so which one "wins" never depends on the
            // order operations happen to run in.
            float bombRemainingBefore = bombController.BombRemaining;
            float defuseRemainingBefore = settings.DefuseDuration - defuseElapsed;
            bool bombEventThisTick = bombRemainingBefore <= deltaTime;
            bool defuseEventThisTick = defuseRemainingBefore <= deltaTime;

            if (bombEventThisTick || defuseEventThisTick)
            {
                float bombEventOffset = bombEventThisTick ? bombRemainingBefore : float.PositiveInfinity;
                float defuseEventOffset = defuseEventThisTick ? defuseRemainingBefore : float.PositiveInfinity;

                // Spec: defuse-completion strictly before explosion wins; a tie (or explosion
                // first) goes to the explosion. Only one of Defused/Exploded is ever committed.
                if (defuseEventOffset < bombEventOffset)
                    CompleteDefuseSuccess();
                else
                    ResolveExplosionDuringDefuse(deltaTime);
                return;
            }

            defuseElapsed += deltaTime;
            bombController.TickBombTimer(deltaTime);
        }

        private void CompleteDefuseSuccess()
        {
            defuseElapsed = settings.DefuseDuration;
            bombController.CompleteDefuse(); // fires OnBombDefused
            ReleaseAssignedDefuser();
        }

        /// <summary>Explosion wins the same-tick race (or simply happens first): the Bomb fuse is
        /// advanced (and will detonate, firing OnBombExploded) but the defuse itself just stops --
        /// deliberately not routed through CancelDefuse()/OnDefuseCancelled, since spec's own race
        /// rule ("発火イベントは片方のみ") means only OnBombExploded may fire here, not a second
        /// Cancelled event on top of it.</summary>
        private void ResolveExplosionDuringDefuse(float deltaTime)
        {
            bombController.TickBombTimer(deltaTime);
            defuseElapsed = 0f;
            ReleaseAssignedDefuser();
        }

        private void CancelDefuse(bool reassignEligible)
        {
            bombController.CancelDefusing(); // no-op (false) if not currently Defusing
            defuseElapsed = 0f;

            if (assignedDefuser == null)
                return;

            UnsubscribeDamageAndDeath();
            assignedDefuser.ExternalActionsSuspended = false;

            if (reassignEligible && bombController.PlantedBomb != null)
            {
                // A routine interrupt (out of range/occluded/enemy sighted/RoundState change) keeps
                // the same Bot re-approaching rather than picking a new one for a trivial blip --
                // EnsureAssignment will naturally reselect next tick if it's no longer valid or
                // reachable (e.g. the death path below, which clears the assignment outright first).
                assignedDefuser.SetMoveOverrideTarget(bombController.PlantedBomb.transform);
            }
        }

        private void ReleaseAssignedDefuser()
        {
            UnsubscribeDamageAndDeath();
            if (assignedDefuser != null)
                assignedDefuser.ExternalActionsSuspended = false;
            assignedDefuser = null;
        }

        private void SubscribeDamageAndDeath(BotAI bot)
        {
            var health = bot.GetComponent<HealthComponent>();
            if (health == null)
                return;

            subscribedHealth = health;
            health.Damaged += OnDefuserDamaged;
            health.Died += OnDefuserDied;
        }

        private void UnsubscribeDamageAndDeath()
        {
            if (subscribedHealth == null)
                return;

            subscribedHealth.Damaged -= OnDefuserDamaged;
            subscribedHealth.Died -= OnDefuserDied;
            subscribedHealth = null;
        }

        private void OnDefuserDamaged()
        {
            // HealthComponent.ApplyDamage fires Damaged (with CurrentHealth already reduced)
            // strictly before Died on the very same fatal hit -- if the routine-interrupt path
            // below ran unconditionally, it would unsubscribe from Died right here and
            // OnDefuserDied would never fire for that same call. Deferring a fatal hit to
            // OnDefuserDied (which owns the "drop the assignment, never reassign to the dead Bot"
            // behavior) keeps a lethal shot and a survivable one on two different, correct paths.
            if (subscribedHealth != null && subscribedHealth.CurrentHealth <= 0f)
                return;

            if (bombController.CurrentState == BombState.Defusing)
                CancelDefuse(reassignEligible: true);
        }

        /// <summary>Spec §20.9's death/reassignment path: cancel immediately, then drop the
        /// assignment outright (rather than reassignEligible's "same Bot re-approaches" path) so
        /// the next Tick's EnsureAssignment picks a fresh candidate -- IsValidCandidate's own
        /// IsDead check guarantees the just-died Bot can never be reselected.</summary>
        private void OnDefuserDied()
        {
            bombController.CancelDefusing();
            defuseElapsed = 0f;
            ReleaseAssignedDefuser();
        }

        private bool IsEnemySighted(BotAI bot)
        {
            var ownTeam = bot.GetComponent<TeamMember>();
            if (ownTeam == null || roster == null)
                return false;

            foreach (TeamMember candidate in roster.Survivors)
            {
                if (candidate.TeamId == ownTeam.TeamId)
                    continue; // never treat an ally as a sighted enemy; roster.Survivors already excludes the dead

                var zones = candidate.GetComponent<CharacterHitZones>();
                if (zones == null)
                    continue;

                bool visible = VisionShape.IsPointVisible(
                    bot.transform.position, bot.FacingDirection, zones.BodyCenter,
                    visionNearRadius, visionFarConeHalfAngleDegrees, visionFarRange, obstructionMask);
                if (visible)
                    return true;
            }

            return false;
        }

        /// <summary>Spec §20.9's exact boundary: "Bomb残り時間 &lt;= 解除残り時間 + 1秒" continues
        /// the defuse despite a sighted enemy. Implemented with the same `&lt;=` the spec itself
        /// uses, so the boundary is unambiguous (Bomb残り4.5秒/解除残り4秒 -&gt; continues; a
        /// strictly-greater Bomb残り -&gt; interrupts).</summary>
        private bool UrgentContinuePreferred()
        {
            return bombController.BombRemaining <= DefuseRemaining + 1f;
        }
    }
}
