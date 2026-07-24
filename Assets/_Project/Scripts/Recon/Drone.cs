using System.Collections.Generic;
using UnityEngine;
using AngleZero.Combat;
using AngleZero.Input;

namespace AngleZero.Recon
{
    /// <summary>
    /// Recon drone from spec §6.1: player-steered, short duration, its light radius reveals
    /// Detectable targets (occluded by walls same as vision/gunfire). Destroyed by a single hit
    /// (§6.2); detection stops the instant it's destroyed or its duration runs out.
    /// </summary>
    public class Drone : MonoBehaviour
    {
        [SerializeField] private float duration = 8f;
        [SerializeField] private float moveSpeed = 8f;
        [SerializeField] private float lightRadius = 5f;
        [SerializeField] private LayerMask visionObstructionMask;

        // Step 12-11: matches this prefab's own hit-detection CircleCollider2D (radius 0.5 at the
        // 0.4 local scale = 0.2m effective), so the Drone stops at the same footprint a bullet
        // would need to reach it. blockingMask is Wall + WallBlocking (same as Player/Bot), so
        // fixed walls, the map perimeter, and a destructible wall's movement-blocking collider
        // (disabled only once it reaches the large-hole state) all stop the Drone the same way.
        [SerializeField] private float collisionRadius = 0.2f;
        [SerializeField] private LayerMask blockingMask;

        private static readonly List<Detectable> EmptyList = new();
        private readonly List<Detectable> detected = new();
        private readonly Collider2D[] overlapBuffer = new Collider2D[32];

        private InputReader steeringInput;
        private float remainingTime;
        private bool destroyed;

        public bool IsActive => !destroyed && remainingTime > 0f;
        public float DetectionRadius => lightRadius;
        public IReadOnlyList<Detectable> DetectedTargets => IsActive ? detected : EmptyList;

        public void Launch(InputReader steeringInputReader)
        {
            steeringInput = steeringInputReader;
            remainingTime = duration;
            destroyed = false;
        }

        private void Update()
        {
            // Fix18 follow-up: MoveStick owns Drone steering during operation.
            Vector2 steer = steeringInput != null ? steeringInput.MoveInput : Vector2.zero;
            Tick(Time.deltaTime, steer);
        }

        /// <summary>Advances the drone by one step. Exposed separately from Update so tests can
        /// drive it deterministically, matching the rest of the codebase's Tick(dt) convention.</summary>
        public void Tick(float deltaTime, Vector2 steer)
        {
            if (!IsActive)
                return;

            remainingTime = Mathf.Max(0f, remainingTime - deltaTime);
            transform.position += (Vector3)MoveWithinBounds(steer * moveSpeed * deltaTime);

            RefreshDetection();
        }

        // A single Update() step at the Drone's 8 m/s can be a large discrete jump (worse under
        // frame-rate dips), so this sweeps a circle along the intended move instead of only
        // checking the final position -- an OverlapCircle-at-destination check (as Player/Bot use
        // at their slower speeds) could otherwise let the Drone tunnel clean through a thin wall
        // within a single frame.
        private Vector2 MoveWithinBounds(Vector2 delta)
        {
            float distance = delta.magnitude;
            if (distance <= 0f)
                return Vector2.zero;

            Vector2 direction = delta / distance;

            // Fix (Droneがカバー際で起動すると身動きが取れなくなる): the Drone launches at the
            // Player's own position, but the Player's collisionRadius (0.15m) is smaller than the
            // Drone's (0.2m) -- a Player pressed right up against a wall, which their own
            // collision happily allows, can still launch a Drone that starts already overlapping
            // that wall. A CircleCast swept from an already-overlapping origin reports a
            // same-spot hit for every direction, including ones that would clear it, which would
            // otherwise freeze the Drone in place for the rest of the round.
            //
            // The overlap check below must use a noticeably *smaller* radius than the swept check
            // (a skin width), not collisionRadius itself: a Drone correctly stopped flush against
            // a wall by the CircleCast below sits at essentially zero clearance, and re-checking
            // with the full radius on the very next frame reads that legitimate contact as
            // "embedded" too -- which silently let the Drone drift through walls it had already
            // stopped at (caught by this fix's own regression tests). EmbeddedSkinWidth is well
            // under the 0.05m true overlap from the Player/Drone radius mismatch above, but well
            // over ordinary floating-point contact noise.
            if (Physics2D.OverlapCircle(transform.position, collisionRadius - EmbeddedSkinWidth, blockingMask) != null)
                return delta;

            RaycastHit2D hit = Physics2D.CircleCast(
                transform.position, collisionRadius, direction, distance, blockingMask);
            float allowedDistance = hit.collider != null ? hit.distance : distance;
            return direction * allowedDistance;
        }

        private const float EmbeddedSkinWidth = 0.02f;

        public void DestroyByHit()
        {
            destroyed = true;
            EndOperation();
        }

        public void EndOperation()
        {
            remainingTime = 0f;
            detected.Clear();
        }

        private void RefreshDetection()
        {
            detected.Clear();
            if (!IsActive)
                return;

            int count = Physics2D.OverlapCircleNonAlloc(transform.position, lightRadius, overlapBuffer);
            for (int i = 0; i < count; i++)
            {
                var target = overlapBuffer[i].GetComponentInParent<Detectable>();
                if (target == null || detected.Contains(target))
                    continue;

                if (LineOfSight.IsClear(transform.position, target.transform.position, visionObstructionMask))
                    detected.Add(target);
            }
        }
    }
}
