using UnityEngine;
using AngleZero.Combat;
using AngleZero.Round;
using AngleZero.Team;
using AngleZero.Vision;

namespace AngleZero.AI
{
    /// <summary>
    /// Simple state machine from spec §10.2: search -> approach/retreat -> shoot. No flanking
    /// or coordination. Detection reuses the vision system from step 5 (near-circle + far-cone
    /// + the same Linecast occlusion as everything else).
    ///
    /// <see cref="facingDirection"/> is deliberately independent of the target's actual position:
    /// while Searching it stays fixed (wherever the bot was last facing), so a target outside the
    /// facing cone genuinely goes unnoticed instead of the bot omnisciently "aiming" at whoever's
    /// nearby to pass its own detection check. Once Engaging, facing turns to track the target --
    /// but at a limited <see cref="facingTurnRateDegreesPerSecond"/>, not an instant snap.
    ///
    /// Fix (Bot AIが対象を永久追跡するバグ): an instant snap-to-target every Engaging tick was
    /// previously used instead. Since that re-centers the facing cone on the target's exact
    /// bearing every single frame, the angular check (Vision Shape's far-cone half-angle) could
    /// only ever be defeated by an unrealistic single-frame teleport -- during ordinary
    /// continuous movement the per-frame bearing change is always tiny, so facing perpetually
    /// re-locked with negligible lag and the target could never actually leave the cone by
    /// moving, no matter how far it drifted over time. A capped turn rate restores a genuine gap
    /// that grows over time whenever the target's true angular speed (relative to the bot)
    /// exceeds what the bot can turn to follow, letting §5's cone rule (and wall occlusion, which
    /// was never affected by this bug) actually break tracking again.
    /// </summary>
    public class BotAI : MonoBehaviour
    {
        [SerializeField] private WeaponController weapon;
        [SerializeField] private HealthComponent targetHealth;
        [SerializeField] private CharacterHitZones targetZones;
        [SerializeField] private LayerMask obstructionMask;

        [SerializeField] private float visionNearRadius = 4f;
        [SerializeField] private float visionFarConeHalfAngleDegrees = 50f;
        [SerializeField] private float visionFarRange = 15f;

        [SerializeField] private float preferredRange = 8f;
        [SerializeField] private float retreatRange = 3f;
        [SerializeField] private float moveSpeed = 4f;
        [SerializeField] private float facingTurnRateDegreesPerSecond = 90f;

        // Step 12-10: matches PlayerController's own collisionRadius/blockingMask so the Bot's
        // footprint against walls (fixed and destructible) is identical to the Player's -- same
        // 1.6 prefab scale, same movement-blocking layers.
        [SerializeField] private float collisionRadius = 0.15f;
        [SerializeField] private LayerMask blockingMask;

        [SerializeField] private Vector2 facingDirection = Vector2.right;

        // Phase 3 Step 3-2: optional multi-target awareness. Left null, every Bot behaves exactly
        // as before (the single hardcoded targetHealth/targetZones pair above, untouched) -- this
        // keeps every pre-Step-3-2 test (which sets that pair directly and never touches this
        // field) passing unmodified. Only Actors wired by the Step 3-2 bootstrap get a live
        // TeamRoster reference, at which point targetHealth/targetZones become a per-tick cache
        // of "nearest visible enemy this frame" instead of a fixed reference.
        [SerializeField] private TeamRoster roster;

        // Metadata only (see BotRole's own doc) -- never branches Tick()'s own logic.
        [SerializeField] private BotRole role;

        // Phase 3 §20.19: ally-follow movement, used only while Searching (never overrides
        // Engaging's approach/retreat combat movement below). Null (the default) means "not a
        // follower" -- a Bot with no followTarget and patrolEnabled == false does nothing while
        // Searching, exactly like every Bot before Step 3-2.
        [SerializeField] private Transform followTarget;
        [SerializeField] private float followPreferredDistance = 3f;
        [SerializeField] private float followMinDistance = 2f;
        [SerializeField] private float followRejoinDistance = 8f;

        // Fix 3 (味方Botの開始時後退): the retreat branch below previously fired on the exact
        // condition `distance < followMinDistance`, with no margin -- a Spawn arrangement that
        // places a follower exactly followMinDistance away from the Player (as
        // attacker_bot_01/02's own formal Spawn does, both exactly 2m from the Player) sits right
        // on that boundary, where ordinary per-frame float noise from the first movement tick can
        // tip the comparison either way. A small hysteresis band means "at or barely under the
        // threshold" reads as "close enough, seek the formation slot normally" rather than
        // "back away" -- retreat now only triggers when genuinely, unambiguously too close.
        [SerializeField] private float followMinDistanceHysteresis = 0.2f;

        // Fix 3 (Playerとの距離が開きやすい): normal following and combat approach/retreat both
        // still move at the plain moveSpeed (spec's own "戦闘時の速度を不自然に高速化しない" and
        // "瞬間移動は禁止" both apply there) -- but moveSpeed alone can never let a follower that
        // fell behind actually close the gap again while the Player keeps moving at the same
        // speed in a straight line, since same-speed pursuit never gains ground. This multiplier
        // applies only in the >followRejoinDistance "re-合流優先" branch below, spec's own
        // explicitly-called-out exception ("8m超の再合流中だけ小さな追従補正を許可").
        [SerializeField] private float rejoinSpeedMultiplier = 1.3f;

        // Rotates the desired follow slot around followTarget's own facing (its transform.right,
        // the same "facing" convention PlayerController/PlayerCombat already use) rather than a
        // world-fixed offset, so it adapts as the followed Actor turns -- spec §20.19 explicitly
        // asks for this instead of a fixed compass direction. Two followers get two different
        // angles (e.g. -140/+140) so they never converge on the same slot.
        [SerializeField] private float followOffsetAngleDegrees = 150f;

        // Phase 3 §20.20: small-radius patrol between two authored points, used only while
        // Searching. Disabled by default (the same "does nothing unless opted in" contract as
        // followTarget above).
        [SerializeField] private bool patrolEnabled;
        [SerializeField] private Vector3 patrolPointA;
        [SerializeField] private Vector3 patrolPointB;
        [SerializeField] private float patrolSpeed = 1.5f;
        private bool patrolHeadingToB;

        // Phase 3 Step 3-3: optional round gate, same null-permissive pattern established for
        // every other optional field above.
        [SerializeField] private Phase3RoundController roundController;

        // Phase 3 Step 3-5 (spec §20.9's "解除中は移動/射撃/巡回/追跡/カバー移動...全て禁止"):
        // a per-instance freeze, distinct from roundController's round-wide ActionsAllowed gate
        // above -- only the one defender Bot actually assigned to defuse needs to stop, not the
        // whole team. Runtime-only (not serialized): Phase3DefuseCoordinator sets/clears it as
        // assignment changes, so no prefab/scene wiring is needed for it to exist. Checked first
        // in Tick(), before even ResolveDynamicTarget(), so a suspended Bot's target selection
        // itself never changes either -- "他目標への切替禁止" falls out for free rather than
        // needing its own separate guard.
        public bool ExternalActionsSuspended { get; set; }

        // Phase 3 Step 3-5: an externally-assigned move destination (the Bomb, while a defender
        // Bot is approaching it to defuse), reusing the exact MoveWithCollision primitive
        // follow/patrol already use below rather than a new movement system. Takes priority over
        // followTarget/patrolEnabled while Searching (never overrides Engaging's own combat
        // movement) -- but unlike those two fields, it's set/cleared at runtime by
        // Phase3DefuseCoordinator rather than authored once by an Editor bootstrap, since which
        // Bot (if any) is approaching the Bomb changes over the course of a round.
        private Transform moveOverrideTarget;
        [SerializeField] private float moveOverrideStopDistance = 1f;

        public BotState State { get; private set; } = BotState.Searching;
        public BotRole Role => role;

        public void SetMoveOverrideTarget(Transform target)
        {
            moveOverrideTarget = target;
        }

        /// <summary>Exposed for tests to confirm facing freezes once sight is lost, instead of
        /// continuing to silently track the target.</summary>
        public Vector2 FacingDirection => facingDirection;

        private HealthComponent ownHealth;
        private TeamMember ownTeam;

        // Lazily fetched (not Awake/Start): a sibling component on the same GameObject, so
        // GetComponent works whenever first asked regardless of Unity lifecycle timing. Null
        // (no HealthComponent at all, e.g. some test rigs) means "no death state to check".
        private HealthComponent OwnHealth => ownHealth ??= GetComponent<HealthComponent>();

        // Same lazy pattern. Null (no TeamMember, e.g. existing test rigs predating Phase 3
        // Step 3-1) means "no team to check" -- detection falls back to its prior, team-agnostic
        // behavior so none of those rigs need updating.
        private TeamMember OwnTeam => ownTeam ??= GetComponent<TeamMember>();

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        /// <summary>Exposed separately from Update so tests can drive it deterministically.</summary>
        public void Tick(float deltaTime)
        {
            // Fix (死亡時の見た目上の処理漏れ): a bot at 0 HP could otherwise keep chasing,
            // turning, and firing indefinitely.
            if (OwnHealth != null && OwnHealth.IsDead)
                return;

            // Phase 3 Step 3-5: the currently-defusing Bot only (see ExternalActionsSuspended's
            // own doc). Health/TeamRoster/hit-zones/rendering are untouched -- only Tick()'s own
            // movement/facing/firing is skipped, matching spec's explicit "Healthは有効/被弾可能/
            // 敵から標的にされる" requirement.
            if (ExternalActionsSuspended)
            {
                weapon.SetTriggerHeld(false);
                return;
            }

            // Phase 3 §20.4: Initializing/Countdown/Ended freeze every Bot in place -- no
            // movement (combat or follow/patrol alike), no searching, no firing -- while leaving
            // TeamRoster registration and Health untouched.
            if (roundController != null && !roundController.ActionsAllowed)
            {
                weapon.SetTriggerHeld(false);
                return;
            }

            ResolveDynamicTarget();

            if (targetHealth == null || targetZones == null)
            {
                State = BotState.Searching;
                weapon.SetTriggerHeld(false);
                DoNonCombatMovement(deltaTime);
                return;
            }

            Vector2 toTarget = targetZones.BodyCenter - (Vector2)transform.position;

            // Phase 3 §20.3/§20.19/§20.20: never detect/engage a teammate, and never keep
            // "seeing" a target that has already died (previously nothing checked the target's
            // own death at all, so a Bot could keep Engaging/firing at a corpse's hit-zone
            // position -- harmless against HealthComponent's own IsDead guard, but a real gap
            // against "死亡済みActorを標的にしない").
            var targetTeam = targetHealth != null ? targetHealth.GetComponent<TeamMember>() : null;
            bool sameTeam = OwnTeam != null && targetTeam != null && targetTeam.TeamId == OwnTeam.TeamId;
            bool targetAlive = targetHealth == null || !targetHealth.IsDead;

            bool canSee = targetAlive && !sameTeam && VisionShape.IsPointVisible(
                transform.position, facingDirection, targetZones.BodyCenter,
                visionNearRadius, visionFarConeHalfAngleDegrees, visionFarRange, obstructionMask);

            State = canSee ? BotState.Engaging : BotState.Searching;
            weapon.SetTriggerHeld(State == BotState.Engaging);

            if (State != BotState.Engaging)
            {
                DoNonCombatMovement(deltaTime);
                return;
            }

            if (toTarget.sqrMagnitude > 0.0001f)
                facingDirection = RotateTowards(facingDirection, toTarget.normalized, facingTurnRateDegreesPerSecond * deltaTime);

            float angle = Mathf.Atan2(facingDirection.y, facingDirection.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);

            float distance = toTarget.magnitude;
            Vector2 moveDir = Vector2.zero;
            if (distance > preferredRange)
                moveDir = facingDirection; // approach
            else if (distance < retreatRange)
                moveDir = -facingDirection; // retreat

            Vector3 targetPosition = transform.position + (Vector3)(moveDir * moveSpeed * deltaTime);
            if (Physics2D.OverlapCircle(targetPosition, collisionRadius, blockingMask) == null)
                transform.position = targetPosition;

            weapon.TryFireAtTarget(targetHealth, targetZones, obstructionMask);
        }

        /// <summary>
        /// Phase 3 §20.19/§20.20: when a live TeamRoster is wired, scans it every tick for the
        /// nearest enemy this Bot can currently see, falling back to the nearest enemy overall
        /// (still team/death filtered) if none are visible -- so Tick()'s own canSee check below
        /// still correctly reports Searching, but a target reference always exists to face/track
        /// toward rather than leaving facingDirection with nothing to reason about. No-op (and
        /// leaves the legacy single-target fields exactly as externally set) when roster is null,
        /// which is every pre-Step-3-2 Actor/test rig.
        /// </summary>
        private void ResolveDynamicTarget()
        {
            if (roster == null)
                return;

            TeamMember own = OwnTeam;
            if (own == null)
                return;

            TeamMember bestVisible = null;
            float bestVisibleDistanceSquared = float.MaxValue;
            TeamMember nearestAny = null;
            float nearestAnyDistanceSquared = float.MaxValue;

            foreach (TeamMember candidate in roster.Survivors)
            {
                if (candidate == own || candidate.TeamId == own.TeamId)
                    continue;

                CharacterHitZones zones = candidate.GetComponent<CharacterHitZones>();
                if (zones == null)
                    continue;

                float distanceSquared = ((Vector2)zones.BodyCenter - (Vector2)transform.position).sqrMagnitude;
                if (distanceSquared < nearestAnyDistanceSquared)
                {
                    nearestAnyDistanceSquared = distanceSquared;
                    nearestAny = candidate;
                }

                bool visible = VisionShape.IsPointVisible(
                    transform.position, facingDirection, zones.BodyCenter,
                    visionNearRadius, visionFarConeHalfAngleDegrees, visionFarRange, obstructionMask);
                if (visible && distanceSquared < bestVisibleDistanceSquared)
                {
                    bestVisibleDistanceSquared = distanceSquared;
                    bestVisible = candidate;
                }
            }

            TeamMember chosen = bestVisible ?? nearestAny;
            if (chosen != null)
            {
                targetHealth = chosen.Health;
                targetZones = chosen.GetComponent<CharacterHitZones>();
            }
            else
            {
                targetHealth = null;
                targetZones = null;
            }
        }

        /// <summary>Runs whenever this tick ends up not Engaging: follow takes priority over
        /// patrol (a Bot is never wired with both), and a Bot with neither does nothing, exactly
        /// as every Bot did before Step 3-2.</summary>
        private void DoNonCombatMovement(float deltaTime)
        {
            // Phase 3 Step 3-5: an active defuse assignment overrides follow/patrol, mirroring the
            // "does nothing unless opted in, and only one movement mode ever applies" contract
            // followTarget/patrolEnabled already established for each other.
            if (moveOverrideTarget != null)
            {
                DoMoveOverrideMovement(deltaTime);
                return;
            }

            if (followTarget != null)
            {
                DoFollowMovement(deltaTime);
                return;
            }

            if (patrolEnabled)
                DoPatrolMovement(deltaTime);
        }

        private void DoMoveOverrideMovement(float deltaTime)
        {
            Vector2 toTarget = (Vector2)moveOverrideTarget.position - (Vector2)transform.position;
            if (toTarget.magnitude <= moveOverrideStopDistance)
                return; // close enough; Phase3DefuseCoordinator owns the actual defuse-range/occlusion decision

            MoveWithCollision(toTarget.normalized, moveSpeed, deltaTime);
        }

        private void DoFollowMovement(float deltaTime)
        {
            Vector2 botPosition = transform.position;
            Vector2 followPosition = followTarget.position;
            Vector2 toFollowTarget = followPosition - botPosition;
            float distance = toFollowTarget.magnitude;

            Vector2 moveDirection;
            float speed = moveSpeed;
            if (distance > followRejoinDistance)
            {
                // §20.19 "8m以上離れたら再合流優先": ignore the offset slot and head straight in,
                // with a small speed boost (Fix 3) -- otherwise a Player moving away in a straight
                // line at the same moveSpeed can never actually be caught back up to.
                moveDirection = distance > 0.0001f ? toFollowTarget.normalized : Vector2.zero;
                speed = moveSpeed * rejoinSpeedMultiplier;
            }
            else if (distance < followMinDistance - followMinDistanceHysteresis)
            {
                // Too close (including fully overlapping the followed Actor): back off directly
                // rather than aiming for the rotated slot, so the Bot never sits on top of it.
                // Fix 3: the hysteresis margin above keeps a Spawn distance that lands exactly on
                // (or a hair under) followMinDistance from tipping into this branch at all.
                moveDirection = distance > 0.0001f ? -toFollowTarget.normalized : Vector2.zero;
            }
            else
            {
                Vector2 followFacing = followTarget.right;
                float followFacingAngle = Mathf.Atan2(followFacing.y, followFacing.x) * Mathf.Rad2Deg;
                float desiredAngle = (followFacingAngle + followOffsetAngleDegrees) * Mathf.Deg2Rad;
                Vector2 desiredOffset =
                    new Vector2(Mathf.Cos(desiredAngle), Mathf.Sin(desiredAngle)) * followPreferredDistance;
                Vector2 desiredPosition = followPosition + desiredOffset;
                Vector2 toDesiredPosition = desiredPosition - botPosition;

                // Small deadzone avoids jitter once the slot is effectively reached.
                moveDirection = toDesiredPosition.magnitude > 0.3f ? toDesiredPosition.normalized : Vector2.zero;
            }

            MoveWithCollision(moveDirection, speed, deltaTime);
        }

        private void DoPatrolMovement(float deltaTime)
        {
            Vector2 waypoint = patrolHeadingToB ? (Vector2)patrolPointB : (Vector2)patrolPointA;
            Vector2 toWaypoint = waypoint - (Vector2)transform.position;
            if (toWaypoint.magnitude < 0.2f)
            {
                patrolHeadingToB = !patrolHeadingToB;
                waypoint = patrolHeadingToB ? (Vector2)patrolPointB : (Vector2)patrolPointA;
                toWaypoint = waypoint - (Vector2)transform.position;
            }

            Vector2 moveDirection = toWaypoint.sqrMagnitude > 0.0001f ? toWaypoint.normalized : Vector2.zero;
            MoveWithCollision(moveDirection, patrolSpeed, deltaTime);
        }

        /// <summary>
        /// Fix 1 (右側防衛Botの見た目上の挙動異常): the single shared movement primitive behind
        /// follow/patrol/defuse-approach (DoFollowMovement/DoPatrolMovement/
        /// DoMoveOverrideMovement) now also turns facingDirection/transform.rotation toward the
        /// direction actually being walked, using the same turn-rate-limited RotateTowards
        /// Engaging already uses (never an instant snap). Previously only Engaging's own combat
        /// branch touched facing/rotation at all -- every non-combat movement left both frozen at
        /// whatever they were at spawn (or last Engaging), for every Bot equally. That's a general
        /// defect, not a right-side-specific one, but it only reads as visibly "broken" where a
        /// Bot's spawn facing happens to mismatch its own patrol axis: defender_bot_03 spawns
        /// facing 180 deg (west) and patrols along the same east-west axis, so the frozen facing
        /// coincidentally lines up with its movement and the bug is invisible; defender_bot_02
        /// spawns facing 135 deg (its Site-B doorway-facing angle) while patrolling the same
        /// horizontal axis, a ~45-135 deg mismatch that reads as the character visibly gliding
        /// sideways/backwards while "looking" the wrong way. Fixing it at this single shared call
        /// site (rather than duplicating the rotation logic into each of the three callers, or
        /// special-casing defender_bot_02) fixes the vision cone's own direction too (Tick()'s
        /// Searching-state visibility check already reads facingDirection), for every Bot that
        /// uses this method, on both sides of the map, without touching Spawn/Site
        /// positions/BotRole/the Step 3-5 defuse state machine at all.
        /// </summary>
        private void MoveWithCollision(Vector2 direction, float speed, float deltaTime)
        {
            if (direction.sqrMagnitude < 0.0001f)
                return;

            facingDirection = RotateTowards(facingDirection, direction.normalized, facingTurnRateDegreesPerSecond * deltaTime);
            float facingAngle = Mathf.Atan2(facingDirection.y, facingDirection.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, facingAngle);

            Vector3 candidatePosition = transform.position + (Vector3)(direction * speed * deltaTime);
            if (Physics2D.OverlapCircle(candidatePosition, collisionRadius, blockingMask) == null)
                transform.position = candidatePosition;
        }

        private static Vector2 RotateTowards(Vector2 current, Vector2 target, float maxDeltaDegrees)
        {
            float currentAngle = Mathf.Atan2(current.y, current.x) * Mathf.Rad2Deg;
            float targetAngle = Mathf.Atan2(target.y, target.x) * Mathf.Rad2Deg;
            float newAngle = Mathf.MoveTowardsAngle(currentAngle, targetAngle, maxDeltaDegrees);
            float rad = newAngle * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
        }
    }
}
