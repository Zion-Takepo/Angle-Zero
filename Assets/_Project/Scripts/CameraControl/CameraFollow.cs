using UnityEngine;
using AngleZero.Player;

namespace AngleZero.CameraControl
{
    /// <summary>
    /// Fix 5: the Main Camera has been fixed at the origin since step 1. Keeps the camera
    /// centered on the target (the player) every frame so the character stays on screen as it
    /// moves, instead of an eased/lagging follow -- simplicity and an exact guarantee over
    /// tunable smoothing that has no interactive session available to tune it against.
    ///
    /// Fix (ドローン操作中のカメラ): while <see cref="droneOperator"/> reports
    /// <see cref="DroneOperator.IsOperatingDrone"/>, follows the drone instead of the player, so
    /// the player can actually see what the drone is scouting (spec 6.1's whole point). Reverts
    /// to the player automatically the instant operation ends -- duration running out or the
    /// drone being destroyed both flip IsOperatingDrone back to false on their own -- rather than
    /// needing an explicit "operation ended" notification.
    ///
    /// Fix (game_spec.md §18.3): Step 12-9 had added a map-bounds clamp so the camera's own
    /// viewport never showed the void past the map edge. Real play found the clamp itself
    /// objectionable -- it broke the "player always exactly centered" guarantee near any map
    /// edge, which was the more important invariant. The clamp is removed entirely; the camera
    /// now always centers exactly on the target, and showing empty space past the map edge near
    /// a boundary is explicitly accepted.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraFollow : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private Vector2 offset = Vector2.zero;
        [SerializeField] private DroneOperator droneOperator;

        // Phase 3 Step 3-7: runtime-only (not serialized -- who's being spectated, if anyone,
        // changes over the course of a round and has no meaningful Editor-authored default,
        // matching BotAI.moveOverrideTarget's own reasoning from Step 3-5). Non-null takes
        // priority over even the Drone (a dead Player can never be operating the Drone anyway --
        // DroneOperator's own Health.IsDead guards already force-stop it -- so the two never
        // actually compete in practice, but the ordering still reflects "spectating dominates").
        private Transform spectateTarget;

        public void SetSpectateTarget(Transform target)
        {
            spectateTarget = target;
        }

        private void LateUpdate()
        {
            Tick();
        }

        /// <summary>Exposed separately from LateUpdate so tests can drive it deterministically.</summary>
        public void Tick()
        {
            Transform effectiveTarget =
                spectateTarget != null ? spectateTarget :
                droneOperator != null && droneOperator.IsOperatingDrone ? droneOperator.ActiveDroneTransform :
                target;

            if (effectiveTarget == null)
                return;

            Vector3 targetPosition = effectiveTarget.position;
            float x = targetPosition.x + offset.x;
            float y = targetPosition.y + offset.y;

            transform.position = new Vector3(x, y, transform.position.z);
        }
    }
}
