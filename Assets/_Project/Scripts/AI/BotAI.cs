using UnityEngine;
using AngleZero.Combat;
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
    /// nearby to pass its own detection check. Once Engaging, facing turns to track the target,
    /// same as a real spotted-you reaction.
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

        [SerializeField] private Vector2 facingDirection = Vector2.right;

        public BotState State { get; private set; } = BotState.Searching;

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        /// <summary>Exposed separately from Update so tests can drive it deterministically.</summary>
        public void Tick(float deltaTime)
        {
            Vector2 toTarget = targetZones.BodyCenter - (Vector2)transform.position;

            bool canSee = VisionShape.IsPointVisible(
                transform.position, facingDirection, targetZones.BodyCenter,
                visionNearRadius, visionFarConeHalfAngleDegrees, visionFarRange, obstructionMask);

            State = canSee ? BotState.Engaging : BotState.Searching;
            weapon.SetTriggerHeld(State == BotState.Engaging);

            if (State != BotState.Engaging)
                return;

            if (toTarget.sqrMagnitude > 0.0001f)
                facingDirection = toTarget.normalized;

            float angle = Mathf.Atan2(facingDirection.y, facingDirection.x) * Mathf.Rad2Deg;
            transform.rotation = Quaternion.Euler(0f, 0f, angle);

            float distance = toTarget.magnitude;
            Vector2 moveDir = Vector2.zero;
            if (distance > preferredRange)
                moveDir = facingDirection; // approach
            else if (distance < retreatRange)
                moveDir = -facingDirection; // retreat

            transform.position += (Vector3)(moveDir * moveSpeed * deltaTime);

            weapon.TryFireAtZone(targetHealth, targetZones, HitZone.Body, obstructionMask);
        }
    }
}
