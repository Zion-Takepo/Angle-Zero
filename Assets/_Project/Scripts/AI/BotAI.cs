using UnityEngine;
using AngleZero.Combat;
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

        public BotState State { get; private set; } = BotState.Searching;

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
                return;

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
