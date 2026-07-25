using UnityEngine;
using AngleZero.Combat;
using AngleZero.Input;
using AngleZero.Round;

namespace AngleZero.Player
{
    /// <summary>
    /// Twin-stick movement: position follows Move, facing follows Aim. The two are
    /// read independently every frame so moving and aiming never influence each other.
    /// </summary>
    public class PlayerController : MonoBehaviour
    {
        [SerializeField] private InputReader input;
        [SerializeField] private float moveSpeed = 4f;
        // With Physics2D's 0.01 m contact offset, the effective movement radius matches
        // the 0.16 m placeholder body radius. Combat HitZones remain independent.
        [SerializeField] private float collisionRadius = 0.15f;
        [SerializeField] private LayerMask blockingMask;
        [SerializeField] private DroneOperator droneOperator;

        // Phase 3 Step 3-3: optional round gate. Null (every pre-Phase-3 test rig) means
        // "always allowed", matching the exact pattern Step 3-2 established for BotAI's own
        // optional fields.
        [SerializeField] private Phase3RoundController roundController;

        private HealthComponent health;

        // Lazily fetched (not Awake/Start): a sibling component on the same GameObject, so
        // GetComponent works whenever first asked regardless of Unity lifecycle timing. Null
        // (no HealthComponent at all, e.g. some test rigs) means "no death state to check".
        private HealthComponent Health => health ??= GetComponent<HealthComponent>();

        private void Update()
        {
            // Fix (死亡時の見た目上の処理漏れ): a character at 0 HP could otherwise keep moving
            // and turning to aim indefinitely.
            if (Health != null && Health.IsDead)
                return;

            // Phase 3 §20.4: Initializing/Countdown/Ended freeze the Player exactly in place --
            // no movement, no aim rotation -- while leaving CameraFollow's own strict centering
            // (§18.3) untouched, since that just reads whatever transform.position already is.
            if (roundController != null && !roundController.ActionsAllowed)
                return;

            bool operatingDrone = droneOperator != null && droneOperator.IsOperatingDrone;
            // Fix18 follow-up: MoveStick belongs exclusively to the Drone during operation.
            // Applying it to the Player made the following camera look inverted and could move
            // the real Player body into Bot vision and fire.
            if (operatingDrone)
                return;

            Vector2 move = input.MoveInput;
            Vector3 targetPosition = transform.position + (Vector3)(move * moveSpeed * Time.deltaTime);

            if (Physics2D.OverlapCircle(targetPosition, collisionRadius, blockingMask) == null)
                transform.position = targetPosition;

            Vector2 aim = input.AimInput;
            if (aim.sqrMagnitude > 0.0001f)
            {
                float angle = Mathf.Atan2(aim.y, aim.x) * Mathf.Rad2Deg;
                transform.rotation = Quaternion.Euler(0f, 0f, angle);
            }
        }
    }
}
